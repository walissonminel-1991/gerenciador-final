using System.Diagnostics;
using System.Security.Cryptography;
using System.Globalization;
using System.Text.Json;

namespace GerenciadorAplicativos;

// Elevação única, sem registro de inicialização, tarefa, serviço ou senha.
// Chamado exclusivamente após a confirmação explícita e fechamento normal.
internal sealed record V269AdminLaunchTicket(string Path,string Sha256)
{
    internal IReadOnlyDictionary<string,string>? ManagedFiles {get;init;}
    internal string[] PresentationArguments {get;init;}=[];
}

internal static class V269AdminSessionLauncher
{
    internal static bool IsEligible(string? path) =>
        !string.IsNullOrWhiteSpace(path)&&Path.IsPathFullyQualified(path)&&
        string.Equals(Path.GetFileName(path),"GerenciadorFinal.exe",StringComparison.OrdinalIgnoreCase)&&
        !path.Contains('"')&&!path.Contains('\r')&&!path.Contains('\n')&&File.Exists(path);

    internal static ProcessStartInfo Build(string path)
    {
        if(!IsEligible(path))throw new InvalidDataException("Executável atual não elegível.");
        return new ProcessStartInfo
        {
            FileName=path,WorkingDirectory=Path.GetDirectoryName(path)!,
            UseShellExecute=true,Verb="runas"
        };
    }

