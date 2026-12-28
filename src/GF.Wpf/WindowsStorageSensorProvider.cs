using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Wmi = System.Management;

namespace GerenciadorAplicativos;

// Contrato de disco físico do Windows Storage Management. NÃO equivale à
// temperatura da placa-mãe nem a SMART bruto lido por porta privilegiada.
internal sealed record StorageDeviceSensors(
    string DeviceId,
    string Name,
    MonitorReading<double> TemperatureC,
    MonitorReading<double> WearPercent,
    MonitorReading<ulong> PowerOnHours)
{
    // Somente preenchido quando o vínculo REF WMI foi comprovado.
    internal StorageReliabilityCounters? Diagnostics { get; init; }
    internal string? ReportedManufacturer { get; init; }
    internal string? ReportedModel { get; init; }
}

internal sealed record StorageSensorsSnapshot(
    DateTimeOffset CapturedAtUtc,
    HardwareDiscoveryState State,
    IReadOnlyList<StorageDeviceSensors> Disks,
    string? Limitation)
{
    internal string Source { get; init; } = "Windows Storage WMI";
}

internal sealed record StorageIdentity(string DeviceId, string FriendlyName,
    string? Manufacturer = null, string? Model = null);
internal sealed record StorageReliabilityRaw(string DeviceId, object? Temperature,
    object? Wear, object? PowerOnHours)
{
    internal StorageReliabilityCounterRaw? Diagnostics { get; init; }
}

internal static class WindowsStorageSensorProvider
{
    private const string Source = "Windows Storage MSFT_StorageReliabilityCounter";
    private const int MaxRows = 256;

    internal static MonitorReading<double> Temperature(object? input)
    {
        // WMI retorna UInt8 nullable. Zero não é temperatura comprovada.
        uint? value = ParseNumber(input);
        return value is > 0 and <= 125
            ? MonitorReading<double>.Available(value.Value, Source + ".Temperature")
            : MonitorReading<double>.Unavailable(Source + ".Temperature");
    }

    internal static MonitorReading<double> Wear(object? input)
    {
        // Campo Wear mede desgaste relatado pelo disco; NÃO é saúde restante.
        // Zero pode ser valor-padrão WMI de hardware sem contador, então
        // manter inconclusivo em vez de afirmar "0% de desgaste".
        uint? value = ParseNumber(input);
        return value is > 0 and <= 100
            ? MonitorReading<double>.Available(value.Value, Source + ".Wear")
            : MonitorReading<double>.Unavailable(Source + ".Wear");
    }

    internal static MonitorReading<ulong> Hours(object? input)
    {
        uint? value = ParseNumber(input);
        return value is > 0 and <= 65_535
            ? MonitorReading<ulong>.Available(value.Value, Source + ".PowerOnHours")
            : MonitorReading<ulong>.Unavailable(Source + ".PowerOnHours");
    }

    private static uint? ParseNumber(object? input)
    {
        if (input is null or DBNull) return null;
        if (input is not (byte or ushort or uint or int or long or ulong))
            return null;
        try { return Convert.ToUInt32(input, CultureInfo.InvariantCulture); }
        catch (Exception ex) when (ex is OverflowException or FormatException or InvalidCastException)
        { return null; }
    }

