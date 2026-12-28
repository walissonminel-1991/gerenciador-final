using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Security.Principal;

namespace GerenciadorAplicativos;

// Reducao de conjunto de trabalho por API suportada do Windows.
// Nao e "limpeza de toda a RAM", nao apaga dados e pode gerar novas leituras de disco.
// Escolhe apenas um processo local em segundo plano; automatico reusa a MESMA identidade autorizada.
internal sealed record MemoryTrimTarget(int Pid, DateTime StartedUtc, string Name, string Executable, long WorkingSet);

internal sealed record MemoryIdleCandidate(MemoryTrimTarget Target, TimeSpan Cpu, long ObservedAt, long MinimumBytes);
internal sealed record MemoryTrimMeasurement(bool Accepted, long? Before, long? After, string Message)
{
    internal long? Removed => Before.HasValue && After.HasValue ? Math.Max(0, Before.Value-After.Value) : null;
    internal string Describe(string name) => !Accepted ? Message : Removed is long bytes ?
        $"{name}: conjunto de trabalho {Before!.Value/1048576.0:F1} → {After!.Value/1048576.0:F1} MiB; redução observada {bytes/1048576.0:F1} MiB. O aplicativo continua ativo; a memória pode ser recarregada." :
        $"{name}: Windows aceitou o ajuste, mas a redução não pôde ser medida.";
}

