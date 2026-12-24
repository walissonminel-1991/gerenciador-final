namespace GerenciadorAplicativos;

// Recovered original automatic discovery, invoked on explicit selected-app query only.
// The complete inventory is kept for identity collision checks. Other rows cannot
// obtain plans from this request. No scan result is attached to execution authority.
internal static class PortableAutomaticDiscovery
{
    internal sealed record Evidence(string Version,string Provider,string Assessment,string Status,
        bool SilentCandidate,DateTimeOffset ObservedAt,string PackageId="",string Sha256=""){internal string ProfileBinding {get;init;}="";}
    internal static bool IsSecuritySensitive(ProgramEntry app) =>
        app.Name.Contains("DBeaver",StringComparison.OrdinalIgnoreCase) ||
        app.Publisher.Contains("DBeaver",StringComparison.OrdinalIgnoreCase) ||
        app.Name.Contains("MariaDB",StringComparison.OrdinalIgnoreCase) ||
        app.Publisher.Contains("MariaDB",StringComparison.OrdinalIgnoreCase);
    internal static ProgramEntry? Exact(PortableApp app,UnifiedInventoryScan scan) => ExactCore(app,scan,false);
    // Advisory only: a failed unrelated game/managed-provider enumeration does not
    // erase an exact registry identity. Never use this variant to create execution authority.
    internal static ProgramEntry? ExactForAdvisory(PortableApp app,UnifiedInventoryScan scan) => ExactCore(app,scan,true);
    private static ProgramEntry? ExactCore(PortableApp app,UnifiedInventoryScan scan,bool advisory)
    {
        bool incomplete=advisory?scan.Registry.ReadFailures>0||scan.Msix.Failures>0||scan.Msix.Status!="ok":scan.Incomplete;
        if(incomplete||app.Restricted||app.Hidden||app.ReviewedMsiAlias)return null;
        var rows=scan.Items.Where(p=>p.InventoryId.Equals(app.InventoryId,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if(rows is not [var local]||local.InventoryOnly||local.HiddenFromNormalView||!local.BundleMetadataReliable||
            local.BundleProviderKey.Length!=0||local.BundleParentKeyName.Length!=0||
            local.Name!=app.Name||local.Publisher!=app.Publisher||local.Version!=app.Version||
            local.InstallLocation!=app.InstallLocation||local.UninstallString!=app.UninstallString||
            local.DisplayIcon!=app.DisplayIcon||app.RegisteredMsi!=(local.MsiProductCode.Length>0))return null;
        if(app.RegisteredMsi&&(!Guid.TryParse(local.MsiProductCode,out var code)||code==Guid.Empty||
            !Guid.TryParse(app.InventoryId.Split('|').Last(),out var key)||code!=key))return null;
        return local;
    }
    internal static InstalledApp Project(ProgramEntry entry,ProgramEntry chosen) =>
        new(entry.Name,entry.Version,entry.Publisher,
            EligibleForUpdates:ReferenceEquals(entry,chosen),
            Scope:entry.InventoryId.StartsWith("LocalMachine|",StringComparison.Ordinal)?"machine":
                entry.InventoryId.StartsWith("CurrentUser|",StringComparison.Ordinal)?"user":"unknown",
            InstallType:entry.MsiProductCode.Length>0?"msi":"unknown",
            InventoryId:entry.InventoryId,InstallLocation:entry.InstallLocation);

    internal static async Task<Evidence> QueryAsync(PortableApp app,CancellationToken token)
    {
        var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
        token.ThrowIfCancellationRequested();
        var chosen=Exact(app,scan);
        if(chosen is null)return new("","","inventory_incomplete_or_changed","blocked",false,DateTimeOffset.UtcNow);
        if(PortableAppActions.HasPending(app.InventoryId)||PortableReviewedMsi.PendingFor(app))
            return new("","","pending_operation","blocked",false,DateTimeOffset.UtcNow);
        if(ReviewedSquirrelProfiles.KnownInventory(chosen.InventoryId)&&
            await ReviewedSquirrelProfiles.Query(app,scan,chosen,token) is {} squirrelEvidence)return squirrelEvidence;
        if(ReviewedInnoProfiles.ByInventory(chosen.InventoryId) is {} profileFamily&&
            await ReviewedInnoProfiles.Query(profileFamily,app,scan,chosen,token) is {} profileEvidence)
            return profileEvidence;
        if(chosen.InventoryId==ReviewedUnsignedInstalledExe.GimpInventory)
        {
            if(ReviewedUnsignedInstalledExe.MatchRegistration(chosen)!=ReviewedUnsignedInstalledExe.Old||
                !ReviewedUnsignedInstalledExe.MatchInstalled(chosen,scan.Items))
                return new("","","reviewed_identity_unproven_or_current","ok",false,DateTimeOffset.UtcNow);
            var m=await PortableFreshExe.ReadManifestFor(PortableFreshExe.Gimp,token);
            var reread=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
            var after=Exact(app,reread);
            if(m is null||after is null||!ReviewedUnsignedInstalledExe.MatchInstalled(after,reread.Items))
                return new("","","reviewed_manifest_or_identity_unproven","ok",false,DateTimeOffset.UtcNow);
            return new(m.Version,"Catálogo Microsoft HTTPS","reviewed_pinned_unsigned_installed","ok",true,DateTimeOffset.UtcNow,m.PackageId,m.Sha256);
        }
        var all=scan.Items.ToArray();
        var result=await AutomaticUpdateDiscovery.QueryAsync(all,all.Select(p=>Project(p,chosen)).ToArray(),token);
        token.ThrowIfCancellationRequested();
        if(result.Diagnostic.Status!="ok")return new("","",result.Diagnostic.Status,result.Diagnostic.Status,false,DateTimeOffset.UtcNow);
        var fresh=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
        var local=Exact(app,fresh);
        if(local is null||!AutomaticAppInstallation.Binding(local).Equals(AutomaticAppInstallation.Binding(chosen),StringComparison.Ordinal))
            return new("","","inventory_incomplete_or_changed","blocked",false,DateTimeOffset.UtcNow);
        var observations=result.Findings.Where(f=>f.Installed.InventoryId==chosen.InventoryId).ToArray();
        var plans=result.Plans.Where(p=>ReferenceEquals(p.App,chosen)).ToArray();
        bool safe=plans is [var plan]&&!plan.Installer.Interactive&&!IsSecuritySensitive(chosen)&&
            plan.Installation.Current(fresh.Items);
        // A Microsoft-authenticated release is consultative. A silent candidate
        // is still not a validated payload or a permission to launch it.
        string reason=result.Assessments?.GetValueOrDefault(AutomaticAppInstallation.Binding(chosen))??"no_candidate";
        if(IsSecuritySensitive(chosen)&&observations.Length>0){reason="vendor_sensitive_operation";safe=false;}
        if(observations is not [var observation])return new("","",reason,"ok",false,DateTimeOffset.UtcNow);
        return new(observation.LatestVersion,observation.Provider,reason,"ok",safe,observation.ObservedAt,safe?plans[0].Installer.PackageId:"",safe?plans[0].Installer.Sha256:"");
    }
}