namespace GerenciadorAplicativos;

// Consultative fields refer to the same selected DXGI adapter as Monitor.
// Static PnP data is refreshed separately on the existing GPU worker, not on UI navigation.
internal static class HomeGpuMetadata
{
    private static readonly TimeSpan InventoryInterval=TimeSpan.FromSeconds(60);
    private static readonly TimeSpan InventoryLifetime=TimeSpan.FromSeconds(90);
    static string[] Topology(DxgiGpuSnapshot? snapshot)=>snapshot is {State:HardwareDiscoveryState.Complete}
        ?snapshot.Adapters.Where(a=>!a.IsSoftware).Select(a=>$"{a.LuidHigh:X8}/{a.LuidLow:X8}/{a.VendorId:X8}/{a.DeviceId:X8}/{a.SubSystemId:X8}").OrderBy(x=>x,StringComparer.Ordinal).ToArray():[];
    internal static bool NeedsInventory(HardwareSensorPortfolio previous,HardwareSensorPortfolio current,DateTimeOffset now)
    {
        var topology=Topology(current.DxgiAdapters);
        if(topology.Length==0)return false;
        var age=now-previous.DeviceInventory.CapturedAtUtc;
        return !topology.SequenceEqual(Topology(previous.DxgiAdapters))||age<TimeSpan.Zero||age>=InventoryInterval;
    }
    static bool SamePci(DxgiGpuIdentity a,DxgiGpuIdentity b)=>
        a.VendorId==b.VendorId&&a.DeviceId==b.DeviceId&&a.SubSystemId==b.SubSystemId;
    static bool PciMatches(NvidiaGpuSensorSample sample,DxgiGpuIdentity adapter)=>
        sample.PciIdentity is { } pci&&pci.Vendor==adapter.VendorId&&pci.Device==adapter.DeviceId&&pci.Subsystem==adapter.SubSystemId;
    internal static Dictionary<string,HomeField> Project(HardwareSensorPortfolio snapshot,WddmGpuKey? selected,
        DateTimeOffset now,HomeField unavailable)
    {
        var fields=new Dictionary<string,HomeField>{["Model1"]=unavailable};
        for(int i=0;i<5;i++)fields["Metric1_"+i]=unavailable;
        void Set(int slot,string? value){if(!string.IsNullOrWhiteSpace(value))fields["Metric1_"+slot]=HomeField.Value(value);}
        if(snapshot.DxgiAdapters is not {State:HardwareDiscoveryState.Complete} dxgi||
           !GfResourceMonitorAdapter.IsFresh(dxgi.CapturedAtUtc,now))return fields;
        // Without selected measured GPU only one hardware DXGI identity may label the card.
        var hardware=dxgi.Adapters.Where(a=>!a.IsSoftware).ToArray();
        var matches=hardware.Where(a=>selected is not { } key||a.LuidHigh==key.LuidHigh&&a.LuidLow==key.LuidLow).Take(2).ToArray();
        if(matches is not [var adapter])return fields;
        // Reject a duplicated LUID even if one member is a software adapter.
        if(dxgi.Adapters.Count(a=>a.LuidHigh==adapter.LuidHigh&&a.LuidLow==adapter.LuidLow)!=1)return fields;
        if(!string.IsNullOrWhiteSpace(adapter.Name))fields["Model1"]=HomeField.Value(adapter.Name);
        ulong? capacity=adapter.DedicatedVideoMemory>0?adapter.DedicatedVideoMemory:null;
        string? memory=capacity is ulong bytes?$"{bytes/1073741824d:0.##} GiB":null;
        Set(0,memory);
        // PCI correlation is stricter than a model name, index, or ambiguous LUID.
        if(selected is {Physical:>0}||hardware.Count(a=>SamePci(a,adapter))!=1)return fields;
        var age=now-snapshot.DeviceInventory.CapturedAtUtc;
        if(snapshot.DeviceInventory.State!=HardwareDiscoveryState.Complete||age<TimeSpan.Zero||age>InventoryLifetime||
           DxgiGpuIdentityProvider.MatchUniquePnp(adapter,snapshot.DeviceInventory.Devices) is not { } instance)return fields;
        var devices=snapshot.DeviceInventory.Devices.Where(d=>d.Kind==HardwareDeviceKind.Graphics&&
            string.Equals(d.InstanceId,instance,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if(devices is not [var pnp])return fields;
        NvidiaGpuSensorSample? nvml=null;
        var nvidia=snapshot.NvidiaGpus;
        if(nvidia.ProviderAvailable&&nvidia.Limitation is null&&nvidia.Devices.All(d=>d.PciIdentity is not null)&&GfResourceMonitorAdapter.IsFresh(nvidia.CapturedAtUtc,now))
        {
            var candidates=nvidia.Devices.Where(d=>PciMatches(d,adapter)).Take(2).ToArray();
            if(candidates is [var unique])nvml=unique;
        }
        if(nvml is not null)
        {
            capacity??=nvml.DedicatedMemoryBytes is >0?nvml.DedicatedMemoryBytes:null;
            if(capacity is ulong total)
            {
                memory=$"{total/1073741824d:0.##} GiB";
                if(GpuMetadataPolicy.V269GpuMemoryType(nvml,total) is { } type)memory+=" "+type+" (catálogo)";
                Set(0,memory);
            }
        }
        Set(1,nvml?.CurrentPcieLink??pnp.ReportedPcieLink);
        Set(2,GpuMetadataPolicy.V269BarEvidence(adapter,nvml));
        Set(3,pnp.InstalledDriverVersion is { } installed?installed+" (Windows)":
            nvml is not null&&nvidia.NvidiaDriverVersion is { } version?version+" (NVML)":null);
        Set(4,nvml?.ReportedArchitecture is { } architecture?architecture+" (NVML)":null);
        return fields;
    }
}
