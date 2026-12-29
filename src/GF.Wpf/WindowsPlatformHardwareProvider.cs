using Wmi = System.Management;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace GerenciadorAplicativos;

// Inventário consultivo por componente SMBIOS/WMI e uso por instância lógica
// de CPU. Um ID WMI não é um sensor térmico de CPU, DIMM, chipset ou VRM.
internal sealed record WmiCpuSocketRaw(
    string? DeviceId, string? Name, object? NumberOfCores,
    object? NumberOfLogicalProcessors, object? CurrentClockSpeed,
    object? Architecture = null, object? L3CacheSize = null,
    object? VirtualizationFirmwareEnabled = null, string? SocketDesignation = null);
internal sealed record WmiRamModuleRaw(
    string? BankLabel, string? DeviceLocator, object? Capacity,
    object? ConfiguredClockSpeed, object? SMBIOSMemoryType,
    object? ConfiguredVoltage = null,
    object? MinVoltage = null, object? MaxVoltage = null,
    string? Manufacturer = null, string? PartNumber = null);
internal sealed record WmiMotherboardRaw(
    string? Tag, string? Manufacturer, string? Product, string? Version);
internal sealed record WmiLogicalCpuRaw(string? Name, object? PercentProcessorTime);

internal sealed record WindowsCpuSocket(
    string DeviceId, string? ReportedName,
    uint? PhysicalCores, uint? LogicalProcessors,
    MonitorReading<double> ReportedCurrentMhz)
{
    internal string? ReportedArchitecture { get; init; }
    internal uint? ReportedL3KiB { get; init; }
    internal bool? FirmwareVirtualizationEnabled { get; init; }
    internal string? ReportedSocketDesignation { get; init; }
}
internal sealed record WindowsRamModule(
    string BankLabel, string DeviceLocator,
    MonitorReading<ulong> CapacityBytes,
    MonitorReading<double> ConfiguredMhz, uint? SmbiosMemoryType)
{
    internal string? ReportedManufacturer { get; init; }
    internal string? ReportedPartNumber { get; init; }
    // SMBIOS configurado, NÃO leitura elétrica instantânea nem sensor VRM.
    internal MonitorReading<double> ConfiguredMilliVolts { get; init; } =
        MonitorReading<double>.Unavailable("Windows WMI Win32_PhysicalMemory.ConfiguredVoltage");
    internal MonitorReading<double> MinMilliVolts { get; init; } =
        MonitorReading<double>.Unavailable("Windows WMI Win32_PhysicalMemory.MinVoltage");
    internal MonitorReading<double> MaxMilliVolts { get; init; } =
        MonitorReading<double>.Unavailable("Windows WMI Win32_PhysicalMemory.MaxVoltage");
}
internal sealed record WindowsMotherboard(
    string Tag, string? Manufacturer, string? Product, string? Version);
internal sealed record WindowsLogicalCpuLoad(
    string CounterInstance, MonitorReading<double> UsagePercent);

internal sealed record WindowsPlatformHardwareSnapshot(
    DateTimeOffset CapturedAtUtc,
    HardwareDiscoveryState CpuSocketsState,
    IReadOnlyList<WindowsCpuSocket> CpuSockets,
    HardwareDiscoveryState RamModulesState,
    IReadOnlyList<WindowsRamModule> RamModules,
    HardwareDiscoveryState MotherboardsState,
    IReadOnlyList<WindowsMotherboard> Motherboards,
    HardwareDiscoveryState LogicalCpuState,
    IReadOnlyList<WindowsLogicalCpuLoad> LogicalCpuInstances)
{
    internal string? ReportedBiosVersion { get; init; }
    internal int? IntelNominalBaseMhz { get; init; }
    internal int? IntelReportedMaximumMhz { get; init; }
    internal int? ReportedPopulatedMemoryChannels { get; init; }
    internal bool CpuTopologyComplete { get; init; }
    internal bool RamTopologyComplete { get; init; }
    internal bool MotherboardTopologyComplete { get; init; }
    internal uint? ReportedConfiguredMemoryMtps { get; init; }
    internal RamCasReading? ActiveCas { get; init; }
    internal int MeasuredLogicalCpuInstances => LogicalCpuInstances.Count(x =>
        x.UsagePercent.Availability == MonitorAvailability.Available &&
        x.UsagePercent.Value.HasValue);
}

