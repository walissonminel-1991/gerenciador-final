using System.Collections.Concurrent;
using System.IO;
namespace GerenciadorAplicativos;

// A fresh installation cannot borrow authority from a fabricated installed row.
// This family comes from a reviewed, edition-specific local policy, not user input.
internal static class PortableFreshExe
{
    const string Id="KDE.Krita", Publisher="Krita Foundation", Signer="K Desktop Environment e.V.", Code="Krita_x64", InventoryId="LocalMachine|Registry64|Krita_x64";
    internal sealed record Family(string Id,string Name,string Publisher,string Signer,string Code,string InventoryId,string RelativeRoot,string Site,string[] ManagedAliases,VerifiedUpdateRecipe? Pin=null,string Engine="nullsoft",string Arguments="/S")
    {internal ReviewedInnoProfiles.Family? Profile {get;init;} internal string Root=>Id==ReviewedSquirrelProfiles.Id?ReviewedSquirrelProfiles.Root:Profile?.Root??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),RelativeRoot);}
    internal static readonly Family Krita=new(Id,"Krita",Publisher,Signer,Code,InventoryId,"Krita (x64)","https://krita.org/",["krita"]);
    internal static readonly Family Obs=new("OBSProject.OBSStudio","OBS Studio","OBS Project","OBS Project, LLC","OBS Studio","LocalMachine|Registry32|OBS Studio","obs-studio","https://obsproject.com/download",["obs","obs-studio","obs-studio.install","obs-studio.portable","obsstudio"],VerifiedUpdaters.ObsRecipe());
    internal static readonly Family Gimp=new(ReviewedUnsignedInstalledExe.GimpId,"GIMP","The GIMP Team",ReviewedUnsignedInstalledExe.GimpSigner,ReviewedUnsignedInstalledExe.GimpCode,ReviewedUnsignedInstalledExe.GimpInventory,"GIMP 3","https://www.gimp.org/downloads/",["gimp","gimp.install","gimp.portable"],ReviewedUnsignedInstalledExe.GimpRecipe(),"inno",ReviewedUnsignedInstalledExe.InnoMachine);
        internal static IReadOnlyList<Family> Families {get;}=Array.AsReadOnly(new[]{Krita,Obs,Gimp,new Family(ReviewedSquirrelProfiles.Id,ReviewedSquirrelProfiles.Name,ReviewedSquirrelProfiles.Publisher,ReviewedSquirrelProfiles.SignedBy,ReviewedSquirrelProfiles.Code,ReviewedSquirrelProfiles.Inventory,ReviewedSquirrelProfiles.Code,ReviewedSquirrelProfiles.Official,["githubdesktop","github-desktop"],Engine:"exe",Arguments:"--silent")}.Concat(ReviewedInnoProfiles.Families.Select(f=>
        new Family(f.PackageId,f.Name,f.Publisher,"unsigned: vendor and authenticated catalog SHA-256",f.Code,f.Inventory,f.RootRelative,f.OfficialPage,f.Aliases,Engine:"inno"){Profile=f})).ToArray());
    static bool Known(Family f)=>Families.Any(x=>ReferenceEquals(x,f));
    internal static string ActionTag(Family family)=>family==Krita?"GFInstallFreshExe":"GFInstallFreshExe"+family.Id.Replace(".","");
    internal static bool CatalogAction(string action,string identity)=>Families.Any(f=>ActionTag(f)==action&&identity=="fresh:"+f.Id);
    internal sealed record Offer(string Version,string Hash,DateTimeOffset Observed);
    sealed record Permit(VerifiedUpdateRecipe Recipe,Family Family,DateTimeOffset Expires);
    static readonly ConcurrentDictionary<string,Permit> Permits=new();
    static readonly ConcurrentDictionary<string,byte> Executed=new();
    internal static bool IsFresh(VerifiedUpdateRecipe recipe)=>recipe.Identifier.StartsWith("fresh-",StringComparison.Ordinal);
    internal static bool IsApproved(VerifiedUpdateRecipe recipe)=>Permits.TryGetValue(recipe.Identifier,out var p)&&ReferenceEquals(p.Recipe,recipe)&&p.Expires>DateTimeOffset.UtcNow;
    static bool Related(Family family,ProgramEntry p)=>p.InventoryId.EndsWith("|"+family.Code,StringComparison.OrdinalIgnoreCase)||
        p.Name.StartsWith(family.Name,StringComparison.OrdinalIgnoreCase)||InstallerEngineEvidence.RegistrationOverlaps(family.Root,p)||
        p.InventoryId.StartsWith("MANAGED|",StringComparison.OrdinalIgnoreCase)&&p.InventoryId.Split('|').Any(x=>family.ManagedAliases.Contains(x,StringComparer.OrdinalIgnoreCase));
    internal static bool Absent()=>AbsentFor(Krita);
    internal static bool AbsentFor(Family family)
    {
        try{
            if(!Known(family)||!Environment.Is64BitOperatingSystem||PortableAutomaticExecution.GatePending)return false;
            if(family.Id==ReviewedSquirrelProfiles.Id)return ReviewedSquirrelProfiles.Absent();
            if(family.Profile is {} profile)return ReviewedInnoProfiles.Absent(profile);
            var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
            if(scan.Incomplete||scan.Items.Any(p=>Related(family,p)))return false;
            using var pin=InstallerFileGuard.PinDirectory(Path.GetDirectoryName(family.Root)!,true);
            try{_=File.GetAttributes(family.Root);return false;}catch(FileNotFoundException){return true;}catch(DirectoryNotFoundException){return true;}
        }catch(Exception ex)when(IntegratedResidualCleanup.Expected(ex)){return false;}
    }
    static bool ManifestPolicy(AutomaticInstaller m)=>ManifestPolicyFor(Krita,m);
    static bool ManifestPolicyFor(Family family,AutomaticInstaller m)=>Known(family)&&m.PackageId==family.Id&&m.Name==family.Name&&
        Matching.NormalizePublisher(m.Publisher)==Matching.NormalizePublisher(family.Publisher)&&m.ProductCode==family.Code&&
        m.Scope=="machine"&&m.Architecture=="x64"&&m.Type==family.Engine&&!m.Interactive&&m.Arguments==family.Arguments&&
        m.Sha256.Length==64&&m.Sha256.All(char.IsAsciiHexDigit)&&AutomaticPackageManifest.IsPublicHttps(m.Download)&&
        (family.Pin is null||m.Version==family.Pin.Version&&m.Download==family.Pin.Download&&m.Sha256.Equals(family.Pin.Sha256,StringComparison.OrdinalIgnoreCase));
    static async Task<AutomaticInstaller?> Read(Family family,CancellationToken ct)
    {
        if(!AbsentFor(family))return null;
        var m=await ReadManifestFor(family,ct);return m!=null&&AbsentFor(family)?m:null;
    }
    internal static async Task<AutomaticInstaller?> ReadManifestFor(Family family,CancellationToken ct)
    {
        if(!Known(family))return null;
        if(family.Id==ReviewedSquirrelProfiles.Id)return await ReviewedSquirrelProfiles.ReadManifest(ct);
        if(family.Profile is {} profile)return await ReviewedInnoProfiles.ReadManifest(profile,ct);
        using var index=await PackageCatalogIndex.DownloadAsync(ct);
        var refs=index.FindForReviewByPackageId(family.Publisher,family.Id,ct);
        var latest=AutomaticUpdateDiscovery.NewestCandidate(refs,"0.0");
        if(latest is null||latest.Id!=family.Id)return null;
        var bytes=await PackageCatalogIndex.ReadManifestAsync(latest,ct);
        var m=AutomaticPackageManifest.SelectWithReason(bytes,latest,"x64","machine",family.Engine,out _);
        return m!=null&&ManifestPolicyFor(family,m)?m:null;
    }
    internal static Task<Offer?> QueryAsync(CancellationToken ct)=>QueryForAsync(Krita,ct);
    internal static async Task<Offer?> QueryForAsync(Family family,CancellationToken ct)
    {
        var m=await Read(family,ct);return m==null?null:new(m.Version,m.Sha256,DateTimeOffset.UtcNow);
    }
    internal static bool Fresh(Offer o,DateTimeOffset now)=>o.Observed<=now&&now-o.Observed<=TimeSpan.FromMinutes(2)&&
        VerifiedUpdaters.TryVersion(o.Version,out _)&&o.Hash.Length==64&&o.Hash.All(char.IsAsciiHexDigit);
    internal static void VerifyPayload(VerifiedUpdateRecipe recipe,string path)
    {
        if(!IsApproved(recipe)||!Permits.TryGetValue(recipe.Identifier,out var permit)||!VerifiedUpdaters.VerifyAuthenticode(path,permit.Family.Signer,out _)||
            InstallerEngineEvidence.Detect(path)!=permit.Family.Engine)throw new UpdateSignatureException("Assinatura ou motor do instalador divergente.");
        if(ReferenceEquals(permit.Family,Gimp))
        {
            if(!ReviewedUnsignedInstalledExe.MatchInstaller(recipe,path))throw new InvalidDataException("Instalador Inno revisado divergente.");
            return;
        }
        var m=System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
        bool metadata=permit.Family.Pin is {} pin?
            string.Equals(recipe.Sha256,pin.Sha256,StringComparison.OrdinalIgnoreCase)&&recipe.Version==pin.Version&&recipe.Download==pin.Download&&m.ProductName==permit.Family.Name&&
            InstallerEngineEvidence.SameVersion(m.FileVersion??"",recipe.Version)&&string.IsNullOrEmpty(m.ProductVersion):
            AutomaticAppInstallation.RegisteredInstallerMetadata(m.ProductName,m.FileVersion,m.ProductVersion,permit.Family.Name,recipe.Version);
        if(!metadata)
            throw new InvalidDataException("Produto ou versão do instalador divergente.");
    }
    static bool Confirm(Family family,AutomaticInstaller m)
    {
        var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
        var rows=scan.Items.Where(p=>Related(family,p)).ToArray();
        if(scan.Incomplete||rows is not [var row]||row.InventoryId!=family.InventoryId||!InstallerEngineEvidence.SameVersion(row.Version,m.Version))return false;
        if(ReferenceEquals(family,Gimp))return ReviewedUnsignedInstalledExe.MatchInstalled(row,scan.Items,requireTarget:true);
        if(family.Pin is {} pin)return UpdateInstallationContract.IsSafe(pin,row,scan.Items);
        var local=AutomaticAppInstallation.ReadByRegisteredCode(row,m.Name,out _);
        return local!=null&&local.Root.Equals(family.Root,StringComparison.OrdinalIgnoreCase)&&local.RegisteredSigner.Equals(family.Signer,StringComparison.OrdinalIgnoreCase)&&
            PortableAutomaticExecution.Policy(m,local)&&local.Current(scan.Items);
    }
    internal static Task<string> ExecuteAsync(Offer o,Action<string,double?>? phase=null)=>ExecuteForAsync(Krita,o,phase);
    internal static Task<string> ExecuteForAsync(Family family,Offer o,Action<string,double?>? phase=null)
    {
        if(Known(family)&&family.Id==ReviewedSquirrelProfiles.Id)return ReviewedSquirrelProfiles.ExecuteFresh(o,phase);
        if(Known(family)&&family.Profile is {} profile)return ReviewedInnoProfiles.ExecuteFresh(profile,o,phase);
        if(!Known(family)||!Fresh(o,DateTimeOffset.UtcNow))return Task.FromResult("Consulta vencida. Nenhuma execução.");
        return PortableAutomaticExecution.ExecuteCoreAsync("fresh:"+family.Id,async ct=>{
            var m=await Read(family,ct);
            if(m is null||m.Version!=o.Version||!m.Sha256.Equals(o.Hash,StringComparison.OrdinalIgnoreCase))return null;
            foreach(var p in Permits.Where(p=>p.Value.Expires<=DateTimeOffset.UtcNow))Permits.TryRemove(p.Key,out _);
            if(Permits.Count>=32)return null;
            var recipe=new VerifiedUpdateRecipe("fresh-"+Guid.NewGuid().ToString("N"),m.Name,m.Version,m.Download,m.Sha256,family.Signer,m.Arguments,false,family.Site);
            if(!Permits.TryAdd(recipe.Identifier,new(recipe,family,DateTimeOffset.UtcNow.AddMinutes(30))))return null;
            return new(recipe,"fresh-"+family.Id,family.InventoryId,family.Publisher,family.Signer,family.Id,m.Version,()=>AbsentFor(family),()=>Confirm(family,m),
                ()=>{if(!IsApproved(recipe)||!Executed.TryAdd(recipe.Identifier,0))throw new InvalidDataException("Permissão já usada.");},
                ()=>Executed.TryRemove(recipe.Identifier,out _));
        },phase);
    }
}
