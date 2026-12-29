using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GerenciadorAplicativos;

internal sealed record DriverPublishedPackage(DriverStoreEvidence Evidence, int ObservedDevices,
    bool DeviceInventoryPartial)
{
    internal bool CanMaintain => false;
    internal string AssociationLabel => ObservedDevices > 0 ? $"{ObservedDevices} dispositivos observados"
        : DeviceInventoryPartial ? "Associação desconhecida: inventário parcial; preservar"
        : "Sem dispositivo observado nesta consulta; preservar";
}
internal sealed record DriverPublishedAuditResult(IReadOnlyList<DriverPublishedPackage> Packages,
    bool Partial, bool EnumerationComplete)
{
    internal string Summary => $"INFs publicados observados nesta consulta: {Packages.Count}; " +
        $"{Packages.Count(x => x.ObservedDevices == 0)} sem dispositivo observado nesta consulta" +
        (Partial || !EnumerationComplete ? " (enumeração ou associação parcial/inconclusiva)." : ".") +
        " A contagem não comprova o total de pacotes no sistema. " +
        "Não enumera diretórios órfãos do Driver Store; ausência não demonstra desuso.";
}

// Enumeração nativa do diretório INF do Windows. Não varre pastas por nome,
// não invoca pnputil/DISM e não confunde falta de associação WMI com lixo.
internal static class DriverPublishedPackages
{
    internal static string[] Enumerate() => Enumerate(null);

