using System.Runtime.InteropServices;
using System.Text;

namespace GerenciadorAplicativos;

internal sealed record DriverLocalInf(string Name,string Sha256,string Signer);
internal static class DriverCopyInfGraph
{
    // SetupAPI resolves INF syntax, field quoting and [Strings] expansions.
    // Only signed files in the same folder or nested ordinary directories are reviewed.
    internal static DriverLocalInf[] Inspect(string path,CancellationToken token)
    {
        string root=Path.GetDirectoryName(Path.GetFullPath(path))!;
        var items=new Dictionary<string,DriverLocalInf>(StringComparer.OrdinalIgnoreCase);
        Visit(Path.GetFileName(path));
        return items.Values.ToArray();
        void Visit(string name)
        {
            token.ThrowIfCancellationRequested();
            name=SafeRelative(name);
            if(items.ContainsKey(name))return;
            if(items.Count>=64)throw new IOException("Grafo CopyINF excede limite.");
            string file=Path.Combine(root,name);
            var trust=DriverInfVerification.InspectInf(file,token);
            if(trust.Trust!=DriverInfTrust.VerifiedInf)throw new IOException("INF ou dependência não assinada: "+name);
            items.Add(name,new(name,trust.Sha256,trust.Signer));
            foreach(var dep in References(file,token))Visit(Path.Combine(Path.GetDirectoryName(name)??"",dep));
        }
    }
    internal static string Digest(DriverLocalInf[] items) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n",items.OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).Select(x=>x.Name.ToUpperInvariant()+":"+x.Sha256)))));
    private static string SafeRelative(string value)
    {
        while(value.StartsWith(@".\",StringComparison.Ordinal))value=value[2..];
        if(string.IsNullOrWhiteSpace(value)||Path.IsPathRooted(value)||value.Length>512||value.Contains(':')||value.Contains('/')||
            value.Split(Path.DirectorySeparatorChar).Any(x=>x.Length==0||x is "." or ".."||x.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c is not ('.' or '_' or '-'))))
            throw new IOException("CopyINF caminho relativo inválido.");
        if(!DriverPackageLinks.IsValidInf(Path.GetFileName(value)))throw new IOException("CopyINF nome inválido.");
        return value;
    }
    private static string[] References(string path,CancellationToken token)
    {
        var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        IntPtr handle=SetupOpenInfFileW(path,null,2,out _);
        if(handle==new IntPtr(-1))throw new IOException("SetupOpenInfFile");
        try
        {
            for(uint i=0;i<65536;i++)
            {
                token.ThrowIfCancellationRequested();
                var section=new StringBuilder(1024);
                if(!SetupEnumInfSectionsW(handle,i,section,(uint)section.Capacity,out _))
                {
                    if(Marshal.GetLastWin32Error()==259)return result.ToArray();
                    throw new IOException("SetupEnumInfSections: "+Marshal.GetLastWin32Error());
                }
                if(!SetupFindFirstLineW(handle,section.ToString(),"CopyINF",out var context))continue;
                do
                {
                    uint count=SetupGetFieldCount(ref context);
                    if(count is 0 or >32)throw new IOException("CopyINF campos inválidos.");
                    for(uint n=1;n<=count;n++)
                    {
                        var name=new StringBuilder(1024);
                        if(!SetupGetStringFieldW(ref context,n,name,(uint)name.Capacity,out _))
                            throw new IOException("CopyINF campo indisponível.");
                        _ = SafeRelative(name.ToString());
                        result.Add(name.ToString());
                        if(result.Count>64)throw new IOException("CopyINF limite.");
                    }
                    if(!SetupFindNextMatchLineW(ref context,"CopyINF",out var next))break;
                    context=next;
                }while(true);
            }
            throw new IOException("Limite de seções INF.");
        }
        finally{SetupCloseInfFile(handle);}
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct InfContext { public IntPtr Inf,CurrentInf; public uint Section,Line; }
    [DllImport("setupapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    private static extern IntPtr SetupOpenInfFileW(string file,string? infClass,uint style,out uint errorLine);
    [DllImport("setupapi.dll",ExactSpelling=true)]
    private static extern void SetupCloseInfFile(IntPtr handle);
    [DllImport("setupapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    private static extern bool SetupEnumInfSectionsW(IntPtr handle,uint index,StringBuilder buffer,uint size,out uint needed);
    [DllImport("setupapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    private static extern bool SetupFindFirstLineW(IntPtr handle,string section,string key,out InfContext context);
    [DllImport("setupapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    private static extern bool SetupFindNextMatchLineW(ref InfContext context,string key,out InfContext next);
    [DllImport("setupapi.dll",ExactSpelling=true)]
    private static extern uint SetupGetFieldCount(ref InfContext context);
    [DllImport("setupapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    private static extern bool SetupGetStringFieldW(ref InfContext context,uint index,StringBuilder buffer,uint size,out uint needed);
}
