using System.Diagnostics;

namespace GerenciadorAplicativos;

// These contracts can only read data. A result produced here has no authority:
// only AutomaticUpdateDiscovery can seal a production scan from the signed index.
internal interface IAutomaticCatalogSource
{
    IReadOnlyList<CatalogManifestReference> Find(ProgramEntry app, CancellationToken token);
    IReadOnlyList<CatalogManifestReference> ByProductCode(ProgramEntry app, CancellationToken token);
    IReadOnlyList<CatalogManifestReference> ByRegisteredCode(ProgramEntry app,CancellationToken token)=>[];
    IReadOnlyList<CatalogManifestReference> ByPackageFamily(ProgramEntry app, CancellationToken token);
    IReadOnlyList<CatalogManifestReference> ByPackageId(ProgramEntry app, string id, CancellationToken token);
    Task<IReadOnlyList<CatalogManifestReference>> ByMsiFamilyAsync(ProgramEntry app,CancellationToken token)=>Task.FromResult<IReadOnlyList<CatalogManifestReference>>([]);
    Task<IReadOnlyList<CatalogManifestReference>> ByInnoSelectionAsync(ProgramEntry app,CancellationToken token)=>Task.FromResult<IReadOnlyList<CatalogManifestReference>>([]);
    Task<byte[]> ManifestAsync(CatalogManifestReference reference, CancellationToken token);
}
internal sealed class SignedAutomaticCatalog(PackageCatalogIndex index) : IAutomaticCatalogSource
{
    public IReadOnlyList<CatalogManifestReference> Find(ProgramEntry app,CancellationToken token)=>index.Find(app.Name,app.Publisher,app.MsiProductCode,token);
    public IReadOnlyList<CatalogManifestReference> ByProductCode(ProgramEntry app,CancellationToken token)=>index.FindForReviewByProductCode(app.Publisher,app.MsiProductCode,token);
    public IReadOnlyList<CatalogManifestReference> ByRegisteredCode(ProgramEntry app,CancellationToken token)
    {
        string? code=RegisteredArpCode(app);
        return code is null?[]:index.FindForReviewByRegisteredCode(app.Publisher,code,token)
            .Where(r=>RegisteredAdvisoryNameMatches(app,r.Name)).ToArray();
    }
    internal static string? RegisteredArpCode(ProgramEntry app)
    {
        if(app.MsiProductCode.Length>0||app.InventoryOnly||app.HiddenFromNormalView||!app.BundleMetadataReliable||
            app.BundleProviderKey.Length>0||app.BundleParentKeyName.Length>0||
            app.InventoryId.Split('|') is not [("LocalMachine" or "CurrentUser"),("Registry32" or "Registry64"),var code]||
            code.Length is <2 or >128||Guid.TryParse(code,out _)||
            !System.Text.RegularExpressions.Regex.IsMatch(code,@"^[A-Za-z0-9][A-Za-z0-9_.+() -]{1,127}$"))return null;
        return code;
    }
    // Scope decorations on ARP names are not product editions. Accept one
    // exact version and scope only for the advisory path which has already
    // matched a unique authenticated product code and publisher. Do not change
    // strict name validation of executable plans or the displayed inventory.
    internal static bool RegisteredAdvisoryNameMatches(ProgramEntry app,string candidate)
    {
        if(RegisteredArpCode(app) is null)return false;
        if(RegisteredNameMatches(app.Name,app.Version,candidate))return true;
        var m=System.Text.RegularExpressions.Regex.Match(app.Name,
            @"^(?<base>.+?)\s+v?(?<version>\d+(?:\.\d+){1,3})\s+\((?<scope>current user|all users)\)$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        if(!m.Success||!InstallerEngineEvidence.SameVersion(m.Groups["version"].Value,app.Version))return false;
        var scope=m.Groups["scope"].Value;
        if(scope.Equals("current user",StringComparison.OrdinalIgnoreCase)&&!app.InventoryId.StartsWith("CurrentUser|",StringComparison.Ordinal))return false;
        if(scope.Equals("all users",StringComparison.OrdinalIgnoreCase)&&!app.InventoryId.StartsWith("LocalMachine|",StringComparison.Ordinal))return false;
        return InstallerEngineEvidence.SameProduct(m.Groups["base"].Value,candidate);
    }
    internal static bool RegisteredNameMatches(string name,string version,string candidate)
    {
        if(InstallerEngineEvidence.SameProduct(name,candidate))return true;
        // A release build can decorate ARP with its git revision. For
        // advisory lookup only, strip an exact revision suffix when the
        // preceding numeric version equals the declared registration version.
        var m=System.Text.RegularExpressions.Regex.Match(name,
            @"^(?<base>.+?)\s+(?<version>\d+(?:\.\d+){1,3})\s+\(git (?<commit>[0-9a-fA-F]{7,40})\)$",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        if(!m.Success||!InstallerEngineEvidence.SameVersion(m.Groups["version"].Value,version))return false;
        return InstallerEngineEvidence.SameProduct(m.Groups["base"].Value,candidate);
    }
    public async Task<IReadOnlyList<CatalogManifestReference>> ByMsiFamilyAsync(ProgramEntry app,CancellationToken token)
    {
        string scope=app.InventoryId.StartsWith("LocalMachine|",StringComparison.Ordinal)?"machine":app.InventoryId.StartsWith("CurrentUser|",StringComparison.Ordinal)?"user":"unknown";
        if(!Guid.TryParse(app.MsiProductCode,out var code)||code==Guid.Empty||
            !Guid.TryParse(app.InventoryId.Split('|').Last(),out var registered)||registered!=code||
            !UninstallCommand.TryParse(app.UninstallString,out var command)||!Guid.TryParse(command.ProductCode,out var invoked)||invoked!=code)return [];
        var installed=MsiPackageEvidence.Installed(app.MsiProductCode,scope);
        if(!Guid.TryParse(installed.ProductCode,out var actual)||actual!=code||
            !InstallerEngineEvidence.SameVersion(installed.Version,app.Version)||
            Matching.NormalizePublisher(installed.Publisher)!=Matching.NormalizePublisher(app.Publisher))return [];
        var candidates=index.FindMsiFamilyCandidates(installed.Name,installed.Publisher,token);
        var matches=new List<CatalogManifestReference>();
        foreach(var r in candidates)
        {
            var bytes=await PackageCatalogIndex.ReadManifestAsync(r,token);
            if(AutomaticPackageManifest.MatchesMsiFamily(bytes,r,installed))matches.Add(r);
        }
        return matches.Count==1?matches:[];
    }
    public async Task<IReadOnlyList<CatalogManifestReference>> ByInnoSelectionAsync(ProgramEntry app,CancellationToken token)
    {
        if(InnoSelectionState.InteriorVersionName(app.Name,app.Version) is not {} name||InnoSelectionState.Read(app) is null)return [];
        var rows=index.Find(name,app.Publisher,"",token);
        var matches=new List<CatalogManifestReference>();
        string scope=app.InventoryId.StartsWith("LocalMachine|",StringComparison.Ordinal)?"machine":"user";
        foreach(var row in rows){
            var bytes=await ManifestAsync(row,token);
            var m=AutomaticPackageManifest.Select(bytes,row,Environment.Is64BitOperatingSystem?"x64":"x86",scope,"inno")??
                AutomaticPackageManifest.Select(bytes,row,"x86",scope,"inno");
            if(m is not null&&m.Name.Equals(name,StringComparison.OrdinalIgnoreCase)&&
                Matching.NormalizePublisher(m.Publisher)==Matching.NormalizePublisher(app.Publisher)&&
                (m.ProductCode.Length==0||m.ProductCode.Equals(RegisteredArpCode(app),StringComparison.OrdinalIgnoreCase)))matches.Add(row);
        }
        return matches.Select(x=>x.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count()==1?matches:[];
    }
    public IReadOnlyList<CatalogManifestReference> ByPackageFamily(ProgramEntry app,CancellationToken token)=>index.FindForReviewByPackageFamily(app.Publisher,app.MsixPackageFamilyName,token);
    public IReadOnlyList<CatalogManifestReference> ByPackageId(ProgramEntry app,string id,CancellationToken token)=>index.FindForReviewByPackageId(app.Publisher,id,token);
    public Task<byte[]> ManifestAsync(CatalogManifestReference reference,CancellationToken token)=>PackageCatalogIndex.ReadManifestAsync(reference,token);
}
internal static class AutomaticDiscoveryPipeline
{
    internal static bool IsItemFailure(Exception ex)=>ex is IOException or InvalidDataException or UnauthorizedAccessException or
        HttpRequestException or System.Runtime.InteropServices.ExternalException or YamlDotNet.Core.YamlException or
        DllNotFoundException or EntryPointNotFoundException or ArgumentException or BadImageFormatException or
        NotSupportedException or System.Security.SecurityException;
    internal static async Task<AutomaticDiscoveryResult> RunAsync(ProgramEntry[] apps,InstalledApp[] identities,
        IAutomaticCatalogSource source,CancellationToken userToken,CancellationToken budgetToken)
    {
        if(apps.Length!=identities.Length || apps.Where((a,i)=>a.Name!=identities[i].Name ||
            a.Publisher!=identities[i].Publisher || a.Version!=identities[i].Version || a.InventoryId!=identities[i].InventoryId).Any())
            throw new ArgumentException("Identidades nao pertencem ao inventario consultado.");
        var clock=Stopwatch.StartNew();
        var findings=new List<OfficialRelease>();
        var plans=new List<(ProgramEntry,AutomaticAppInstallation,AutomaticInstaller)>();
        var counts=new Dictionary<string,int>(StringComparer.Ordinal);
        var assessments=new Dictionary<string,string>(StringComparer.Ordinal);
        string? activeBinding=null;
        void Count(string code)
        { counts[code]=counts.GetValueOrDefault(code)+1; if(activeBinding is not null)assessments[activeBinding]=code; }
        int inspected=0;bool partial=false;
        for(int i=0;i<apps.Length;i++)
        {
            activeBinding=AutomaticAppInstallation.Binding(apps[i]);
            userToken.ThrowIfCancellationRequested();
            if(budgetToken.IsCancellationRequested){Count("budget_exhausted");partial=true;break;}
            var app=apps[i];CatalogManifestReference? latest=null;int advisory=-1;
            void Advisory()
            {
                if(latest is null || advisory>=0)return;
                advisory=findings.Count;
                findings.Add(new(identities[i],latest.Version,"Catálogo Microsoft (consulta)",
                    "https://github.com/microsoft/winget-pkgs","catalog-review","",DateTimeOffset.UtcNow,
                    Channel:"stable",EvidenceKind:"catalog-version-only"));
            }
            try
            {
                bool executionContext=AutomaticAppInstallation.Eligible(app);
                if(!identities[i].EligibleForUpdates || ProtectedApplications.IsProtectedName(app.Name) ||
                    (!executionContext && app.MsixPackageFamilyName.Length==0 && EcosystemInventory.Get(app) is null))
                {Count("policy_or_inventory_only");continue;}
                if(inspected==512){Count("inventory_limit");partial=true;break;}
                inspected++;
                var rows=source.Find(app,budgetToken);bool strict=rows.Count>0;bool stableMsi=false;
                if(!strict){rows=source.ByProductCode(app,budgetToken);stableMsi=rows.Count>0;}
                bool registeredOnly=false;
                if(rows.Count==0){rows=source.ByRegisteredCode(app,budgetToken);registeredOnly=rows.Count>0;}
                if(rows.Count==0 && app.MsixPackageFamilyName.Length>0)rows=source.ByPackageFamily(app,budgetToken);
                if(rows.Count==0 && EcosystemInventory.Get(app) is {Identity.Provider:"winget",Identity.Managed:true} origin)
                {rows=source.ByPackageId(app,origin.Identity.PackageId,budgetToken);stableMsi=rows.Count>0 && app.MsiProductCode.Length>0;}
                // Catalog may retain only the newest ProductCode and expose
                // several product tracks with the same name. Use cached native
                // UpgradeCode and authenticated manifests for advisory only.
                bool msiFamilyOnly=false;
                if(rows.Count==0&&app.MsiProductCode.Length>0){rows=await source.ByMsiFamilyAsync(app,budgetToken);msiFamilyOnly=rows.Count>0;}
                bool decoratedInnoOnly=false;
                if(rows.Count==0&&app.MsiProductCode.Length==0){rows=await source.ByInnoSelectionAsync(app,budgetToken);decoratedInnoOnly=rows.Count>0;}
                latest=AutomaticUpdateDiscovery.NewestCandidate(rows,app.Version);
                if(latest is null){Count(rows.Count==0?"identity_unmatched":"no_newer_version");continue;}
                Advisory();
                if(msiFamilyOnly){Count("msi_family_requires_review");continue;}
                if(decoratedInnoOnly){Count("inno_selection_requires_review");continue;}
                
                if(!executionContext || EcosystemInventory.Ambiguous(app))
                {Count(EcosystemInventory.Ambiguous(app)?"identity_ambiguous":"consultative_only");continue;}
                AutomaticAppInstallation? installation;
                string reason;
                if(strict)installation=AutomaticAppInstallation.Read(app,out reason);
                else if(stableMsi)installation=AutomaticAppInstallation.ReadByCatalogIdentity(app,latest.Name,out reason);
                else if(registeredOnly)installation=AutomaticAppInstallation.ReadByRegisteredCode(app,latest.Name,out reason);
                else{Count("consultative_only");continue;}
                if(installation is null){Count(reason);continue;}
                if(!installation.Current(apps)){Count("installation_changed_or_shared");continue;}
                var bytes=await source.ManifestAsync(latest,budgetToken);
                var installer=AutomaticPackageManifest.SelectWithReason(bytes,latest,installation.Architecture,installation.Scope,installation.Kind,out var manifestReason);
                if(installer is null){Count(manifestReason);continue;}
                if(registeredOnly&&!installer.ProductCode.Equals(installation.RegisteredCodeIdentity,StringComparison.OrdinalIgnoreCase)){Count("registered_manifest_code_mismatch");continue;}
                if((installation.Kind=="msi"?installer.Type is not ("msi" or "wix"):installer.Type!=installation.Kind) ||
                    !InstallerEngineEvidence.SameProduct(installer.Name,installation.BinaryProduct) ||
                    Matching.NormalizePublisher(installer.Publisher)!=Matching.NormalizePublisher(installation.Publisher) ||
                    installer.ProductCode.Length>0 && installation.Kind!="msi" &&
                        !installer.ProductCode.Equals(app.InventoryId.Split('|').Last(),StringComparison.OrdinalIgnoreCase))
                {Count("manifest_not_eligible");continue;}
                // New MSI routes also require the installed cache, signer and
                // UpgradeCode-family uniqueness before a permit can be issued.
                if(installer.RequiresMsiIdentity && !installation.HasCatalogIdentity)
                {
                    installation=AutomaticAppInstallation.ReadByCatalogIdentity(app,latest.Name,out reason);
                    if(installation is null){Count(reason);continue;}
                    if(!installation.Current(apps)){Count("installation_changed_or_shared");continue;}
                }
                budgetToken.ThrowIfCancellationRequested();userToken.ThrowIfCancellationRequested();
                findings[advisory]=new(identities[i],installer.Version,"Catalogo Microsoft HTTPS","https://github.com/microsoft/winget-pkgs",
                    "automatic-manifest","",DateTimeOffset.UtcNow,installation.Architecture,"stable",installation.Scope,
                    installer.Type,EvidenceKind:"authenticated-installer-manifest");
                plans.Add((app,installation,installer));
                Count(installer.ScopeFromPayload?"msi_scope_payload_required":installation.HasCatalogIdentity?"msi_catalog_identity_plan":installer.Interactive?"supervised_plan":installation.HasRegisteredIdentity?"registered_code_signed_binary_plan":"silent_plan");
            }
            catch(OperationCanceledException)when(userToken.IsCancellationRequested){throw;}
            catch(OperationCanceledException)when(budgetToken.IsCancellationRequested)
            {Advisory();Count("budget_exhausted");partial=true;break;}
            catch(OperationCanceledException)
            {Advisory();Count("item_unavailable");partial=true;}
            catch(Exception ex)when(IsItemFailure(ex) || ex is TimeoutException)
            {Advisory();Count("item_unavailable");partial=true;}
        }
        userToken.ThrowIfCancellationRequested();
        return new(findings.AsReadOnly(),plans.AsReadOnly(),new("automatic-manifest",partial?"parcial":"ok",clock.ElapsedMilliseconds),
            new System.Collections.ObjectModel.ReadOnlyDictionary<string,int>(counts),
            new System.Collections.ObjectModel.ReadOnlyDictionary<string,string>(assessments));
    }
}
