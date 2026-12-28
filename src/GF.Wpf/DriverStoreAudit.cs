using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace GerenciadorAplicativos;

internal enum DriverStoreState { Mapped, Unavailable, Inconsistent, NotConsulted }
internal enum DriverStoreStage { None, Platform, StoreLookup, PublishedLookup, Mapping, Attributes, NativeUnavailable, PathValidation, PublishedMismatch, OutsideRepository, InfInvalid, StorePathValidation, PublishedPathValidation }
internal sealed record DriverStoreEvidence(string InfName, DriverStoreState State,
    string PublishedPath = "", string StorePath = "", DriverStoreStage FailureStage = DriverStoreStage.None, int NativeError = 0)
{
    internal string Label => State switch
    {
        DriverStoreState.Mapped => "Vínculo de pacote confirmado pela API do Windows",
        DriverStoreState.Inconsistent => "Vínculo de pacote inconsistente; preservar",
        DriverStoreState.NotConsulted => "Pacote não consultado; preservar",
        _ => "Vínculo de pacote indisponível; preservar"
    };
    // Localização não demonstra compatibilidade, conteúdo, assinatura ou remoção segura.
    internal bool CanMaintain => false;
}
internal sealed record DriverStoreAuditResult(IReadOnlyList<DriverStoreEvidence> Packages,
    bool Partial, int WithoutInf)
{
    internal string Summary => $"Driver Store: {Packages.Count(x => x.State == DriverStoreState.Mapped)}/{Packages.Count} vínculos consultivos confirmados" +
        (Partial ? " (PARCIAL)." : ".") + " Este vínculo não verifica assinatura criptográfica; INFs publicados são enumerados separadamente.";
}

// Somente APIs de consulta SetupAPI. Sem comandos, enumeração recursiva,
// leitura de conteúdo, elevação, download ou qualquer operação de manutenção.
internal static class DriverStoreAudit
{
    internal enum AuditPhase { Inventory, WmiConnect, WmiPnp, WmiSigned, Store, Published, History, Correlation, Binding, Metadata, PublishedListSize, PublishedListRead, PublishedResolve }
    internal static readonly TimeSpan InteractiveTimeout = TimeSpan.FromSeconds(20);

    // Mesma rota consultiva utilizada pelo GF e pela prova nativa da CI.
    internal static DriverInventoryResult CaptureForDisplay(CancellationToken token,
        Action<AuditPhase,bool,long>? observe = null)
    {
        // Only the consultative display may overlap independent sources.
        // Keep update/removal/recovery callers on the original serial route,
        // and do not compete for cores on modest machines.
        var inventory = Environment.ProcessorCount >= 6 && OperatingSystem.IsWindows()
            ? CaptureDisplayWithPackages(token, observe)
            : CaptureWithPackages(token, observe);
        return RunPhase(AuditPhase.Metadata, token, observe,
            () => DriverDeviceMetadata.Enrich(inventory, token));
    }

    internal static DriverInventoryResult CaptureWithPackages(CancellationToken token) =>
        CaptureWithPackages(token,null);

    internal static DriverInventoryResult CaptureWithPackages(CancellationToken token,
        Action<AuditPhase,bool,long>? observe)
    {
        var inventory = Phase(AuditPhase.Inventory, () => DriverInventory.Capture(token, observe));
        var store = Phase(AuditPhase.Store, () => Capture(inventory, token));
        var published = Phase(AuditPhase.Published, () => DriverPublishedPackages.Capture(inventory, token, observe: observe));
        var history = Phase(AuditPhase.History, () => DriverWindowsHistory.Capture(token));
        return CorrelateAndBind(inventory, store, published, history, token, observe);

        T Phase<T>(AuditPhase phase, Func<T> work) => RunPhase(phase, token, observe, work);
    }

    private static DriverInventoryResult CaptureDisplayWithPackages(CancellationToken token,
        Action<AuditPhase,bool,long>? observe)
    {
        // The diagnostic callback used by native timing probes was serial
        // before this optimization. Protect it, never serialize actual reads.
        object? gate = observe is null ? null : new object();
        Action<AuditPhase,bool,long>? serialized = observe is null ? null :
            (phase, end, ms) => { lock (gate!) observe(phase, end, ms); };
        var (devices, packages) = RunDisplayPair(token,
            () =>
            {
                var inventory = RunPhase(AuditPhase.Inventory, token, serialized,
                    () => DriverInventory.CaptureDisplaySnapshot(token, serialized));
                var store = RunPhase(AuditPhase.Store, token, serialized,
                    () => Capture(inventory, token));
                return (Inventory: inventory, Store: store);
            },
            () =>
            {
                var raw = RunPhase(AuditPhase.Published, token, serialized,
                    () => DriverPublishedPackages.CaptureIndependent(token, observe: serialized));
                var history = RunPhase(AuditPhase.History, token, serialized,
                    () => DriverWindowsHistory.Capture(token));
                return (Raw: raw, History: history);
            });
        // This association is computed from the same real device snapshot as
        // the original sequential route. No default absence is published.
        var published = DriverPublishedPackages.Associate(packages.Raw, devices.Inventory, token);
        return CorrelateAndBind(devices.Inventory, devices.Store, published, packages.History, token, serialized);
    }

