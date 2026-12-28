using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

namespace GerenciadorAplicativos;

// Reviewed per-user Squirrel releases. Reuses the original Squirrel format,
// installed registration and signed binary checks and the shared EXE transaction.
internal static class ReviewedSquirrelProfiles
{
    internal sealed record Release(string Version,Uri Url,string Sha,long Bytes,string Updater,string Launcher,string Binary,string Package,long PackageBytes);
    internal const string Id="GitHub.GitHubDesktop", Name="GitHub Desktop", Publisher="GitHub, Inc.", Code="GitHubDesktop", Inventory="CurrentUser|Registry64|GitHubDesktop",
        Official="https://desktop.github.com/", SignedBy="GitHub, Inc.";
    internal static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Code);
    internal static readonly Release Previous=new("4.0.0",new("https://desktop.githubusercontent.com/releases/4.0.0-0f104a18/GitHubDesktopSetup-x64.exe"),
        "83B52DECB7BE64EAC69E8ED641B320C1F26AD5B4958923411C8744E1F3B7886A",289201952,
        "054B7314BE3671C55A902A5E0AC3FD1E52634FF7532E2B5754770AE2B834F03E","98BE8CA5E6BE735D6271C66883F7D72C6B73D57F198A617E2A0DC01D6AD2A923",
        "2F36CAD3BE73E230F77714ECF197E22287FFEA41E56A005BF36E78069C20F383","7B75CB617900CC0A825DB979947736D58A5273F39BAC5739C74B8FBFD94DC47D",288883625);
    internal static readonly Release Target=new("4.0.1",new("https://desktop.githubusercontent.com/releases/4.0.1-53be01da/GitHubDesktopSetup-x64.exe"),
        "49F7EA69467DFCDD8E7DEB5EF18AD59EADA567E70E33F2B63CDCA88DC2F36F9F",289211168,
        "E56E878D69CCF4D4E4477D6452057F82C67E7195191D3197DB6D6E63A8F9826D","76B147147419A65A0CB25BEF18FA8F87EEEAC5AE6B01552C477155273FB70832",
        "E040978339B2D5AE917E401656800495A4E5D91C9FB70955F552EE3B722F5E6E","358B7FD6FBB3733996B0BDDF96E54B42E4BACC9D21D9DE31DD8AFA1851D660B3",288893584);
    // Only the exact vendor-created files observed after native 4.0.1 removal.
    // Unrecognized paths (including arbitrary executable/config/log files) and
    // the separate Roaming user-data tree never acquire deletion authority.
    internal const string ResidualPolicy="reviewed-squirrel-user-root";
    internal static readonly (string Path,long Size,string Sha)[] Residues=[
        (".dead",1,"36A9E7F1C95B82FFB99743E0C5C4CE95D83C9A430AAC59F84EF3CBFAB6145068"),
        ("Update.exe",2045728,Target.Updater),
        (@"app-4.0.1\d3dcompiler_47.dll",4741488,"A05F99734F7C4822FEFC12B367AF21FD0976ED6608752FB1E1E80B6ECE7ECBBB"),
        (@"app-4.0.1\dxcompiler.dll",25760032,"74EBD0C42535EDF7A23954990A8A8C0CD24A5F197FE34F1D7C93A754DA8680F3"),
        (@"app-4.0.1\dxil.dll",1509760,"77E039C905030A641E53658A008B74E90635A5EA9B6B79EABD0F2003BDFCA59A"),
        (@"app-4.0.1\GitHubDesktop.exe",246895392,Target.Binary),
        (@"app-4.0.1\icudtl.dat",10824576,"E1ED8F674BB8449731B79CAE956042DA59F9ECBD37C8D3F86586A22B4836E5B2"),
        (@"app-4.0.1\LICENSE",1096,"5154E165BD6C2CC0CFBCD8916498C7ABAB0497923BAFCD5CB07673FE8480087D"),
        (@"app-4.0.1\resources.pak",12436649,"D4C91B9C40009F16DA5C7CFADCCFF7872B27347AC2224A6DFCD164F5D81FF771"),
        (@"app-4.0.1\snapshot_blob.bin",369232,"29AA09C6D87373812B55868B32E2DD0120D9E0336475ECDECA1173492CA80E05"),
        (@"app-4.0.1\squirrel.exe",2045728,Target.Updater),
        (@"app-4.0.1\v8_context_snapshot.bin",742656,"4CE7F02BD56817A12CFB93D59A650D9FF15D48BEEEBAC831A9C0E4CF86695E05"),
        (@"app-4.0.1\vk_swiftshader.dll",5536032,"CFCAEDBB3405B62CAAAE4DEB4B79D1BE77A1BBBD4EC70BC3C80AF73F2BCBA40F"),
        (@"app-4.0.1\vk_swiftshader_icd.json",106,"32D83FF113FEF532A9F97E0D2831F8656628AB1C99E9060F0332B1532839AFD9"),
        (@"app-4.0.1\vulkan-1.dll",955168,"67DBC30267DE88A42B911510FB127D7B47BE86568375F94F96D0C963D4CE3088")];
    static string UpdateLog=>Path.Combine(Root,@"app-4.0.1\Squirrel-UpdateSelf.log");
    internal static long ResidualBudget=>Residues.Sum(x=>x.Size)+65536;
    internal static bool ResidualPath(string path)=>Residues.Any(x=>UpdateInstallationContract.SamePath(path,Path.Combine(Root,x.Path)))||
        UpdateInstallationContract.SamePath(path,UpdateLog);
    internal static bool ResidualMatches(string path,long size,string digest)=>Residues.Any(x=>UpdateInstallationContract.SamePath(path,Path.Combine(Root,x.Path))&&size==x.Size&&digest==x.Sha)||
        UpdateInstallationContract.SamePath(path,UpdateLog)&&size is >0 and <=65536&&digest.Length==64&&digest.All(char.IsAsciiHexDigit);

    static bool IsIdentity(string id)=>id.Equals(Inventory,StringComparison.OrdinalIgnoreCase)||
        id.Equals("CurrentUser|Registry32|"+Code,StringComparison.OrdinalIgnoreCase);
    internal static bool KnownInventory(string id)=>IsIdentity(id);
    internal static bool NormalUser()
    {
        using var identity=WindowsIdentity.GetCurrent();
        using var process=Process.GetCurrentProcess();
        return Environment.UserInteractive&&process.SessionId!=0&&identity.User is not null&&
            !new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
    internal static bool Related(ProgramEntry row)=>row.InventoryId.EndsWith("|"+Code,StringComparison.OrdinalIgnoreCase)||
        row.Name.StartsWith(Name,StringComparison.OrdinalIgnoreCase)||InstallerEngineEvidence.RegistrationOverlaps(Root,row);
    internal static Release? Registration(ProgramEntry row)
    {
        if(!IsIdentity(row.InventoryId)||row.Name!=Name||row.Publisher!=Publisher||row.InventoryOnly||row.HiddenFromNormalView||
            !UpdateInstallationContract.SamePath(row.InstallLocation,Root)||
            !UninstallCommand.TryParse(row.UninstallString,out var command)||command.ProductCode is not null||command.Arguments!="--uninstall"||
            !UpdateInstallationContract.SamePath(command.FileName,Path.Combine(Root,"Update.exe"))||
            !UninstallCommand.TryParse(row.QuietUninstallString,out var quiet)||quiet.ProductCode is not null||quiet.Arguments!="--uninstall -s"||
            !UpdateInstallationContract.SamePath(quiet.FileName,command.FileName))return null;
        return new[]{Previous,Target}.SingleOrDefault(x=>x.Version==row.Version);
    }
    internal static bool PackageSize(ProgramEntry app,string name,long size)=>Registration(app) is {} r&&
        name==Code+"-"+r.Version+"-full.nupkg"&&size==r.PackageBytes;
    internal static bool PackageDigest(ProgramEntry app,string name,Stream data)
    {
        if(Registration(app) is not {} r||!PackageSize(app,name,data.Length))return false;
        data.Position=0;return Convert.ToHexString(SHA256.HashData(data))==r.Package;
    }
    static bool FileHash(string path,string hash)
    {
        using var lease=InstallerFileGuard.OpenRead(path,true);
        return Convert.ToHexString(SHA256.HashData(lease))==hash;
    }
    internal static Release? MatchInstalled(ProgramEntry row,IEnumerable<ProgramEntry> rows)
    {
        try{
            if(Registration(row) is not {} r||rows.Where(Related).ToArray() is not [var unique]||row.InventoryId!=unique.InventoryId||
                AutomaticAppInstallation.Binding(row)!=AutomaticAppInstallation.Binding(unique)||
                !UninstallCommand.TryParse(row.UninstallString,out var normal)||!SquirrelUninstallEvidence.TrySelect(row,normal,out _)||
                !FileHash(Path.Combine(Root,"Update.exe"),r.Updater)||!FileHash(Path.Combine(Root,"GitHubDesktop.exe"),r.Launcher)||
                !FileHash(Path.Combine(Root,"app-"+r.Version,"GitHubDesktop.exe"),r.Binary))return null;
            return r;
        }catch(Exception ex)when(AutomaticDiscoveryPipeline.IsItemFailure(ex)||ex is System.ComponentModel.Win32Exception){return null;}
    }
    internal static bool Closed(bool prepared=false)
    {
        try{
            foreach(var name in new[]{"GitHubDesktop","Update","squirrel"})
            {
                var list=Process.GetProcessesByName(name);
                try{if(list.Any(x=>x.SessionId==Process.GetCurrentProcess().SessionId))return false;}finally{foreach(var p in list)p.Dispose();}
            }
            return true;
        }catch(Exception ex)when(AutomaticDiscoveryPipeline.IsItemFailure(ex)||ex is System.ComponentModel.Win32Exception){return false;}
    }
    internal static bool Absent()
    {
        try{
            if(!NormalUser())return false;
            var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();if(scan.Incomplete||scan.Items.Any(Related))return false;
            using var pin=InstallerFileGuard.PinDirectory(Path.GetDirectoryName(Root)!,true);
            try{_=File.GetAttributes(Root);return false;}catch(FileNotFoundException){return true;}catch(DirectoryNotFoundException){return true;}
        }catch(Exception ex)when(AutomaticDiscoveryPipeline.IsItemFailure(ex)){return false;}
    }
    internal static bool ManifestMatches(AutomaticInstaller m)=>m.PackageId==Id&&m.Name==Name&&Matching.NormalizePublisher(m.Publisher)==Matching.NormalizePublisher(Publisher)&&
        m.Version==Target.Version&&m.Type=="exe"&&m.Architecture=="x64"&&m.Scope=="user"&&m.Download==Target.Url&&m.Sha256.Equals(Target.Sha,StringComparison.OrdinalIgnoreCase)&&
        m.ProductCode==Code&&m.Arguments=="--silent"&&!m.Interactive&&!m.SupervisedFallback&&!m.ScopeFromPayload;
    internal static Task<AutomaticInstaller?> ReadManifest(CancellationToken ct,Action<UpdateProgress>? progress=null)=>
        AutomaticUpdateDiscovery.WithFreshCatalogAsync<AutomaticInstaller?>(async (index,token)=>{
            var candidate=AutomaticUpdateDiscovery.NewestCandidate(index.FindForReviewByPackageId(Publisher,Id,token),"0.0");
            if(candidate is null||candidate.Version!=Target.Version)return null;
            var result=AutomaticPackageManifest.SelectReviewedSquirrel(await PackageCatalogIndex.ReadManifestAsync(candidate,token),candidate);
            return result!=null&&ManifestMatches(result)?result:null;
        },ct,progress);
    sealed record Permit(VerifiedUpdateRecipe Recipe,bool Fresh,DateTimeOffset Expiry);
    static readonly ConcurrentDictionary<string,Permit> Permits=new();
    static readonly ConcurrentDictionary<string,byte> Used=new();
    internal static bool IsRecipe(string id)=>id.StartsWith("squirrel-user-",StringComparison.Ordinal);
    internal static bool IsApproved(VerifiedUpdateRecipe r)=>IsRecipe(r.Identifier)&&Permits.TryGetValue(r.Identifier,out var p)&&ReferenceEquals(p.Recipe,r)&&p.Expiry>DateTimeOffset.UtcNow;
    internal static bool IsFresh(VerifiedUpdateRecipe r)=>IsApproved(r)&&Permits[r.Identifier].Fresh;
    internal static bool AllowedUri(string id,Uri uri)=>Permits.TryGetValue(id,out var p)&&p.Expiry>DateTimeOffset.UtcNow&&uri==Target.Url;
    internal static long DownloadLimit(VerifiedUpdateRecipe r)=>IsApproved(r)?Target.Bytes:0;
    internal static bool ExactReceipt(Guid family,Guid product,ulong size)=>family==Guid.Parse("BD3E870D-1D27-42F1-866B-8214DB56413A")&&
        product==new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(Id+"|"+Target.Version)).AsSpan(0,16))&&size==(ulong)Target.Bytes;
    internal static bool VerifyPayload(VerifiedUpdateRecipe r,string path)
    {
        if(!IsApproved(r))return false;
        using var f=InstallerFileGuard.OpenRead(path,true);
        return f.Length==Target.Bytes&&Convert.ToHexString(SHA256.HashData(f))==Target.Sha&&
            VerifiedUpdaters.VerifyAuthenticode(path,SignedBy,out _)&&InstallerEngineEvidence.SameVersion(FileVersionInfo.GetVersionInfo(path).FileVersion??"",Target.Version);
    }
    static VerifiedUpdateRecipe? Issue(AutomaticInstaller m,bool fresh)
    {
        if(!ManifestMatches(m))return null;
        foreach(var p in Permits.Where(x=>x.Value.Expiry<=DateTimeOffset.UtcNow)){if(Permits.TryRemove(p.Key,out _))Used.TryRemove(p.Key,out _);}
        if(Permits.Count>=32)return null;
        var r=new VerifiedUpdateRecipe("squirrel-user-"+Guid.NewGuid().ToString("N"),Name,Target.Version,Target.Url,Target.Sha,SignedBy,"--silent",false,Official);
        return Permits.TryAdd(r.Identifier,new(r,fresh,DateTimeOffset.UtcNow.AddMinutes(30)))?r:null;
    }
    static bool CurrentTarget()
    {
        var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();var rows=scan.Items.Where(Related).ToArray();
        return !scan.Incomplete&&rows is [var row]&&MatchInstalled(row,scan.Items)==Target;
    }
    internal static bool IsOffer(PortableAutomaticDiscovery.Evidence e)=>e.PackageId==Id&&e.Version==Target.Version&&e.Sha256.Equals(Target.Sha,StringComparison.OrdinalIgnoreCase);
    internal static async Task<PortableAutomaticDiscovery.Evidence?> Query(PortableApp app,UnifiedInventoryScan scan,ProgramEntry row,CancellationToken ct)
    {
        if(!NormalUser()||MatchInstalled(row,scan.Items)!=Previous||!Closed())return null;
        var m=await ReadManifest(ct);var after=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
        if(m is null||PortableAutomaticDiscovery.Exact(app,after) is not {} found||MatchInstalled(found,after.Items)!=Previous)return null;
        return new(m.Version,"Catalogo Microsoft HTTPS + pacote assinado","reviewed_squirrel_user","ok",true,DateTimeOffset.UtcNow,m.PackageId,m.Sha256);
    }
    static Task<string> Execute(string claim,Func<bool> preflight,bool fresh,Action<string,double?>? phase,Action<UpdateAttemptResult,bool>? record=null)
        =>PortableAutomaticExecution.ExecuteCoreAsync(claim,async ct=>{
            if(!NormalUser()||!preflight())return null;
            var m=await ReadManifest(ct);if(m is null||!preflight())return null;
            var recipe=Issue(m,fresh);if(recipe is null)return null;
            return new PortableAutomaticExecution.Execution(recipe,"squirrel-user-"+Code,Inventory,Publisher,SignedBy,Id,Target.Version,
                ()=>NormalUser()&&preflight(),CurrentTarget,()=>{if(!IsApproved(recipe)||!Used.TryAdd(recipe.Identifier,0))throw new InvalidDataException("Permissao usada.");},
                ()=>Used.TryRemove(recipe.Identifier,out _)){UserScope=true};
        },phase,record);
    internal static Task<string> ExecuteUpdate(PortableApp app,PortableAutomaticDiscovery.Evidence evidence,Action<string,double?>? phase,Action<UpdateAttemptResult,bool>? record)
    {
        bool Read(){var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();return PortableAutomaticDiscovery.Exact(app,scan) is {} row&&MatchInstalled(row,scan.Items)==Previous&&Closed();}
        return IsOffer(evidence)?Execute(app.InventoryId,Read,false,phase,record):Task.FromResult("Oferta nao corresponde.");
    }
    internal static Task<string> ExecuteFresh(PortableFreshExe.Offer o,Action<string,double?>? phase)
        =>PortableFreshExe.Fresh(o,DateTimeOffset.UtcNow)&&o.Version==Target.Version&&o.Hash.Equals(Target.Sha,StringComparison.OrdinalIgnoreCase)
            ?Execute("fresh:"+Id,Absent,true,phase):Task.FromResult("Oferta nao corresponde.");
}