internal sealed record RamCasReading(int? A,int? B,string Detail);

internal static class WindowsPlatformHardwareProvider
{
    private const string Source = "Windows WMI root\\cimv2";
    private const int MaxRowsPerClass = 512;
    private const int MaxRamModules = 128;
    private const int MaxCpuSockets = 64;
    private const int MaxMotherboards = 16;

    internal static ulong? UInt(object? raw)
    {
        if (raw is null or DBNull or bool or float or double or decimal) return null;
        if (raw is string s)
            return ulong.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture,
                out ulong n) && n != ulong.MaxValue ? n : null;
        if (raw is not (byte or ushort or uint or ulong or short or int or long))
            return null;
        try
        {
            ulong n = Convert.ToUInt64(raw, CultureInfo.InvariantCulture);
            return n == ulong.MaxValue ? null : n;
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        { return null; }
    }

    internal static string? Identity(string? value)
    {
        string? clean = value?.Trim();
        if (string.IsNullOrEmpty(clean) || clean.Length > 256 ||
            clean.Any(char.IsControl) ||
            clean.Equals("unknown", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("not specified", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("to be filled by o.e.m.", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("default string", StringComparison.OrdinalIgnoreCase))
            return null;
        return clean;
    }

    private static HardwareDiscoveryState Section(bool querySucceeded, bool partial, int count)
    {
        if (!querySucceeded || count == 0) return HardwareDiscoveryState.Unavailable;
        return partial ? HardwareDiscoveryState.Partial : HardwareDiscoveryState.Complete;
    }

    internal static WindowsPlatformHardwareSnapshot Join(
        IEnumerable<WmiCpuSocketRaw> sockets,
        IEnumerable<WmiRamModuleRaw> memory,
        IEnumerable<WmiMotherboardRaw> boards,
        IEnumerable<WmiLogicalCpuRaw> logical,
        bool socketsOk = true, bool memoryOk = true, bool boardsOk = true,
        bool logicalOk = true, bool sourcePartial = false,
        string? reportedBiosVersion = null, bool cpuSourcePartial = false,
        bool ramSourcePartial = false, bool boardSourcePartial = false, bool logicalSourcePartial = false)
    {
        var cpus = sockets.Take(MaxRowsPerClass + 1).ToArray();
        var rams = memory.Take(MaxRowsPerClass + 1).ToArray();
        var baseboards = boards.Take(MaxRowsPerClass + 1).ToArray();
        var loads = logical.Take(MaxRowsPerClass + 1).ToArray();

        bool cpuPartial = sourcePartial || cpuSourcePartial || cpus.Length > MaxCpuSockets;
        bool memoryPartial = sourcePartial || ramSourcePartial || rams.Length > MaxRamModules;
        bool boardPartial = sourcePartial || boardSourcePartial || baseboards.Length > MaxMotherboards;
        bool loadPartial = sourcePartial || logicalSourcePartial || loads.Length > MaxRowsPerClass;

        var cpuIdentities = cpus.Take(MaxCpuSockets)
            .Select(x => (Row: x, Id: Identity(x.DeviceId)))
            .ToArray();
        var cpuDuplicates = cpuIdentities.Where(x => x.Id is not null)
            .GroupBy(x => x.Id!, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (cpuDuplicates.Count != 0) cpuPartial = true;
        var cpuResult = new List<WindowsCpuSocket>();
        foreach (var (raw, id) in cpuIdentities)
        {
            if (id is null || cpuDuplicates.Contains(id))
            { cpuPartial = true; continue; }
            ulong? cores = UInt(raw.NumberOfCores);
            ulong? logicalCount = UInt(raw.NumberOfLogicalProcessors);
            ulong? mhz = UInt(raw.CurrentClockSpeed);
            if (cores is null or 0 or > 4096 ||
                logicalCount is null or 0 or > 8192 ||
                mhz is null or 0 or > 20_000)
                cpuPartial = true;
            cpuResult.Add(new(id, Identity(raw.Name),
                cores is > 0 and <= 4096 ? (uint)cores.Value : null,
                logicalCount is > 0 and <= 8192 ? (uint)logicalCount.Value : null,
                mhz is >= 100 and <= 20_000
                    ? MonitorReading<double>.Available(mhz.Value, Source + " Win32_Processor.CurrentClockSpeed (reportado)")
                    : MonitorReading<double>.Unavailable(Source + " Win32_Processor.CurrentClockSpeed"))
            {
                // Win32_Processor.Architecture identifica ISA, não microarquitetura.
                ReportedArchitecture = UInt(raw.Architecture) switch
                { 0 => "x86", 1 => "MIPS", 2 => "Alpha", 3 => "PowerPC",
                  5 => "ARM", 6 => "IA64", 9 => "x64", 12 => "ARM64", _ => null },
                ReportedL3KiB = UInt(raw.L3CacheSize) is > 0 and <= 16_777_216
                    ? (uint)UInt(raw.L3CacheSize)!.Value : null,
                FirmwareVirtualizationEnabled = raw.VirtualizationFirmwareEnabled is bool enabled
                    ? enabled : null,
                ReportedSocketDesignation = Identity(raw.SocketDesignation)
            });
        }

        var ramIdentities = rams.Take(MaxRamModules)
            .Select(x => (Row: x, Bank: Identity(x.BankLabel),
                Slot: Identity(x.DeviceLocator))).ToArray();
        var duplicateSlots = ramIdentities
            .Where(x => x.Bank is not null || x.Slot is not null)
            .GroupBy(x => (x.Bank ?? "") + "\u001f" + (x.Slot ?? ""),
                StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (duplicateSlots.Count != 0) memoryPartial = true;
        var ramResult = new List<WindowsRamModule>();
        foreach (var (raw, bank, slot) in ramIdentities)
        {
            if ((bank is null && slot is null) ||
                duplicateSlots.Contains((bank ?? "") + "\u001f" + (slot ?? "")))
            { memoryPartial = true; continue; }
            ulong? capacity = UInt(raw.Capacity);
            ulong? mhz = UInt(raw.ConfiguredClockSpeed);
            ulong? memoryType = UInt(raw.SMBIOSMemoryType);
            ulong? millivolts = UInt(raw.ConfiguredVoltage);
            ulong? minimumMillivolts = UInt(raw.MinVoltage);
            ulong? maximumMillivolts = UInt(raw.MaxVoltage);
            // ConfiguredVoltage = 0 ou null significa "não informado"
            // segundo Win32_PhysicalMemory; não tornar o módulo inválido.
            // Valor presente mas impossível só afeta a confiabilidade da fonte.
            bool voltageProvided = raw.ConfiguredVoltage is not null &&
                raw.ConfiguredVoltage is not DBNull;
            bool voltageValid = millivolts is >= 500 and <= 5_000;
            bool minimumProvided = raw.MinVoltage is not null and not DBNull;
            bool maximumProvided = raw.MaxVoltage is not null and not DBNull;
            bool minimumValid = minimumMillivolts is >= 500 and <= 5_000;
            bool maximumValid = maximumMillivolts is >= 500 and <= 5_000;
            // Um intervalo mínimo > máximo é contraditório. Não se presume
            // que a tensão configurada precise ficar dentro dele (ex.: XMP).
            bool contradictoryBounds = minimumValid && maximumValid &&
                minimumMillivolts!.Value > maximumMillivolts!.Value;
            if (capacity is null or < 16_777_216 or > 4_398_046_511_104 ||
                mhz is null or < 100 or > 20_000 ||
                (voltageProvided && millivolts != 0 && !voltageValid) ||
                (minimumProvided && minimumMillivolts != 0 && !minimumValid) ||
                (maximumProvided && maximumMillivolts != 0 && !maximumValid) ||
                contradictoryBounds)
                memoryPartial = true;
            ramResult.Add(new(bank ?? "", slot ?? "",
                capacity is >= 16_777_216 and <= 4_398_046_511_104
                    ? MonitorReading<ulong>.Available(capacity.Value, Source + " Win32_PhysicalMemory.Capacity")
                    : MonitorReading<ulong>.Unavailable(Source + " Win32_PhysicalMemory.Capacity"),
                mhz is >= 100 and <= 20_000
                    ? MonitorReading<double>.Available(mhz.Value, Source + " Win32_PhysicalMemory.ConfiguredClockSpeed")
                    : MonitorReading<double>.Unavailable(Source + " Win32_PhysicalMemory.ConfiguredClockSpeed"),
                memoryType is > 0 and <= ushort.MaxValue
                    ? (uint)memoryType.Value : null)
            {
                ReportedManufacturer = Identity(raw.Manufacturer),
                ReportedPartNumber = Identity(raw.PartNumber),
                ConfiguredMilliVolts = voltageValid
                    ? MonitorReading<double>.Available(millivolts!.Value,
                        Source + " Win32_PhysicalMemory.ConfiguredVoltage (mV SMBIOS reportados, não medidos)")
                    : MonitorReading<double>.Unavailable(
                        Source + " Win32_PhysicalMemory.ConfiguredVoltage (0/nulo/fora da faixa)"),
                MinMilliVolts = minimumValid && !contradictoryBounds
                    ? MonitorReading<double>.Available(minimumMillivolts!.Value,
                        Source + " Win32_PhysicalMemory.MinVoltage (mV SMBIOS, não medidos)")
                    : MonitorReading<double>.Unavailable(
                        Source + " Win32_PhysicalMemory.MinVoltage (0/nulo/inválido)"),
                MaxMilliVolts = maximumValid && !contradictoryBounds
                    ? MonitorReading<double>.Available(maximumMillivolts!.Value,
                        Source + " Win32_PhysicalMemory.MaxVoltage (mV SMBIOS, não medidos)")
                    : MonitorReading<double>.Unavailable(
                        Source + " Win32_PhysicalMemory.MaxVoltage (0/nulo/inválido)")
            });
        }

        var boardIdentities = baseboards.Take(MaxMotherboards)
            .Select(x => (Row: x, Tag: Identity(x.Tag))).ToArray();
        var duplicateTags = boardIdentities.Where(x => x.Tag is not null)
            .GroupBy(x => x.Tag!, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (duplicateTags.Count != 0) boardPartial = true;
        var boardsResult = new List<WindowsMotherboard>();
        foreach (var (raw, tag) in boardIdentities)
        {
            if (tag is null || duplicateTags.Contains(tag))
            { boardPartial = true; continue; }
            var maker = Identity(raw.Manufacturer);
            var model = Identity(raw.Product);
            if (maker is null || model is null) boardPartial = true;
            boardsResult.Add(new(tag, maker, model, Identity(raw.Version)));
        }

        var validLoads = loads.Take(MaxRowsPerClass).Select(x =>
            (Raw: x, Name: Identity(x.Name))).ToArray();
        var duplicateInstances = validLoads
            .Where(x => x.Name is not null && IsLogicalIndex(x.Name))
            .GroupBy(x => x.Name!, StringComparer.Ordinal)
            .Where(g => g.Count() > 1).Select(g => g.Key)
            .ToHashSet(StringComparer.Ordinal);
        if (duplicateInstances.Count != 0) loadPartial = true;
        var loadResult = new List<WindowsLogicalCpuLoad>();
        foreach (var (raw, name) in validLoads)
        {
            if (name == "_Total") continue;
            if (name is null || !IsLogicalIndex(name) || duplicateInstances.Contains(name))
            { loadPartial = true; continue; }
            ulong? usage = UInt(raw.PercentProcessorTime);
            if (usage is > 100 or null) loadPartial = true;
            loadResult.Add(new(name,
                usage is <= 100
                    ? MonitorReading<double>.Available(usage.Value, Source + " Win32_PerfFormattedData_PerfOS_Processor.PercentProcessorTime (instância lógica)")
                    : MonitorReading<double>.Unavailable(Source + " Win32_PerfFormattedData_PerfOS_Processor.PercentProcessorTime")));
        }

        return new(DateTimeOffset.UtcNow,
            Section(socketsOk, cpuPartial, cpuResult.Count), cpuResult.AsReadOnly(),
            Section(memoryOk, memoryPartial, ramResult.Count), ramResult.AsReadOnly(),
            Section(boardsOk, boardPartial, boardsResult.Count), boardsResult.AsReadOnly(),
            Section(logicalOk, loadPartial, loadResult.Count), loadResult.AsReadOnly())
        {
            ReportedBiosVersion = Identity(reportedBiosVersion),
            CpuTopologyComplete = socketsOk && !sourcePartial && !cpuSourcePartial && cpus.Length is > 0 and <= MaxCpuSockets && cpuResult.Count == cpus.Length,
            RamTopologyComplete = memoryOk && !sourcePartial && !ramSourcePartial && rams.Length is > 0 and <= MaxRamModules && ramResult.Count == rams.Length,
            MotherboardTopologyComplete = boardsOk && !sourcePartial && !boardSourcePartial && baseboards.Length is > 0 and <= MaxMotherboards && boardsResult.Count == baseboards.Length
        };
    }

    private static bool IsLogicalIndex(string name) =>
        name.Length is >= 1 and <= 4 && name.All(char.IsAsciiDigit) &&
        ushort.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out ushort n) &&
        n <= 4095;

    internal static WindowsPlatformHardwareSnapshot Capture(CancellationToken token,bool includeLogicalCpuLoads=true)
    {
        if (!OperatingSystem.IsWindows())
            return Join([], [], [], [], false, false, false, false);
        var cpus = new List<WmiCpuSocketRaw>();
        var ram = new List<WmiRamModuleRaw>();
        var boards = new List<WmiMotherboardRaw>();
        var loads = new List<WmiLogicalCpuRaw>();
        try
        {
            token.ThrowIfCancellationRequested();
            var service=new Wmi.ManagementScope(@"\\.\root\cimv2");
            service.Connect();
            if(!service.IsConnected)return Join([],[],[],[],false,false,false,false);
            var clock = Stopwatch.StartNew();
            bool partial = false;

            bool Query(string sql, Action<Func<string, object?>> use)
            {
                try
                {
                    token.ThrowIfCancellationRequested();
                    var remaining=TimeSpan.FromSeconds(12)-clock.Elapsed;
                    if(remaining<=TimeSpan.Zero){partial=true;return false;}
                    using var searcher=new Wmi.ManagementObjectSearcher(service,new Wmi.ObjectQuery(sql),new Wmi.EnumerationOptions{ReturnImmediately=true,Rewindable=false,BlockSize=32,Timeout=remaining});
                    using var result=searcher.Get();int count=0;
                    foreach(Wmi.ManagementObject row in result)
                    {
                        using(row)
                        {
                            if(++count>MaxRowsPerClass||clock.Elapsed>TimeSpan.FromSeconds(12)){partial=true;break;}
                            token.ThrowIfCancellationRequested();
                            object? Get(string key)
                            {
                                token.ThrowIfCancellationRequested();
                                try{return row.GetPropertyValue(key);}
                                catch(Exception ex) when(ex is Wmi.ManagementException or COMException or InvalidComObjectException or InvalidCastException){partial=true;return null;}
                            }
                            use(Get);
                        }
                    }
                    return true;
                }
                catch(Exception ex) when(ex is Wmi.ManagementException or COMException or InvalidComObjectException or UnauthorizedAccessException or InvalidCastException){partial=true;return false;}
            }

            bool cpuOk = Query("SELECT DeviceID, Name, NumberOfCores, " +
                "NumberOfLogicalProcessors, CurrentClockSpeed, Architecture, L3CacheSize, " +
                "VirtualizationFirmwareEnabled, SocketDesignation FROM Win32_Processor",
                get => cpus.Add(new(
                    Convert.ToString(get("DeviceID"), CultureInfo.InvariantCulture),
                    Convert.ToString(get("Name"), CultureInfo.InvariantCulture),
                    get("NumberOfCores"), get("NumberOfLogicalProcessors"),
                    get("CurrentClockSpeed"), get("Architecture"), get("L3CacheSize"),
                    get("VirtualizationFirmwareEnabled"),
                    Convert.ToString(get("SocketDesignation"), CultureInfo.InvariantCulture))));
            bool cpuSourcePartial = partial; partial = false;
            bool ramOk = Query("SELECT BankLabel, DeviceLocator, Capacity, " +
                "ConfiguredClockSpeed, SMBIOSMemoryType, ConfiguredVoltage, " +
                "MinVoltage, MaxVoltage, Manufacturer, PartNumber FROM Win32_PhysicalMemory",
                get => ram.Add(new(
                    Convert.ToString(get("BankLabel"), CultureInfo.InvariantCulture),
                    Convert.ToString(get("DeviceLocator"), CultureInfo.InvariantCulture),
                    get("Capacity"), get("ConfiguredClockSpeed"), get("SMBIOSMemoryType"),
                    get("ConfiguredVoltage"), get("MinVoltage"), get("MaxVoltage"),
                    Convert.ToString(get("Manufacturer"), CultureInfo.InvariantCulture),
                    Convert.ToString(get("PartNumber"), CultureInfo.InvariantCulture))));
            bool ramSourcePartial = partial; partial = false;
            bool boardOk = Query("SELECT Tag, Manufacturer, Product, Version FROM Win32_BaseBoard",
                get => boards.Add(new(
                    Convert.ToString(get("Tag"), CultureInfo.InvariantCulture),
                    Convert.ToString(get("Manufacturer"), CultureInfo.InvariantCulture),
                    Convert.ToString(get("Product"), CultureInfo.InvariantCulture),
                    Convert.ToString(get("Version"), CultureInfo.InvariantCulture))));
            bool boardSourcePartial = partial; partial = false;
            bool loadOk = includeLogicalCpuLoads && Query("SELECT Name, PercentProcessorTime " +
                "FROM Win32_PerfFormattedData_PerfOS_Processor",
                get => loads.Add(new(
                    Convert.ToString(get("Name"), CultureInfo.InvariantCulture),
                    get("PercentProcessorTime"))));
            // Consulta adicional isolada: Win32_BIOS.SMBIOSBIOSVersion é a
            // versão reportada pelo firmware, não versão da placa-base.
            // Falha opcional não deve contaminar a cobertura já obtida.
            bool logicalSourcePartial = partial; partial = false;
            var bios = new List<string?>();
            bool biosOk = Query("SELECT SMBIOSBIOSVersion FROM Win32_BIOS",
                get => bios.Add(Identity(Convert.ToString(get("SMBIOSBIOSVersion"), CultureInfo.InvariantCulture))));
            string? biosVersion = biosOk && !partial && bios.Count == 1 ? bios[0] : null;
            var snapshot = Join(cpus, ram, boards, loads,
                cpuOk, ramOk, boardOk, loadOk, sourcePartial:false, reportedBiosVersion:biosVersion,
                cpuSourcePartial:cpuSourcePartial, ramSourcePartial:ramSourcePartial,
                boardSourcePartial:boardSourcePartial, logicalSourcePartial:logicalSourcePartial);
            if ((snapshot.CpuSocketsState == HardwareDiscoveryState.Complete || snapshot.CpuTopologyComplete) &&
                snapshot.CpuSockets.Count == 1 && snapshot.CpuSockets[0].ReportedArchitecture == "x64" &&
                V269IntelCpuidClocks.Capture() is { } clocks)
                snapshot = snapshot with { IntelNominalBaseMhz = clocks.BaseMhz,
                    IntelReportedMaximumMhz = clocks.MaximumMhz };
            token.ThrowIfCancellationRequested();
            if (snapshot.RamTopologyComplete)
            {
                var memoryInfo=V269SmbiosChannels.CaptureMemory(snapshot.RamModules.Count);
                snapshot=snapshot with { ReportedPopulatedMemoryChannels=memoryInfo.Channels, ReportedConfiguredMemoryMtps=memoryInfo.ConfiguredMtps };
            }
            return snapshot;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is Wmi.ManagementException or COMException or InvalidComObjectException or
            UnauthorizedAccessException or InvalidCastException or
            ArgumentException or System.Security.SecurityException)
        { return Join([], [], [], [], false, false, false, false); }
    }

}


// Intel SDM, CPUID leaf 16H. Base e máximo reportados em MHz.
// Somente um socket homogêneo, sem hipervisor anunciado. O máximo
// arquitetural não é automaticamente a frequência Turbo Boost.
internal sealed record V269IntelCpuidClocks(int BaseMhz, int? MaximumMhz)
{
    internal static V269IntelCpuidClocks? Parse(int eax, int ebx)
    {
        int basis = eax & 0xffff, maximum = ebx & 0xffff;
        if (basis is < 100 or > 20_000) return null;
        return new(basis, maximum >= basis && maximum <= 20_000 ? maximum : null);
    }

    internal static V269IntelCpuidClocks? Capture()
    {
        if (!System.Runtime.Intrinsics.X86.X86Base.IsSupported) return null;
        var (max, b, c, d) = System.Runtime.Intrinsics.X86.X86Base.CpuId(0, 0);
        if (max < 0x16 || b != 0x756e6547 || d != 0x49656e69 || c != 0x6c65746e)
            return null; // GenuineIntel, e folha implementada.
        var features = System.Runtime.Intrinsics.X86.X86Base.CpuId(1, 0);
        if ((unchecked((uint)features.Ecx) & 0x80000000u) != 0) return null;
        var extended = System.Runtime.Intrinsics.X86.X86Base.CpuId(7, 0);
        if ((extended.Edx & (1 << 15)) != 0) return null; // CPUs híbridas: sem inferência.
        var frequency = System.Runtime.Intrinsics.X86.X86Base.CpuId(0x16, 0);
        return Parse(frequency.Eax, frequency.Ebx);
    }
}


// SMBIOS DSP0134 §§7.17, 7.18, 7.38. Topologia descrita pelo
// firmware; não prova interleaving ativo, largura efetiva nem latência CAS.
// Não ler strings, números de série, UUIDs ou outros identificadores;
// o buffer bruto é temporário e nunca entra em relatório/persistência.
internal static class V269SmbiosChannels
{
    private const uint Rsmb = 0x52534D42;
    private const int MaximumBytes = 4 * 1024 * 1024;

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetSystemFirmwareTable(uint provider, uint table,
        [Out] byte[]? buffer, uint size);

    internal static int? Capture(int expectedModules) => CaptureMemory(expectedModules).Channels;

    internal static (int? Channels,uint? ConfiguredMtps) CaptureMemory(int expectedModules)
    {
        if (!OperatingSystem.IsWindows() || expectedModules is < 1 or > 128) return (null,null);
        byte[]? buffer = null;
        try
        {
            uint bytes = GetSystemFirmwareTable(Rsmb, 0, null, 0);
            if (bytes < 14 || bytes > MaximumBytes) return (null,null);
            buffer = new byte[(int)bytes];
            if (GetSystemFirmwareTable(Rsmb, 0, buffer, bytes) != bytes) return (null,null);
            return (Parse(buffer, expectedModules),ParseConfiguredMtps(buffer,expectedModules));
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or
            BadImageFormatException or UnauthorizedAccessException or System.Security.SecurityException)
        { return (null,null); }
        finally { if (buffer is not null) Array.Clear(buffer); }
    }

    internal static uint? ParseConfiguredMtps(ReadOnlySpan<byte> raw,int expectedModules)
    {
        if(raw.Length<14||raw.Length>MaximumBytes||(raw[1]<3||(raw[1]==3&&raw[2]==0))||expectedModules is <1 or >128)return null;
        uint declared=System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(raw.Slice(4,4));
        if(declared!=raw.Length-8||declared<6)return null;
        var table=raw[8..];var seen=new HashSet<ushort>();var arrays=new Dictionary<ushort,bool>();
        var modules=new List<(ushort Array,bool? Populated,uint? Rate)>();int offset=0,records=0;bool ended=false;
        static ushort U16(ReadOnlySpan<byte> v,int i)=>System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(v.Slice(i,2));
        static uint U32(ReadOnlySpan<byte> v,int i)=>System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(v.Slice(i,4));
        while(offset+4<=table.Length&&++records<=8192)
        {
            byte type=table[offset],length=table[offset+1];
            if(length<4||offset+length+2>table.Length)return null;
            var row=table.Slice(offset,length);ushort handle=U16(row,2);if(!seen.Add(handle))return null;
            int end=offset+length;while(end+1<table.Length&&(table[end]!=0||table[end+1]!=0))end++;
            if(end+1>=table.Length)return null;offset=end+2;
            if(type==127){if(length!=4)return null;ended=true;break;}
            if(type==16){if(length<15)return null;arrays.Add(handle,row[5]==3);}
            else if(type==17)
            {
                if(length<21)return null;ushort size=U16(row,12);
                // Defer size trust until the physical array's use is known.
                // Unknown VRAM/cache size must not poison system RAM evidence.
                bool? isInstalled=size==0?false:size is 0xffff or 0x8000||
                    size==0x7fff&&(length<32||U32(row,28)==0||(U32(row,28)&0x80000000u)!=0)?null:true;
                uint? rate=length>=34?U16(row,32):null;
                // FFFF represents >= 65535 MT/s, outside the current engine range.
                if(rate==0xffff)rate=null;
                if(rate is not (>=100 and <=20000))rate=null;
                modules.Add((U16(row,4),isInstalled,rate));
            }
        }
        if(!ended||modules.Any(m=>!arrays.ContainsKey(m.Array)))return null;
        var system=modules.Where(m=>arrays[m.Array]).ToArray();
        if(system.Any(m=>m.Populated is null))return null;
        var populated=system.Where(m=>m.Populated==true).ToArray();
        if(populated.Length!=expectedModules||populated.Any(m=>m.Rate is null))return null;
        var rates=populated.Select(m=>m.Rate).Distinct().ToArray();return rates is [var only]?only:null;
    }

    internal static int? Parse(ReadOnlySpan<byte> raw, int expectedModules)
    {
        if (raw.Length < 14 || raw.Length > MaximumBytes ||
            expectedModules is < 1 or > 128) return null;
        uint declared = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(raw.Slice(4, 4));
        if (declared != raw.Length - 8 || declared < 6) return null;
        var table = raw[8..];
        var seen = new HashSet<ushort>();
        var arrays = new Dictionary<ushort, bool>();
        var modules = new Dictionary<ushort, (ushort Array, bool? Populated)>();
        var channels = new List<ushort[]>();
        bool endMarker = false;
        static ushort U16(ReadOnlySpan<byte> value, int offset) =>
            System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(value.Slice(offset, 2));

        int offset = 0, records = 0;
        while (offset + 4 <= table.Length && ++records <= 8192)
        {
            byte type = table[offset], length = table[offset + 1];
            if (length < 4 || offset + length + 2 > table.Length) return null;
            var record = table.Slice(offset, length);
            ushort handle = U16(record, 2);
            if (!seen.Add(handle)) return null;
            int end = offset + length;
            // Strings somente delimitam registros; seu conteúdo não é usado.
            while (end + 1 < table.Length && (table[end] != 0 || table[end + 1] != 0)) end++;
            if (end + 1 >= table.Length) return null;
            offset = end + 2;
            if (type == 127)
            {
                if (length != 4) return null;
                endMarker = true; break;
            }
            if (type == 16)
            {
                if (length < 15) return null;
                arrays.Add(handle, record[5] == 3); // System Memory.
            }
            else if (type == 17)
            {
                if (length < 21) return null;
                ushort size = U16(record, 12);
                // 0 = empty; FFFF/invalid extended = unknown. Defer the
                // size verdict until the array is identified as system RAM.
                bool? isInstalled = size==0?false:size is 0xffff or 0x8000?null:true;
                if (size == 0x7fff)
                {
                    uint extended = length < 32 ? 0 : System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(record.Slice(28, 4));
                    if (extended == 0 || (extended & 0x80000000u) != 0) isInstalled=null;
                }
                modules.Add(handle, (U16(record, 4), isInstalled));
            }
            else if (type == 37)
            {
                if (length < 7) return null;
                int count = record[6];
                if (count > 82 || length < 7 + 3 * count) return null;
                var members = new ushort[count];
                int load = 0;
                for (int i = 0; i < count; i++)
                {
                    load += record[7 + 3 * i];
                    members[i] = U16(record, 8 + 3 * i);
                }
                if (load > record[5]) return null;
                channels.Add(members);
            }
        }
        if (!endMarker || channels.Count == 0 ||
            modules.Values.Any(m => !arrays.ContainsKey(m.Array))) return null;
        if(modules.Values.Any(m=>arrays[m.Array]&&m.Populated is null))return null;
        var populated = modules.Where(m => m.Value.Populated==true && arrays[m.Value.Array])
            .Select(m => m.Key).ToHashSet();
        if (populated.Count != expectedModules) return null;
        var mapped = new HashSet<ushort>();
        var allChannelMembers = new HashSet<ushort>();
        int usedChannels = 0;
        foreach (var channel in channels)
        {
            bool used = false;
            foreach (ushort handle in channel)
            {
                if (!modules.ContainsKey(handle) || !allChannelMembers.Add(handle)) return null;
                if (!populated.Contains(handle)) continue;
                mapped.Add(handle); used = true;
            }
            if (used) usedChannels++;
        }
        return mapped.SetEquals(populated) && usedChannels > 0 ? usedChannels : null;
    }
}
