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
    // Bounded one-entry cache: only resolve after a fresh, unambiguous DXGI
    // selection. Do not repeat catalog parsing on telemetry refresh.
    static (string Name,uint Vendor,uint Device,StudioPciVisualIndex.Result Result)? visualIdentity;
    static StudioPciVisualIndex.Result VisualIdentity(DxgiGpuIdentity adapter)
    {
        string name=adapter.Name??"";
        if(visualIdentity is {} cache&&cache.Name==name&&cache.Vendor==adapter.VendorId&&cache.Device==adapter.DeviceId)return cache.Result;
        var ordinary=StudioHardwareFamilyCatalog.Resolve(1,name,adapter.VendorId);
        // A named DXGI adapter with a coherent vendor does not need a second
        // model lookup. When the name is incomplete, consult the GF PCI index.
        string? label=ordinary==StudioHardwareFamilyCatalog.Unknown?DriverHardwareCatalog.VisualPciLabel(adapter.VendorId,adapter.DeviceId):null;
        var result=StudioPciVisualIndex.ResolveGpuWithLabel(name,adapter.VendorId,label);
        visualIdentity=(name,adapter.VendorId,adapter.DeviceId,result);return result;
    }
    static bool SamePci(DxgiGpuIdentity a,DxgiGpuIdentity b)=>
        a.VendorId==b.VendorId&&a.DeviceId==b.DeviceId&&a.SubSystemId==b.SubSystemId;
    static bool PciMatches(NvidiaGpuSensorSample sample,DxgiGpuIdentity adapter)=>
        sample.PciIdentity is { } pci&&pci.Vendor==adapter.VendorId&&pci.Device==adapter.DeviceId&&pci.Subsystem==adapter.SubSystemId;
    // A failed/expired inventory is not a confirmed topology change.
    // With a fresh inventory, reject unresolved multiple adapters, duplicate
    // LUIDs or multiple physical indices behind a single logical DXGI adapter.
    internal static bool IsConfirmedSelectionAmbiguous(HardwareSensorPortfolio snapshot,WddmGpuKey? selected,DateTimeOffset now)
    {
        if(snapshot.DxgiAdapters is not {State:HardwareDiscoveryState.Complete} dxgi||
           !GfResourceMonitorAdapter.IsFresh(dxgi.CapturedAtUtc,now))return false;
        var targets=dxgi.Adapters.Where(a=>!a.IsSoftware&&
            (selected is not {} key||a.LuidHigh==key.LuidHigh&&a.LuidLow==key.LuidLow)).Take(2).ToArray();
        if(targets is not [var adapter]||
           dxgi.Adapters.Count(a=>a.LuidHigh==adapter.LuidHigh&&a.LuidLow==adapter.LuidLow)!=1)return true;
        return selected is null&&snapshot.D3dKmtGpuSensors is {} thermal&&
            GfResourceMonitorAdapter.IsFresh(thermal.CapturedAtUtc,now)&&
            thermal.Adapters.Count(a=>a.Key.LuidHigh==adapter.LuidHigh&&a.Key.LuidLow==adapter.LuidLow)>1;
    }
    internal static bool IsPhysicalCapacityAmbiguous(HardwareSensorPortfolio snapshot,WddmGpuKey? selected,DateTimeOffset now)
    {
        if(snapshot.DxgiAdapters is not {State:HardwareDiscoveryState.Complete} dxgi||
           !GfResourceMonitorAdapter.IsFresh(dxgi.CapturedAtUtc,now))return false;
        if(selected is {Physical:>0})return true;
        var adapters=dxgi.Adapters.Where(a=>!a.IsSoftware&&
            (selected is not {} key||a.LuidHigh==key.LuidHigh&&a.LuidLow==key.LuidLow)).Take(2).ToArray();
        return adapters is [var adapter]&&snapshot.D3dKmtGpuSensors is {} thermal&&
            GfResourceMonitorAdapter.IsFresh(thermal.CapturedAtUtc,now)&&
            thermal.Adapters.Count(a=>a.Key.LuidHigh==adapter.LuidHigh&&a.Key.LuidLow==adapter.LuidLow)>1;
    }
    internal static Dictionary<string,HomeField> Project(HardwareSensorPortfolio snapshot,WddmGpuKey? selected,
        DateTimeOffset now,HomeField unavailable)
    {
        var fields=new Dictionary<string,HomeField>{["Model1"]=unavailable};
        for(int i=0;i<5;i++)fields["Metric1_"+i]=unavailable;
        void Set(int slot,string? value){if(!string.IsNullOrWhiteSpace(value))fields["Metric1_"+slot]=HomeField.Value(value);}
        if(snapshot.DxgiAdapters is not {State:HardwareDiscoveryState.Complete} dxgi||
           !GfResourceMonitorAdapter.IsFresh(dxgi.CapturedAtUtc,now))return fields;
        if(IsConfirmedSelectionAmbiguous(snapshot,selected,now))return fields;
        // Without selected measured GPU only one hardware DXGI identity may label the card.
        var hardware=dxgi.Adapters.Where(a=>!a.IsSoftware).ToArray();
        var matches=hardware.Where(a=>selected is not { } key||a.LuidHigh==key.LuidHigh&&a.LuidLow==key.LuidLow).Take(2).ToArray();
        if(matches is not [var adapter])return fields;
        // Reject a duplicated LUID even if one member is a software adapter.
        if(dxgi.Adapters.Count(a=>a.LuidHigh==adapter.LuidHigh&&a.LuidLow==adapter.LuidLow)!=1)return fields;
        var visual=VisualIdentity(adapter);
        // Never replace a usable OS-reported model with a PCI description.
        // Family evidence is independent of the text and the display edition.
        fields["Model1"]=HomeField.Value(visual.Model) with { ArtworkIdentity=visual.Identity };
        if(visual.Conflict)fields["Model1"]=fields["Model1"] with { Detail=visual.Source };
        // The selected unique physical adapter may be measured even if PnP inventory
        // is delayed. NVML must prove PCI/LUID identity independently; do not pair
        // another GPU's vendor memory with this adapter's Windows counters.
        var key=new WddmGpuKey(adapter.LuidHigh,adapter.LuidLow,0);
        NvidiaGpuSensorSample? nvml=selected is {Physical:>0}?null:
            GfResourceMonitorAdapter.MatchNvml(snapshot,key,now);
        // DXGI capacity belongs to the logical adapter. It cannot be
        // labelled as the memory of a separately indexed physical device.
        bool physicalAmbiguous=IsPhysicalCapacityAmbiguous(snapshot,selected,now);
        ulong? capacity=physicalAmbiguous?null:nvml?.DedicatedMemoryBytes is >0?nvml.DedicatedMemoryBytes:
            adapter.DedicatedVideoMemory>0?adapter.DedicatedVideoMemory:null;
        if(capacity is ulong bytes)
        {
            string memory=$"{bytes/1073741824d:0.##} GiB";
            if(nvml is not null&&GpuMetadataPolicy.V269GpuMemoryType(nvml,bytes) is { } type)memory+=" "+type+" (catálogo)";
            string source=nvml?.DedicatedMemoryBytes is >0?"NVIDIA NVML: total informado pelo driver do fabricante":"Windows DXGI: DedicatedVideoMemory";
            fields["Metric1_0"]=new HomeField(memory,source);
        }
        if(selected is {Physical:>0}||hardware.Count(a=>SamePci(a,adapter))!=1)return fields;
        Set(1,nvml?.CurrentPcieLink);
        Set(2,GpuMetadataPolicy.V269BarEvidence(adapter,nvml));
        Set(3,nvml is not null&&snapshot.NvidiaGpus.NvidiaDriverVersion is { } version?version+" (NVML)":null);
        Set(4,nvml?.ReportedArchitecture is { } architecture?architecture+" (NVML)":null);
        // Windows installed version and PCIe metadata remain available only when
        // the current PnP inventory uniquely corresponds to this DXGI adapter.
        var age=now-snapshot.DeviceInventory.CapturedAtUtc;
        if(snapshot.DeviceInventory.State!=HardwareDiscoveryState.Complete||age<TimeSpan.Zero||age>InventoryLifetime||
           DxgiGpuIdentityProvider.MatchUniquePnp(adapter,snapshot.DeviceInventory.Devices) is not { } instance)return fields;
        var devices=snapshot.DeviceInventory.Devices.Where(d=>d.Kind==HardwareDeviceKind.Graphics&&
            string.Equals(d.InstanceId,instance,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if(devices is not [var pnp])return fields;
        Set(1,nvml?.CurrentPcieLink??pnp.ReportedPcieLink);
        if(pnp.InstalledDriverVersion is { } installed)Set(3,installed+" (Windows)");
        return fields;
    }
}
