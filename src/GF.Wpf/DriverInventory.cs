using System.Diagnostics;
using Wmi = System.Management;

namespace GerenciadorAplicativos;

internal sealed record DriverInventoryEntry(string DeviceId, string DeviceName, string Provider,
    string Version, string InfName, bool? Signed, bool? Present)
{
    internal DriverDeviceMetadata? DeviceMetadata { get; init; }
    internal DriverBindingEvidence? DeviceBinding { get; init; }
    internal DriverBindingStatus BindingStatus =>
        DeviceBinding?.Compare(InfName, Version) ?? DriverBindingStatus.Unavailable;
    internal DriverStoreEvidence? PackageEvidence { get; init; }
    internal IReadOnlyList<string> HardwareIds { get; init; } = [];
    internal IReadOnlyList<string> CompatibleIds { get; init; } = [];
    internal IReadOnlyList<DriverWindowsEvent> WindowsEvents { get; init; } = [];
    // Codigo informado pelo PnP do Windows, não diagnóstico independente de hardware.
    internal int? PnpProblemCode { get; init; }
    // DeviceClass relatado por Win32_PnPSignedDriver, não inferido do hardware.
    internal string ReportedDriverClass { get; init; } = "";
    internal string ReportedPnpClass { get; init; } = "";
    internal bool HasGameInputUsage { get; init; }
    internal bool WithoutSignedDriverAssociation { get; init; }
    internal bool HasPnpProblem => PnpProblemCode is > 0;
    internal string PnpStatusLabel => PnpProblemCode switch
    {
        0 => "Sem código de problema PnP informado (não garante saúde)",
        22 => "Dispositivo desativado (PnP 22)",
        28 => "Driver não instalado (PnP 28)",
        > 0 => $"Problema relatado pelo Windows (PnP {PnpProblemCode})",
        _ => "Estado PnP não informado"
    };
    internal string SignatureLabel => Signed switch { true => "Sim (Windows)", false => "Não (Windows)", _ => "Indeterminado" };
    internal string PresenceLabel => Present switch { true => "Presente", false => "Não presente", _ => "Indeterminado" };
}
internal sealed record DriverInventoryResult(IReadOnlyList<DriverInventoryEntry> Items, bool Partial, string Status)
{
    internal DriverStoreAuditResult? Store { get; init; }
    internal DriverPublishedAuditResult? PublishedPackages { get; init; }
    internal DriverWindowsHistoryResult? WindowsHistory { get; init; }
    internal int PnpEntities { get; init; }
    internal int SignedRows { get; init; }
    internal int HistoryExcludedPrinterAliases { get; init; }
    internal IReadOnlyList<string> OtherPnpTargetIds { get; init; } = [];
}

// Somente SELECT. Nao enumera todo o Driver Store nem autoriza exclusoes.
// IsSigned e um relato WMI, nao uma nova verificacao criptografica do pacote.
internal static class DriverInventory
{
    internal static bool ValidHardwareId(string? id) => id is { Length: > 2 and <= 4000 } &&
        id == id.Trim() && id.Contains('\\') && !id.Any(char.IsControl) &&
        !id.Contains('*') && !id.Contains('?');

    // Microsoft documents generic (*...) and class-specific PnP identifiers.
    // Treat them conservatively as literal compatibility/collision evidence,
    // never promote them to the primary HardwareId accepted by the pilot.
    internal static bool ValidCompatibleId(string? id)
    {
        if(ValidHardwareId(id))return true;
        if(id is not {Length:>2 and <=4000}||id!=id.Trim()||
           id.Any(c=>char.IsControl(c)||c=='?'))return false;
        int star=id.IndexOf('*');
        if(star>=0)
            return (star==0||id[star-1]=='\\')&&star<id.Length-1&&
                id.IndexOf('*',star+1)<0&&id[(star+1)..].All(c=>char.IsAsciiLetterOrDigit(c)||c is '_' or '-' or '&' or '.');
        return !id.Contains('\\')&&id.All(c=>char.IsAsciiLetterOrDigit(c)||c is '_' or '-' or '&' or ':' or '.' or '+' or '{' or '}' or '#');
    }

