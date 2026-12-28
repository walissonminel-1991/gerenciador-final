using System.Diagnostics;
using System.Security.Cryptography;
namespace GerenciadorAplicativos;

// Removal-first is a reusable transaction policy, separated from installer format.
// A self-issued certificate is NOT treated as trusted Authenticode: exact reviewed
// release bytes must match a Microsoft-authenticated manifest and native MSI/PE evidence.
internal static class ReviewedMsiRemovalFirst
{
    internal sealed record Family(string CatalogId,PortableReviewedMsi.Recipe Previous,PortableReviewedMsi.Recipe Target,
        string OldBinaryHash,string NewBinaryHash,string DefaultLocation,bool AllowReviewedSelfIssued=false,bool ExplicitMachine=false,long PreviousBytes=0,long TargetBytes=0,Companion[]? Companions=null,string PolicyTag="reviewed-msi-root",string[]? PersonalRoots=null);
    internal sealed record Companion(string RelativeFile,string OldHash,string NewHash);
    internal static readonly Family Inkscape=new("Inkscape.Inkscape",
        new("inkscape-x64-1.4.3","Inkscape","Inkscape","Inkscape","1.4.3",
            "{C653D4A8-392F-476F-A1B5-C64F217938D7}","{4D5FEDAA-84A0-48BE-BD2A-08246398361A}",
            new("https://media.inkscape.org/dl/resources/file/inkscape-1.4.3.msi"),
            "D80842F349BEC6505129E48A56495C6F337884693E5A18E505DBBC5D7AFC2266","inkscape.org","Inkscape",@"bin\inkscape.exe"),
        new("inkscape-x64-1.4.4","Inkscape","Inkscape","Inkscape","1.4.4",
            "{15D8477C-2591-49DF-B5E9-A69E1CDE95AD}","{4D5FEDAA-84A0-48BE-BD2A-08246398361A}",
            new("https://media.inkscape.org/dl/resources/file/inkscape-1.4.4_2026-05-05_dcaf3e7-x64.signed_xMx7DJV.msi"),
            "2FA033E95113AE83D6430B2479E7E63E4266D0632A5B03F99EE3DB9360E3B8B8","inkscape.org","Inkscape",@"bin\inkscape.exe"),
        "2F4DEA1BB22C38879390901F7B966065980BF71E5455F11C6178D9A4EFBF2640","19DE9E238422E012BC37B86BFF89639515124452845F9A35CF5FC52474909D7C","INSTALL_ROOT=\"<INSTALLPATH>\"",AllowReviewedSelfIssued:true,PolicyTag:"inkscape-msi-root",PersonalRoots:["inkscape"]);
        // New data entries reuse the same transaction, exact package and rollback
    // validation. They are not separate execution implementations.
    internal static readonly Family Blender=new("BlenderFoundation.Blender",
        new("blender-x64-5.3.0","Blender","Blender","Blender Foundation","5.3.0",
            "{BCCBDF6A-9448-4838-944B-2CB9539D572E}","{F26FE7C6-0B11-50DD-AAAF-2DC493706BDE}",
            new("https://download.blender.org/release/Blender5.3/blender-5.3.0-windows-x64.msi"),
            "3FF4EC8A488BE1148AA2BDB2CB229BE21B8050E75931DA617934CAC254DD726C","Blender Foundation",@"Blender Foundation\Blender 5.3","blender.exe"),
        new("blender-x64-5.3.1","Blender","Blender","Blender Foundation","5.3.1",
            "{E817FF75-88B1-49B4-B960-9FB0627FDCC2}","{F26FE7C6-0B11-50DD-AAAF-2DC493706BDE}",
            new("https://download.blender.org/release/Blender5.3/blender-5.3.1-windows-x64.msi"),
            "7FEE8F729B655C758097C70800D0E9C582F7308B6C619647D1CF0BFBE423E8B0","Blender Foundation",@"Blender Foundation\Blender 5.3","blender.exe"),
        "739A8167F81FC3DBCABAA448BB5335923B04C91F9A2408FD979C778E14D3D642",
        "D576453C48446F461461062EB8EA6C782258B11A76720721DEA98DA3AE5F6084",
        "INSTALL_ROOT=\"<INSTALLPATH>\"",ExplicitMachine:true,PreviousBytes:383557632,TargetBytes:383569920,
        Companions:[new("blender-launcher.exe","1C8798BEB42D0127832107CC89DFF2AF073860B2469CE615304C9519EE5DCC56","49D26B2E0BEF056BBD93F93F77D6BC1654647C7577770C256886835F14443862")],
        PersonalRoots:["Blender Foundation"]);
    internal static readonly Family[] Families=[Inkscape,Blender];
    internal static IReadOnlyList<PortableReviewedMsi.Recipe> Targets=>Families.Select(f=>f.Target).ToArray();
    internal static bool UsesReviewedSelfIssued(PortableReviewedMsi.Recipe r)=>For(r)?.AllowReviewedSelfIssued==true;
    internal static bool ExplicitMachine(PortableReviewedMsi.Recipe r)=>For(r)?.ExplicitMachine==true;
    internal static long ExpectedBytes(PortableReviewedMsi.Recipe r)=>For(r) is {} f?(r==f.Previous?f.PreviousBytes:f.TargetBytes):0;
    internal static Family? For(PortableReviewedMsi.Recipe r)=>Families.SingleOrDefault(x=>r==x.Target||r==x.Previous);
    internal static bool IsReviewedCatalog(string id)=>Families.Any(f=>f.CatalogId==id);
    internal static bool DefaultLocationTemplate(string id,string template)=>Families.Any(f=>f.CatalogId==id&&f.DefaultLocation==template);
    internal static bool CatalogMatches(Family family,AutomaticInstaller m)=>m.PackageId==family.CatalogId&&m.Name.Equals(family.Target.ProductName,StringComparison.OrdinalIgnoreCase)&&
        m.Publisher==family.Target.Publisher&&m.Version==family.Target.Version&&m.Architecture=="x64"&&m.Scope=="machine"&&
        m.Type is "msi" or "wix"&&!m.Interactive&&m.Arguments=="/qn /norestart"&&m.Download==family.Target.Download&&
        m.Sha256.Equals(family.Target.Sha256,StringComparison.OrdinalIgnoreCase)&&m.ProductCode.Equals(family.Target.ProductCode,StringComparison.OrdinalIgnoreCase)&&
        m.UpgradeCode.Equals(family.Target.UpgradeCode,StringComparison.OrdinalIgnoreCase);
    internal static Task<bool> VerifyCatalog(Family f,CancellationToken token)=>
        AutomaticUpdateDiscovery.WithFreshCatalogAsync(async (index,ct)=>{
            var list=index.FindForReviewByPackageId(f.Target.Publisher,f.CatalogId,ct);
            var latest=AutomaticUpdateDiscovery.NewestCandidate(list,"0.0");
            if(latest is null||latest.Version!=f.Target.Version)return false;
            var bytes=await PackageCatalogIndex.ReadManifestAsync(latest,ct);
            var m=AutomaticPackageManifest.SelectRemovalFirst(bytes,latest,f.CatalogId,out _);
            return m!=null&&CatalogMatches(f,m);
        },token);
    // Byte equality to independently authenticated, fixed vendor release is a
    // separate evidence type. Never substitute a root certificate or accept
    // bad-digest, revoked, expired, generic untrusted or unknown packages.
    internal static bool ReviewedTrustStatus(string issue)=>issue.Equals("WinVerifyTrust=0x800B0109",StringComparison.OrdinalIgnoreCase);
    internal static bool VerifyPinnedPackage(PortableReviewedMsi.Recipe r,string path,FileStream held)
    {
        held.Position=0;var f=For(r);if(f is null||!Convert.ToHexString(SHA256.HashData(held)).Equals(r.Sha256,StringComparison.OrdinalIgnoreCase))return false;
        var actual=MsiPackageEvidence.Read(path);
        if(!PayloadMetadataMatches(r,actual))return false;
        bool trusted=TrustedFileSignature.TryGetSigner(path,out string signer,out string issue);
        return trusted?signer.Equals(r.Signer,StringComparison.OrdinalIgnoreCase):f.AllowReviewedSelfIssued&&ReviewedTrustStatus(issue);
    }
    internal static bool MetadataMatches(PortableReviewedMsi.Recipe r,MsiPackageEvidence.Metadata m)=>For(r)!=null&&
        m.Name==r.ProductName&&m.Publisher==r.Publisher&&m.Version==r.Version&&m.Architecture=="x64"&&m.Scope=="machine"&&!m.Services&&
        m.ProductCode.Equals(r.ProductCode,StringComparison.OrdinalIgnoreCase)&&m.UpgradeCode.Equals(r.UpgradeCode,StringComparison.OrdinalIgnoreCase);
    // Payload scope is not the installed context. The reviewed signed release
    // with explicit machine launch must use the same native MSI identity; its
    // installed cache/registration is always checked as machine afterwards.
    internal static bool PayloadMetadataMatches(PortableReviewedMsi.Recipe r,MsiPackageEvidence.Metadata m)
        =>MetadataMatches(r,m)||(ExplicitMachine(r)&&m.Scope=="user"&&MetadataMatches(r,m with {Scope="machine"}));
    internal static bool BinaryMatches(Family f,string version,string file)
    {
        var recipe=version==f.Previous.Version?f.Previous:version==f.Target.Version?f.Target:null;
        if(recipe is null)return false;
        bool old=recipe==f.Previous;
        bool Check(string path,string expected)
        {
            using var stream=InstallerFileGuard.OpenRead(path,true);
            var meta=FileVersionInfo.GetVersionInfo(path);
            var fixedVersion=new Version(meta.FileMajorPart,meta.FileMinorPart,meta.FileBuildPart,meta.FilePrivatePart);
            if(VerifiedUpdaters.GetPortableExecutableMachine(path)!=0x8664||
                !(InstallerEngineEvidence.SameVersion(meta.FileVersion??"",version)||
                  InstallerEngineEvidence.SameVersion(fixedVersion.ToString(),version))||
                !Convert.ToHexString(SHA256.HashData(stream)).Equals(expected,StringComparison.OrdinalIgnoreCase))return false;
            return f.AllowReviewedSelfIssued||(TrustedFileSignature.TryGetSigner(path,out var signer,out _)&&signer.Equals(recipe.Signer,StringComparison.OrdinalIgnoreCase));
        }
        if(!Check(file,old?f.OldBinaryHash:f.NewBinaryHash))return false;
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),recipe.RelativeRoot);
        foreach(var c in f.Companions??[])
            if(!Check(Path.Combine(root,c.RelativeFile),old?c.OldHash:c.NewHash))return false;
        return true;
    }
    internal static (Family Family,PortableReviewedMsi.Recipe Recipe,string Root)? Registration(ResidualAppIdentity id)
    {
        var matches=Families.SelectMany(f=>new[]{f.Previous,f.Target}.Select(r=>(Family:f,Recipe:r)))
            .Where(x=>id.Name==x.Recipe.ProductName&&id.Publisher==x.Recipe.Publisher&&id.Version==x.Recipe.Version&&
                id.InventoryId.Equals("LocalMachine|Registry64|"+x.Recipe.ProductCode,StringComparison.OrdinalIgnoreCase)&&
                id.MsiProductCode.Equals(x.Recipe.ProductCode,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(matches is not [var match])return null;
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),match.Recipe.RelativeRoot);
        return UpdateInstallationContract.SamePath(id.InstallLocation,root)?(match.Family,match.Recipe,root):null;
    }
    internal static bool Before(Family f,PortableApp app)
    {
        try{
            var a=f.Previous;return app.Name==a.ProductName&&app.Publisher==a.Publisher&&app.Version==a.Version&&
                app.InventoryId.Equals("LocalMachine|Registry64|"+a.ProductCode,StringComparison.OrdinalIgnoreCase)&&
                MetadataMatches(a,MsiPackageEvidence.Installed(a.ProductCode,"machine"))&&
                UpdateInstallationContract.SamePath(app.InstallLocation,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),a.RelativeRoot));
        }catch(Exception ex)when(IntegratedResidualCleanup.Expected(ex)){return false;}
    }
    internal static bool Closed(Family f)
    {
        var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),f.Previous.RelativeRoot,f.Previous.RelativeBinary);
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),f.Previous.RelativeRoot);
        var resources=new[]{path,Path.ChangeExtension(path,".com")}.Concat((f.Companions??[]).Select(c=>Path.Combine(root,c.RelativeFile))).ToArray();
        var scan=InstallerLockScanner.Inspect(resources);
        return scan.Success&&scan.Processes.Count==0;
    }
}