    // Join on every exit, including exceptions/cancellation: no detached
    // scanner may survive the display request. Native API calls remain
    // bounded by their original cooperative limits. Preserve exception type.
    internal static (TFirst First,TSecond Second) RunDisplayPair<TFirst,TSecond>(
        CancellationToken token, Func<TFirst> first, Func<TSecond> second)
    {
        token.ThrowIfCancellationRequested();
        var worker = Task.Run(() => { token.ThrowIfCancellationRequested(); return second(); });
        TFirst firstResult;
        try { firstResult = first(); }
        catch
        {
            try { worker.GetAwaiter().GetResult(); }
            catch { /* The caller's first failure remains authoritative. */ }
            throw;
        }
        TSecond secondResult = worker.GetAwaiter().GetResult();
        token.ThrowIfCancellationRequested();
        return (firstResult, secondResult);
    }

    private static DriverInventoryResult CorrelateAndBind(DriverInventoryResult inventory,
        DriverStoreAuditResult store, DriverPublishedAuditResult published, DriverWindowsHistoryResult history,
        CancellationToken token, Action<AuditPhase,bool,long>? observe)
    {
        var audited = Phase(AuditPhase.Correlation, () =>
        {
            var byInf = store.Packages.ToDictionary(x => x.InfName, StringComparer.OrdinalIgnoreCase);
            return inventory with
            {
                Store = store, PublishedPackages = published, WindowsHistory = history,
                Items = inventory.Items.Select(x => x with
                    { PackageEvidence = byInf.GetValueOrDefault(x.InfName), WindowsEvents = DriverWindowsHistory.Correlate(x, history) }).ToArray()
            };
        });
        return Phase(AuditPhase.Binding, () => DriverBindingEvidence.Enrich(audited, token));

        T Phase<T>(AuditPhase phase, Func<T> work) => RunPhase(phase, token, observe, work);
    }

