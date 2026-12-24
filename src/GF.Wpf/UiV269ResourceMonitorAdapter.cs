namespace GerenciadorAplicativos;

// Adaptador puro: somente dados já coletados, sem timer ou GPU implícita.
internal static class GfResourceMonitorAdapter
{
    internal static bool IsFresh(DateTimeOffset measured, DateTimeOffset now) =>
        measured <= now.AddSeconds(5) && measured >= now.AddSeconds(-10);

    internal static NvidiaGpuSensorSample? MatchNvml(HardwareSensorPortfolio portfolio,WddmGpuKey key,DateTimeOffset now)
    {
        if(key.Physical!=0||portfolio.DxgiAdapters is not {State:HardwareDiscoveryState.Complete} dxgi||
           !IsFresh(dxgi.CapturedAtUtc,now)||portfolio.NvidiaGpus is not {ProviderAvailable:true,Limitation:null} nvml||
           !IsFresh(nvml.CapturedAtUtc,now)||nvml.Devices.Any(x=>x.PciIdentity is null))return null;
        var adapters=dxgi.Adapters.Where(a=>a.LuidHigh==key.LuidHigh&&a.LuidLow==key.LuidLow).ToArray();
        if(adapters is not [var a]||a.IsSoftware||a.VendorId!=0x10de||
           dxgi.Adapters.Count(x=>!x.IsSoftware&&x.VendorId==a.VendorId&&x.DeviceId==a.DeviceId&&x.SubSystemId==a.SubSystemId)!=1)return null;
        if(portfolio.D3dKmtGpuSensors?.Adapters.Count(x=>x.Key.LuidHigh==key.LuidHigh&&x.Key.LuidLow==key.LuidLow)>1)return null;
        var matches=nvml.Devices.Where(x=>x.PciIdentity is {} p&&p.Vendor==a.VendorId&&p.Device==a.DeviceId&&p.Subsystem==a.SubSystemId).ToArray();
        return matches is [var sample]?sample:null;
    }
    private static double? Read(MonitorReading<double> reading) =>
        reading.Availability == MonitorAvailability.Available && reading.Value is double v && double.IsFinite(v) ? v : null;

    internal static GfResourceMonitorSnapshot FromCounters(LiveHardwareSample sample)
    {
        ArgumentNullException.ThrowIfNull(sample);
        DateTimeOffset? ramAt = sample.Memory is { } m && m.At.Kind == DateTimeKind.Utc ? new DateTimeOffset(m.At) : null;
        double? ram = sample.Memory is { TotalBytes: > 0 } memory && memory.AvailableBytes <= memory.TotalBytes &&
            ramAt is DateTimeOffset at && IsFresh(at, sample.CapturedAtUtc)
            ? (memory.TotalBytes - memory.AvailableBytes) * 100d / memory.TotalBytes : null;
        return new(sample.CapturedAtUtc, Read(sample.CpuUsagePercent), null, ram, null,
            Read(sample.Sensors.CpuTemperatureC), null, MetricTimes:
                new(sample.CapturedAtUtc, null, ramAt, null, sample.Sensors.PhysicalCapturedAtUtc??sample.CapturedAtUtc, null));
    }

    internal static GfResourceMonitorSnapshot FromPortfolio(HardwareSensorPortfolio portfolio, WddmGpuKey? selected) =>
        FromPortfolio(portfolio, selected, portfolio.CapturedAtUtc);

