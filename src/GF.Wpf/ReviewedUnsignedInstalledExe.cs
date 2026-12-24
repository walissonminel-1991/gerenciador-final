using System.Diagnostics;
using System.Security.Cryptography;
using System.IO;
namespace GerenciadorAplicativos;

// A reviewed signed installer can legitimately ship an unsigned main PE.
// Only these release-specific, independently observed payload identities
// qualify; no executable can gain authority from a version string alone.
internal static class ReviewedUnsignedInstalledExe
{
    internal const string GimpId="GIMP.GIMP.3", GimpCode="GIMP-3_is1", GimpInventory="LocalMachine|Registry64|GIMP-3_is1";
    internal const string InnoMachine="/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS /ALLUSERS";
    internal const string GimpSigner="Jernej Simon\u010di\u010d";
    internal const string GimpVersion="3.2.8.0";
    internal const string GimpDigest="1D78874295661D791EAF149982E9B3564888631EA29186DA5FF99E8114020A5B";
    internal static readonly Uri GimpUrl=new("https://download.gimp.org/gimp/v3.2/windows/gimp-3.2.8-setup.exe");
    internal static VerifiedUpdateRecipe GimpRecipe()=>new("gimp-inno-x64-3.2.8","GIMP",GimpVersion,GimpUrl,GimpDigest,GimpSigner,InnoMachine,false,"https://www.gimp.org/downloads/");
    internal sealed record Release(string Version,string DisplayName,string BinarySha,string UninstallerSha);
    internal static readonly Release Old=new("3.2.6.0","GIMP 3.2.6","40396CBEBCC809F389BFF23A9C21B742FB5DD88B0D69A6004A35CA8887CF5B93","1F34734451BE405ABBCDDD8A7B9303B8A334B4E20F7BD504232B09A3C1BA76AC");
    internal static readonly Release Target=new(GimpVersion,"GIMP 3.2.8","C1306F189D3628BDBDA20095AD3482370955BCFB2C6362EEEC57CBC0915756FA","1564E33D82AC2CABC44BB44BF9B55E5E017B6160DB12780E98795AAEAE5453F8");
    internal static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"GIMP 3");
    internal static string Binary=>Path.Combine(Root,@"bin\gimp-3.exe");
    internal static string Uninstaller=>Path.Combine(Root,@"uninst\unins000.exe");
    internal static bool GimpRelated(ProgramEntry a)=>a.InventoryId.EndsWith("|"+GimpCode,StringComparison.OrdinalIgnoreCase)||
        InstallerEngineEvidence.SameProduct(a.Name,"GIMP") || InstallerEngineEvidence.RegistrationOverlaps(Root,a)||
        a.InventoryId.StartsWith("MANAGED|",StringComparison.Ordinal)&&a.InventoryId.Split('|').Any(x=>x.Equals("gimp",StringComparison.OrdinalIgnoreCase)||x.Equals("gimp.install",StringComparison.OrdinalIgnoreCase)||x.Equals("gimp.portable",StringComparison.OrdinalIgnoreCase));
    internal static Release? MatchRegistration(ProgramEntry a)
    {
        var release=new[]{Old,Target}.SingleOrDefault(x=>a.DisplayVersionCompat(x.Version)&&a.Name==x.DisplayName);
        if(release is null||a.InventoryOnly||a.Publisher!="The GIMP Team"||a.InventoryId!=GimpInventory||a.MsiProductCode.Length!=0||
            !UpdateInstallationContract.SamePath(a.InstallLocation,Root)||
            !UninstallCommand.TryParse(a.UninstallString,out var un)||un.ProductCode is not null||un.Arguments.Length!=0||!UpdateInstallationContract.SamePath(un.FileName,Uninstaller)||
            !UninstallCommand.TryParse(a.QuietUninstallString,out var q)||q.ProductCode is not null||q.Arguments!="/SILENT"||!UpdateInstallationContract.SamePath(q.FileName,Uninstaller))return null;
        return release;
    }
    // ProgramEntry carries the version read from the actual ARP registration.
    static bool DisplayVersionCompat(this ProgramEntry a,string version)=>a.Version==version;
    internal static bool MatchInstalled(ProgramEntry a,IEnumerable<ProgramEntry> inventory,bool requireTarget=false)
    {
        var r=MatchRegistration(a);
        if(r is null||requireTarget&&r!=Target||!UpdateInstallationContract.SamePath(a.DisplayIcon,Binary))return false;
        var related=inventory.Where(GimpRelated).ToArray();
        if(related is not [var match]||match.InventoryId!=a.InventoryId||AutomaticAppInstallation.Binding(match)!=AutomaticAppInstallation.Binding(a))return false;
        try
        {
            using var bin=InstallerFileGuard.OpenRead(Binary,allowDirectoryWrites:true);
            using var un=InstallerFileGuard.OpenRead(Uninstaller,allowDirectoryWrites:true);
            if(!Convert.ToHexString(SHA256.HashData(bin)).Equals(r.BinarySha,StringComparison.Ordinal)||
               !Convert.ToHexString(SHA256.HashData(un)).Equals(r.UninstallerSha,StringComparison.Ordinal)||
               VerifiedUpdaters.GetPortableExecutableMachine(Binary)!=0x8664||
               !UninstallCommand.TryParse(a.UninstallString,out var cmd)||!InstallerEngineEvidence.IsVerifiedInnoUninstaller(cmd))return false;
            var m=FileVersionInfo.GetVersionInfo(Binary);
            return m.ProductName=="GNU Image Manipulation Program"&&
                InstallerEngineEvidence.SameVersion(m.FileVersion??"",r.Version)&&InstallerEngineEvidence.SameVersion(m.ProductVersion??"",r.Version);
        }
        catch(Exception ex)when(AutomaticDiscoveryPipeline.IsItemFailure(ex)){return false;}
    }
    internal static bool MatchInstaller(VerifiedUpdateRecipe recipe,string path)
    {
        var p=GimpRecipe();
        if(recipe.Version!=p.Version||recipe.Download!=p.Download||recipe.RequiredSigner!=p.RequiredSigner||
            !string.Equals(recipe.Sha256,p.Sha256,StringComparison.OrdinalIgnoreCase)||recipe.Arguments!=p.Arguments||recipe.ProductName!=p.ProductName||
            !VerifiedUpdaters.VerifyAuthenticode(path,p.RequiredSigner,out _)||InstallerEngineEvidence.Detect(path)!="inno")return false;
        using var held=InstallerFileGuard.OpenRead(path,allowDirectoryWrites:true);
        if(!Convert.ToHexString(SHA256.HashData(held)).Equals(p.Sha256,StringComparison.OrdinalIgnoreCase))return false;
        var m=FileVersionInfo.GetVersionInfo(path);
        return AutomaticAppInstallation.RegisteredInstallerMetadata(m.ProductName?.Trim(),m.FileVersion?.Trim(),m.ProductVersion?.Trim(),"GIMP",p.Version);
    }
}