    private static string[] Enumerate(Action<DriverStoreAudit.AuditPhase,bool,long>? observe)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        return EnumerateCore(
            () =>
            {
                bool ok = SetupGetInfFileListW(null, 2, null, 0, out uint required);
                return (ok, required);
            },
            buffer =>
            {
                bool ok = SetupGetInfFileListW(null, 2, buffer, (uint)buffer.Length, out uint actual);
                return (ok, actual);
            }, observe);
    }

    // A mesma sequência nativa, com observador exclusivamente consultivo.
    // Nenhum nome, caminho ou dado do inventário vai para o trace.
    internal static string[] EnumerateCore(Func<(bool Ok,uint Required)> size,
        Func<char[],(bool Ok,uint Actual)> read,
        Action<DriverStoreAudit.AuditPhase,bool,long>? observe = null)
    {
        var (sizeOk, required) = Observe(DriverStoreAudit.AuditPhase.PublishedListSize, observe, size);
        if (!sizeOk || required is < 2 or > 1_048_576)
            throw new IOException("Lista de INFs indisponível.");
        var buffer = new char[required];
        var (readOk, actual) = Observe(DriverStoreAudit.AuditPhase.PublishedListRead, observe, () => read(buffer));
        if (!readOk || actual > required)
            throw new IOException("Lista de INFs mudou ou está indisponível.");
        return new string(buffer, 0, (int)actual).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    // A instrumentação não introduz cancelamentos ou prazos diferentes:
    // Capture e o RunPhase externo continuam sendo a autoridade de cancelamento.
    private static T Observe<T>(DriverStoreAudit.AuditPhase phase,
        Action<DriverStoreAudit.AuditPhase,bool,long>? observe, Func<T> work) =>
        observe is null ? work() : DriverStoreAudit.RunPhase(phase, CancellationToken.None, observe, work);

    internal static DriverPublishedAuditResult Capture(DriverInventoryResult inventory, CancellationToken token,
        Func<string[]>? enumerate = null, Func<string, DriverStoreEvidence>? resolve = null,
        int maximumPackages = 2048, TimeSpan? timeout = null,
        Action<DriverStoreAudit.AuditPhase,bool,long>? observe = null) =>
        CaptureCore(inventory, token, enumerate, resolve, maximumPackages, timeout, observe);

    // Evidence only, not a publishable device association. The full display
    // joins this independent read with the real device inventory afterwards.
    internal sealed record UnassociatedEvidence(IReadOnlyList<DriverStoreEvidence> Packages,
        bool Partial, bool EnumerationComplete);

    internal static UnassociatedEvidence CaptureIndependent(CancellationToken token,
        Func<string[]>? enumerate = null, Func<string, DriverStoreEvidence>? resolve = null,
        int maximumPackages = 2048, TimeSpan? timeout = null,
        Action<DriverStoreAudit.AuditPhase,bool,long>? observe = null)
    {
        var raw = CaptureCore(null, token, enumerate, resolve, maximumPackages, timeout, observe);
        token.ThrowIfCancellationRequested();
        return new(raw.Packages.Select(p => p.Evidence).ToArray(), raw.Partial, raw.EnumerationComplete);
    }

    internal static DriverPublishedAuditResult Associate(UnassociatedEvidence raw,
        DriverInventoryResult inventory, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        bool associationPartial = AssociationPartial(inventory);
        var associated = Associations(inventory);
        var result = raw.Packages.Select(e =>
        {
            token.ThrowIfCancellationRequested();
            return new DriverPublishedPackage(e, associated.GetValueOrDefault(e.InfName), associationPartial);
        }).ToArray();
        token.ThrowIfCancellationRequested();
        return new(result, raw.Partial || associationPartial, raw.EnumerationComplete);
    }

    private static bool AssociationPartial(DriverInventoryResult inventory) =>
        inventory.Partial || inventory.Items.Any(d => string.IsNullOrWhiteSpace(d.DeviceId));

    private static Dictionary<string,int> Associations(DriverInventoryResult inventory) =>
        inventory.Items.Where(d => !string.IsNullOrWhiteSpace(d.DeviceId) && DriverPackageLinks.IsValidInf(d.InfName))
            .GroupBy(d => d.InfName, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key,
                g => g.Select(d => d.DeviceId.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count(), StringComparer.OrdinalIgnoreCase);

    private static DriverPublishedAuditResult CaptureCore(DriverInventoryResult? inventory, CancellationToken token,
        Func<string[]>? enumerate, Func<string, DriverStoreEvidence>? resolve,
        int maximumPackages, TimeSpan? timeout, Action<DriverStoreAudit.AuditPhase,bool,long>? observe)
    {
        var clock = Stopwatch.StartNew();
        var result = new List<DriverPublishedPackage>();
        bool associationPartial = inventory is not null && AssociationPartial(inventory);
        bool partial = associationPartial;
        string[] all;
        try { token.ThrowIfCancellationRequested(); all = enumerate is null ? Enumerate(observe) : enumerate(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            System.Security.SecurityException or NotSupportedException or DllNotFoundException or EntryPointNotFoundException)
        { return new([], true, false); }
        var valid = all.Where(DriverPackageLinks.IsValidInf).Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase).ToArray();
        bool complete = all.Length <= 8192 && all.All(DriverPackageLinks.IsValidInf);
        partial |= !complete;
        var associated = inventory is null ? null : Associations(inventory);
        return Observe(DriverStoreAudit.AuditPhase.PublishedResolve, observe, ResolvePublished);

        DriverStoreEvidence ResolveOne(string inf)
        {
            DriverStoreEvidence evidence;
            try { evidence = (resolve ?? DriverStoreAudit.Resolve)(inf); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or
                System.Security.SecurityException or NotSupportedException or DllNotFoundException or EntryPointNotFoundException)
            { evidence = new(inf, DriverStoreState.Unavailable); }
            if (!evidence.InfName.Equals(inf, StringComparison.OrdinalIgnoreCase))
                evidence = new(inf, DriverStoreState.Inconsistent);
            return evidence;
        }

        void Add(string inf, DriverStoreEvidence evidence)
        {
            partial |= evidence.State != DriverStoreState.Mapped;
            result.Add(new(evidence, associated?.GetValueOrDefault(inf) ?? 0, associationPartial));
        }

        DriverPublishedAuditResult ResolvePublished()
        {
            int requested = Math.Min(valid.Length, 8192);
            int limit = Math.Min(requested, Math.Clamp(maximumPackages, 0, 4096));
            var budget = timeout ?? TimeSpan.FromSeconds(4);
            bool Expired() => clock.Elapsed >= budget;
            // Only the actual independent, read-only native mapping is parallel.
            // Keep injected test/custom providers and modest CPUs sequential.
            if (resolve is null && enumerate is null && Environment.ProcessorCount >= 4 && limit >= 32)
            {
                var prefix = ResolveOrderedPair(limit, token, Expired, i => ResolveOne(valid[i]));
                for (int i = 0; i < prefix.Length; i++) Add(valid[i], prefix[i]);
                if (prefix.Length < requested) { partial = true; complete = false; }
            }
            else
            {
                foreach (string inf in valid.Take(8192))
                {
                    token.ThrowIfCancellationRequested();
                    if (result.Count >= limit || Expired())
                    { partial = true; complete = false; break; }
                    Add(inf, ResolveOne(inf));
                }
            }
            return new(result, partial, complete);
        }
    }

    // Two workers claim monotonically increasing indices; the published result
    // is the completed contiguous prefix in original order. Never publish a
    // later result across an earlier unobserved slot or abandon a live worker.
    internal static T[] ResolveOrderedPair<T>(int count, CancellationToken token,
        Func<bool> expired, Func<int,T> resolve) where T:class
    {
        if (count is < 0 or > 4096) throw new ArgumentOutOfRangeException(nameof(count));
        token.ThrowIfCancellationRequested();
        var slots = new T[count];
        int next = -1;
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? fault = null;
        void Worker()
        {
            try
            {
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    if (Volatile.Read(ref fault) is not null || expired()) return;
                    int i = Interlocked.Increment(ref next);
                    if (i >= count) return;
                    token.ThrowIfCancellationRequested();
                    if (Volatile.Read(ref fault) is not null || expired()) return;
                    slots[i] = resolve(i) ?? throw new InvalidOperationException("Resolução ausente.");
                }
            }
            catch (Exception ex)
            {
                Interlocked.CompareExchange(ref fault, System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex), null);
            }
        }
        var second = Task.Run(Worker);
        try { Worker(); }
        finally { second.GetAwaiter().GetResult(); }
        fault?.Throw();
        token.ThrowIfCancellationRequested();
        int prefix = 0;
        while (prefix < slots.Length && slots[prefix] is not null) prefix++;
        if (prefix != slots.Length) Array.Resize(ref slots, prefix);
        return slots;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupGetInfFileListW(string? directory, uint style,
        [Out] char[]? buffer, uint capacity, out uint requiredSize);
}