    // A entrega possui relógio próprio. O portfólio pode conter inventário
    // estático e fontes atualizadas em cadências distintas (2 s / 8 s).
    internal static GfResourceMonitorSnapshot FromPortfolio(HardwareSensorPortfolio portfolio, WddmGpuKey? selected,
        DateTimeOffset deliveredAt)
    {
        ArgumentNullException.ThrowIfNull(portfolio);
        var result = FromCounters(portfolio.WindowsCounters) with { CapturedAtUtc = deliveredAt };
        result = GfMonitorMetricTimes.FreshAt(result, deliveredAt);
        if (selected is not WddmGpuKey key || portfolio.DxgiAdapters is not { } dxgi ||
            dxgi.State != HardwareDiscoveryState.Complete || !IsFresh(dxgi.CapturedAtUtc, deliveredAt)) return result;
        var identities = dxgi.Adapters.Where(x => x.LuidHigh == key.LuidHigh && x.LuidLow == key.LuidLow).ToArray();
        if (identities.Length != 1 || identities[0].IsSoftware) return result;
        // Temperatura não depende do sucesso do contador WDDM, mas depende
        // da identidade DXGI e da chave física D3DKMT inequívocas.
        var thermal = portfolio.D3dKmtGpuSensors;
        var temperatures = thermal?.Adapters.Where(x => x.Key == key).ToArray();
        bool thermalFresh = thermal is not null && IsFresh(thermal.CapturedAtUtc, deliveredAt);
        double? temperature = thermalFresh && temperatures is { Length: 1 } ? Read(temperatures[0].TemperatureC) : null;
        var nvml=MatchNvml(portfolio,key,deliveredAt);
        bool temperatureFromNvml=temperature is null&&nvml is not null&&GfMeterScale.Valid(Read(nvml.TemperatureC),GfMeterKind.Temperature);
        if(temperatureFromNvml)temperature=Read(nvml!.TemperatureC);
        var wddm = portfolio.WindowsGpuCounters;
        var counters = wddm?.Adapters.Where(x => x.Key.LuidHigh == key.LuidHigh && x.Key.LuidLow == key.LuidLow).ToArray();
        var gpu = wddm is not null && IsFresh(wddm.CapturedAtUtc, deliveredAt) &&
            counters is { Length: 1 } && counters[0].Key == key ? counters[0] : null;
        var physical = thermal?.Adapters.Where(x => x.Key.LuidHigh == key.LuidHigh && x.Key.LuidLow == key.LuidLow).ToArray();
        double? vram = gpu is not null && key.Physical == 0 && physical is not { Length: > 1 } &&
            gpu.DedicatedUsedBytes.Availability == MonitorAvailability.Available &&
            gpu.DedicatedUsedBytes.Value is ulong used && identities[0].DedicatedVideoMemory > 0 &&
            used <= identities[0].DedicatedVideoMemory ? used * 100d / identities[0].DedicatedVideoMemory : null;
        bool vramFromNvml=vram is null&&nvml?.VramUsedBytes is {Availability:MonitorAvailability.Available,Value:ulong nvUsed}&&
            nvml.DedicatedMemoryBytes is ulong nvTotal&&nvTotal>0&&nvUsed<=nvTotal;
        if(vramFromNvml)vram=nvml!.VramUsedBytes.Value!.Value*100d/nvml.DedicatedMemoryBytes!.Value;
        double? usage=gpu is null?null:Read(gpu.BusiestEnginePercent);
        bool usageFromNvml=usage is null&&nvml is not null&&GfMeterScale.Valid(Read(nvml.UsagePercent),GfMeterKind.Usage);
        if(usageFromNvml)usage=Read(nvml!.UsagePercent);
        return GfMonitorMetricTimes.FreshAt(result with
        {
            GpuPercent = usage,
            VramPercent = vram, GpuTemperature = temperature, GpuIdentity = key.ToString(),
            GpuDisplayName = dxgi.Adapters.Count(adapter => !adapter.IsSoftware) > 1 ? identities[0].Name : null,
            MetricTimes = result.MetricTimes! with
            {
                Gpu = usageFromNvml?portfolio.NvidiaGpus.CapturedAtUtc:wddm?.CapturedAtUtc,
                Vram = vramFromNvml?portfolio.NvidiaGpus.CapturedAtUtc:wddm?.CapturedAtUtc,
                GpuTemperature = temperatureFromNvml?portfolio.NvidiaGpus.CapturedAtUtc:thermal?.CapturedAtUtc, GpuIdentity = dxgi.CapturedAtUtc
            }
        }, deliveredAt);
    }
}
