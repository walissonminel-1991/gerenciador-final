using System.Text.RegularExpressions;
using Microsoft.Win32;
namespace GerenciadorAplicativos;

// Read native Inno selection state only; never treat registry text as an
// executable command. This is reusable evidence, not package execution authority.
internal sealed record InnoSelectionState(string Components,string DeselectedComponents,string Tasks,string DeselectedTasks,string Language,string SetupType)
{
    static readonly Regex Token=new(@"^[A-Za-z0-9_][A-Za-z0-9_\\-]{0,127}$",RegexOptions.CultureInvariant);
    static bool Tokens(string? text,out string canonical)
    {
        canonical="";
        if(text is null||text.Length>4096)return false;
        if(text.Length==0)return true;
        string[] parts=text.Split(',');
        if(parts.Length>256||parts.Any(p=>!Token.IsMatch(p))||parts.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=parts.Length)return false;
        canonical=string.Join(",",parts);return true;
    }
    static HashSet<string> Set(string list)=>list.Split(',',StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
    static bool Disjoint(string a,string b)=>!Set(a).Overlaps(Set(b));
    internal static InnoSelectionState? Parse(string? selected,string? deselected,string? tasks,string? disabled,string? language,string? type)
    {
        if(!Tokens(selected,out var a)||!Tokens(deselected,out var b)||!Tokens(tasks,out var c)||!Tokens(disabled,out var d)||
            !Disjoint(a,b)||!Disjoint(c,d)||language is null||!Regex.IsMatch(language,@"^[A-Za-z0-9_-]{1,32}$",RegexOptions.CultureInvariant)||
            type is null||!Regex.IsMatch(type,@"^[A-Za-z0-9_-]{1,64}$",RegexOptions.CultureInvariant))return null;
        return new(a,b,c,d,language,type);
    }
    internal string ContinuationArguments()
        =>"/COMPONENTS=\""+Components+"\" /TASKS=\""+Tasks+"\" /LANG="+Language;
    // Only an explicitly reviewed lifecycle task may disappear after upgrade.
    // No new selections or new hidden/unselected components are assumed safe.
    internal bool PreservedBy(InnoSelectionState after,IEnumerable<string>? absentLifecycleTasks=null)
    {
        var allowed=(absentLifecycleTasks??[]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if(!Set(Components).SetEquals(Set(after.Components))||!Set(DeselectedComponents).SetEquals(Set(after.DeselectedComponents))||
            !Language.Equals(after.Language,StringComparison.OrdinalIgnoreCase)||!Set(DeselectedTasks).SetEquals(Set(after.DeselectedTasks)))return false;
        var old=Set(Tasks);var next=Set(after.Tasks);
        return next.IsSubsetOf(old)&&old.Except(next,StringComparer.OrdinalIgnoreCase).All(allowed.Contains);
    }
    internal static string? InteriorVersionName(string name,string declared)
    {
        // remove exactly one whitespace-delimited numeric token matching the
        // declared version; preserve both names/edition around it.
        var matches=Regex.Matches(name,@"(?<!\S)v?\d+(?:\.\d+){1,3}(?!\S)",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase)
            .Where(x=>InstallerEngineEvidence.SameVersion(x.Value.TrimStart('v','V'),declared)).ToArray();
        if(matches is not [var m]||m.Index==0||m.Index+m.Length>=name.Length-1)return null;
        var a=name[..m.Index].Trim();var b=name[(m.Index+m.Length)..].Trim();
        return a.Length>0&&b.Length>0?a+" "+b:null;
    }
    internal static InnoSelectionState? Read(ProgramEntry app)
    {
        try{
            if(SignedAutomaticCatalog.RegisteredArpCode(app) is not {} code||
                !code.EndsWith("_is1",StringComparison.OrdinalIgnoreCase)||
                app.InventoryId.Split('|') is not [var hive,var view,var _]||
                !UninstallCommand.TryParse(app.UninstallString,out var command)||
                !InstallerEngineEvidence.IsVerifiedInnoUninstaller(command))return null;
            var root=InstallerFileGuard.ValidateLocalPath(app.InstallLocation.Trim().TrimEnd('\\'));
            string[] bases=hive=="LocalMachine"?[Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)]:[Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)];
            if(!bases.Any(b=>b.Length>0&&root.StartsWith(b.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))||
                !command.FileName.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase))return null;
            using var guard=InstallerFileGuard.PinDirectory(root,true);
            using var baseKey=RegistryKey.OpenBaseKey(hive=="LocalMachine"?RegistryHive.LocalMachine:RegistryHive.CurrentUser,view=="Registry64"?RegistryView.Registry64:RegistryView.Registry32);
            using var key=baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\"+code,false);
            if(key is null)return null;
            string? Value(string n)=>key.GetValue(n,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
            if(Value("DisplayName")!=app.Name||Value("DisplayVersion")!=app.Version||Value("Publisher")!=app.Publisher||
                Value("UninstallString")!=app.UninstallString||Value("QuietUninstallString")!=app.QuietUninstallString||
                !UpdateInstallationContract.SamePath(Value("InstallLocation")??"",root)||
                !UpdateInstallationContract.SamePath(Value("Inno Setup: App Path")??"",root)||
                !Version.TryParse(Value("Inno Setup: Setup Version"),out _))return null;
            return Parse(Value("Inno Setup: Selected Components"),Value("Inno Setup: Deselected Components"),
                Value("Inno Setup: Selected Tasks"),Value("Inno Setup: Deselected Tasks"),Value("Inno Setup: Language"),Value("Inno Setup: Setup Type"));
        }catch(Exception ex)when(AutomaticDiscoveryPipeline.IsItemFailure(ex)||ex is System.ComponentModel.Win32Exception){return null;}
    }
}