internal static class SelectiveMemoryTrim
{
    private const uint QueryLimited = 0x1000;
    private const uint SetQuota = 0x0100;
    private const long MinimumWorkingSet = 128L * 1024 * 1024;
    private static int trimming;
    internal static readonly TimeSpan MinimumProcessAge=TimeSpan.FromMinutes(1);
    internal static readonly TimeSpan TargetCooldown=TimeSpan.FromMinutes(60);
    internal const int MaximumAutomaticTargets=3;
    private const uint TokenQuery=0x0008;
    private const int TokenElevation=20;
    private const long AutomaticMinimumWorkingSet=192L*1024*1024;
    private const int MaximumSampledProcesses=12;
    internal static long MinimumAutomaticBytes(ulong total) =>
        total>0&&total<=8UL*1024*1024*1024?MinimumWorkingSet:AutomaticMinimumWorkingSet;
    private static readonly string[] AutomaticExcluded = [
        "security", "antivirus", "defender", "sentinel", "crowdstrike", "sophos",
        "kaspersky", "bitdefender", "malwarebytes", "norton", "mcafee", "eset",
        "avast", "forti", "cisco", "paloalto", "system", "service", "backup",
        "password", "credential", "auth", "vpn", "firewall", "endpoint",
        "gerenciadorfinal", "gf-studio", "gfstudio", "monitor", "codex"
    ];
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryCounters
    {
        internal uint Size, PageFaultCount;
        internal UIntPtr PeakWorkingSetSize, WorkingSetSize,
            QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage,
            QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage,
            PagefileUsage, PeakPagefileUsage;
    }
    [DllImport("kernel32.dll", SetLastError=true, EntryPoint="K32GetProcessMemoryInfo")]
    private static extern bool GetProcessMemoryInfo(IntPtr process, ref MemoryCounters counters, uint size);
    [DllImport("kernel32.dll", SetLastError=true)]
    private static extern bool IsProcessCritical(IntPtr process, out bool critical);
    [DllImport("advapi32.dll", SetLastError=true)]
    private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError=true)]
    private static extern bool GetTokenInformation(IntPtr token, int kind, out int value, int size, out int returned);
    private delegate bool EnumWindowProc(IntPtr window, IntPtr state);
    [DllImport("user32.dll", SetLastError=true)]
    private static extern bool EnumWindows(EnumWindowProc callback, IntPtr state);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);

    private static long? ReadWorkingSet(IntPtr process)
    {
        var info=new MemoryCounters { Size=(uint)Marshal.SizeOf<MemoryCounters>() };
        return GetProcessMemoryInfo(process,ref info,info.Size) && info.WorkingSetSize.ToUInt64()<=long.MaxValue ?
            (long)info.WorkingSetSize.ToUInt64() : null;
    }
    private static bool IsNonElevatedCurrentUser(IntPtr process)
    {
        if(!OpenProcessToken(process,TokenQuery,out var token))return false;
        try
        {
            if(!GetTokenInformation(token,TokenElevation,out var elevated,sizeof(int),out var bytes)||
               bytes<sizeof(int)||elevated!=0)return false;
            using var owner=new WindowsIdentity(token);
            using var current=WindowsIdentity.GetCurrent();
            return owner.User is {} sid && current.User is {} own && sid.Equals(own);
        }
        finally{CloseHandle(token);}
    }
    private static HashSet<int>? VisibleProcesses()
    {
        var ids=new HashSet<int>();
        if(!EnumWindows((window,_)=>{
            if(IsWindowVisible(window))
            {
                GetWindowThreadProcessId(window,out uint pid);
                if(pid>0&&pid<=int.MaxValue)ids.Add((int)pid);
            }
            return true;
        },IntPtr.Zero))return null;
        var foreground=GetForegroundWindow();
        if(foreground!=IntPtr.Zero)
        {
            GetWindowThreadProcessId(foreground,out uint pid);
            if(pid>0&&pid<=int.MaxValue)ids.Add((int)pid);
        }
        return ids;
    }
    internal static string IdentityKey(MemoryTrimTarget target) =>
        $"{target.Pid}|{target.StartedUtc.Ticks}|{target.Executable.ToUpperInvariant()}";
    internal static bool IsIdleSample(TimeSpan before,TimeSpan after,TimeSpan elapsed) =>
        elapsed>=TimeSpan.FromMilliseconds(1800) && elapsed<=TimeSpan.FromSeconds(10) &&
        after>=before && (after-before).TotalMilliseconds <= elapsed.TotalMilliseconds*0.025;
    internal static bool AutomaticPathAllowed(string name,string path,long bytes,DateTime started,DateTime now,
        bool visible,bool sameNonElevatedUser,bool critical,string[] roots)
    {
        return AutomaticPathAllowedForCapacity(name,path,bytes,started,now,visible,sameNonElevatedUser,critical,roots,AutomaticMinimumWorkingSet);
    }
    internal static bool AutomaticPathAllowedForCapacity(string name,string path,long bytes,DateTime started,DateTime now,
        bool visible,bool sameNonElevatedUser,bool critical,string[] roots,long minimumBytes)
    {
        if(visible||!sameNonElevatedUser||critical||bytes<Math.Max(MinimumWorkingSet,minimumBytes)||
            started>now||now-started<MinimumProcessAge||AutomaticExcluded.Any(x=>
                name.Contains(x,StringComparison.OrdinalIgnoreCase)))return false;
        string full=Path.GetFullPath(path);
        return roots.Where(x=>!string.IsNullOrWhiteSpace(x)).Any(root=>
            full.StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase)) &&
            !AutomaticExcluded.Any(x=>full.Contains(x,StringComparison.OrdinalIgnoreCase));
    }
    private static string[] AutomaticRoots() => [
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
    ];
    private static bool AutoEligible(Process p,Process current,MemoryTrimTarget target,HashSet<int> visible,
        IntPtr handle,long minimumBytes)
    {
        if(!IsCandidate(p.Id,current.Id,p.SessionId,current.SessionId,p.ProcessName,target.Executable,
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),p.WorkingSet64,
            p.MainWindowHandle!=IntPtr.Zero||visible.Contains(p.Id)))return false;
        if(!TryReadHandleIdentity(handle,out var pid,out var started,out var path)||
            !SameAuthorizedIdentity(target,pid,started,path))return false;
        if(!IsProcessCritical(handle,out bool critical))return false;
        return AutomaticPathAllowedForCapacity(p.ProcessName,path,p.WorkingSet64,started,DateTime.UtcNow,
            visible.Contains(pid),IsNonElevatedCurrentUser(handle),critical,AutomaticRoots(),minimumBytes);
    }
    // A autorização automática pode ser cancelada e a fonte descartada pelo
    // usuário enquanto o worker observa o alvo. Não esperar em WaitHandle que
    // pode ser fechado durante a espera, nem perder um resultado já registrado.
    internal static bool CancelledDuringWait(CancellationToken token,TimeSpan interval)
    {
        if(token.IsCancellationRequested)return true;
        try{Task.Delay(interval,token).GetAwaiter().GetResult();return token.IsCancellationRequested;}
        catch(OperationCanceledException) when(token.IsCancellationRequested){return true;}
        catch(ObjectDisposedException){return true;}
    }
    internal static IReadOnlyList<MemoryIdleCandidate> ChooseAutomaticCandidates(
        ISet<string> recentlyAttempted, CancellationToken token, ulong totalBytes)
    {
        if(!OperatingSystem.IsWindows()||token.IsCancellationRequested)return [];
        long minimumBytes=MinimumAutomaticBytes(totalBytes);
        using var current=Process.GetCurrentProcess();
        var visible=VisibleProcesses(); if(visible==null)return [];
        var candidates=new List<(MemoryTrimTarget target,TimeSpan cpu,long mark)>();
        var processes=Process.GetProcesses();int next=0;
        try
        {
            while(next<processes.Length)
            {
                using var p=processes[next++];
                if(token.IsCancellationRequested)return [];
                try
                {
                    // Cheap first gate: no module/handle inspection of small,
                    // foreign-session, visible or own processes.
                    long workingSet=p.WorkingSet64;
                    if(p.Id<=4||p.Id==current.Id||p.SessionId!=current.SessionId||visible.Contains(p.Id)||workingSet<minimumBytes)continue;
                    var path=p.MainModule?.FileName??"";
                    var target=new MemoryTrimTarget(p.Id,p.StartTime.ToUniversalTime(),p.ProcessName,path,workingSet);
                    if(recentlyAttempted.Contains(IdentityKey(target)))continue;
                    if(!IsCandidate(p.Id,current.Id,p.SessionId,current.SessionId,p.ProcessName,path,
                        Environment.GetFolderPath(Environment.SpecialFolder.Windows),p.WorkingSet64,
                        p.MainWindowHandle!=IntPtr.Zero||visible.Contains(p.Id)))continue;
                    var h=OpenProcess(QueryLimited,false,p.Id); if(h==IntPtr.Zero)continue;
                    try {if(AutoEligible(p,current,target,visible,h,minimumBytes))
                        candidates.Add((target,p.TotalProcessorTime,Stopwatch.GetTimestamp()));}
                    finally{CloseHandle(h);}
                }
                catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception or
                    UnauthorizedAccessException or NotSupportedException or ArgumentException) {}
            }
        }
        finally
        {
            // Unvisited wrappers must be released on early cancellation too.
            while(next<processes.Length)processes[next++].Dispose();
        }
        var limited=candidates.OrderByDescending(x=>x.target.WorkingSet).Take(MaximumSampledProcesses).ToArray();
        if(limited.Length==0||CancelledDuringWait(token,TimeSpan.FromSeconds(2)))return [];
        visible=VisibleProcesses(); if(visible==null)return [];
        var result=new List<MemoryIdleCandidate>();
        foreach(var candidate in limited)
        {
            if(token.IsCancellationRequested)return [];
            try
            {
                using var p=Process.GetProcessById(candidate.target.Pid);
                var h=OpenProcess(QueryLimited,false,p.Id); if(h==IntPtr.Zero)continue;
                try
                {
                    if(!AutoEligible(p,current,candidate.target,visible,h,minimumBytes))continue;
                    var cpu=p.TotalProcessorTime; var mark=Stopwatch.GetTimestamp();
                    if(IsIdleSample(candidate.cpu,cpu,Stopwatch.GetElapsedTime(candidate.mark,mark)))
                        result.Add(new(candidate.target,cpu,mark,minimumBytes));
                }
                finally{CloseHandle(h);}
            }
            catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception or
                UnauthorizedAccessException or NotSupportedException or ArgumentException) {}
        }
        return result.OrderByDescending(x=>x.Target.WorkingSet).Take(MaximumAutomaticTargets).ToArray();
    }
    private static readonly string[] Excluded = [
        "av", "antivirus", "defender", "security", "vpn", "antitrack", "driver",
        "service", "system", "svchost", "lsass", "csrss", "wininit", "winlogon",
        "explorer", "dwm", "sihost", "searchhost", "taskhost", "runtimebroker",
        "smartscreen", "msmpeng", "memory compression"
    ];

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "K32EmptyWorkingSet")]
    private static extern bool EmptyWorkingSet(IntPtr process);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited,
        out long kernel, out long user);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetProcessId(IntPtr process);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags,
        StringBuilder executable, ref uint size);

    internal static bool SameAuthorizedIdentity(MemoryTrimTarget target, int pid, DateTime startedUtc, string path) =>
        target.Pid == pid && target.StartedUtc == startedUtc &&
        !string.IsNullOrWhiteSpace(path) && path.Equals(target.Executable, StringComparison.OrdinalIgnoreCase);

    internal static bool TryReadHandleIdentity(IntPtr handle, out int pid, out DateTime startedUtc, out string path)
    {
        pid = 0; startedUtc = default; path = "";
        if (handle == IntPtr.Zero || !OperatingSystem.IsWindows() ||
            !GetProcessTimes(handle, out long created, out _, out _, out _) ||
            !GetExitCodeProcess(handle, out uint exit) || exit != 259) return false;
        uint id = GetProcessId(handle);
        var buffer = new StringBuilder(32768); uint size = (uint)buffer.Capacity;
        if (id is 0 or > int.MaxValue || !QueryFullProcessImageNameW(handle, 0, buffer, ref size)) return false;
        pid = (int)id; startedUtc = DateTime.FromFileTimeUtc(created); path = buffer.ToString();
        return path.Length > 0;
    }

    internal static bool IsCandidate(int pid, int ownPid, int session, int ownSession,
        string name, string path, string windowsFolder, long bytes, bool hasWindow)
    {
        if (pid <= 4 || pid == ownPid || session != ownSession ||
            hasWindow || bytes < MinimumWorkingSet ||
            string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
            string.IsNullOrWhiteSpace(windowsFolder) ||
            !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return false;
        if (Excluded.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase)))
            return false;
        string windows = Path.GetFullPath(windowsFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string executable = Path.GetFullPath(path);
        return !executable.StartsWith(windows, StringComparison.OrdinalIgnoreCase);
    }

    internal static MemoryTrimTarget? ChooseCandidate()
    {
        if (!OperatingSystem.IsWindows()) return null;
        using var current = Process.GetCurrentProcess();
        int ownPid = current.Id, session = current.SessionId;
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (string.IsNullOrWhiteSpace(windows)) return null;
        var candidates = new List<MemoryTrimTarget>();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    var modulePath = p.MainModule?.FileName ?? "";
                    long bytes = p.WorkingSet64;
                    if (!IsCandidate(p.Id, ownPid, p.SessionId, session, p.ProcessName,
                        modulePath, windows, bytes, p.MainWindowHandle != IntPtr.Zero))
                        continue;
                    candidates.Add(new(p.Id, p.StartTime.ToUniversalTime(), p.ProcessName, modulePath, bytes));
                }
                catch (Exception ex) when (ex is InvalidOperationException or
                    System.ComponentModel.Win32Exception or UnauthorizedAccessException or
                    NotSupportedException) { /* Falha de leitura: nunca autorizar. */ }
            }
        }
        return candidates.OrderByDescending(x=>x.WorkingSet).FirstOrDefault();
    }

    // Existing manual entry point remains compatible; the full GF also records
    // actual resident working-set readings from the exact handle being adjusted.
    internal static bool TryTrimAuthorized(MemoryTrimTarget target, out string result)
    {
        var measured=TrimMeasured(target);
        result=measured.Describe(target.Name);
        return measured.Accepted;
    }
    internal static MemoryTrimMeasurement TrimMeasured(MemoryTrimTarget target,
        MemoryIdleCandidate? automatic=null, Func<bool>? stillAllowed=null)
    {
        var unavailable=new MemoryTrimMeasurement(false,null,null,"O processo mudou ou a operação não está disponível.");
        if (!OperatingSystem.IsWindows() || Interlocked.CompareExchange(ref trimming, 1, 0) != 0) return unavailable;
        try
        {
            using var current=Process.GetCurrentProcess();
            using var p=Process.GetProcessById(target.Pid);
            string path=p.MainModule?.FileName??"";
            string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if(p.StartTime.ToUniversalTime()!=target.StartedUtc||
                !path.Equals(target.Executable,StringComparison.OrdinalIgnoreCase)||
                !IsCandidate(p.Id,current.Id,p.SessionId,current.SessionId,p.ProcessName,path,windows,
                    p.WorkingSet64,p.MainWindowHandle!=IntPtr.Zero))return unavailable;
            IntPtr handle=OpenProcess(QueryLimited|SetQuota,false,p.Id);
            if(handle==IntPtr.Zero)return unavailable with {Message="O Windows não permitiu ajustar a memória desse aplicativo."};
            try
            {
                if(!TryReadHandleIdentity(handle,out int pid,out DateTime started,out string executable)||
                   !SameAuthorizedIdentity(target,pid,started,executable)||
                   !IsProcessCritical(handle,out bool critical)||critical||!IsNonElevatedCurrentUser(handle))return unavailable;
                var visibleNow=VisibleProcesses();
                if(visibleNow is null||visibleNow.Contains(pid))return unavailable;
                if(automatic is {} sample)
                {
                    var visible=VisibleProcesses();
                    var age=Stopwatch.GetElapsedTime(sample.ObservedAt);
                    var cpu=p.TotalProcessorTime;
                    if(visible==null||sample.Target!=target||age>TimeSpan.FromSeconds(10)||
                       cpu<sample.Cpu||(cpu-sample.Cpu).TotalMilliseconds>Math.Max(15,age.TotalMilliseconds*0.025)||
                       !AutoEligible(p,current,target,visible,handle,sample.MinimumBytes))return unavailable;
                }
                long? before=ReadWorkingSet(handle);
                if(automatic is {} idle&&(!before.HasValue||before.Value<Math.Max(MinimumWorkingSet,idle.MinimumBytes)))return unavailable;
                if(stillAllowed!=null&&!stillAllowed())return unavailable with {Message="Pressão normalizada ou automático desligado; nenhum ajuste iniciado."};
                if(!EmptyWorkingSet(handle))return unavailable with {Message="O Windows não conseguiu reduzir a memória desse aplicativo."};
                var after=ReadWorkingSet(handle);
                return new(true,before,after,"O Windows aceitou o ajuste.");
            }
            finally{CloseHandle(handle);}
        }
        catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception or
            UnauthorizedAccessException or NotSupportedException or ArgumentException or EntryPointNotFoundException)
        {return unavailable;}
        finally{Volatile.Write(ref trimming,0);}
    }
}