    private static FileStream OpenStable(string path)
    {
        if(!IsEligible(path))throw new InvalidDataException("Executável atual não elegível.");
        // Não seguir uma troca de link no caminho que será passado ao UAC.
        for(string? item=path;item is not null;item=Path.GetDirectoryName(item))
        {
            if((File.GetAttributes(item)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Caminho com redirecionamento não elegível.");
            if(string.Equals(item,Path.GetPathRoot(item),StringComparison.OrdinalIgnoreCase))break;
        }
        return new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
    }
    // Only audited visual configuration, never recovery, monitor, test-output or arbitrary arguments.
    static readonly string[] PresentationFlags=["--gf-shell-compacto","--gf-cenas-interativo","--gf-cenas-interativo-adaptativo","--gf-cenas-configuracoes","--gf-cenas-sistema","--gf-cenas-reparo","--gf-cenas-limpeza","--gf-cenas-drivers","--gf-cenas-inicializacao","--gf-cenas-shell-permanente","--gf-cenas-shell-menu-retido","--gf-cenas-footer-retido"];
    internal static string[] SelectPresentationArguments(string[] args)=>PresentationFlags.Where(x=>args.Contains(x,StringComparer.Ordinal)).ToArray();
    // No-argument product opens the already validated composition. An explicit
    // subset still means exactly that subset for historical engineering probes.
    internal static string[] ResolvePresentationArguments(string[] args)
    {
        var selected=SelectPresentationArguments(args);
        if(selected.Length>0)return selected;
        if(args.Contains("--gf-cenas-interativo-ensaio",StringComparer.Ordinal))
            return PresentationFlags.ToArray();
        if(args.Any(x=>x.StartsWith("--gf-prova-",StringComparison.Ordinal)||
                      x.StartsWith("--gf-cenas-ensaio-",StringComparison.Ordinal)))return [];
        return PresentationFlags.ToArray();
    }
    static readonly HashSet<string> EffectivePresentation=new(ResolvePresentationArguments(Environment.GetCommandLineArgs()),StringComparer.Ordinal);
    internal static bool PresentationEnabled(string flag)=>EffectivePresentation.Contains(flag);

    static readonly string[] ManagedNames=["GerenciadorFinal.dll","GerenciadorFinal.deps.json","GerenciadorFinal.runtimeconfig.json","Microsoft.Windows.SDK.NET.dll","WinRT.Runtime.dll","YamlDotNet.dll"];
    const int MaxManagedFiles=512;
    const long MaxManagedBytes=512L*1024*1024;
    // The portable self-contained build loads CLR and WPF from its own folder.
    // Its elevation ticket must cover that local runtime, not just the six
    // managed files of the framework-dependent build.
    static string[] ManagedFileNames(string path)
    {
        string root=Path.GetDirectoryName(path)!;
        bool localRuntime;
        try
        {
            using var config=InstallerFileGuard.OpenRead(Path.Combine(root,"GerenciadorFinal.runtimeconfig.json"),true);
            using var json=JsonDocument.Parse(config);
            localRuntime=json.RootElement.GetProperty("runtimeOptions").TryGetProperty("includedFrameworks",out _);
        }
        catch(Exception ex) when(ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {throw new InvalidDataException("Configuração de runtime inválida.",ex);}
        string[] core=["coreclr.dll","hostfxr.dll","hostpolicy.dll","clrjit.dll","System.Private.CoreLib.dll"];
        localRuntime|=core.Any(name=>File.Exists(Path.Combine(root,name)));
        if(!localRuntime)return ManagedNames.ToArray();
        if(core.Any(name=>!File.Exists(Path.Combine(root,name))))
            throw new InvalidDataException("Runtime local incompleto.");
        var names=new HashSet<string>(ManagedNames,StringComparer.OrdinalIgnoreCase);
        void Add(string folder,string? prefix)
        {
            foreach(var file in Directory.EnumerateFiles(folder,"*.dll",SearchOption.TopDirectoryOnly).Take(MaxManagedFiles+1))
            {
                string name=Path.GetFileName(file);
                if(prefix!=null&&!name.EndsWith(".resources.dll",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("DLL não esperada em diretório de idioma.");
                names.Add(prefix==null?name:Path.Combine(prefix,name));
                if(names.Count>MaxManagedFiles)throw new InvalidDataException("Runtime excede o limite de arquivos.");
            }
        }
        Add(root,null);
        var dirs=Directory.EnumerateDirectories(root).Take(33).ToArray();
        if(dirs.Length>32)throw new InvalidDataException("Diretórios de runtime excedem o limite.");
        foreach(var folder in dirs)
        {
            string culture=Path.GetFileName(folder);
            if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0||Directory.EnumerateDirectories(folder).Any())
                throw new InvalidDataException("Diretório de runtime inesperado.");
            try
            {
                if(!CultureInfo.GetCultureInfo(culture).Name.Equals(culture,StringComparison.OrdinalIgnoreCase))
                    throw new CultureNotFoundException();
            }
            catch(CultureNotFoundException ex){throw new InvalidDataException("Diretório não é idioma do runtime.",ex);}
            Add(folder,culture);
        }
        return names.Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    static Dictionary<string,string> ManagedHashes(string path)
    {
        var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);long total=0;
        foreach(var name in ManagedFileNames(path))
        {
            var file=Path.Combine(Path.GetDirectoryName(path)!,name);
            using var stream=InstallerFileGuard.OpenRead(file,true);
            total+=stream.Length;if(total>MaxManagedBytes)throw new InvalidDataException("Runtime excede o limite de bytes.");
            result.Add(name,Convert.ToHexString(SHA256.HashData(stream)));
        }
        return result;
    }
    internal static V269AdminLaunchTicket Prepare(string path)
    {
        using var stream=OpenStable(path);
        var ticket=new V269AdminLaunchTicket(Path.GetFullPath(path),Convert.ToHexString(SHA256.HashData(stream)));
        if(string.Equals(Environment.ProcessPath,path,StringComparison.OrdinalIgnoreCase))ticket=ticket with{ManagedFiles=ManagedHashes(path),PresentationArguments=SelectPresentationArguments(Environment.GetCommandLineArgs())};return ticket;
    }
    internal static bool Verify(V269AdminLaunchTicket ticket)
    {
        try
        {
            using var stream=OpenStable(ticket.Path);
            if(Convert.ToHexString(SHA256.HashData(stream))!=ticket.Sha256)return false;
            if(ticket.ManagedFiles is null)return !string.Equals(Environment.ProcessPath,ticket.Path,StringComparison.OrdinalIgnoreCase);
            var observed=ManagedHashes(ticket.Path);return observed.Count==ticket.ManagedFiles.Count&&observed.All(x=>ticket.ManagedFiles.TryGetValue(x.Key,out var hash)&&hash==x.Value);
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or
            ArgumentException or System.Security.SecurityException){return false;}
    }
    internal static bool RequestOnce(V269AdminLaunchTicket ticket)=>RequestProtected(ticket,null);
    internal static bool RequestWhileOpen(V269AdminLaunchTicket ticket)
    {
        if(PortableGeneralSettings.ReadElevation()!=false)return false;
        try
        {
            using var handoff=GfAdminHandoffEvents.Create();
            return RequestProtected(ticket,handoff);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException)
        {return false;}
    }
    private static bool RequestProtected(V269AdminLaunchTicket ticket,GfAdminHandoffEvents? handoff)
    {
        try
        {
            if(!string.Equals(Environment.ProcessPath,ticket.Path,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Origem alterada.");
            using var stream=OpenStable(ticket.Path);
            if(Convert.ToHexString(SHA256.HashData(stream))!=ticket.Sha256||ticket.ManagedFiles is null)throw new InvalidDataException("Executável alterado após confirmação.");
            string root=Path.GetDirectoryName(ticket.Path)!;
            var names=ManagedFileNames(ticket.Path);
            bool localRuntime=names.Length>ManagedNames.Length;
            if(names.Length!=ticket.ManagedFiles.Count||!names.All(ticket.ManagedFiles.ContainsKey))
                throw new InvalidDataException("Conjunto de dependências mudou.");
            using var directory=InstallerFileGuard.PinDirectory(root,!localRuntime);
            var held=new List<FileStream>();
            var folders=new List<IDisposable>();
            try
            {
                if(localRuntime)
                    foreach(var folder in names.Select(Path.GetDirectoryName).Where(x=>!string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase))
                        folders.Add(InstallerFileGuard.PinDirectory(Path.Combine(root,folder!),false));
                long total=0;
                foreach(var name in names)
                {
                    var file=Path.Combine(root,name);
                    var f=InstallerFileGuard.OpenRead(file,true);held.Add(f);
                    total+=f.Length;
                    if(total>MaxManagedBytes||!ticket.ManagedFiles.TryGetValue(name,out var hash)||
                       Convert.ToHexString(SHA256.HashData(f))!=hash)
                        throw new InvalidDataException("Assembly ou dependência alterada.");
                }
                if(!names.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(ManagedFileNames(ticket.Path)))
                    throw new InvalidDataException("Conjunto de dependências mudou.");
                // Files and runtime directories remain pinned through the single
                // explicitly authorized ShellExecute; no signature claim is inferred.
                var start=Build(ticket.Path);foreach(var arg in SelectPresentationArguments(ticket.PresentationArguments))start.ArgumentList.Add(arg);
                if(handoff is not null)start.ArgumentList.Add(handoff.Argument);
                using var process=Process.Start(start);
                return process is not null&&(handoff is null||handoff.WaitForReadyAndCommit(process));
            }
            finally{foreach(var f in held)f.Dispose();foreach(var folder in folders)folder.Dispose();}
        }
        catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or IOException or InvalidDataException or
            UnauthorizedAccessException or InvalidOperationException or ArgumentException or System.Security.SecurityException)
        {
            return false;
        }
    }
}
