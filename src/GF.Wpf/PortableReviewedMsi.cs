using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace GerenciadorAplicativos;

// Reviewed MSI package catalog; provider metadata never becomes an executable command.
// ProductCode can change across a major upgrade; UpgradeCode and MSI context establish continuity.
internal static class PortableReviewedMsi
{
    internal sealed record Recipe(string Id,string Family,string ProductName,string Publisher,string Version,
        string ProductCode,string UpgradeCode,Uri Download,string Sha256,string Signer,string RelativeRoot,string RelativeBinary);
    internal sealed record Plan(Recipe Package,PortableApp? Previous);
    internal static readonly Recipe TortoiseGit=new("tortoisegit-x64-2.19.3.0","TortoiseGit",
        "TortoiseGit 2.19.3.0 (64 bit)","TortoiseGit","2.19.3.0",
        "{6DEF244B-7C5F-492C-9FF7-88B2EC4137DA}","{F46D0E11-F71A-48A0-8A7B-FD8669B5080C}",
        new("https://download.tortoisegit.org/tgit/2.19.0.0/TortoiseGit-2.19.3.0-64bit.msi"),
        "3DB58AEB1699310FD66F669C5E21ACD766C95A569C32460395628BC9904C77AC",
        "Open Source Developer Sven Strickroth","TortoiseGit",@"bin\TortoiseGitProc.exe");
    // Signed official 11.4 maintenance packages. The binaries themselves are
    // unsigned; validate their exact bytes extracted from the reviewed MSI CAB.
    internal static readonly Recipe MariaDbOld=new("mariadb-x64-11.4.13","MariaDB",
        "MariaDB 11.4 (x64)","MariaDB Corporation Ab","11.4.13.0",
        "{51A63B5A-0857-4949-A73A-79433AE91E0B}","{2331E7BD-EE58-431B-9E18-B2B918BCEB1B}",
        new("https://hasky.mariadb.org/mariadb-11.4.13/winx64-packages/mariadb-11.4.13-winx64.msi"),
        "5AF228931E6E13C599060D9EAF78F71A9FA62879A3D3FA9327CB458B756A6C04",
        "MariaDB USA, Inc.","MariaDB 11.4",@"bin\mariadbd.exe");
    internal static readonly Recipe MariaDb=new("mariadb-x64-11.4.14","MariaDB",
        "MariaDB 11.4 (x64)","MariaDB Corporation Ab","11.4.14.0",
        "{BA89C2B9-D63D-4BB0-B96C-C9EEA5785145}","{2331E7BD-EE58-431B-9E18-B2B918BCEB1B}",
        new("https://hasky.mariadb.org/mariadb-11.4.14/winx64-packages/mariadb-11.4.14-winx64.msi"),
        "A5CE9558D2AF6FD960185719A2B0659A2DD9DC91EF0EF772D22B7CE241A72C3C",
        "MariaDB USA, Inc.","MariaDB 11.4",@"bin\mariadbd.exe");
    internal static IReadOnlyList<Recipe> Catalog=>[TortoiseGit,MariaDb,..ReviewedMsiRemovalFirst.Targets];
    internal static bool IsMariaDb(Recipe r)=>r==MariaDb||r==MariaDbOld;
    internal static bool MariaDbSensitive(PortableApp a)=>a.Name.Contains("MariaDB",StringComparison.OrdinalIgnoreCase)||
        a.Publisher.Contains("MariaDB",StringComparison.OrdinalIgnoreCase)||
        Same(Code(a),MariaDb.ProductCode)||Same(Code(a),MariaDbOld.ProductCode);
    internal static Recipe? MariaDbRegistration(PortableApp a)
        => new[]{MariaDbOld,MariaDb}.SingleOrDefault(r=>a.RegisteredMsi&&!a.Restricted&&InMachine64(a)&&
            Same(Code(a),r.ProductCode)&&!a.Hidden&&
            ((a.ReviewedMsiAlias&&Same(a.InventoryId,MariaDbAlias))||Same(a.InventoryId,"LocalMachine|Registry64|"+r.ProductCode))&&
            a.Name==r.ProductName&&a.Publisher==r.Publisher&&a.Version==r.Version&&
            Same(a.InstallLocation.TrimEnd('\\'),Root(r)));
    internal static string? SafeRemoveArguments(PortableApp a,string code)
    {
        if(!Guid.TryParseExact(code,"B",out var id)||id==Guid.Empty||!Same(Code(a),code))return null;
        if(!MariaDbSensitive(a))return "/x "+id.ToString("B")+" /qn /norestart";
        return MariaDbRegistration(a) is null?null:
            "/x "+id.ToString("B")+" /qn /norestart CLEANUPDATA=\"\"";
    }
    internal static string[] MariaDbFileHashes(string version)=>version switch{
        "11.4.13.0"=>["103FDDD6CB26F4692B2438742D498EC66AA9518A23CBF02DD6F2E3DC7F242DE3","2E1F02FD6429878DD49A185332C21F34C957254EFC957820D70274C6CCC7CBA7","DB4BDE74FC1E7A8E644BC3EDA7128515D12F3B3C31C86932784F1CBBFBA2DD3D"],
        "11.4.14.0"=>["4BC20763E9D41A071D928531DCC83A63F3615CA7EF2983CC42A9CD00CC717B69","AB48C8DE5D73329BE7EACCA15A2DB849B4D29C96F994A1663C08F6CE2C40D115","1BCA73854ECD3FAF7CFAFBD6CB4C66A7AB51C79D7B1425985607BDC50599323B"],
        _=>[]
    };
    internal static bool MariaDbBinarySet(Recipe r,string version)
    {
        if(!IsMariaDb(r)||MariaDbFileHashes(version) is not [var wrapper,var server,var client])return false;
        var bin=Path.Combine(Root(r),"bin");
        foreach(var part in new[]{("mariadbd.exe",wrapper),("mysqld.exe",wrapper),("server.dll",server),("mariadb.exe",client)})
        {
            string path=Path.Combine(bin,part.Item1);
            using var stream=InstallerFileGuard.OpenRead(path,true);
            if(!Same(Convert.ToHexString(SHA256.HashData(stream)),part.Item2))return false;
        }
        return true;
    }
    static bool Approved(Recipe r)=>Catalog.Contains(r);
    static string Root(Recipe r)=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),r.RelativeRoot);
    static string Binary(Recipe r)=>Path.Combine(Root(r),r.RelativeBinary);
    static bool Family(Recipe r,PortableApp a)=>a.Name.Equals(r.Family,StringComparison.OrdinalIgnoreCase)||
        a.Name.StartsWith(r.Family+" ",StringComparison.OrdinalIgnoreCase);
    internal const string MariaDbAlias="LocalMachine|Registry64|MariaDB 11.4 (x64)";
    static string Code(PortableApp a)=>a.InventoryId.Equals(MariaDbAlias,StringComparison.OrdinalIgnoreCase)&&
        UninstallCommand.TryParse(a.UninstallString,out var parsed)&&parsed.ProductCode is {} id?id:a.InventoryId.Split('|').Last();
    internal static IReadOnlyList<PortableApp> ReconcileMariaDb(IReadOnlyList<PortableApp> inventory)
    {
        // Vendor MSI deliberately hides its GUID registration (ARPSYSTEMCOMPONENT=1)
        // and publishes a separate visible ARP entry. Never unlock a hidden product
        // by name alone; require the exact two records from a complete snapshot.
        var matches=inventory.Where(MariaDbSensitive).ToArray();
        if(matches.Length!=2)return inventory;
        var aliases=matches.Where(a=>Same(a.InventoryId,MariaDbAlias)&&!a.Hidden&&!a.RegisteredMsi&&!a.Restricted).ToArray();
        var hidden=matches.Where(a=>a.Hidden&&a.RegisteredMsi&&a.Restricted&&InMachine64(a)).ToArray();
        if(aliases is not [var visible]||hidden is not [var native])return inventory;
        var candidate=visible with{RegisteredMsi=true,ReviewedMsiAlias=true};
        var recipe=MariaDbRegistration(candidate);
        if(recipe is null||!Same(native.InventoryId,"LocalMachine|Registry64|"+recipe.ProductCode)||
            native.Name!=visible.Name||native.Publisher!=visible.Publisher||native.Version!=visible.Version||
            !Same(native.InstallLocation.TrimEnd('\\'),visible.InstallLocation.TrimEnd('\\'))||
            !UninstallCommand.TryParse(native.UninstallString,out var nativeCmd)||
            !Same(nativeCmd.ProductCode??"",recipe.ProductCode))return inventory;
        return inventory.Where(a=>a!=native).Select(a=>a==visible?candidate:a).ToArray();
    }
    static bool Same(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase);
    static bool InMachine64(PortableApp a)=>a.InventoryId.StartsWith("LocalMachine|Registry64|",StringComparison.Ordinal);
    static bool VersionAtLeast(string? s,Version target)=>Version.TryParse(s?.TrimStart('v','V'),out var v)&&v>=target;
    static bool RuntimeInstalled(string arch)
    {
        string dir=arch=="x64"?Environment.SystemDirectory:Environment.GetFolderPath(Environment.SpecialFolder.SystemX86);
        var runtime=Path.Combine(dir,"vcruntime140.dll");
        if(!File.Exists(runtime)||!VersionAtLeast(FileVersionInfo.GetVersionInfo(runtime).FileVersion?.Split(' ')[0],new(14,42,34433,0)))return false;
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
        {
            using var h=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view);
            using var k=h.OpenSubKey(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\"+arch);
            if(k?.GetValue("Installed") is 1 && VersionAtLeast(k.GetValue("Version") as string,new(14,42,34433,0)))return true;
        }
        return false;
    }
    static bool GitPresent()=>File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Git\cmd\git.exe"));
    internal static string? MissingPrerequisite(Recipe r)
    {
        if(!Approved(r))return "Receita indisponível.";
        if(IsMariaDb(r)||ReviewedMsiRemovalFirst.For(r)!=null)return null; // reviewed package has no declared external dependency
        if(!GitPresent())return "Git for Windows não confirmado.";
        foreach(var arch in new[]{"x64","x86"})
            if(!RuntimeInstalled(arch))return "Visual C++ Redistributable "+arch+" ausente ou abaixo da versão exigida.";
        return null;
    }
    internal static bool CanPrepareRuntime(Recipe r)=>r==TortoiseGit&&GitPresent()&&(!RuntimeInstalled("x64")||!RuntimeInstalled("x86"));
    // Fixed Microsoft redistributables; they are shared dependencies, never a residual cleanup target.
    internal static async Task<string> InstallRuntimesAsync(Action<string,double?>? phase=null)
    {
        if(!CanPrepareRuntime(TortoiseGit))return "Pré-requisitos já presentes ou Git não confirmado.";
        const string claim="msi:runtime-v14";
        if(!PortableAppActions.TryClaimPending(claim))return "Operação anterior requer reconciliação.";
        bool started=false,success=false;
        using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(15));var ct=deadline.Token;
        try
        {
            if(!DiagnosticTrace.Write("MSI.DEPENDENCIA etapa=consentimento estado=confirmado receita=vc14"))return "Diário indisponível.";
            var items=new[]{
                (Arch:"x64",Url:"https://download.visualstudio.microsoft.com/download/pr/c5d455ba-0384-409f-a5c4-c8faba4b0205/7ACA0477C32519E54D888102ECF02495C8C05F83D61858A73BF75958DDC29835/VC_redist.x64.exe",Hash:"7ACA0477C32519E54D888102ECF02495C8C05F83D61858A73BF75958DDC29835",Length:18863152L),
                (Arch:"x86",Url:"https://download.visualstudio.microsoft.com/download/pr/9b86116f-5f77-4f8f-8eba-bcea3cbdddc6/067B997E8E2D444EDA6F5ADCE816FCAB23154192C4C04F8EEBB24B01A757F4BF/VC_redist.x86.exe",Hash:"067B997E8E2D444EDA6F5ADCE816FCAB23154192C4C04F8EEBB24B01A757F4BF",Length:6917368L)};
            string local=InstallerFileGuard.ValidateLocalPath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            using var localLease=InstallerFileGuard.PinDirectory(local,true);
            string cache=Path.Combine(local,"GerenciadorFinal.Work2");Directory.CreateDirectory(cache);
            using var cacheLease=InstallerFileGuard.PinDirectory(cache,true);
            string parent=Path.Combine(cache,"installers");Directory.CreateDirectory(parent);
            using var parentLease=InstallerFileGuard.PinDirectory(parent,true);
            string folder=Path.Combine(parent,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
            using var folderLease=InstallerFileGuard.PinDirectory(folder,true);
            foreach(var item in items)
            {
                if(RuntimeInstalled(item.Arch))continue;
                var path=Path.Combine(folder,"vc_redist."+item.Arch+".exe");
                using(var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})
                using(var http=new HttpClient(handler){Timeout=TimeSpan.FromMinutes(5)})
                {
                    http.DefaultRequestHeaders.UserAgent.Add(ProductHttpIdentity.UserAgent);
                    using var response=await http.GetAsync(item.Url,HttpCompletionOption.ResponseHeadersRead,ct);
                    response.EnsureSuccessStatusCode();
                    if(response.Content.Headers.ContentLength!=item.Length)throw new InvalidDataException("Tamanho divergente.");
                    using var input=await response.Content.ReadAsStreamAsync(ct);
                    using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true);
                    byte[] buffer=new byte[65536];long received=0;
                    for(int n;(n=await input.ReadAsync(buffer.AsMemory(),ct))>0;)
                    {received+=n;if(received>item.Length)throw new InvalidDataException("Tamanho divergente.");await output.WriteAsync(buffer.AsMemory(0,n),ct);phase?.Invoke("Baixando Visual C++ "+item.Arch,100.0*received/item.Length);}
                    if(received!=item.Length)throw new InvalidDataException("Pacote incompleto.");
                }
                using var hold=InstallerFileGuard.OpenRead(path,true);
                var info=FileVersionInfo.GetVersionInfo(path);
                if(!Same(Convert.ToHexString(await SHA256.HashDataAsync(hold,ct)),item.Hash)||
                    !VerifiedUpdaters.VerifyAuthenticode(path,"Microsoft Corporation",out _)||
                    info.FileVersion!="14.52.37025.0"||info.ProductName!="Microsoft Visual C++ v14 Redistributable ("+item.Arch+") - 14.52.37025")
                    return "Dependência não corresponde ao pacote Microsoft revisado. Nenhuma execução.";
                if(RuntimeInstalled(item.Arch))continue;
                if(!DiagnosticTrace.Write("MSI.DEPENDENCIA etapa=despacho arquitetura="+item.Arch))return "Diário indisponível.";
                var psi=new ProcessStartInfo(path){UseShellExecute=true,Verb="runas",WorkingDirectory=folder,WindowStyle=ProcessWindowStyle.Hidden};
                foreach(var a in new[]{"/install","/quiet","/norestart"})psi.ArgumentList.Add(a);
                phase?.Invoke("Instalando dependência "+item.Arch+" silenciosamente.",null);
                using var process=Process.Start(psi)??throw new IOException("Instalação não iniciada.");
                started=true;await process.WaitForExitAsync(ct);
                if(process.ExitCode!=0||!RuntimeInstalled(item.Arch))
                {
                    DiagnosticTrace.Write("MSI.DEPENDENCIA etapa=resultado estado=pendente codigo="+process.ExitCode+" arquitetura="+item.Arch);
                    return "Dependência não confirmada (código "+process.ExitCode+"). Confira antes de repetir.";
                }
                if(!DiagnosticTrace.Write("MSI.DEPENDENCIA etapa=resultado estado=confirmado codigo=0 arquitetura="+item.Arch))return "Diário indisponível.";
            }
            success=RuntimeInstalled("x64")&&RuntimeInstalled("x86");
            return success?"Visual C++ x64/x86 confirmados no Registro e arquivos de runtime. Dependências compartilhadas serão preservadas.":"Dependências ainda não confirmadas.";
        }
        finally{if(!started||success)PortableAppActions.ResolvePending(claim);}
    }

    static string[]? Related(Recipe r)
    {
        var result=new List<string>();
        for(uint i=0;i<64;i++)
        {
            var b=new StringBuilder(39);
            uint status=MsiEnumRelatedProducts(r.UpgradeCode,0,i,b);
            if(status==259)return result.ToArray();
            if(status!=0||!Guid.TryParseExact(b.ToString(),"B",out _))return null;
            result.Add(b.ToString());
        }
        return null;
    }
    static bool InstalledBinary(Recipe r,string version)
    {
        if(IsMariaDb(r)){
            try{return MariaDbBinarySet(r,version);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException){return false;}
        }
        var binary=Binary(r);
        if(!File.Exists(binary))return false;
        if(ReviewedMsiRemovalFirst.For(r) is {} replacement)
        {
            try{return ReviewedMsiRemovalFirst.BinaryMatches(replacement,version,binary);}
            catch(Exception ex)when(IntegratedResidualCleanup.Expected(ex)){return false;}
        }
        try {
            using var pin=InstallerFileGuard.OpenRead(binary,true);
            var info=FileVersionInfo.GetVersionInfo(binary);
            return Version.TryParse(version,out var expected)&&Version.TryParse(info.FileVersion?.Split(' ')[0],out var actual)&&actual==expected&&
                VerifiedUpdaters.GetPortableExecutableMachine(binary)==0x8664&&
                TrustedFileSignature.TryGetSigner(binary,out var signer,out _)&&
                (Same(signer,r.Signer)||Same(signer,"Open Source Developer, Sven Strickroth"));
        } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException){return false;}
    }
    static bool Pending(Recipe r)=>PortableAppActions.HasPending("msi:"+r.UpgradeCode)||
        ReviewedMsiPending.Observe(ReviewedMsiPending.Parent,Guid.Parse(r.UpgradeCode)).Status!=ReviewedMsiPending.State.Clear;
    internal static bool PendingFor(PortableApp app)=>Catalog.Any(r=>Family(r,app)&&Pending(r));
    internal static void ReconcilePending(PortableAppActions.ScanResult scan){
        if(!scan.Complete)return;
        foreach(var r in Catalog){
            try{
                var obs=ReviewedMsiPending.Observe(ReviewedMsiPending.Parent,Guid.Parse(r.UpgradeCode));
                if(ReviewedMsiRemovalFirst.For(r)!=null)continue; // multi-package receipt requires its own reconciliation
                if(obs.Status!=ReviewedMsiPending.State.ReconcileAfterBoot||obs.Receipt is not {} receipt||
                    receipt.Product!=Guid.Parse(r.ProductCode))continue;
                var related=Related(r);var rows=scan.Items.Where(a=>Family(r,a)).ToArray();
                if(related is not [var code]||!Same(code,r.ProductCode)||rows is not [var row]||
                    !InMachine64(row)||!Same(Code(row),r.ProductCode)||row.Name!=r.ProductName||row.Publisher!=r.Publisher||row.Version!=r.Version||
                    !PortableAppActions.CanRemoveIdentity(row,scan)||!InstalledBinary(r,r.Version))continue;
                if(!DiagnosticTrace.Write("MSI.PACOTE etapa=reconciliacao estado=confirmado_pos_reinicio receita="+r.Id))continue;
                if(!ReviewedMsiPending.CleanCache(ReviewedMsiPending.Parent,receipt,r.Id,r.Sha256))
                    DiagnosticTrace.Write("MSI.CACHE estado=preservado receita="+r.Id);
                if(ReviewedMsiPending.Complete(ReviewedMsiPending.Parent,receipt))PortableAppActions.ResolvePending("msi:"+r.UpgradeCode);
            }catch(Exception ex) when(IntegratedResidualCleanup.Expected(ex)){ /* remain blocked */ }
        }
    }
    internal static Plan? Prepare(Recipe r,PortableApp? previous)
        =>!Approved(r)||Pending(r)?null:PrepareIdentity(r,previous);
    static Plan? PrepareIdentity(Recipe r,PortableApp? previous)
    {
        if(!Approved(r)||previous!=null&&!Family(r,previous)||!Environment.Is64BitOperatingSystem||MissingPrerequisite(r)!=null)return null;
        var inv=PortableAppActions.Scan();if(!inv.Complete)return null;
        var family=inv.Items.Where(a=>Family(r,a)).ToArray();
        var related=Related(r);if(related==null)return null;
        if(previous==null)
            return family.Length==0&&related.Length==0&&!Directory.Exists(Root(r))?new(r,null):null;
        if(family is not [var found]||found!=previous||related is not [var product]||!Same(product,Code(found))||
            !InMachine64(found)||!Same(found.Publisher,r.Publisher)||!found.RegisteredMsi||found.Restricted||
            !Version.TryParse(found.Version,out var oldVersion)||!Version.TryParse(r.Version,out var next)||oldVersion>=next||
            !(IsMariaDb(r)?MariaDbRegistration(found)==MariaDbOld:ReviewedMsiRemovalFirst.For(r) is {} f?ReviewedMsiRemovalFirst.Before(f,found)&&ReviewedMsiRemovalFirst.Closed(f):found.Name.Equals(r.Family+" "+found.Version+" (64 bit)",StringComparison.Ordinal))||
            !PortableAppActions.CanRemoveIdentity(found,inv)||!InstalledBinary(r,found.Version))return null;
        // MSI identity is independently bound to the registered product code and upgrade family.
        return new(r,previous);
    }
    internal static bool MatchesPackage(Recipe r,string file)
    {
        if(ReviewedMsiRemovalFirst.For(r)!=null)return ReviewedMsiRemovalFirst.PayloadMetadataMatches(r,MsiPackageEvidence.Read(file));
        if((!Approved(r)&&r!=MariaDbOld)||MsiOpenDatabase(file,IntPtr.Zero,out var db)!=0)return false;
        try {
            return Same(Property(db,"ProductCode")??"",r.ProductCode)&&
                Same(Property(db,"UpgradeCode")??"",r.UpgradeCode)&&
                Property(db,"ProductVersion")==r.Version&&Property(db,"ProductName")==r.ProductName&&
                Property(db,"Manufacturer")==r.Publisher&&Property(db,"ALLUSERS")=="1"&&
                (!IsMariaDb(r)||Property(db,"CLEANUPDATA")=="1"&&MariaDbCleanupCondition(db));
        } finally {MsiCloseHandle(db);}
    }
    static bool MariaDbCleanupCondition(uint db)
    {
        // Exact reviewed conditional custom action; no generic MSI property authorization.
        const string expected="($C.datadir=2) AND (CLEANUPDATA) AND NOT UPGRADINGPRODUCTCODE";
        foreach(string action in new[]{"RemoveDataDirectory.SetProperty","RemoveDataDirectory"}){
            string sql="SELECT "+(char)96+"Condition"+(char)96+" FROM "+(char)96+"InstallExecuteSequence"+(char)96+
                " WHERE "+(char)96+"Action"+(char)96+"='"+action+"'";
            if(MsiDatabaseOpenView(db,sql,out var view)!=0)return false;
            try{
                if(MsiViewExecute(view,0)!=0||MsiViewFetch(view,out var rec)!=0)return false;
                try{var b=new StringBuilder(512);uint n=512;if(MsiRecordGetString(rec,1,b,ref n)!=0||b.ToString()!=expected)return false;}
                finally{MsiCloseHandle(rec);}
            }finally{MsiCloseHandle(view);}
        }
        return true;
    }
    static string? Property(uint db,string name)
    {
        // Only a fixed set of literal property names is queried by MatchesPackage.
        var query="SELECT `Value` FROM `Property` WHERE `Property`='"+name+"'";
        if(MsiDatabaseOpenView(db,query,out var view)!=0)return null;
        try {
            if(MsiViewExecute(view,0)!=0||MsiViewFetch(view,out var rec)!=0)return null;
            try {var b=new StringBuilder(512);uint n=512;return MsiRecordGetString(rec,1,b,ref n)==0?b.ToString():null;}
            finally {MsiCloseHandle(rec);}
        } finally {MsiCloseHandle(view);}
    }
    static bool Absent(Recipe r)
    {
        var scan=PortableAppActions.Scan();var related=Related(r);
        if(!scan.Complete||related is not {Length:0}||scan.Items.Any(a=>Family(r,a)))return false;
        try{_=File.GetAttributes(Root(r));return false;}
        catch(FileNotFoundException){return true;}catch(DirectoryNotFoundException){return true;}
    }
    static async Task<int> RunMsiAsync(string executor,params string[] args)
    {
        var psi=new ProcessStartInfo(executor){UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory,WindowStyle=ProcessWindowStyle.Hidden};
        foreach(var a in args)psi.ArgumentList.Add(a);
        using var process=Process.Start(psi)??throw new IOException("MSI não iniciou.");
        using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(15));await process.WaitForExitAsync(stop.Token);
        return process.ExitCode;
    }
    static async Task DownloadOwnedAsync(Recipe r,string path,Action<FileStream> created,CancellationToken ct,Action<string,double?>? phase)
    {
        using var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false};
        using var http=new HttpClient(handler){Timeout=TimeSpan.FromMinutes(8)};http.DefaultRequestHeaders.UserAgent.Add(ProductHttpIdentity.UserAgent);
        using var response=await http.GetAsync(r.Download,HttpCompletionOption.ResponseHeadersRead,ct);
        response.EnsureSuccessStatusCode();
        long exactSize=ReviewedMsiRemovalFirst.ExpectedBytes(r);
        if(response.Content.Headers.ContentLength is not long length||length<=0||(exactSize>0?length!=exactSize:length>260*1024*1024))
            throw new InvalidDataException("Tamanho do pacote não confirmado.");
        using var input=await response.Content.ReadAsStreamAsync(ct);
        using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true);created(output);
        byte[] buffer=new byte[65536];long received=0;
        for(int n;(n=await input.ReadAsync(buffer.AsMemory(),ct))>0;)
        {received+=n;if(received>length)throw new InvalidDataException("Tamanho divergente.");await output.WriteAsync(buffer.AsMemory(0,n),ct);phase?.Invoke("Baixando MSI oficial.",100.0*received/length);}
        if(received!=length)throw new InvalidDataException("Pacote incompleto.");
    }
    static bool After(Plan plan)
    {
        var r=plan.Package;var scan=PortableAppActions.Scan();var related=Related(r);
        if(!scan.Complete||related is not [var code]||!Same(code,r.ProductCode))return false;
        var rows=scan.Items.Where(a=>Family(r,a)).ToArray();
        return rows is [var row]&&InMachine64(row)&&Same(Code(row),r.ProductCode)&&
            row.Name==r.ProductName&&row.Publisher==r.Publisher&&row.Version==r.Version&&
            PortableAppActions.CanRemoveIdentity(row,scan)&&InstalledBinary(r,r.Version)&&
            (ReviewedMsiRemovalFirst.For(r) is null||ReviewedMsiRemovalFirst.MetadataMatches(r,MsiPackageEvidence.Installed(r.ProductCode,"machine")));
    }
    // Separate initial install/upgrade plans; no arbitrary path, URL, or switch accepted.
    internal static async Task<string> ExecuteAsync(Plan plan,Action<string,double?>? phase=null,Action<UpdateAttemptResult,bool>? recordOutcome=null)
    {
        var r=plan.Package;
        if(Prepare(r,plan.Previous)!=plan)return "Bloqueado: identidade, versão ou dependências mudaram. Nenhuma alteração.";
        string operation=plan.Previous==null?"instalacao":"atualizacao";
        string claim="msi:"+r.UpgradeCode;
        if(!PortableAppActions.TryClaimPending(claim))return "Operação MSI anterior requer reconciliação.";
        int? nativeExit=null;bool auditFailed=false;
        bool started=false,confirmed=false,restored=false,rollbackMarked=false; ReviewedMsiPending.Record? receipt=null,rollbackCache=null;
        string? rollbackFile=null,rollbackFolder=null;InstallerFileGuard.FileIdentity? rollbackInitial=null;
        IReadOnlyList<InstallerFileGuard.DirectoryIdentity>? rollbackChain=null;
        var replacement=ReviewedMsiRemovalFirst.For(r);
        string? ownFolder=null,ownFile=null; IReadOnlyList<InstallerFileGuard.DirectoryIdentity>? ownChain=null; InstallerFileGuard.FileIdentity? ownInitial=null;
        using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(20));
        var ct=deadline.Token;
        try {
            if(replacement!=null&&!await ReviewedMsiRemovalFirst.VerifyCatalog(replacement,ct))
                    return "Bloqueado: catálogo autenticado divergiu da receita revisada.";
                if(!DiagnosticTrace.Write("MSI.PACOTE etapa=consentimento estado=confirmado operacao="+operation+" receita="+r.Id))
                return "Diário indisponível. Nenhuma alteração.";
            string local=InstallerFileGuard.ValidateLocalPath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            using var localLease=InstallerFileGuard.PinDirectory(local,allowLeafWrites:true);
            string cache=Path.Combine(local,"GerenciadorFinal.Work2");Directory.CreateDirectory(cache);
            using var cacheLease=InstallerFileGuard.PinDirectory(cache,allowLeafWrites:true);
            string parent=Path.Combine(cache,"installers");Directory.CreateDirectory(parent);
            using var parentLease=InstallerFileGuard.PinDirectory(parent,allowLeafWrites:true);
            string folder=Path.Combine(parent,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
            using var folderLease=InstallerFileGuard.PinDirectory(folder,allowLeafWrites:true);
            string path=Path.Combine(folder,r.Id+".msi"); ownFolder=folder; ownFile=path; ownChain=folderLease.Identities();
              await DownloadOwnedAsync(r,path,f=>ownInitial=InstallerFileGuard.ReadIdentity(f),ct,phase);
            phase?.Invoke(replacement!=null?"Validando SHA-256 autenticado e identidade MSI.":"Validando SHA-256, assinatura e identidade MSI.",null);
            using var packageLease=InstallerFileGuard.OpenMsiRead(path);
            if(!Same(Convert.ToHexString(await SHA256.HashDataAsync(packageLease,ct)),r.Sha256)||
                !(replacement!=null?ReviewedMsiRemovalFirst.VerifyPinnedPackage(r,path,packageLease):VerifiedUpdaters.VerifyAuthenticode(path,r.Signer,out _))||!MatchesPackage(r,path))
                return "Bloqueado: pacote não corresponde à receita revisada.";
            using var rollback= replacement!=null&&plan.Previous!=null? await PrepareRollback():null;
                async Task<FileStream> PrepareRollback(){
                    var f=replacement!;var folderId=Guid.NewGuid();
                    rollbackFolder=Path.Combine(parent,folderId.ToString("N"));Directory.CreateDirectory(rollbackFolder);
                    using var dirPin=InstallerFileGuard.PinDirectory(rollbackFolder,true);rollbackChain=dirPin.Identities();
                    rollbackFile=Path.Combine(rollbackFolder,f.Previous.Id+".msi");
                    await DownloadOwnedAsync(f.Previous,rollbackFile,x=>rollbackInitial=InstallerFileGuard.ReadIdentity(x),ct,
                        (p,pct)=>phase?.Invoke("Preparando pacote de recuperação anterior.",pct));
                    var held=InstallerFileGuard.OpenMsiRead(rollbackFile);
                    try{
                        if(!ReviewedMsiRemovalFirst.VerifyPinnedPackage(f.Previous,rollbackFile,held))throw new InvalidDataException("Pacote de recuperação divergente.");
                        var dir=rollbackChain.Last();
                        rollbackCache=new ReviewedMsiPending.Record(Guid.Parse(f.Previous.UpgradeCode),Guid.Parse(f.Previous.ProductCode),folderId,
                            Guid.NewGuid(),DateTime.UtcNow.Ticks,Environment.TickCount64,InstallerFileGuard.ReadIdentity(held),dir.Volume,dir.Index);
                        return held;
                    }catch{held.Dispose();throw;}
                }
                if(PrepareIdentity(r,plan.Previous)!=plan)return "Bloqueado: estado mudou antes do despacho.";
            string executor=Path.Combine(Environment.SystemDirectory,"msiexec.exe");
            using var executorLease=InstallerFileGuard.OpenWindowsMsiExecutor();
            var fid=InstallerFileGuard.ReadIdentity(packageLease);var dir=folderLease.Identities().Last();
            var candidateReceipt=new ReviewedMsiPending.Record(Guid.Parse(r.UpgradeCode),Guid.Parse(r.ProductCode),
                Guid.ParseExact(Path.GetFileName(folder),"N"),Guid.NewGuid(),DateTime.UtcNow.Ticks,Environment.TickCount64,fid,dir.Volume,dir.Index);
            if(!ReviewedMsiPending.Begin(parent,candidateReceipt))return "Bloqueado: recibo local de operação pendente indisponível.";
            receipt=candidateReceipt;
            if(rollbackCache is {} pre){if(!ReviewedMsiPending.BeginRollback(parent,candidateReceipt,pre))return "Recibo de recuperação indisponível; nenhuma remoção.";rollbackMarked=true;}
            if(!DiagnosticTrace.Write("MSI.PACOTE etapa=despacho operacao="+operation+" receita="+r.Id))return "Diário indisponível. Nenhuma alteração.";
            var psi=new ProcessStartInfo(executor){UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory,WindowStyle=ProcessWindowStyle.Hidden};
            if(IsMariaDb(r)){
                // Fresh installation is binaries only: no new database, service, guest access
                // or bundled HeidiSQL. Minor update relies on reviewed MigrateFeatureStates.
                psi.Arguments="/i \""+path+"\" /qn /norestart REBOOT=ReallySuppress CLEANUPDATA=\"\""+
                    (plan.Previous is null?" ADDLOCAL=ALL REMOVE=DBInstance,HeidiSQL,ThirdPartyTools":"");
            }else {foreach(var a in new[]{"/i",path,"/qn","/norestart","REBOOT=ReallySuppress"})psi.ArgumentList.Add(a);if(ReviewedMsiRemovalFirst.ExplicitMachine(r))psi.ArgumentList.Add("ALLUSERS=1");}
            if(replacement!=null&&plan.Previous!=null)
              {
                  if(rollback is null||rollbackFile is null||!ReviewedMsiRemovalFirst.Closed(replacement))return "Bloqueado: recuperação ou arquivos em uso.";
                  phase?.Invoke("Removendo versão anterior, conforme orientação do fabricante.",null);
                  started=true;
                  int removal=await RunMsiAsync(executor,"/x",replacement.Previous.ProductCode,"/qn","/norestart","REBOOT=ReallySuppress");
                  // The previous removal has its own native code; target update exit is still unknown.
                  if(removal!=0||!await UpdateInstallationContract.ConfirmAfterAsync(()=>Task.FromResult(Absent(r)),ct))
                  {if(removal is 3010 or 1641)ReviewedMsiPending.MarkReboot(parent,candidateReceipt);
                   return "Remoção anterior não confirmada (código "+removal+"). Operação pendente; pacotes preservados.";}
                  if(!DiagnosticTrace.Write("MSI.PACOTE etapa=remocao_anterior estado=confirmado receita="+r.Id)){auditFailed=true;return "Diário indisponível após remoção; recuperação preservada.";}
                  nativeExit=null; // do not substitute previous removal code for the target installer
              }
              phase?.Invoke("Windows Installer: operação silenciosa.",null);
              started=true; // ambiguous launch remains pending
            using var proc=Process.Start(psi)??throw new IOException("Windows Installer não iniciou.");
            await proc.WaitForExitAsync(ct);
            int exit=proc.ExitCode;nativeExit=exit;
            if((exit is 3010 or 1641)&&receipt is {} rebootReceipt&&!ReviewedMsiPending.MarkReboot(parent,rebootReceipt))
                DiagnosticTrace.Write("MSI.PACOTE etapa=reconciliação estado=recibo_indisponivel receita="+r.Id);
            phase?.Invoke("Conferindo registro, família MSI e binário instalado.",null);
            // A reboot-required result is not final; no automatic reboot or retry.
            bool present=exit==0&&await UpdateInstallationContract.ConfirmAfterAsync(()=>Task.FromResult(After(plan)),ct);
            confirmed=present&&DiagnosticTrace.Write("MSI.PACOTE etapa=resultado estado=confirmado codigo=0 receita="+r.Id);
            auditFailed=present&&!confirmed;
            if(confirmed)return r.ProductName+" confirmado no registro, MSI e binário.";
              if(replacement!=null&&plan.Previous!=null&&rollback!=null&&rollbackFile!=null&&exit is not (0 or 3010 or 1641)&&Absent(r))
              {
                  phase?.Invoke("Restaurando versão anterior verificada.",null);
                  var restoreArgs=new[]{"/i",rollbackFile,"/qn","/norestart","REBOOT=ReallySuppress"};
                  if(ReviewedMsiRemovalFirst.ExplicitMachine(replacement.Previous))restoreArgs=[..restoreArgs,"ALLUSERS=1"];
                  int restore=await RunMsiAsync(executor,restoreArgs);
                  restored=restore==0&&await UpdateInstallationContract.ConfirmAfterAsync(()=>Task.FromResult(After(new(replacement.Previous,null))),ct)&&
                      DiagnosticTrace.Write("MSI.PACOTE etapa=recuperacao estado=confirmado receita="+r.Id);
                  if(restored)return "Atualização não concluída; versão anterior restaurada e confirmada.";
              }
            auditFailed|=!DiagnosticTrace.Write("MSI.PACOTE etapa=resultado estado=pendente codigo="+exit+" receita="+r.Id);
            return exit is 3010 or 1641?"Pendente: Windows exige reinicialização. Confira antes de repetir.":"Resultado MSI não confirmado (código "+exit+"). Confira o inventário.";
        }
        finally {
            if(plan.Previous!=null&&PortableUpdateHistory.FromReviewed(started,confirmed,restored,nativeExit) is {} typed)recordOutcome?.Invoke(typed,auditFailed);
            if(!started||confirmed||restored){
                  bool release=true;
                  if(rollbackCache is {} old&&replacement!=null)
                  {
                      if(!ReviewedMsiPending.CleanCache(ReviewedMsiPending.Parent,old,replacement.Previous.Id,replacement.Previous.Sha256))
                      {DiagnosticTrace.Write("MSI.CACHE estado=preservado_recuperacao receita="+r.Id);release=false;}
                      if(release&&rollbackMarked)release=ReviewedMsiPending.CompleteRollback(ReviewedMsiPending.Parent,old);
                  }
                  else if(rollbackFolder!=null&&rollbackFile!=null&&rollbackChain!=null&&
                    !ReviewedMsiPending.CleanAbandoned(rollbackFolder,rollbackFile,rollbackChain,rollbackInitial))release=false;
                if(receipt is {} done){
                    if(!ReviewedMsiPending.CleanCache(ReviewedMsiPending.Parent,done,r.Id,r.Sha256))
                      {DiagnosticTrace.Write("MSI.CACHE estado=preservado receita="+r.Id);if(replacement!=null)release=false;}
                      if(release)release=ReviewedMsiPending.Complete(ReviewedMsiPending.Parent,done);
                }
                else if(!started&&ownFolder!=null&&ownFile!=null&&ownChain!=null&&
                    !ReviewedMsiPending.CleanAbandoned(ownFolder,ownFile,ownChain,ownInitial))DiagnosticTrace.Write("MSI.CACHE estado=preservado_pre_despacho receita="+r.Id);
                if(release)PortableAppActions.ResolvePending(claim);
            }
        }
    }
    [DllImport("msi.dll",EntryPoint="MsiEnumRelatedProductsW",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint MsiEnumRelatedProducts(string upgradeCode,uint reserved,uint index,StringBuilder product);
    [DllImport("msi.dll",EntryPoint="MsiOpenDatabaseW",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint MsiOpenDatabase(string path,IntPtr persist,out uint db);
    [DllImport("msi.dll",EntryPoint="MsiDatabaseOpenViewW",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint MsiDatabaseOpenView(uint db,string sql,out uint view);
    [DllImport("msi.dll",ExactSpelling=true)]static extern uint MsiViewExecute(uint view,uint record);
    [DllImport("msi.dll",ExactSpelling=true)]static extern uint MsiViewFetch(uint view,out uint record);
    [DllImport("msi.dll",EntryPoint="MsiRecordGetStringW",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint MsiRecordGetString(uint record,uint field,StringBuilder value,ref uint size);
    [DllImport("msi.dll",ExactSpelling=true)]static extern uint MsiCloseHandle(uint handle);
}







