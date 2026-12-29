using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
namespace GerenciadorAplicativos;

// Reusable reviewed Inno profile transaction. Release-specific evidence is data;
// no executable or arbitrary switch gets authority from ARP text alone.
internal static class ReviewedInnoProfiles
{
    internal sealed record FileEvidence(string RelativePath,string PreviousSha,string TargetSha);
    internal sealed record SettingGroup(string SubKey,string[] Names);
    internal sealed record Release(string Version,Uri Url,string Sha,long Bytes);
    internal sealed record Family(string PackageId,string Name,string Publisher,string Inventory,string RootRelative,string OfficialPage,Release Previous,Release Target,
        FileEvidence[] Files,InnoSelectionState Profile,string[] UpdateOnlyAbsentTasks,string ExtraArguments,SettingGroup[] Settings,string[] Aliases)
    {
        internal string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),RootRelative);
        internal string Code=>Inventory.Split('|').Last();
        internal string Uninstaller=>Path.Combine(Root,"unins000.exe");
    }
    static readonly InnoSelectionState StandardNoPlayer=InnoSelectionState.Parse(
        @"video,video\lav,audio,audio\lav,sourcefilter,sourcefilter\lav,subtitles,subtitles\vsfilter,other,other\mpcvr,tools,tools\codectweaktool,tools\mediainfo,shell,shell\icaros_thumbnail,shell\icaros_property,misc,misc\brokencodecs,misc\brokenfilters",
        @"player,player\mpchc,player\mpchc\x64,player\mpchc\x86",
        @"reset_settings,reset_settings\fresh,mediainfo_contextmenu,mediainfo_sendto,config_shortcuts,systray_lavsplitter,systray_lav,wmp_reg_formats,adjust_preferred_decoders,w10_disable_thumb_cleanup,update,update\d90",
        @"ctt_desktop,lav_buffer_increase,use_lav_for_http,use_lav_for_https,no_thumb_overlays,icaros_cache,update\d7,update\d14,update\d30,update\minor","en","std_play_np")!;
    // The official vendor explicitly publishes SHA-256, and the authenticated
    // Microsoft catalog independently pins the same release. Neither is falsely
    // presented as an Authenticode signature. No Windows security setting changes.
    internal static readonly Family Klite=new("CodecGuide.K-LiteCodecPack.Standard","K-Lite Codec Pack Standard","KLCP","LocalMachine|Registry32|KLiteCodecPack_is1","K-Lite Codec Pack",
        "https://codecguide.com/download_k-lite_codec_pack_standard.htm",
        new("20.2.0",new("https://files2.codecguide.com/K-Lite_Codec_Pack_2020_Standard.exe"),"3CAF9D253F788937D1A1B665CF67FFC3B75DFB48A998AC09F3AC3F47F3252941",39540812),
        new("20.3.0",new("https://files2.codecguide.com/K-Lite_Codec_Pack_2030_Standard.exe"),"EF497F7CEA14E1FE0E1133E3D23318C2D05FB2B53BE45AC53A8BF5BDCBCF218C",40904442),
        [new("unins000.exe","6D232C3ABF002708A4C1CBDFCE41249C36D808C2D8D1FDE53AAC46E680F416E1","53A99D94AF9858B4E6948EAAD562781633A812AAFF6F06E1E1851A9874408AC5"),
         new(@"Tools\CodecTweakTool.exe","015F202C68E4D168D139F4A9B52C01845AB0CD344F4B57D3CE618DCF9BE53C8F","015F202C68E4D168D139F4A9B52C01845AB0CD344F4B57D3CE618DCF9BE53C8F"),
         new(@"Filters\LAV64\LAVAudio.ax","39364835DCF80D729581B370248182663931A0635AEA76CDBDEE87672CAD0DD8","9DE707A87AD09D619A0D61143B59FDCCACC85BC160949F63849C896909187CA3"),
         new(@"Filters\LAV\LAVAudio.ax","E8EA86E81D57DA68779CE8647B8BA283613D9AFF73B0B1EB529EF7A7B00F95F1","A1CAB4B4230CA6873051DBD63AD5DBA9CC730029BE6BF8C0C0FC43EE1A258316")],
        StandardNoPlayer,[@"reset_settings\fresh"],"/NOFILEASSOCIATIONS",
        [new(@"SOFTWARE\LAV\Audio",["MixingLayout","Mixing","MixingFlags","MixingCenterLevel","MixingLFELevel","Bitstreaming_ac3","Bitstreaming_dts","Bitstreaming_eac3","Bitstreaming_dtshd","Bitstreaming_truehd"])],
        ["k-litecodecpack","k-litecodecpack.standard","klitecodecpack","klitecodecpack-standard"]);
    internal static IReadOnlyList<Family> Families {get;}=Array.AsReadOnly(new[]{Klite});
    internal static Family? ByInventory(string id)=>Families.SingleOrDefault(f=>f.Inventory.Equals(id,StringComparison.OrdinalIgnoreCase));
    internal static Family? Registration(ResidualAppIdentity id)
    {
        var f=ByInventory(id.InventoryId);
        return f!=null&&id.Publisher==f.Publisher&&(id.Version==f.Previous.Version||id.Version==f.Target.Version)&&
            InnoSelectionState.InteriorVersionName(id.Name,id.Version)==f.Name&&
            UpdateInstallationContract.SamePath(id.InstallLocation,f.Root)&&
            UninstallCommand.TryParse(id.UninstallString,out var cmd)&&cmd.ProductCode is null&&cmd.Arguments.Length==0&&
            UpdateInstallationContract.SamePath(cmd.FileName,f.Uninstaller)?f:null;
    }
    internal static Family? ByPackage(string id)=>Families.SingleOrDefault(f=>f.PackageId.Equals(id,StringComparison.Ordinal));
    internal static bool Related(Family f, ProgramEntry row)=>row.InventoryId.EndsWith("|"+f.Code,StringComparison.OrdinalIgnoreCase)||
        InstallerEngineEvidence.RegistrationOverlaps(f.Root,row)||
        row.InventoryId.StartsWith("MANAGED|",StringComparison.Ordinal)&&row.InventoryId.Split('|').Any(x=>f.Aliases.Contains(x,StringComparer.OrdinalIgnoreCase));
    internal static bool ManifestMatches(Family f,AutomaticInstaller m)=>ByPackage(f.PackageId)==f&&m.PackageId==f.PackageId&&
        m.Name==f.Name&&Matching.NormalizePublisher(m.Publisher)==Matching.NormalizePublisher(f.Publisher)&&m.Version==f.Target.Version&&
        m.Download==f.Target.Url&&m.Sha256.Equals(f.Target.Sha,StringComparison.OrdinalIgnoreCase)&&m.Type=="inno"&&m.Scope=="machine"&&
        m.Architecture=="x64"&&!m.Interactive&&!m.SupervisedFallback&&(m.ProductCode.Length==0||m.ProductCode.Equals(f.Code,StringComparison.OrdinalIgnoreCase));
    internal static Task<AutomaticInstaller?> ReadManifest(Family f,CancellationToken ct,Action<UpdateProgress>? progress=null)=>
        AutomaticUpdateDiscovery.WithFreshCatalogAsync<AutomaticInstaller?>(async (index,token)=>{
            var rows=index.FindForReviewByPackageId(f.Publisher,f.PackageId,token);
            var next=AutomaticUpdateDiscovery.NewestCandidate(rows,"0.0");
            if(next is null||next.Version!=f.Target.Version)return null;
            var m=AutomaticPackageManifest.Select(await PackageCatalogIndex.ReadManifestAsync(next,token),next,"x64","machine","inno");
            return m is not null&&ManifestMatches(f,m)?m:null;
        },ct,progress);
    internal sealed record Installed(Release Release,InnoSelectionState Selection,string SettingsDigest);
    static string? Settings(Family f)
    {
        // Read only the reviewed setting keys/values. Do not log preferences.
        using var baseKey=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry32);
        var values=new List<string>();
        foreach(var g in f.Settings){
            using var key=baseKey.OpenSubKey(g.SubKey,false);
            if(key is null)return null;
            foreach(var n in g.Names){
                if(key.GetValue(n,null,RegistryValueOptions.DoNotExpandEnvironmentNames) is not int v||key.GetValueKind(n)!=RegistryValueKind.DWord)return null;
                values.Add(n+"="+v.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n",values))));
    }
    static bool Hash(string path,string expected)
    {
        using var held=InstallerFileGuard.OpenRead(path,true);
        return Convert.ToHexString(SHA256.HashData(held)).Equals(expected,StringComparison.OrdinalIgnoreCase);
    }
    internal static Installed? MatchInstalled(Family f,ProgramEntry row,IEnumerable<ProgramEntry> inventory)
    {
        try{
            if(ByInventory(row.InventoryId)!=f||row.Publisher!=f.Publisher||row.InventoryOnly||row.HiddenFromNormalView||
                InnoSelectionState.InteriorVersionName(row.Name,row.Version)!=f.Name||
                !UpdateInstallationContract.SamePath(row.InstallLocation,f.Root)||
                !UninstallCommand.TryParse(row.UninstallString,out var un)||un.Arguments.Length!=0||
                !UpdateInstallationContract.SamePath(un.FileName,f.Uninstaller)||
                !UninstallCommand.TryParse(row.QuietUninstallString,out var q)||q.Arguments!="/SILENT"||
                !UpdateInstallationContract.SamePath(q.FileName,f.Uninstaller))return null;
            var release=new[]{f.Previous,f.Target}.SingleOrDefault(r=>r.Version==row.Version);
            if(release is null||inventory.Where(p=>Related(f,p)).ToArray() is not [var unique]||unique.InventoryId!=row.InventoryId||
                AutomaticAppInstallation.Binding(row)!=AutomaticAppInstallation.Binding(unique)||InnoSelectionState.Read(row) is not {} profile)return null;
            // This exact selection contract was tested. Other selected profiles
            // remain consultative until validated; data is never guessed.
            if(!f.Profile.PreservedBy(profile,release==f.Target?f.UpdateOnlyAbsentTasks:[]))return null;
            foreach(var file in f.Files)
                if(!Hash(Path.Combine(f.Root,file.RelativePath),release==f.Previous?file.PreviousSha:file.TargetSha))return null;
            if(!InstallerEngineEvidence.IsVerifiedInnoUninstaller(un)||Settings(f) is not {} settings)return null;
            return new(release,profile,settings);
        }catch(Exception ex)when(AutomaticDiscoveryPipeline.IsItemFailure(ex)||ex is System.ComponentModel.Win32Exception){return null;}
    }
    internal static string Binding(Installed state)
        =>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(state.Release.Version+"|"+state.Selection+"|"+state.SettingsDigest)));
    internal static bool Closed(Family f)=>ClosedCore(f,null);
    // Only the exact registered uninstaller held by our PreparedUninstaller
    // may report this process. Keep protection through Process.Start and
    // continue checking every other resource, including any other self lock.
    internal static bool ClosedForRemoval(Family f,string preparedUninstaller)
        =>UpdateInstallationContract.SamePath(preparedUninstaller,f.Uninstaller)&&ClosedCore(f,preparedUninstaller);
    internal static bool RemovalPinOnly(LockInspection inspection)
        =>inspection.Success&&inspection.Processes.All(p=>p.ProcessId==Environment.ProcessId);
    static bool ClosedCore(Family f,string? preparedUninstaller)
    {
        // Also consult DLL/AX components acquired by media players; no process
        // is closed automatically. A capped, complete local enumeration fails closed.
        try{
            var files=Directory.EnumerateFiles(f.Root,"*",new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=false,
                AttributesToSkip=FileAttributes.ReparsePoint,MaxRecursionDepth=4}).Where(p=>Path.GetExtension(p).ToLowerInvariant() is ".exe" or ".dll" or ".ax").Take(161).ToArray();
            if(files.Length==0||files.Length>160)return false;
            if(preparedUninstaller is not null)
            {
                var held=files.Where(p=>UpdateInstallationContract.SamePath(p,preparedUninstaller)).ToArray();
                if(held.Length!=1||!RemovalPinOnly(InstallerLockScanner.Inspect(held)))return false;
                files=files.Where(p=>!UpdateInstallationContract.SamePath(p,preparedUninstaller)).ToArray();
                if(files.Length==0)return false;
            }
            var scan=InstallerLockScanner.Inspect(files);return scan.Success&&scan.Processes.Count==0;
        }catch(Exception ex)when(AutomaticDiscoveryPipeline.IsItemFailure(ex)||ex is System.ComponentModel.Win32Exception){return false;}
    }
    internal static bool Absent(Family f)
    {
        try{
            var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
            if(scan.Incomplete||scan.Items.Any(p=>Related(f,p)))return false;
            using var guard=InstallerFileGuard.PinDirectory(Path.GetDirectoryName(f.Root)!,true);
            try{_=File.GetAttributes(f.Root);return false;}catch(FileNotFoundException){return true;}catch(DirectoryNotFoundException){return true;}
        }catch(Exception ex)when(AutomaticDiscoveryPipeline.IsItemFailure(ex)){return false;}
    }
    static string Arguments(Family f,InnoSelectionState selection)=>
        "/VERYSILENT /NORESTART /SUPPRESSMSGBOXES /SP- /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS "+f.ExtraArguments+" "+selection.ContinuationArguments();
        // The vendor's unattended wizard supplies a profile that the fresh
    // installer consumes. /COMPONENTS alone was ignored on a clean machine.
    // These are the reviewed, nonpersonal wizard settings, not downloaded text.
    private const string FreshKliteIni = """
        [Setup]
        Group=K-Lite Codec Pack
        NoIcons=0
        SetupType=std_play_np
        Tasks=reset_settings\fresh, mediainfo_contextmenu, mediainfo_sendto, config_shortcuts, systray_lavsplitter, systray_lav, wmp_reg_formats, adjust_preferred_decoders, w10_disable_thumb_cleanup, update\d90
        NoRestart=1
        CloseApplications=0
        [Data]
        uim_version=18
        [Settings]
        abort_if_existing_version_is_newer=1
        keep_existing_settings_on_upgrade=1
        install_only_x64_components=0
        install_codecs_only_for_mpchc=0
        [Thumbnails]
        Extensions=.avi;.divx;.amv;.mpeg;.mpg;.m1v;.m2v;.mp2v;.vob;.wmv;.asf;.mp4;.m4v;.mp4v;.mov;.hdmov;.3g2;.3gp2;.3gpp;.mkv;.mk3d;.webm;.ts;.m2ts;.tp;.flv;.f4v;.ogm;.ogv;.rm;.rmvb;.dv;.mxf;.ivf;.evo;.264;.video;.webp;.cbr;.cbz;.cb7;.mp3;.wav;.m4a;.ape;.flac;.ogg;.mka;.mpc;.opus;.tak;.wv
        [Audio Configuration]
        Speakers=2.0
        audio_mix_boost_center=1
        audio_mix_include_lfe=0
        audio_passthrough=0
        bitstream_ac3=0
        bitstream_dts=0
        bitstream_eac3=0
        bitstream_dtshd=0
        bitstream_truehd=0
        [Hardware Acceleration]
        hwa_other_auto=1
        [Languages]
        lang_set_preferred=1
        lang_autodetect=1
        """;
    internal static byte[]? FreshConfiguration(VerifiedUpdateRecipe r)
        =>IsFresh(r)&&Permits.TryGetValue(r.Identifier,out var p)&&p.Family==Klite
            ?Encoding.ASCII.GetBytes(FreshKliteIni.ReplaceLineEndings("\r\n")+"\r\n"):null;
    internal static string FreshArguments(VerifiedUpdateRecipe r,string path)
    {
        if(FreshConfiguration(r) is null||Path.GetFileName(path)!="reviewed-profile.ini"||path.Contains('"'))
            throw new InvalidDataException("Perfil de instalacao nao autorizado.");
        return "/VERYSILENT /NORESTART /SUPPRESSMSGBOXES /SP- /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS /NOFILEASSOCIATIONS /LOADINF=\""+path+"\"";
    }
    sealed record Permit(VerifiedUpdateRecipe Recipe,Family Family,DateTimeOffset Expiry,bool Fresh);
    static readonly ConcurrentDictionary<string,Permit> Permits=new();
    static readonly ConcurrentDictionary<string,byte> Used=new();
    internal static bool IsProfileRecipe(string id)=>id.StartsWith("profile-inno-",StringComparison.Ordinal);
    internal static bool IsFresh(VerifiedUpdateRecipe r)=>Permits.TryGetValue(r.Identifier,out var p)&&ReferenceEquals(p.Recipe,r)&&p.Expiry>DateTimeOffset.UtcNow&&p.Fresh;
    internal static bool IsApproved(VerifiedUpdateRecipe r)=>IsProfileRecipe(r.Identifier)&&Permits.TryGetValue(r.Identifier,out var p)&&ReferenceEquals(p.Recipe,r)&&p.Expiry>DateTimeOffset.UtcNow;
    internal static bool AllowedUri(string id,Uri uri)=>Permits.TryGetValue(id,out var p)&&p.Expiry>DateTimeOffset.UtcNow&&uri==p.Family.Target.Url;
    internal static bool VerifyPayload(VerifiedUpdateRecipe r,string file)
    {
        if(!IsApproved(r)||!Permits.TryGetValue(r.Identifier,out var permit))return false;
        try{
            using var lease=InstallerFileGuard.OpenRead(file,true);
            return lease.Length==permit.Family.Target.Bytes&&Hash(file,permit.Family.Target.Sha)&&
                !TrustedFileSignature.TryGetSigner(file,out _,out var issue)&&UninstallerSignaturePolicy.IsUnsigned(issue)&&
                InstallerEngineEvidence.Detect(file)=="inno";
        }catch(Exception ex)when(AutomaticDiscoveryPipeline.IsItemFailure(ex)||ex is System.ComponentModel.Win32Exception){return false;}
    }
    static VerifiedUpdateRecipe? Issue(Family f,AutomaticInstaller m,InnoSelectionState profile,bool fresh)
    {
        if(!ManifestMatches(f,m)||!f.Profile.PreservedBy(profile))return null;
        foreach(var p in Permits.Where(x=>x.Value.Expiry<=DateTimeOffset.UtcNow)){if(Permits.TryRemove(p.Key,out _))Used.TryRemove(p.Key,out _);}
        if(Permits.Count>=32)return null;
        var recipe=new VerifiedUpdateRecipe("profile-inno-"+Guid.NewGuid().ToString("N"),f.Name,m.Version,m.Download,m.Sha256,"unsigned: vendor and authenticated catalog SHA-256",Arguments(f,profile),false,f.OfficialPage);
        return Permits.TryAdd(recipe.Identifier,new(recipe,f,DateTimeOffset.UtcNow.AddMinutes(30),fresh))?recipe:null;
    }
    internal static bool IsOffer(PortableAutomaticDiscovery.Evidence e)=>ByPackage(e.PackageId) is {} f&&e.Version==f.Target.Version&&
        e.Sha256.Equals(f.Target.Sha,StringComparison.OrdinalIgnoreCase)&&e.ProfileBinding.Length==64&&e.ProfileBinding.All(char.IsAsciiHexDigit);
    internal static async Task<PortableAutomaticDiscovery.Evidence?> Query(Family f,PortableApp app,UnifiedInventoryScan scan,ProgramEntry row,CancellationToken ct)
    {
        var prior=MatchInstalled(f,row,scan.Items);
        if(prior is null||prior.Release!=f.Previous||!Closed(f))return null;
        var m=await ReadManifest(f,ct);if(m is null)return null;
        var fresh=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();var reread=PortableAutomaticDiscovery.Exact(app,fresh);
        if(reread is null||MatchInstalled(f,reread,fresh.Items) is not {} state||Binding(state)!=Binding(prior))return null;
        return new(m.Version,"Catálogo Microsoft HTTPS + SHA-256 fabricante","reviewed_inno_profile","ok",true,DateTimeOffset.UtcNow,m.PackageId,m.Sha256){ProfileBinding=Binding(prior)};
    }
    internal static Task<string> ExecuteUpdate(Family f,PortableApp app,PortableAutomaticDiscovery.Evidence e,Action<string,double?>? phase,Action<UpdateAttemptResult,bool>? record)
        =>PortableAutomaticExecution.ExecuteCoreAsync(app.InventoryId,async ct=>{
            if(!IsOffer(e)||!Closed(f))return null;
            var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();var row=PortableAutomaticDiscovery.Exact(app,scan);
            if(row is null||MatchInstalled(f,row,scan.Items) is not {} prior||prior.Release!=f.Previous||Binding(prior)!=e.ProfileBinding)return null;
            bool Preflight(){
                var current=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();var r=PortableAutomaticDiscovery.Exact(app,current);
                return r!=null&&MatchInstalled(f,r,current.Items) is {} now&&Binding(now)==Binding(prior)&&Closed(f);
            }
            bool Confirm(){
                var current=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();var found=current.Items.Where(p=>Related(f,p)).ToArray();
                return !current.Incomplete&&found is [var r]&&MatchInstalled(f,r,current.Items) is {} now&&now.Release==f.Target&&
                    prior.Selection.PreservedBy(now.Selection,f.UpdateOnlyAbsentTasks)&&prior.SettingsDigest==now.SettingsDigest;
            }
            var m=await ReadManifest(f,ct);if(m is null||!Preflight())return null;
            var recipe=Issue(f,m,prior.Selection,false);if(recipe is null)return null;
            return new(recipe,"inno-profile-"+f.PackageId,app.InventoryId,f.Publisher,recipe.RequiredSigner,f.PackageId,m.Version,Preflight,Confirm,
                ()=>{if(!IsApproved(recipe)||!Used.TryAdd(recipe.Identifier,0))throw new InvalidDataException("Permissao Inno usada.");},
                ()=>Used.TryRemove(recipe.Identifier,out _));
        },phase,record);
    internal static Task<string> ExecuteFresh(Family f,PortableFreshExe.Offer offer,Action<string,double?>? phase)
        =>PortableAutomaticExecution.ExecuteCoreAsync("fresh:"+f.PackageId,async ct=>{
            if(!PortableFreshExe.Fresh(offer,DateTimeOffset.UtcNow)||!Absent(f)||offer.Version!=f.Target.Version||
                !offer.Hash.Equals(f.Target.Sha,StringComparison.OrdinalIgnoreCase))return null;
            var m=await ReadManifest(f,ct);if(m is null||!Absent(f))return null;
            var recipe=Issue(f,m,f.Profile,true);if(recipe is null)return null;
            bool Confirm(){
                var current=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();var found=current.Items.Where(p=>Related(f,p)).ToArray();
                return !current.Incomplete&&found is [var row]&&MatchInstalled(f,row,current.Items) is {} now&&now.Release==f.Target&&
                    f.Profile.PreservedBy(now.Selection);
            }
            return new(recipe,"fresh-inno-profile-"+f.PackageId,f.Inventory,f.Publisher,recipe.RequiredSigner,f.PackageId,m.Version,()=>Absent(f),Confirm,
                ()=>{if(!IsApproved(recipe)||!Used.TryAdd(recipe.Identifier,0))throw new InvalidDataException("Permissao Inno usada.");},
                ()=>Used.TryRemove(recipe.Identifier,out _));
        },phase);
}