    // Os limites das APIs nativas são cooperativos. Se uma chamada voltar
    // após o cancelamento, não iniciar a próxima fase nem devolver uma
    // fotografia que o chamador já não pode publicar.
    internal static T RunPhase<T>(AuditPhase phase, CancellationToken token,
        Action<AuditPhase,bool,long>? observe, Func<T> work)
    {
        token.ThrowIfCancellationRequested();
        long started = observe is null ? 0 : Stopwatch.GetTimestamp();
        observe?.Invoke(phase, false, 0);
        try
        {
            token.ThrowIfCancellationRequested();
            T result = work();
            token.ThrowIfCancellationRequested();
            return result;
        }
        finally
        {
            // Retorno da chamada, inclusive falha/cancelamento; não prova êxito.
            observe?.Invoke(phase, true, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    internal static DriverStoreAuditResult Capture(DriverInventoryResult inventory, CancellationToken token,
        Func<string, DriverStoreEvidence>? probe = null, TimeSpan? timeout = null, int maximumPackages = 256)
    {
        var links = DriverPackageLinks.Analyze(inventory);
        var clock = Stopwatch.StartNew();
        var found = new List<DriverStoreEvidence>();
        bool partial = inventory.Partial || links.WithoutInf > 0 || inventory.Items.Count == 0;
        int limit = Math.Clamp(maximumPackages, 0, 512);
        foreach (var package in links.Packages)
        {
            if (token.IsCancellationRequested || clock.Elapsed >= (timeout ?? TimeSpan.FromSeconds(6)) || found.Count >= limit)
            {
                // Registrar cada pacote ainda não consultado, sem fingir ausência.
                found.AddRange(links.Packages.Skip(found.Count).Select(p =>
                    new DriverStoreEvidence(p.InfName, DriverStoreState.NotConsulted)));
                partial = true;
                break;
            }
            DriverStoreEvidence result;
            try { result = (probe ?? Resolve)(package.InfName); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                ArgumentException or NotSupportedException or System.Security.SecurityException or
                DllNotFoundException or EntryPointNotFoundException)
            { result = new(package.InfName, DriverStoreState.Unavailable, FailureStage: DriverStoreStage.NativeUnavailable, NativeError: ex.HResult); }
            if (!result.InfName.Equals(package.InfName, StringComparison.OrdinalIgnoreCase))
                result = new(package.InfName, DriverStoreState.Inconsistent);
            if (result.State != DriverStoreState.Mapped) partial = true;
            found.Add(result);
        }
        return new(found.ToArray(), partial, links.WithoutInf);
    }

    internal static DriverStoreEvidence CheckMapping(string inf, string storePath,
        string publishedPath, string windows)
    {
        if (!DriverPackageLinks.IsValidInf(inf)) return new(inf, DriverStoreState.Inconsistent, FailureStage: DriverStoreStage.Mapping);
        try
        {
            string expected = Path.Combine(windows, "INF", inf);
            string repository = Path.Combine(windows, "System32", "DriverStore", "FileRepository");
            if (!LocalAbsolute(windows))
                return new(inf, DriverStoreState.Inconsistent, FailureStage: DriverStoreStage.PathValidation);
            if (!LocalAbsolute(storePath))
                return new(inf, DriverStoreState.Inconsistent, FailureStage: DriverStoreStage.StorePathValidation);
            if (!LocalAbsolute(publishedPath))
                return new(inf, DriverStoreState.Inconsistent, FailureStage: DriverStoreStage.PublishedPathValidation);
            if (!Path.GetFullPath(publishedPath).Equals(Path.GetFullPath(expected), StringComparison.OrdinalIgnoreCase))
                return new(inf, DriverStoreState.Inconsistent, FailureStage: DriverStoreStage.PublishedMismatch);
            if (!Path.GetFullPath(storePath).StartsWith(Path.GetFullPath(repository) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
                return new(inf, DriverStoreState.Inconsistent, FailureStage: DriverStoreStage.OutsideRepository);
            if (!DriverPackageLinks.IsValidInf(Path.GetFileName(storePath)))
                return new(inf, DriverStoreState.Inconsistent, FailureStage: DriverStoreStage.InfInvalid);
            return new(inf, DriverStoreState.Mapped, Path.GetFullPath(publishedPath), Path.GetFullPath(storePath));
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException)
        { return new(inf, DriverStoreState.Inconsistent, FailureStage: DriverStoreStage.Mapping); }
    }

    // Aceitar nome publicado simples somente na fronteira da API nativa e
    // somente se for exatamente o INF pedido. Nunca resolver um caminho
    // relativo arbitrário, mudar de INF ou procurar arquivos por semelhança.
    internal static DriverStoreEvidence CheckNativeMapping(string inf, string storePath,
        string published, string windows) => CheckMapping(inf, storePath,
            DriverPackageLinks.IsValidInf(published) && published.Equals(inf, StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(windows, "INF", inf) : published, windows);

    private static bool LocalAbsolute(string path) => Path.IsPathFullyQualified(path) &&
        !path.StartsWith(@"\\", StringComparison.Ordinal) && !path.StartsWith("//", StringComparison.Ordinal) &&
        !path.Contains('\0') && !path.Split('\\', '/').Any(p => p is "." or "..") &&
        (!OperatingSystem.IsWindows() || path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' &&
            path[2] == '\\' && !path[2..].Contains(':'));

    internal static DriverStoreEvidence Resolve(string inf)
    {
        if (!OperatingSystem.IsWindows()) return new(inf, DriverStoreState.Unavailable, FailureStage: DriverStoreStage.Platform);
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (!LocalAbsolute(windows) || !DriverPackageLinks.IsValidInf(inf)) return new(inf, DriverStoreState.Unavailable, FailureStage: DriverStoreStage.Platform);
        string published = Path.Combine(windows, "INF", inf);
        // Unicamente o INF publicado citado pelo WMI. Nunca procurar por nome parecido.
        var store = new StringBuilder(260);
        if (!SetupGetInfDriverStoreLocationW(published, IntPtr.Zero, null, store, (uint)store.Capacity, out _))
            return new(inf, DriverStoreState.Unavailable, FailureStage: DriverStoreStage.StoreLookup,
                NativeError: Marshal.GetLastWin32Error());
        var roundTrip = new StringBuilder(260);
        if (!SetupGetInfPublishedNameW(store.ToString(), roundTrip, (uint)roundTrip.Capacity, out _))
            return new(inf, DriverStoreState.Unavailable, FailureStage: DriverStoreStage.PublishedLookup,
                NativeError: Marshal.GetLastWin32Error());
        var result = CheckNativeMapping(inf, store.ToString(), roundTrip.ToString(), windows);
        if (result.State != DriverStoreState.Mapped) return result;
        // Apenas atributos e ancestrais. Falha/reparse nunca confirma vínculo.
        foreach (string file in new[] { result.PublishedPath, result.StorePath })
        {
            if ((File.GetAttributes(file) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                return new(inf, DriverStoreState.Inconsistent, FailureStage: DriverStoreStage.Attributes);
            for (var dir = new DirectoryInfo(Path.GetDirectoryName(file)!); dir is not null; dir = dir.Parent)
                if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) return new(inf, DriverStoreState.Inconsistent, FailureStage: DriverStoreStage.Attributes);
        }
        return result;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupGetInfDriverStoreLocationW(string fileName, IntPtr alternatePlatform,
        string? locale, StringBuilder buffer, uint capacity, out uint requiredSize);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupGetInfPublishedNameW(string fileName, StringBuilder buffer,
        uint capacity, out uint requiredSize);
}
