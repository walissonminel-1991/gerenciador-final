using System.Text;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;

namespace GerenciadorAplicativos;

internal sealed record AutomaticInstaller(string PackageId, string Name, string Publisher, string Version, string Type,
    string Architecture, string Scope, Uri Download, string Sha256, string ProductCode, string UpgradeCode, string Arguments,
    bool Interactive = false, bool ScopeFromPayload = false, bool SupervisedFallback = false)
{
    internal bool RequiresMsiIdentity => (Type is "msi" or "wix") && (ScopeFromPayload || SupervisedFallback);
}

// Interpreta dados autenticados; nunca desserializa objetos, scripts ou comandos externos.
internal static class AutomaticPackageManifest
{
    internal static AutomaticInstaller? Select(byte[] bytes, CatalogManifestReference reference, string architecture, string scope, string? installedKind = null)
        => SelectWithReason(bytes, reference, architecture, scope, installedKind, out _);
    internal static AutomaticInstaller? SelectWithReason(byte[] bytes, CatalogManifestReference reference, string architecture, string scope, string? installedKind, out string reason)
        =>SelectCore(bytes,reference,architecture,scope,installedKind,false,out reason);
    internal static AutomaticInstaller? SelectRemovalFirst(byte[] bytes,CatalogManifestReference reference,string reviewedId,out string reason)
    {
        reason="unreviewed_removal_first";
        if(reference.Id!=reviewedId||!ReviewedMsiRemovalFirst.IsReviewedCatalog(reviewedId))return null;
        return SelectCore(bytes,reference,"x64","machine","msi",true,out reason);
    }
    internal static AutomaticInstaller? SelectReviewedSquirrel(byte[] bytes,CatalogManifestReference reference)
        =>reference.Id==ReviewedSquirrelProfiles.Id?SelectCore(bytes,reference,"x64","user","exe",false,out _,true):null;
    static AutomaticInstaller? SelectCore(byte[] bytes, CatalogManifestReference reference, string architecture, string scope, string? installedKind,bool removalFirst,out string reason,bool reviewedSquirrel=false)
    {
        reason = "manifest_not_eligible";
        var root=ParseAuthenticatedRoot(bytes,reference);
        string name = S(root,"PackageName"), publisher = S(root,"Publisher");
        if (name.Length == 0 || publisher.Length == 0 || !VerifiedUpdaters.TryVersion(reference.Version,out _)) return null;
        if (N(root,"Installers") is not YamlSequenceNode installers || installers.Children.Count > 150) return null;
        var options = new List<AutomaticInstaller>();
        foreach (var item in installers.Children.OfType<YamlMappingNode>())
        {
            string Get(string key) => S(item,key) is { Length: > 0 } own ? own : S(root,key);
            YamlNode? GetNode(string key) => N(item,key) ?? N(root,key);
            string type = Get("InstallerType"), arch = Get("Architecture"), targetScope = Get("Scope");
            if (installedKind is not null && (installedKind=="msi" ? type is not ("msi" or "wix") : type!=installedKind))
            { reason="manifest_engine_mismatch"; continue; }
            if (arch != architecture) { reason="manifest_architecture_mismatch"; continue; }
            // Omission is not proof of scope. For MSI/WiX ONLY, the mandatory
            // native Property/Summary check authenticates it from the hashed,
            // signed payload before launch. An explicit mismatch is never inferred away.
            bool scopeFromPayload = targetScope.Length==0 && (type is "msi" or "wix") && (scope is "machine" or "user");
            if (scopeFromPayload) targetScope=scope;
            if (targetScope != scope || (type is not ("nullsoft" or "inno" or "msi" or "wix")&&!(reviewedSquirrel&&type=="exe"&&scope=="user")))
            { reason="manifest_scope_unproven"; continue; }
            if ((removalFirst?Get("UpgradeBehavior")!="uninstallPrevious":Get("UpgradeBehavior") is not ("" or "install")) || GetNode("Dependencies") is not null ||
                Get("InstallerAbortsTerminal") == "true" || Get("InstallLocationRequired") == "true" ||
                GetNode("UnsupportedOSArchitectures") is not null || GetNode("Platform") is not null ||
                GetNode("Markets") is not null) continue;
            bool interactive = false, allowsInteractive = false;
            if (GetNode("InstallModes") is YamlSequenceNode modes && !modes.Children.OfType<YamlScalarNode>().Any(n => n.Value == "silent"))
            {
                if (!modes.Children.OfType<YamlScalarNode>().Any(n => n.Value == "interactive")) continue;
                interactive = true;
            }
            if (GetNode("InstallModes") is YamlSequenceNode declaredModes)
                allowsInteractive=declaredModes.Children.OfType<YamlScalarNode>().Any(n=>n.Value=="interactive");
            if (Get("MinimumOSVersion") is { Length: > 0 } minimum &&
                (!System.Version.TryParse(minimum, out var required) || OperatingSystem.IsWindows() && Environment.OSVersion.Version < required)) continue;
            if (!Uri.TryCreate(Get("InstallerUrl"),UriKind.Absolute,out var url) || !IsPublicHttps(url) ||
                !Regex.IsMatch(Get("InstallerSha256"),"^[A-Fa-f0-9]{64}$")) continue;
            var switches=GetNode("InstallerSwitches") as YamlMappingNode;
            if(removalFirst&&switches is not null&&N(switches,"InstallLocation") is not null)
            {
                // Optional location is not passed to the installer. Only a
                // declared, reviewed default-root template may be ignored.
                if(!ReviewedMsiRemovalFirst.DefaultLocationTemplate(reference.Id,S(switches,"InstallLocation")))continue;
                var filtered=new YamlMappingNode();
                foreach(var pair in switches.Children)if(pair.Key is not YamlScalarNode {Value:"InstallLocation"})filtered.Add(pair.Key,pair.Value);
                switches=filtered;
            }
            string? args = reviewedSquirrel&&type=="exe"
                ?switches!=null&&S(switches,"Silent")=="--silent"&&S(switches,"SilentWithProgress")=="--silent"&&
                    switches.Children.Keys.OfType<YamlScalarNode>().All(k=>k.Value is "Silent" or "SilentWithProgress")?"--silent":null
                :Arguments(type,scope,switches);
            if(reviewedSquirrel&&type=="exe"&&args is null)continue;
            bool supervisedFallback=args is null && allowsInteractive;
            // A rejected silent switch is never copied to an interactive plan.
            // Only an explicit interactive mode can use the local presentation
            // contract, and custom/upgrade/location/repair commands still block.
            if (args is null && allowsInteractive) interactive=true;
            if (args is null && !interactive) { reason="manifest_commands_unproven"; continue; }
            if (interactive)
            {
                // Same authenticated payload, signer, local engine, product,
                // architecture/scope and post-check gates. Only presentation
                // changes; arbitrary vendor switches remain refused.
                args = type switch
                {
                    "nullsoft" => "",
                    "inno" => "/NORESTART /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS " +
                        (scope == "machine" ? "/ALLUSERS" : "/CURRENTUSER"),
                    _ => "/norestart"
                };
                if (GetNode("InstallerSwitches") is YamlMappingNode declared &&
                    new[] { "Custom", "Upgrade", "InstallLocation", "Log", "Repair" }.Any(key => N(declared,key) is not null))
                { reason="manifest_commands_unproven"; continue; }
            }
            string code = Get("ProductCode"), upgrade = "";
            if (GetNode("AppsAndFeaturesEntries") is YamlSequenceNode entries)
            {
                if (entries.Children.Count != 1 || entries.Children[0] is not YamlMappingNode feature) continue;
                if (S(feature,"InstallerType") is {Length:>0} featureType && featureType != type) continue;
                if (S(feature,"ProductCode") is {Length:>0} nested) { if (code.Length>0 && !code.Equals(nested,StringComparison.OrdinalIgnoreCase)) continue; code=nested; }
                upgrade=S(feature,"UpgradeCode");
            }
            if (type is "msi" or "wix" && (!Guid.TryParse(code,out var productCode) || productCode==Guid.Empty)) continue;
            options.Add(new(reference.Id,name,publisher,reference.Version,type,arch,targetScope,url,Get("InstallerSha256"),code,upgrade,args!,interactive,scopeFromPayload,supervisedFallback));
        }
        var unique = options.Distinct().ToArray();
        if(unique.Length>1)reason="manifest_ambiguous";
        if(unique.Length==1)reason=unique[0].ScopeFromPayload?"msi_scope_payload_required":unique[0].Interactive?"supervised_plan":"silent_plan";
        return unique.Length == 1 ? unique[0] : null;
    }
    static YamlMappingNode ParseAuthenticatedRoot(byte[] bytes,CatalogManifestReference reference)
    {
        if (bytes.Length is < 20 or > 2 * 1024 * 1024) throw new InvalidDataException("Manifesto fora do limite.");
        string text = new UTF8Encoding(false, true).GetString(bytes);
        var parser = new Parser(new StringReader(text)); int events = 0, depth = 0;
        while (parser.MoveNext())
        {
            if (++events > 100000 || parser.Current is AnchorAlias || parser.Current is NodeEvent node && !node.Anchor.IsEmpty)
                throw new InvalidDataException("Aliases/anchors YAML nao sao autorizados.");
            if (parser.Current is MappingStart or SequenceStart) { if (++depth > 24) throw new InvalidDataException("YAML excede profundidade."); }
            if (parser.Current is MappingEnd or SequenceEnd) depth--;
        }
        var stream = new YamlStream(); stream.Load(new StringReader(text));
        if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is not YamlMappingNode root) throw new InvalidDataException("Manifesto sem mapa unico.");
        if (S(root, "PackageIdentifier") != reference.Id || S(root, "PackageVersion") != reference.Version ||
            S(root, "ManifestType") is not ("merged" or "singleton") || !S(root,"ManifestVersion").StartsWith("1.", StringComparison.Ordinal))
            throw new InvalidDataException("Identidade do manifesto diverge do indice.");
        return root;
    }
    // Read only a typed MSI family match. No installer recipe, command or
    // execution authorization is created here, even for removal-first packages.
    internal static bool MatchesMsiFamily(byte[] bytes,CatalogManifestReference reference,MsiPackageEvidence.Metadata installed)
    {
        if(!Guid.TryParse(installed.UpgradeCode,out var family)||family==Guid.Empty||installed.Scope is not ("machine" or "user"))return false;
        var root=ParseAuthenticatedRoot(bytes,reference);
        if(!InstallerEngineEvidence.SameProduct(S(root,"PackageName"),installed.Name)||
            Matching.NormalizePublisher(S(root,"Publisher"))!=Matching.NormalizePublisher(installed.Publisher)||
            N(root,"Installers") is not YamlSequenceNode installers||installers.Children.Count>150)return false;
        int count=0;
        foreach(var item in installers.Children.OfType<YamlMappingNode>())
        {
            string Get(string key)=>S(item,key) is {Length:>0} own?own:S(root,key);
            YamlNode? Node(string key)=>N(item,key)??N(root,key);
            if(Get("InstallerType") is not ("msi" or "wix")||Get("Architecture")!=installed.Architecture||Get("Scope")!=installed.Scope||
                !Guid.TryParse(Get("ProductCode"),out var code)||code==Guid.Empty||
                Node("AppsAndFeaturesEntries") is not YamlSequenceNode entries||entries.Children.Count!=1||entries.Children[0] is not YamlMappingNode feature||
                !Guid.TryParse(S(feature,"UpgradeCode"),out var upgrade)||upgrade!=family)continue;
            if(S(feature,"ProductCode") is {Length:>0} declared&&(!Guid.TryParse(declared,out var pc)||pc!=code))return false;
            count++;
        }
        return count==1;
    }
    internal static string? Arguments(string type, string scope, YamlMappingNode? switches)
    {
        string silent = switches is null ? "" : S(switches,"Silent");
        string[] known = type switch
        {
            "nullsoft" => ["/S"],
            "inno" => ["/VERYSILENT","/SILENT","/SUPPRESSMSGBOXES","/NORESTART","/SP-","/NOCLOSEAPPLICATIONS","/NORESTARTAPPLICATIONS"],
            "msi" or "wix" => ["/quiet","/qn","/norestart"], _=>[]
        };
        if (known.Length == 0 || silent.Split(' ',StringSplitOptions.RemoveEmptyEntries).Any(t => !known.Contains(t,StringComparer.Ordinal))) return null;
        var extra = new List<string>();
        foreach (string key in new[] {"Custom","Upgrade"})
        {
            string raw=switches is null ? "" : S(switches,key);
            foreach(string token in raw.Split(' ',StringSplitOptions.RemoveEmptyEntries))
                // A scope switch declared by Inno can only repeat the already
                // selected scope, never replace it or broaden launch authority.
                // Emit the canonical argument once below; reject the opposite.
                if(type=="inno"&&key=="Custom"&&token==(scope=="machine"?"/ALLUSERS":"/CURRENTUSER"))continue;
                else if (type=="inno" && token is "/NORUN" or "/UPDATE") extra.Add(token); else return null;
        }
        if (switches is not null && switches.Children.Keys.OfType<YamlScalarNode>().Any(k => k.Value is "InstallLocation" or "Log" or "Repair")) return null;
        return type switch
        {
            "nullsoft" => "/S",
            "inno" => "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS " +
                (scope=="machine" ? "/ALLUSERS" : "/CURRENTUSER") + (extra.Count>0?" "+string.Join(' ',extra):""),
            _ => "/qn /norestart"
        };
    }
    internal static bool IsPublicHttps(Uri uri)
    {
        if (!uri.IsAbsoluteUri || uri.Scheme!="https" || uri.Port!=443 || uri.UserInfo.Length>0 || uri.Fragment.Length>0 ||
            uri.IsLoopback || uri.HostNameType!=UriHostNameType.Dns || uri.Host.IndexOf('.')<0 || uri.Host.EndsWith(".local",StringComparison.OrdinalIgnoreCase)) return false;
        return !uri.Host.EndsWith(".localhost",StringComparison.OrdinalIgnoreCase);
    }
    private static YamlNode? N(YamlMappingNode map,string key) => map.Children.TryGetValue(new YamlScalarNode(key),out var node)?node:null;
    private static string S(YamlMappingNode map,string key) => N(map,key) is YamlScalarNode scalar ? scalar.Value ?? "" : "";
}