    internal static string[]? ReadCompatibleIds(object? raw)
    {
        if(raw is null or DBNull)return [];
        if(raw is not Array {Rank:1} values||values.Length>64)return null;
        if(values.Cast<object?>().Any(value=>value is not (string or null)||
            value is string id&&!ValidCompatibleId(id)))return null;
        return values.Cast<object?>().OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal sealed record PnpIdentityEvidence(string[] HardwareIds,string[] CompatibleIds,bool HasGameInputUsage);
    internal static PnpIdentityEvidence? ReadPnpIdentity(object? rawHardware,object? rawCompatible)
    {
        var hardware=ReadCompatibleIds(rawHardware);var compatible=ReadCompatibleIds(rawCompatible);
        if(hardware is null||compatible is null)return null;
        var primary=hardware.Where(ValidHardwareId).ToArray();
        var possible=hardware.Where(id=>!ValidHardwareId(id)).Concat(compatible)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(possible.Length>64)return null;
        return new(primary,possible,ReadGameInputUsage(rawHardware)||ReadGameInputUsage(rawCompatible));
    }

    // Esses descritores HID classificam a função da coleção. Permanecem
    // separados dos identificadores usados para selecionar uma oferta WUA.
    internal static bool ReadGameInputUsage(object? raw) =>
        raw is Array { Rank: 1 } values && values.OfType<string>().Any(id =>
            id.Equals("HID_DEVICE_SYSTEM_GAME", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("HID_DEVICE_UP:0001_U:0004", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("HID_DEVICE_UP:0001_U:0005", StringComparison.OrdinalIgnoreCase));

    internal static bool HasExclusiveHardwareId(DriverInventoryResult inventory, string id)
    {
        if(inventory.Partial||!ValidHardwareId(id))return false;
        var comparer = StringComparer.OrdinalIgnoreCase;
        if (inventory.OtherPnpTargetIds.Contains(id, comparer)) return false;
        var targets = inventory.Items.Where(d => d.Present != false &&
            (d.HardwareIds.Contains(id, comparer) || d.CompatibleIds.Contains(id, comparer)))
            .Take(2).ToArray();
        return targets.Length == 1 && targets[0].Present == true &&
            targets[0].HardwareIds.Contains(id, comparer);
    }
    internal static IReadOnlyList<DriverInventoryEntry> Correlate(IEnumerable<DriverInventoryEntry> drivers,
        IReadOnlyDictionary<string, bool?> presence,
        IReadOnlyDictionary<string, string>? deviceNames = null,
        IReadOnlyDictionary<string, string>? pnpClasses = null,
        IReadOnlyDictionary<string, bool>? gameInputs = null)
    {
        var indexed = presence.GroupBy(x => x.Key.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Value).Distinct().Count() == 1
                ? g.First().Value : null, StringComparer.OrdinalIgnoreCase);
        var names = deviceNames is null ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(deviceNames, StringComparer.OrdinalIgnoreCase);
        return drivers.Select(d => d with
            {
                DeviceId = d.DeviceId.Trim(),
                Present = indexed.GetValueOrDefault(d.DeviceId.Trim()),
                ReportedPnpClass = pnpClasses?.GetValueOrDefault(d.DeviceId.Trim()) ?? d.ReportedPnpClass,
                HasGameInputUsage = gameInputs?.GetValueOrDefault(d.DeviceId.Trim()) ?? d.HasGameInputUsage,
                // DeviceName pode ser vazio na associação do driver. O nome
                // PnP só é aproveitado quando pertence ao MESMO ID de dispositivo.
                DeviceName = string.IsNullOrWhiteSpace(d.DeviceName)
                    ? names.GetValueOrDefault(d.DeviceId.Trim(), "") : d.DeviceName,
                HardwareIds = d.HardwareIds.Distinct(StringComparer.OrdinalIgnoreCase)
                    .Order(StringComparer.OrdinalIgnoreCase).ToArray(),
                CompatibleIds = d.CompatibleIds.Distinct(StringComparer.OrdinalIgnoreCase)
                    .Order(StringComparer.OrdinalIgnoreCase).ToArray()
            })
            // G1.19: preservar inclusive as linhas WMI identicas. Deduplicar
            // antes do guard global esconderia uma instancia ambigua de
            // INF/WUA e permitiria uma falsa comparacao historica.
            .OrderBy(d => d.DeviceName, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    // Inclui também dispositivos com problema PnP que não tenham linha em
    // Win32_PnPSignedDriver. Um dispositivo sem linha não é driver obsoleto
    // nem candidato a instalação: é apenas evidência que merece investigação.
    internal static DriverInventoryEntry[] IncludeUnboundProblemDevices(
        IEnumerable<DriverInventoryEntry> signedDrivers,
        IReadOnlyDictionary<string, int?> problemCodes,
        IReadOnlyDictionary<string, string> deviceNames,
        IReadOnlyDictionary<string, string[]> hardwareIds,
        IReadOnlyDictionary<string, string[]>? compatibleIds = null)
    {
        var rows = signedDrivers.Select(d => d with
        {
            PnpProblemCode = problemCodes.GetValueOrDefault(d.DeviceId.Trim())
        }).ToList();
        var withDriver = rows.Select(d => d.DeviceId.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in problemCodes.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
        {
            string id = pair.Key.Trim();
            if (id.Length == 0 || pair.Value is not > 0 || withDriver.Contains(id))
                continue;
            rows.Add(new DriverInventoryEntry(id, deviceNames.GetValueOrDefault(id, ""),
                "", "", "", null, null)
            {
                HardwareIds = hardwareIds.GetValueOrDefault(id) ?? [],
                CompatibleIds = compatibleIds?.GetValueOrDefault(id) ?? [],
                PnpProblemCode = pair.Value,
                WithoutSignedDriverAssociation = true
            });
            withDriver.Add(id);
        }
        return rows.ToArray();
    }

    // Usar Description apenas quando Name vier vazio e somente no MESMO ID PnP.
    // Nao inferir hardware, compatibilidade, fabricante ou versao.
    internal static string ReportedDeviceName(string? name, string? description)
    {
        string primary = name?.Trim() ?? "";
        string secondary = description?.Trim() ?? "";
        // A Description pertence à mesma instância PnP: quando o Name for
        // somente genérico, preferir a descrição específica relatada.
        if (DriverHardwareCatalog.IsGenericName(primary) &&
            DriverHardwareCatalog.ReadableReportedName(secondary))
            return secondary;
        return primary.Length > 0 ? primary : secondary;
    }

    internal static string NormalizeDriverClass(string? value)
    {
        var text = value?.Trim() ?? "";
        return text.Length is > 0 and <= 64 &&
            text.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')
            ? text : "";
    }

    // Duplicatas de um DeviceId com classes PnP conflitantes nunca escolhem
    // a ultima linha. Na captura real a divergencia marca leitura parcial.
    internal static bool RecordDriverClass(IDictionary<string, string> values,
        ISet<string> conflicted, string deviceId, string? reportedClass)
    {
        if (conflicted.Contains(deviceId)) return false;
        string value = NormalizeDriverClass(reportedClass);
        if (values.TryGetValue(deviceId, out var previous) &&
            !string.Equals(previous, value, StringComparison.OrdinalIgnoreCase))
        {
            values[deviceId] = "";
            conflicted.Add(deviceId);
            return false;
        }
        values[deviceId] = value;
        return true;
    }

    // Scope strictly limited to the read-only PnP history. No heuristic
    // classification modifies inventory, review, update, backup or removal.
    internal static bool IsUnboundPrinterAliasCandidate(DriverInventoryEntry row) =>
        row.DeviceId is { Length: > 2 and <= 256 } id && id == id.Trim() &&
        !id.Any(c => char.IsControl(c) || c == '\\' || c == '/' || c == '*' || c == '?' || c == ',') &&
        !row.WithoutSignedDriverAssociation && row.Signed == true && row.Present is null &&
        row.PnpProblemCode is null && string.IsNullOrWhiteSpace(row.DeviceName) &&
        string.IsNullOrWhiteSpace(row.Provider) && string.IsNullOrWhiteSpace(row.InfName) &&
        string.IsNullOrWhiteSpace(row.ReportedDriverClass) && string.IsNullOrWhiteSpace(row.ReportedPnpClass) &&
        row.HardwareIds.Count == 0 && row.CompatibleIds.Count == 0;

    internal static IReadOnlyList<DriverInventoryEntry> ExcludeProvenPrinterAliases(
        IReadOnlyList<DriverInventoryEntry> rows, IReadOnlyList<string> spoolerNames,
        IReadOnlyList<string> queueNames, out int excluded)
    {
        excluded = 0;
        // Retain all ambiguous identities; the unchanged v1 validator will
        // refuse publication. Do not hide duplicate raw signed rows.
        if (rows.Any(r => r.DeviceId is null || r.DeviceId.Any(char.IsControl)) ||
            rows.Select(r => r.DeviceId.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != rows.Count)
            return rows;
        var retained = new List<DriverInventoryEntry>(rows.Count);
        foreach (var row in rows)
        {
            bool confirmed = IsUnboundPrinterAliasCandidate(row) &&
                spoolerNames.Count(name => string.Equals(name,row.DeviceId,StringComparison.OrdinalIgnoreCase)) == 1 &&
                queueNames.Count(name => string.Equals(name,row.DeviceId,StringComparison.OrdinalIgnoreCase)) == 1;
            if (confirmed) excluded++; else retained.Add(row);
        }
        return retained;
    }

    internal static DriverInventoryResult Capture(CancellationToken token) => Capture(token, null);
    internal static DriverInventoryResult CaptureForHistory(CancellationToken token) => Capture(token, null, true);
    // The chipset card only reports PCI SMBus and ISA bridges. Never use this
    // scoped inventory for updates, removal, history, or exclusive-ID proof.
    internal static DriverInventoryResult CaptureForChipset(CancellationToken token) => Capture(token, null, false, true);

    internal static DriverInventoryResult Capture(CancellationToken token,
        Action<DriverStoreAudit.AuditPhase,bool,long>? observe) => Capture(token, observe, false);

    // Additional overlap only for a read-only visual inventory on a sufficiently
    // provisioned PC. Keep maintenance, history, chipset and modest systems serial.
    internal static DriverInventoryResult CaptureDisplaySnapshot(CancellationToken token,
        Action<DriverStoreAudit.AuditPhase,bool,long>? observe)
    {
        bool overlap=false;
        if(OperatingSystem.IsWindows()&&Environment.ProcessorCount>=12)
            try{overlap=ShouldOverlapDisplaySigned(Environment.ProcessorCount,MemoryRamReader.Capture());}
            catch(Exception ex) when(ex is not OutOfMemoryException){/* conservative serial fallback */}
        return Capture(token,observe,false,false,overlap);
    }
    internal static bool ShouldOverlapDisplaySigned(int processors,MemoryRamSample? memory)=>
        processors>=12&&memory is {TotalBytes:>=16UL*1024*1024*1024,AvailableBytes:>=4UL*1024*1024*1024}&&
        memory.AvailableBytes<=memory.TotalBytes&&memory.UsedPercent<=80;
    private const string FullSignedQuery="SELECT DeviceID, DeviceName, DriverProviderName, DriverVersion, InfName, IsSigned, DeviceClass FROM Win32_PnPSignedDriver";
    private sealed record RawSignedDriver(string Id,string Name,string Provider,string Version,string Inf,bool? Signed,string Class);
    private sealed record SignedRead(RawSignedDriver[] Rows,bool Partial);
    private static SignedRead ReadSignedSnapshot(CancellationToken token,Stopwatch clock,
        Action<DriverStoreAudit.AuditPhase,bool,long>? observe)
    {
        return DriverStoreAudit.RunPhase(DriverStoreAudit.AuditPhase.WmiSigned,token,observe,()=>
        {
            // Independent managed WMI scope on the extra STA; never share RCW/row
            // objects, dictionaries, stage or partial flags with the PnP reader.
            var scope=new Wmi.ManagementScope(@"\\.\root\cimv2");
            scope.Connect();if(!scope.IsConnected)throw new InvalidOperationException("WMI indisponível");
            var rows=new List<RawSignedDriver>();bool partial=false;int count=0;
            var remaining=TimeSpan.FromSeconds(18)-clock.Elapsed;
            if(remaining<=TimeSpan.Zero)return new SignedRead([],true);
            using var searcher=new Wmi.ManagementObjectSearcher(scope,new Wmi.ObjectQuery(FullSignedQuery),
                new Wmi.EnumerationOptions{ReturnImmediately=true,Rewindable=false,BlockSize=32,Timeout=remaining});
            using var result=searcher.Get();
            foreach(Wmi.ManagementObject row in result)
            {
                using(row)
                {
                    if(++count>4000||clock.Elapsed>TimeSpan.FromSeconds(18)){partial=true;break;}
                    token.ThrowIfCancellationRequested();
                    object? Get(string name)
                    {
                        token.ThrowIfCancellationRequested();
                        try{return row.GetPropertyValue(name);}
                        catch(Exception ex) when(ex is not OperationCanceledException){partial=true;return null;}
                    }
                    string Text(string key)=>Convert.ToString(Get(key))??"";
                    string id=Text("DeviceID").Trim();
                    if(id.Length==0){partial=true;continue;}
                    string driverClass=Text("DeviceClass");
                    rows.Add(new(id,Text("DeviceName"),Text("DriverProviderName"),
                        Text("DriverVersion"),Text("InfName"),Get("IsSigned") is bool b?b:null,driverClass));
                }
                token.ThrowIfCancellationRequested();
                if(clock.Elapsed>=TimeSpan.FromSeconds(18)){partial=true;break;}
            }
            return new SignedRead(rows.ToArray(),partial);
        });
    }
    private static DriverInventoryResult Capture(CancellationToken token,
        Action<DriverStoreAudit.AuditPhase,bool,long>? observe, bool historyOnly, bool chipsetOnly=false,bool overlapSigned=false)
    {
        var rows = new List<DriverInventoryEntry>();
        var driverClasses = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var classConflicts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pnpClasses = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var pnpClassConflicts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var gameInputs = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var presence = new Dictionary<string, bool?>(StringComparer.OrdinalIgnoreCase);
        var deviceNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var hardwareIds = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        var compatibleIds = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        var conflictingIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var problemCodes = new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase);
        var conflictedCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool partial = false;
        string stage = "conectar";
        Wmi.ManagementScope? services = null;
        var clock = Stopwatch.StartNew();
        Task<SignedRead>? signedWorker=null;
        try
        {
            bool connected = DriverStoreAudit.RunPhase(DriverStoreAudit.AuditPhase.WmiConnect, token, observe, () =>
            {
                // Same local WMI namespace and WQL; the managed enumerator supports
                // forward-only semisynchronous batches without retaining COM rows.
                services = new Wmi.ManagementScope(@"\\.\root\cimv2");
                services.Connect();
                return services.IsConnected;
            });
            if (!connected) return new([], true, "WMI indisponível");
            if(overlapSigned&&!historyOnly&&!chipsetOnly)
                try{signedWorker=StaWorker.Run(()=>ReadSignedSnapshot(token,clock,observe));}
                catch(Exception ex) when(ex is not OutOfMemoryException){/* serial fallback */}
            void Query(DriverStoreAudit.AuditPhase phase, string sql, Action<Func<string, object?>> consume)
            {
                DriverStoreAudit.RunPhase(phase, token, observe, () =>
                {
                    int count = 0;
                    stage = "executar consulta";
                    token.ThrowIfCancellationRequested();
                    var remaining = TimeSpan.FromSeconds(18) - clock.Elapsed;
                    if (remaining <= TimeSpan.Zero) { partial = true; return count; }
                    using var searcher = new Wmi.ManagementObjectSearcher(services!, new Wmi.ObjectQuery(sql),
                        new Wmi.EnumerationOptions
                        {
                            ReturnImmediately = true, Rewindable = false,
                            BlockSize = 32, Timeout = remaining
                        });
                    using var result = searcher.Get();
                    stage = "enumerar consulta";
                    foreach (Wmi.ManagementObject row in result)
                    {
                        using (row)
                        {
                            if (++count > 4000 || clock.Elapsed > TimeSpan.FromSeconds(18)) { partial = true; break; }
                            token.ThrowIfCancellationRequested();
                            object? Get(string name)
                            {
                                token.ThrowIfCancellationRequested();
                                try { return row.GetPropertyValue(name); }
                                catch (Exception ex) when (ex is not OperationCanceledException)
                                { partial = true; return null; }
                            }
                            consume(Get);
                        }
                        // Do not fetch the next row/batch when the global deadline
                        // or cancellation has expired during the current row.
                        token.ThrowIfCancellationRequested();
                        if (clock.Elapsed >= TimeSpan.FromSeconds(18)) { partial = true; break; }
                    }
                    return count;
                });
            }
            Query(DriverStoreAudit.AuditPhase.WmiPnp, "SELECT PNPDeviceID, PNPClass, Name, Description, Present, HardwareID, CompatibleID, ConfigManagerErrorCode FROM Win32_PnPEntity", get =>
            {
                string id = (Convert.ToString(get("PNPDeviceID")) ?? "").Trim();
                if (id.Length > 0)
                {
                    bool? reported = get("Present") is bool b ? b : null;
                    if (presence.TryGetValue(id, out var previous) && previous != reported)
                    { presence[id] = null; partial = true; }
                    else presence[id] = reported;
                    string name = ReportedDeviceName(
                        Convert.ToString(get("Name")), Convert.ToString(get("Description")));
                    if (name.Length > 0) deviceNames[id] = name;
                    if (!RecordDriverClass(pnpClasses, pnpClassConflicts, id, Convert.ToString(get("PNPClass"))))
                        partial = true;
                    object? rawHardware = get("HardwareID");
                    object? rawCompatible = get("CompatibleID");
                    var identity=ReadPnpIdentity(rawHardware,rawCompatible);
                    bool gameInput=identity?.HasGameInputUsage??false;
                    string[] ids=identity?.HardwareIds??[];
                    string[] compatible=identity?.CompatibleIds??[];
                    if (conflictingIds.Contains(id) || identity is null ||
                        (hardwareIds.TryGetValue(id, out var oldIds) &&
                            (!oldIds.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(ids) ||
                             !compatibleIds[id].ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(compatible) ||
                             gameInputs[id] != gameInput)))
                    {
                        hardwareIds[id] = [];
                        compatibleIds[id] = [];
                        gameInputs[id] = false;
                        conflictingIds.Add(id);
                        partial = true;
                    }
                    else
                    {
                        hardwareIds[id] = ids;
                        compatibleIds[id] = compatible;
                        gameInputs[id] = gameInput;
                    }
                    object? rawCode = get("ConfigManagerErrorCode");
                    int? code = rawCode switch
                    {
                        int value when value is >= 0 and <= 9999 => value,
                        uint value when value <= 9999 => (int)value,
                        _ => null
                    };
                    if (rawCode is not null && code is null) partial = true;
                    // Duplicatas conflitantes nunca sao resolvidas pela ultima linha.
                    if (!conflictedCodes.Contains(id))
                    {
                        if (problemCodes.TryGetValue(id, out var previousCode) && previousCode != code)
                        {
                            problemCodes[id] = null;
                            conflictedCodes.Add(id);
                            partial = true;
                        }
                        else problemCodes[id] = code;
                    }
                }
                else partial=true; // an unidentified PnP row cannot prove complete collision coverage.
            });
            // All PnP observations, collisions, unavailable fields and unassociated
            // target IDs are still collected. A non-PCI instance with a chipset
            // class identifier may need its original signed row; fall back rather
            // than hide that ambiguous evidence. Missing signed IDs remain in
            // the filter and cannot silently turn into success.
            bool scoped = chipsetOnly && !partial && !presence.Keys.Any(id =>
                !id.StartsWith(@"PCI\VEN_",StringComparison.OrdinalIgnoreCase) &&
                (hardwareIds.GetValueOrDefault(id)??[]).Concat(compatibleIds.GetValueOrDefault(id)??[])
                    .Any(ChipsetPnpDiagnostic.IsScopedIdentifier));
            string query = scoped ? FullSignedQuery + @" WHERE DeviceID LIKE '%PCI\\VEN[_]%' OR DeviceID IS NULL OR DeviceID = ''" : FullSignedQuery;
            void AddSigned(RawSignedDriver raw)
            {
                string id=raw.Id;
                if(id.Length==0){partial=true;return;}
                if(!RecordDriverClass(driverClasses,classConflicts,id,raw.Class))partial=true;
                rows.Add(new(id,raw.Name,raw.Provider,raw.Version,raw.Inf,raw.Signed,null)
                {
                    HardwareIds=hardwareIds.GetValueOrDefault(id)??[],
                    CompatibleIds=compatibleIds.GetValueOrDefault(id)??[]
                });
            }
            bool consumed=false;
            if(signedWorker is not null)
            {
                SignedRead? read=null;
                try{read=signedWorker.GetAwaiter().GetResult();}
                catch(OperationCanceledException){throw;}
                catch(Exception ex) when(ex is not OutOfMemoryException){/* original query remains authoritative */}
                token.ThrowIfCancellationRequested();
                if(read is {Partial:false})
                {
                    foreach(var raw in read.Rows){token.ThrowIfCancellationRequested();AddSigned(raw);}
                    consumed=true;
                }
            }
            if(!consumed)Query(DriverStoreAudit.AuditPhase.WmiSigned, query, get =>
            {
                string Text(string key) => Convert.ToString(get(key)) ?? "";
                string id = Text("DeviceID").Trim();
                if (id.Length == 0) { partial = true; return; }
                if (!RecordDriverClass(driverClasses, classConflicts, id, Text("DeviceClass")))
                    partial = true;
                rows.Add(new(id, Text("DeviceName"), Text("DriverProviderName"), Text("DriverVersion"),
                    Text("InfName"), get("IsSigned") is bool b ? b : null, null)
                    {
                        HardwareIds = hardwareIds.GetValueOrDefault(id) ?? [],
                        CompatibleIds = compatibleIds.GetValueOrDefault(id) ?? []
                    });
            });
            // A divergência de classe só pode ser descoberta ao fim da leitura.
            rows = rows.Select(d => d with
                { ReportedDriverClass = driverClasses.GetValueOrDefault(d.DeviceId, "") }).ToList();
            var items = Correlate(IncludeUnboundProblemDevices(rows, problemCodes, deviceNames,
                hardwareIds, compatibleIds), presence, deviceNames, pnpClasses, gameInputs);
            int excludedPrinterAliases = 0;
            if (historyOnly && !partial && rows.Any(row => IsUnboundPrinterAliasCandidate(row)))
            {
                // Win32_PnPSignedDriver can include a print-driver alias, not a PnP
                // instance, with no INF/provider/class (observed on Windows 11).
                // Query the spooler only for this explicit history operation.
                var printerDriverNames = new List<string>();
                var queueNames = presence.Where(p => p.Value == true && ValidHardwareId(p.Key) &&
                    string.Equals(pnpClasses.GetValueOrDefault(p.Key), "PRINTQUEUE", StringComparison.OrdinalIgnoreCase))
                    .Select(p => deviceNames.GetValueOrDefault(p.Key, "")).ToArray();
                Query(DriverStoreAudit.AuditPhase.WmiSigned,
                    "SELECT Name, Version, SupportedPlatform, InfName FROM Win32_PrinterDriver", get =>
                    {
                        var name = Convert.ToString(get("Name")) ?? "";
                        var version = Convert.ToString(get("Version")) ?? "";
                        var platform = Convert.ToString(get("SupportedPlatform")) ?? "";
                        var inf = Convert.ToString(get("InfName")) ?? "";
                        if (name.Length is < 1 or > 4000 || !uint.TryParse(version,out _) ||
                            string.IsNullOrWhiteSpace(platform) || platform.Any(char.IsControl) ||
                            !string.IsNullOrWhiteSpace(inf)) return;
                        string suffix = "," + version + "," + platform;
                        if (name.EndsWith(suffix,StringComparison.OrdinalIgnoreCase) && name.Length > suffix.Length)
                            printerDriverNames.Add(name[..^suffix.Length]);
                    });
                if (!partial && rows.Count == items.Count(row => !row.WithoutSignedDriverAssociation))
                    items = ExcludeProvenPrinterAliases(items,printerDriverNames,queueNames,out excludedPrinterAliases);
            }
            var represented = items.Select(item => item.DeviceId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var otherTargetIds = presence.Where(p => p.Value != false && !represented.Contains(p.Key))
                .SelectMany(p => (hardwareIds.GetValueOrDefault(p.Key) ?? [])
                    .Concat(compatibleIds.GetValueOrDefault(p.Key) ?? []))
                .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
            return new(items, partial, partial ? "Consulta parcial" : "Consulta concluída")
            {
                PnpEntities = presence.Count,
                SignedRows = rows.Count - excludedPrinterAliases,
                HistoryExcludedPrinterAliases = excludedPrinterAliases,
                OtherPnpTargetIds = otherTargetIds
            };
        }
        catch (Exception ex)
        {
            return new(Correlate(
                IncludeUnboundProblemDevices(rows, problemCodes, deviceNames, hardwareIds, compatibleIds),
                presence, deviceNames, pnpClasses, gameInputs), true, $"Consulta parcial ou indisponível: {stage}; {ex.GetType().Name}; 0x{ex.HResult:X8}")
                { PnpEntities = presence.Count, SignedRows = rows.Count };
        }
        finally
        {
            // Every exit, including cancellation and failure, waits for the
            // worker's query disposal. No scanner outlives the visual request.
            if(signedWorker is not null)
                try{signedWorker.GetAwaiter().GetResult();}catch{/* prior result/exception authoritative */}
        }

    }
}
