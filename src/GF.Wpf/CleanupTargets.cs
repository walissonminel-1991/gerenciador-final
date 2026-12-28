using System.Runtime.InteropServices;

namespace GerenciadorAplicativos;

internal sealed record CleanupTarget(string Task, string Title, bool Elevated = false)
{
    internal static readonly CleanupTarget UserTemp = new("clean-user-temp", "Temporários do usuário");
    internal static readonly CleanupTarget WindowsTemp = new("clean-windows-temp", "Temporários do Windows", true);
    internal static readonly CleanupTarget UpdateCache = new("clear-update-cache", "Cache do Windows Update", true);
    internal static readonly CleanupTarget DirectX = new("clean-directx-cache", "Shaders DirectX");
    internal static readonly CleanupTarget RecycleBin = new("empty-recycle-bin", "Lixeira");
    internal static IReadOnlyList<CleanupTarget> All { get; } = [UserTemp, WindowsTemp, UpdateCache, DirectX, RecycleBin];

    internal static CleanupTarget? FromTask(string task) => All.FirstOrDefault(target => target.Task == task);

    internal bool CanScanDirectory => this==UserTemp||this==WindowsTemp||this==UpdateCache||this==DirectX;

    // The reviewed scope is a fixed category, not an arbitrary path supplied
    // by a mutable environment variable. Do not silently reinterpret it.
    internal static string? ResolveApprovedDirectory(string expected,string? approved)
    {
        try
        {
            if(!Path.IsPathFullyQualified(expected)||approved is not null&&!Path.IsPathFullyQualified(approved))return null;
            string path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(expected));
            if(string.Equals(path,Path.TrimEndingDirectorySeparator(Path.GetPathRoot(path)!),StringComparison.OrdinalIgnoreCase))return null;
            if(approved is null)return path;
            string reviewed=Path.TrimEndingDirectorySeparator(Path.GetFullPath(approved));
            return string.Equals(path,reviewed,StringComparison.OrdinalIgnoreCase)?reviewed:null;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return null;}
    }
    private string DirectoryPath(string? approvedScope)
    {
        if(!CanScanDirectory)throw new InvalidDataException("Categoria sem escopo de diretório autorizado.");
        string expected=this==UserTemp?Child(Environment.SpecialFolder.LocalApplicationData,"Temp"):
            this==DirectX?Child(Environment.SpecialFolder.LocalApplicationData,"D3DSCache"):
            Child(Environment.SpecialFolder.Windows,this==WindowsTemp?"Temp":@"SoftwareDistribution\Download");
        if(this==UserTemp&&ResolveApprovedDirectory(expected,Path.GetTempPath()) is null)
            throw new InvalidDataException("TEMP atual diverge da categoria fixa do usuário.");
        return ResolveApprovedDirectory(expected,approvedScope)??throw new InvalidDataException("Escopo mudou após revisão.");

        static string Child(Environment.SpecialFolder folder,string relative)
        {
            string root=Environment.GetFolderPath(folder);
            if(!Path.IsPathFullyQualified(root))throw new InvalidDataException("O caminho da categoria não está disponível neste perfil.");
            return Path.Combine(root,relative);
        }
    }

    internal TemporaryCleanupEstimate Estimate(CancellationToken token, Action<CleanupProgress>? progress,string? approvedScope=null)
    {
        try
        {
            if (token.IsCancellationRequested) return new(0, 0, true) { State = CleanupState.Cancelled };
            if(!OperatingSystem.IsWindows()||!CanScanDirectory)return new(0,0,true){State=CleanupState.Unavailable};
            string scope=DirectoryPath(approvedScope);
            using var services = this == UpdateCache ? new UpdateCacheServiceStatus() : null;
            return SafeTemporaryCleanup.Estimate(scope,token,progress,services is null?null:services.CheckState);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
        { return new(0, 0, true) { State = CleanupState.Unavailable }; }
    }

    internal TemporaryCleanupResult Clean(CancellationToken token, Action<CleanupProgress>? progress, Action<string>? log,string? approvedScope=null)
    {
        try
        {
            if (token.IsCancellationRequested) return TemporaryCleanupResult.WithoutChanges(CleanupState.Cancelled);
            if(!OperatingSystem.IsWindows()||!CanScanDirectory)return TemporaryCleanupResult.WithoutChanges(CleanupState.Unavailable);
            string scope=DirectoryPath(approvedScope);
            using var services=this==UpdateCache?new UpdateCacheServiceStatus():null;
            return SafeTemporaryCleanup.Clean(scope,log,token,progress,services is null?null:services.CheckState);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
        {
            log?.Invoke(ex.Message);
            return TemporaryCleanupResult.WithoutChanges(CleanupState.Unavailable);
        }
    }
}

// Consultar os serviços requer só acesso de leitura. Não parar nem iniciar
// serviços para conseguir acesso ao cache ou interromper uma atualização.
internal sealed class UpdateCacheServiceStatus : IDisposable
{
    private readonly ServiceHandle _manager = OpenSCManagerW(null, null, 1);
    private readonly ServiceHandle? _bits;
    private readonly ServiceHandle? _windowsUpdate;

    internal UpdateCacheServiceStatus()
    {
        if (_manager.IsInvalid) return;
        _bits = OpenServiceW(_manager, "BITS", 4);
        _windowsUpdate = OpenServiceW(_manager, "wuauserv", 4);
    }

    internal CleanupState CheckState()
    {
        if (_bits is not { IsInvalid: false } || _windowsUpdate is not { IsInvalid: false } ||
            !QueryServiceStatus(_bits, out var bits) || !QueryServiceStatus(_windowsUpdate, out var update))
            return CleanupState.Unavailable;
        const uint stopped = 1;
        return bits.CurrentState == stopped && update.CurrentState == stopped ? CleanupState.Complete : CleanupState.Busy;
    }

    public void Dispose()
    {
        _windowsUpdate?.Dispose();
        _bits?.Dispose();
        _manager.Dispose();
    }

    private sealed class ServiceHandle : Microsoft.Win32.SafeHandles.SafeHandleZeroOrMinusOneIsInvalid
    {
        public ServiceHandle() : base(ownsHandle: true) { }
        protected override bool ReleaseHandle() => CloseServiceHandle(handle);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        public uint Type, CurrentState, ControlsAccepted, Win32Error, ServiceError, Checkpoint, WaitHint;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern ServiceHandle OpenSCManagerW(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern ServiceHandle OpenServiceW(ServiceHandle manager, string name, uint access);
    [DllImport("advapi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryServiceStatus(ServiceHandle service, out ServiceStatus status);
    [DllImport("advapi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseServiceHandle(IntPtr service);
}
