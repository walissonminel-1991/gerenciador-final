namespace GerenciadorAplicativos;

// Read-only bridge to the original fixed official-source and identity catalog.
// No URLs, tags, arguments or scripts received from a provider acquire execution authority.
internal static class PortableAppOfficial
{
    internal sealed record Evidence(UpdateMatch Match,ProviderScan Scan);
    internal static InstalledApp Project(PortableApp app)=>new(app.Name,app.Version,app.Publisher,
        EligibleForUpdates:!app.Restricted&&!app.Hidden,
        Scope:app.InventoryId.StartsWith("LocalMachine|",StringComparison.Ordinal)?"machine":
            app.InventoryId.StartsWith("CurrentUser|",StringComparison.Ordinal)?"user":"unknown",
        InstallType:app.RegisteredMsi?"msi":"unknown",
        InventoryId:app.InventoryId,InstallLocation:app.InstallLocation);

    internal static async Task<Evidence?> QueryAsync(PortableApp selected,PortableAppActions.ScanResult inventory,
        CancellationToken token,OfficialReleaseSources? provided=null)
    {
        if(!inventory.Complete||PortableAppActions.Resolve(inventory,selected.InventoryId)!=selected||
            selected.Restricted||selected.Hidden)return null;
        var apps=inventory.Items.Select(Project).ToArray();
        int i=Array.FindIndex(apps,a=>a.InventoryId.Equals(selected.InventoryId,StringComparison.OrdinalIgnoreCase));
        if(i<0)return null;
        using var owned=provided is null?new OfficialReleaseSources():null;
        var source=provided??owned!;
        var scan=await source.QueryAsync([apps[i]],token,forceRefresh:true);
        token.ThrowIfCancellationRequested();
        return new(MultiSourceMatcher.Merge(apps,null,scan.Findings)[i],scan);
    }

    internal static bool HasFreshPublishedUpdate(Evidence? evidence,DateTimeOffset now)
    {
        if(evidence is not {Match:{State:MatchState.Candidate,HasSourceConflict:false,RequiresReview:false,IsStale:false} match} ||
           match.Observations.Count==0||evidence.Scan.Diagnostics.Count==0||evidence.Scan.Diagnostics.Any(d=>d.Status!="ok"||d.UsedMemoryCache))return false;
        return match.Observations.Any(o=>o.ObservedAt!=default&&o.ObservedAt<=now&&now-o.ObservedAt<=TimeSpan.FromMinutes(2)&&Matching.CompareVersions(match.Installed.Version,o.Version) is <0);
    }

    // The existing 7-Zip launcher uses an immutable reviewed recipe. Published
    // version metadata is an additional gate, not a replacement for its hash,
    // executable/registry identity, local folder lease or launch gate.
    internal static bool MatchesSevenZip(Evidence? evidence,Version target,DateTimeOffset now)
    {
        if(evidence is not { Match: {State:MatchState.Candidate,HasSourceConflict:false,RequiresReview:false,IsStale:false} match }
            ||evidence.Scan.Diagnostics is not [{Provider:"sevenzip",Status:"ok",UsedMemoryCache:false}]
            ||match.Observations is not [{CanonicalId:"sevenzip",SourceId:"sevenzip",Provider:"GitHub oficial",
                Channel:"stable",EvidenceKind:"vendor-release"} observation]
            ||observation.ObservedAt==default||observation.ObservedAt>now||
            now-observation.ObservedAt>TimeSpan.FromMinutes(2))return false;
        return Matching.CompareVersions(observation.Version,target.ToString())==0;
    }
    internal static async Task<bool> IsCurrentSevenZipAsync(PortableApp selected,PortableAppActions.ScanResult snapshot,
        CancellationToken token)
        =>MatchesSevenZip(await QueryAsync(selected,snapshot,token),PortableSevenZipPolicy.Target,DateTimeOffset.UtcNow);
}
