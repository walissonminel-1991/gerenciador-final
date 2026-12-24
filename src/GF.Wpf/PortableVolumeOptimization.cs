using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
namespace GerenciadorAplicativos;
internal sealed record PortableDiskInfo(string Name,long TotalSize,long AvailableFreeSpace,string Label,string Format,string VolumeId);
internal static class PortableVolumeOptimization
{
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool GetVolumeNameForVolumeMountPoint(string mount,StringBuilder result,uint length);
    internal static string ReadId(string root)
    {
        if(SingleVolumeOptimization.TaskForRoot(root)==null)return "";
        var buffer=new StringBuilder(128);
        return GetVolumeNameForVolumeMountPoint(root,buffer,(uint)buffer.Capacity)?buffer.ToString():"";
    }
    internal static PortableDiskInfo[] ReadDisks()
    {
        var result=new List<PortableDiskInfo>();
        foreach(var drive in DriveInfo.GetDrives())
        {
            try
            {
                if(drive.DriveType!=DriveType.Fixed||!drive.IsReady||SingleVolumeOptimization.TaskForRoot(drive.Name)==null)continue;
                string label="",format="";
                try{label=drive.VolumeLabel;}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
                try{format=drive.DriveFormat;}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
                result.Add(new(drive.Name,drive.TotalSize,drive.AvailableFreeSpace,label,format,ReadId(drive.Name)));
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        }
        return result.ToArray();
    }
    // A volume GUID must be a real native volume identity, not just a nonempty string.
    internal static bool TryVolumeIdentity(string? id,out Guid guid)
    {
        guid=Guid.Empty;
        const string prefix=@"\\?\Volume";
        return id is not null&&id.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&id.EndsWith('\\')&&
            Guid.TryParseExact(id[prefix.Length..^1],"B",out guid)&&guid!=Guid.Empty;
    }
    internal static bool CanOffer(PortableDiskInfo disk)=>TryVolumeIdentity(disk.VolumeId,out _)&&
        SingleVolumeOptimization.TaskForRoot(disk.Name)!=null&&SingleVolumeOptimization.IsEligible(DriveType.Fixed,true,disk.Format);
    internal static bool Matches(PortableDiskInfo offered,PortableDiskInfo current)=>CanOffer(offered)&&CanOffer(current)&&
        string.Equals(offered.Name,current.Name,StringComparison.OrdinalIgnoreCase)&&
        string.Equals(offered.VolumeId,current.VolumeId,StringComparison.OrdinalIgnoreCase)&&
        string.Equals(offered.Format,current.Format,StringComparison.OrdinalIgnoreCase);
    internal static string[]? CommandArguments(PortableDiskInfo offered)=>
        CanOffer(offered)&&SingleVolumeOptimization.TryParseTask(SingleVolumeOptimization.TaskForRoot(offered.Name),out var volume)?
            new[]{volume,"/O","/U"}:null;
    internal static ProcessStartInfo? BuildStart(PortableDiskInfo offered)
    {
        string system=Environment.SystemDirectory;
        var args=CommandArguments(offered);
        if(args is null||string.IsNullOrWhiteSpace(system)||!Path.IsPathFullyQualified(system))return null;
        var start=new ProcessStartInfo(Path.Combine(system,"defrag.exe")){
            WorkingDirectory=system,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in args)start.ArgumentList.Add(arg);
        return start;
    }
    // Pure policy around injected native boundaries. No command is started before every guard.
    internal static async Task<string> RunChecked(PortableDiskInfo offered,bool administrator,
        Func<PortableDiskInfo[]> read,Func<string,string> readId,Func<PortableDiskInfo,Task<int>> dispatch,Action<string> phase)
    {
        var args=CommandArguments(offered);
        if(args is null)return "Volume não elegível. Nenhuma otimização executada.";
        if(!administrator)return "Otimização requer sessão como administrador. Nenhum comando executado.";
        var found=read().Where(x=>string.Equals(x.Name,offered.Name,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if(found is not [var current]||!Matches(offered,current))
            return "Volume alterado, duplicado ou indisponível. Nenhum comando executado.";
        phase("O Windows escolhe a otimização adequada para "+args[0]+".");
        if(!string.Equals(readId(offered.Name),offered.VolumeId,StringComparison.OrdinalIgnoreCase))
            return "Volume alterado. Nenhuma operação iniciada.";
        int code=await dispatch(offered);
        return code==0?"O Windows informou conclusão da otimização de "+args[0]+".":
            "Otimização não confirmada ("+code+"). Consulte o estado de "+args[0]+".";
    }
    static async Task<int> Dispatch(PortableDiskInfo offered)
    {
        var start=BuildStart(offered)??throw new InvalidOperationException("Alvo inválido.");
        using var child=Process.Start(start)??throw new InvalidOperationException("Não iniciou a ferramenta do Windows.");
        var stdout=child.StandardOutput.ReadToEndAsync();var stderr=child.StandardError.ReadToEndAsync();
        await child.WaitForExitAsync();await stdout;await stderr;
        return child.ExitCode;
    }
    internal static Task<string> Run(PortableDiskInfo offered,Action<string> phase)
    {
        using var identity=System.Security.Principal.WindowsIdentity.GetCurrent();
        bool administrator=new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        return RunChecked(offered,administrator,ReadDisks,ReadId,Dispatch,phase);
    }
}