    // Juntar SOMENTE pelo mesmo DeviceId. Duplicatas impedem atribuir
    // a temperatura de um disco ao outro; nenhuma heurística por nome/ordem.
    internal static StorageSensorsSnapshot Join(
        IEnumerable<StorageIdentity> physical,
        IEnumerable<StorageReliabilityRaw> reliability,
        bool sourcePartial = false)
    {
        var physicalRows = physical.Take(MaxRows + 1).ToArray();
        var sensorRows = reliability.Take(MaxRows + 1).ToArray();
        bool partial = sourcePartial || physicalRows.Length > MaxRows || sensorRows.Length > MaxRows||
            sensorRows.Any(r=>string.IsNullOrWhiteSpace(r.DeviceId));
        var groups = sensorRows.Where(x => !string.IsNullOrWhiteSpace(x.DeviceId))
            .GroupBy(x => x.DeviceId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.ToArray(), StringComparer.OrdinalIgnoreCase);
        var duplicatePhysicalIds = physicalRows
            .Where(x => !string.IsNullOrWhiteSpace(x.DeviceId))
            .GroupBy(x => x.DeviceId, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (duplicatePhysicalIds.Count > 0) partial = true;
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var devices = new List<StorageDeviceSensors>();
        foreach (var disk in physicalRows.Take(MaxRows))
        {
            if (string.IsNullOrWhiteSpace(disk.DeviceId) ||
                duplicatePhysicalIds.Contains(disk.DeviceId) || !ids.Add(disk.DeviceId))
            {
                partial = true; continue;
            }
            string name = string.IsNullOrWhiteSpace(disk.FriendlyName)
                ? "Disco físico (nome indisponível)" : disk.FriendlyName;
            if (groups.TryGetValue(disk.DeviceId, out var rows) && rows.Length == 1)
            {
                var r = rows[0];
                var diagnostics = StorageReliabilityCounterMapper.Map(
                    r.Diagnostics, out bool contradictory);
                if (contradictory) partial = true;
                devices.Add(new(disk.DeviceId, name, Temperature(r.Temperature),
                    Wear(r.Wear), Hours(r.PowerOnHours))
                {
                    Diagnostics = diagnostics,
                    ReportedManufacturer = disk.Manufacturer,
                    ReportedModel = disk.Model
                });
            }
            else
            {
                if (rows is { Length: > 1 }) partial = true;
                devices.Add(new(disk.DeviceId, name,
                    Temperature(null), Wear(null), Hours(null))
                { ReportedManufacturer = disk.Manufacturer, ReportedModel = disk.Model });
            }
        }
        if (groups.Keys.Any(id => !ids.Contains(id))) partial = true;
        return new(DateTimeOffset.UtcNow,
            partial ? HardwareDiscoveryState.Partial : HardwareDiscoveryState.Complete,
            devices.AsReadOnly(),
            partial ? "Armazenamento parcial ou identidade contraditória" : null);
    }

    // Somente leitura via COM WMI já usado por DriverInventory, mas namespace
    // independente root\Microsoft\Windows\Storage. Chamar via STA e apenas
    // sob demanda, fora do timer de 2 s e fora da thread da interface.
    internal static StorageSensorsSnapshot Capture(CancellationToken token)
    {
        var wmi=CaptureWmi(token);
        if(token.IsCancellationRequested||!OperatingSystem.IsWindows()||wmi.Disks.Any(HasAnyReading))return wmi;
        var fallback=CaptureNative(token);
        return fallback is not null&&CanUseNativeSnapshot(wmi,fallback)?fallback:wmi;
    }

    private static bool HasAnyReading(StorageDeviceSensors d)=>
        d.TemperatureC.Availability==MonitorAvailability.Available||d.WearPercent.Availability==MonitorAvailability.Available||
        d.PowerOnHours.Availability==MonitorAvailability.Available||d.Diagnostics is not null;

    // This is a replacement inventory from independently verified device handles,
    // never a join on index, model or ordering with MSFT_PhysicalDisk. Require
    // equivalent model coverage (including multiplicity) before discarding even
    // an incomplete WMI inventory. Preserve any confirmed WMI measurements.
    internal static bool CanUseNativeSnapshot(StorageSensorsSnapshot wmi,StorageSensorsSnapshot native)
    {
        if(wmi.Disks.Any(HasAnyReading)||native.Disks.Count==0||!native.Disks.Any(HasAnyReading)||
           native.Disks.Any(d=>string.IsNullOrWhiteSpace(d.ReportedModel)))return false;
        if(wmi.Disks.Count==0)return true;
        if(wmi.Disks.Count!=native.Disks.Count||wmi.Disks.Any(d=>string.IsNullOrWhiteSpace(d.ReportedModel)))return false;
        static IEnumerable<string> Models(StorageSensorsSnapshot s)=>s.Disks.Select(d=>d.ReportedModel!.Trim()).Order(StringComparer.OrdinalIgnoreCase);
        return Models(wmi).SequenceEqual(Models(native),StringComparer.OrdinalIgnoreCase);
    }

    private static StorageSensorsSnapshot CaptureWmi(CancellationToken token)
    {
        if (!OperatingSystem.IsWindows())
            return Unavailable("Storage WMI disponível apenas no Windows");

        try
        {
            token.ThrowIfCancellationRequested();
            var service=new Wmi.ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
            service.Connect();
            if(!service.IsConnected)return Unavailable("Storage WMI indisponível");

            var physical = new List<StorageReferencedPhysical>();
            var reliability = new List<StorageReferencedReliability>();
            var associations = new List<StorageAssociationReference>();
            var clock = Stopwatch.StartNew();
            bool partial=false,identityIncomplete=false;

            void Query(string sql,Action<Func<string,object?>,string?> read,bool requirePath=true)
            {
                token.ThrowIfCancellationRequested();
                var remaining=TimeSpan.FromSeconds(12)-clock.Elapsed;
                if(remaining<=TimeSpan.Zero){partial=true;identityIncomplete=true;return;}
                using var searcher=new Wmi.ManagementObjectSearcher(service,new Wmi.ObjectQuery(sql),new Wmi.EnumerationOptions{ReturnImmediately=true,Rewindable=false,BlockSize=32,Timeout=remaining});
                using var result=searcher.Get();int scanned=0;
                foreach(Wmi.ManagementObject row in result)
                using(row)
                {
                    if(++scanned>MaxRows||clock.Elapsed>TimeSpan.FromSeconds(12)){partial=true;identityIncomplete=true;break;}
                    token.ThrowIfCancellationRequested();
                    object? Get(string key)
                    {
                        token.ThrowIfCancellationRequested();
                        try{return row.GetPropertyValue(key);}
                        catch(Exception ex) when(ex is Wmi.ManagementException or COMException or InvalidComObjectException or InvalidCastException)
                        {
                            partial=true;if(key is "DeviceId" or "PhysicalDisk" or "StorageReliabilityCounter")identityIncomplete=true;
                            return null;
                        }
                    }
                    string? path=requirePath?ReadRelPath(row):null;
                    if(requirePath&&path is null){partial=true;identityIncomplete=true;}
                    read(Get,path);
                }
            }

            Query("SELECT __RELPATH, DeviceId, FriendlyName, Manufacturer, Model FROM MSFT_PhysicalDisk", (get, path) =>
            {
                string id = Convert.ToString(get("DeviceId"), CultureInfo.InvariantCulture)?.Trim() ?? "";
                if(id.Length==0){partial=true;identityIncomplete=true;return;}
                physical.Add(new(new StorageIdentity(id,
                    Convert.ToString(get("FriendlyName"), CultureInfo.InvariantCulture) ?? "",
                    Convert.ToString(get("Manufacturer"), CultureInfo.InvariantCulture),
                    Convert.ToString(get("Model"), CultureInfo.InvariantCulture)), path));
            });
            Query("SELECT __RELPATH, DeviceId, Temperature, Wear, PowerOnHours, " +
                "ReadErrorsTotal, ReadErrorsUncorrected, WriteErrorsTotal, " +
                "WriteErrorsUncorrected, ReadLatencyMax, WriteLatencyMax, " +
                "FlushLatencyMax, StartStopCycleCount, LoadUnloadCycleCount " +
                "FROM MSFT_StorageReliabilityCounter",
                (get, path) =>
            {
                string id = Convert.ToString(get("DeviceId"), CultureInfo.InvariantCulture)?.Trim() ?? "";
                if(id.Length==0){partial=true;identityIncomplete=true;return;}
                var raw = new StorageReliabilityRaw(id, get("Temperature"),
                    get("Wear"), get("PowerOnHours"))
                {
                    Diagnostics = new StorageReliabilityCounterRaw(
                        get("ReadErrorsTotal"), get("ReadErrorsUncorrected"),
                        get("WriteErrorsTotal"), get("WriteErrorsUncorrected"),
                        get("ReadLatencyMax"), get("WriteLatencyMax"),
                        get("FlushLatencyMax"), get("StartStopCycleCount"),
                        get("LoadUnloadCycleCount"))
                };
                reliability.Add(new(raw, path));
            });
            // REF é a evidência oficial de associação, mais forte que DeviceId
            // coincidente. Falha na classe de associação NÃO libera fallback.
            try
            {
                Query("SELECT PhysicalDisk, StorageReliabilityCounter FROM " +
                    "MSFT_PhysicalDiskToStorageReliabilityCounter", (get, _) =>
                {
                    associations.Add(new(
                        Convert.ToString(get("PhysicalDisk"), CultureInfo.InvariantCulture),
                        Convert.ToString(get("StorageReliabilityCounter"), CultureInfo.InvariantCulture)));
                },requirePath:false);
            }
            catch(Exception ex) when(ex is Wmi.ManagementException or COMException or InvalidComObjectException){partial=true;identityIncomplete=true;}
            return StorageAssociationLinker.Join(physical,reliability,associations,partial,identityIncomplete);
        }
        catch (OperationCanceledException) { return Unavailable("Consulta Storage cancelada"); }
        catch (Exception ex) when (ex is Wmi.ManagementException or COMException or InvalidComObjectException or UnauthorizedAccessException or
            InvalidCastException or InvalidOperationException or ArgumentException or
            System.Security.SecurityException)
        {
            return Unavailable("Provedor Storage/WMI indisponível ou acesso negado");
        }
    }

    // SDK winioctl.h: CTL_CODE(IOCTL_STORAGE_BASE, 0x0500 / 0x0420,
    // METHOD_BUFFERED, FILE_ANY_ACCESS). Only the property query and device
    // number requests below are issued. No raw sectors, writes, SMART reset,
    // vendor commands, driver, privilege elevation, or storage protocol pass-through.
    private const uint StorageQueryProperty=0x002D1400,StorageGetDeviceNumber=0x002D1080;
    private const uint StorageDeviceProtocolSpecificProperty=50,ProtocolNvme=3,NvmeLogPage=2,HealthLog=2;
    private const int ProtocolHeader=48,ProtocolDataSize=40,HealthSize=512;
    private const string NativeSource="Windows IOCTL_STORAGE_QUERY_PROPERTY / NVMe SMART-health";
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,EntryPoint="CreateFileW")]
    private static extern SafeFileHandle NativeOpen(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle handle,uint code,byte[] input,uint inputLength,[Out] byte[] output,uint outputLength,out uint returned,IntPtr overlapped);
    private static uint U32(byte[] b,int offset)=>BitConverter.ToUInt32(b,offset);
    private static void Put32(byte[] b,int offset,uint n)=>BitConverter.GetBytes(n).CopyTo(b,offset);
    internal sealed record NativeHealth(double? TemperatureC,double? WearPercent,ulong? PowerOnHours);

    // The descriptor offsets and 512-byte health log layout are from the
    // Windows SDK structures STORAGE_PROTOCOL_DATA_DESCRIPTOR and NVME_HEALTH_INFO_LOG.
    internal static NativeHealth? DecodeNativeHealth(byte[] bytes,uint returned)
    {
        if(returned<ProtocolHeader||returned>bytes.Length||U32(bytes,0)!=ProtocolHeader||U32(bytes,4)!=ProtocolHeader||
           U32(bytes,8)!=ProtocolNvme||U32(bytes,12)!=NvmeLogPage||U32(bytes,16)!=HealthLog||
           U32(bytes,24)<ProtocolDataSize||U32(bytes,28)<HealthSize)return null;
        ulong start=8UL+U32(bytes,24),length=U32(bytes,28);
        if(start+length>returned||start+HealthSize>(ulong)bytes.Length)return null;
        int p=(int)start; int temp=BitConverter.ToUInt16(bytes,p+1)-273;
        double? c=temp is >0 and <=125?temp:null;
        byte used=bytes[p+5]; ulong low=BitConverter.ToUInt64(bytes,p+128),high=BitConverter.ToUInt64(bytes,p+136);
        // Endurance used is not remaining health. A saturated 255 is not exact.
        // A blank/zero payload cannot establish support; legitimate zero values
        // require other plausible data from the validated log.
        bool credible=c.HasValue||used is >0 and <255||high==0&&low>0;
        if(!credible)return null;
        return new(c,used<255?used:null,high==0?low:null);
    }

    private static StorageSensorsSnapshot? CaptureNative(CancellationToken token)
    {
        try
        {
            // Enumerate the OS's exact disk index and DeviceID. Do not probe guessed
            // paths or use WMI name/order to attach a native sensor to a WMI disk.
            using var query=new Wmi.ManagementObjectSearcher(@"\\.\root\cimv2",
                "SELECT Index, DeviceID, Model FROM Win32_DiskDrive",
                new Wmi.EnumerationOptions{ReturnImmediately=true,Rewindable=false,BlockSize=16,Timeout=TimeSpan.FromSeconds(5)});
            using var rows=query.Get();var disks=new List<StorageDeviceSensors>();var seen=new HashSet<uint>();
            foreach(Wmi.ManagementObject row in rows)
            using(row)
            {
                token.ThrowIfCancellationRequested();
                if(disks.Count>=MaxRows||row.GetPropertyValue("Index") is not uint number||!seen.Add(number))return null;
                string path=@"\\.\PhysicalDrive"+number.ToString(CultureInfo.InvariantCulture);
                if(!string.Equals(row.GetPropertyValue("DeviceID") as string,path,StringComparison.OrdinalIgnoreCase))return null;
                string? model=(row.GetPropertyValue("Model") as string)?.Trim();
                if(string.IsNullOrWhiteSpace(model))return null;
                using var h=NativeOpen(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero);
                if(h.IsInvalid)return null;
                byte[] identity=new byte[12];
                if(!DeviceIoControl(h,StorageGetDeviceNumber,[],0,identity,12,out uint returned,IntPtr.Zero)||
                   returned!=12||U32(identity,0)!=7||U32(identity,4)!=number)return null;
                byte[] descriptor=new byte[1024];
                if(!DeviceIoControl(h,StorageQueryProperty,new byte[12],12,descriptor,(uint)descriptor.Length,out returned,IntPtr.Zero)||
                   returned<36||returned>descriptor.Length||U32(descriptor,4)>returned)return null;
                uint bus=U32(descriptor,28);
                // Do not claim a direct physical inventory for virtual disks, Storage
                // Spaces, ambiguous RAID or remote iSCSI paths. Retain WMI instead.
                if(bus is not (1 or 2 or 3 or 4 or 7 or 10 or 11 or 12 or 13 or 17 or 18 or 19))return null;
                NativeHealth? health=null;
                if(bus==17)
                {
                    token.ThrowIfCancellationRequested();
                    byte[] input=new byte[ProtocolHeader+HealthSize],output=new byte[ProtocolHeader+HealthSize];
                    Put32(input,0,StorageDeviceProtocolSpecificProperty);Put32(input,8,ProtocolNvme);
                    Put32(input,12,NvmeLogPage);Put32(input,16,HealthLog);
                    Put32(input,24,ProtocolDataSize);Put32(input,28,HealthSize);
                    // STORAGE_PROTOCOL_DATA_SUBVALUE_GET_LOG_PAGE.RetainAsynEvent=1:
                    // Reading telemetry must not acknowledge pending asynchronous events.
                    Put32(input,44,1);
                    if(DeviceIoControl(h,StorageQueryProperty,input,(uint)input.Length,output,(uint)output.Length,out returned,IntPtr.Zero))
                        health=DecodeNativeHealth(output,returned);
                }
                token.ThrowIfCancellationRequested();
                MonitorReading<T> Reading<T>(T? value,string key) where T:struct => value is T v?
                    MonitorReading<T>.Available(v,NativeSource+"."+key):MonitorReading<T>.Unavailable(NativeSource+"."+key);
                disks.Add(new("NativePhysicalDrive:"+number.ToString(CultureInfo.InvariantCulture),model,
                    Reading(health?.TemperatureC,"CompositeTemperature"),Reading(health?.WearPercent,"PercentageUsed"),
                    Reading(health?.PowerOnHours,"PowerOnHours")){ReportedModel=model});
            }
            if(disks.Count==0||!disks.Any(HasAnyReading))return null;
            // Independent source and scope: the native NVMe health log cannot
            // establish every WMI reliability counter, and other buses remain N/D.
            return new(DateTimeOffset.UtcNow,HardwareDiscoveryState.Partial,disks.AsReadOnly(),
                "Telemetria NVMe nativa; outros barramentos e contadores WMI não confirmados"){Source="Windows IOCTL / NVMe SMART-health"};
        }
        catch(Exception ex) when(ex is not OutOfMemoryException) {return null;}
    }


    private static string? ReadRelPath(Wmi.ManagementObject row)
    {
        try{string? value=row.Path?.RelativePath;return string.IsNullOrWhiteSpace(value)?null:value;}
        catch{return null;}
    }

    private static StorageSensorsSnapshot Unavailable(string reason) =>
        new(DateTimeOffset.UtcNow, HardwareDiscoveryState.Unavailable,
            [], reason);
}
