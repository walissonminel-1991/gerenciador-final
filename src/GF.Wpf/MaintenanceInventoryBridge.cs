using Microsoft.Win32;
namespace GerenciadorAplicativos;

// Exact read-only inventory routines extracted from official GF Program.cs.
// Only unused update architecture inspection and action-only bindings are excluded.
// This reader does not grant an execution or deletion capability.
// Managed-provider partial results are explicitly included in coverage.
internal sealed class ProgramEntry
{
    public string Name { get; init; } = "";
    public string Version { get; init; } = "";
    public string Publisher { get; init; } = "";
    public string DisplayIcon { get; init; } = "";
    internal DateOnly? InstallDate { get; init; }
    // Texto consultivo da fonte local; nunca usado em receitas ou telemetria.
    internal string DeclaredDescription { get; init; } = "";
    internal string ObservedInstallLocation { get; init; } = "";
    internal string ObservedPackageArchitecture { get; init; } = "";
    public string UninstallString { get; init; } = "";
    public string QuietUninstallString { get; init; } = "";
    public string InstallLocation { get; init; } = "";
    public string PackageId { get; set; } = "";
    public string CatalogIdentity { get; set; } = "";
    public string CatalogDisplayName { get; set; } = "";
    public string InventorySource { get; init; } = "";
    public string InventoryId { get; init; } = "";
    // Marcador consultivo da entrada ARP oculta; nunca concede permissao de remocao.
    public bool HiddenFromNormalView { get; init; }
    // ARP: dependências explícitas do instalador; não são regras de desinstalação.
    public string BundleParentKeyName { get; init; } = "";
    public string BundleProviderKey { get; init; } = "";
    public bool BundleMetadataReliable { get; init; } = true;
    // Evidência consultiva capturada junto ao inventário; não autoriza execução.
    internal string QueryArchitecture { get; set; } = "unknown";
    public string MsiProductCode { get; init; } = "";
    public string MsixPackageFamilyName { get; init; } = "";
    public string MsixPackageFullName { get; init; } = "";
    public string MsixPublisherId { get; init; } = "";
    public string MsixPackageName { get; init; } = "";
    public bool? MsixSystemSigned { get; init; }
    // Somente inventário MSIX completo e atual permite remoção direta.
    public bool MsixInventoryComplete { get; init; }
    public bool VerifiedMsixIdentity { get; init; }
    // Entrada MSIX, jogo da biblioteca ou componente protegido: sem desinstalacao direta.
    public string AvailableVersion { get; set; } = "";
    public string Source { get; set; } = "";
    private bool _isUpdate;
    public bool IsUpdate { get => _isUpdate && !ProtectedApplications.IsExcludedFromManagement(Name); set => _isUpdate = value; }
    public bool UpdateRequiresReview { get; set; }
    private bool _canUninstall;
    public bool CanUninstall { get => _canUninstall && !ProtectedApplications.IsExcludedFromManagement(Name); set => _canUninstall = value; }
    private bool _inventoryOnly;
    public bool InventoryOnly { get => _inventoryOnly || ProtectedApplications.IsExcludedFromManagement(Name); init => _inventoryOnly = value; }

}

internal sealed record RegistryInventoryScan(IReadOnlyList<ProgramEntry> Items,
    int Inspected, int HiddenComponents, int UpdateEntries, int ReadFailures, int Duplicates)
{
    // Prévia de bundleware exige inclusive filhos SystemComponent ocultos.
    internal bool IncludesHiddenEntries { get; init; }
}
internal sealed record UnifiedInventoryScan(IReadOnlyList<ProgramEntry> Items,
    RegistryInventoryScan Registry, LocalMsixResult Msix, int Added,
    GameLibraryReport Games, int GamesAdded, IReadOnlyList<ApplicationProviderResult> Managed)
{
    internal bool Incomplete => Registry.ReadFailures > 0 || Msix.Failures > 0 || Msix.Status != "ok" || Games.Partial || Managed.Count != 3 || Managed.Any(x=>x.Status is not ("ok" or "absent"));
}

internal static class MaintenanceInventoryBridge
{
    internal static UnifiedInventoryScan ScanAllInstalledAppsForSafety()=>ScanAllInstalledApps(includeHidden:true);
    private static UnifiedInventoryScan ScanAllInstalledApps(bool includeHidden)
    {
        using var measurement = LocalPerformanceMetrics.Measure(PerformanceStage.Inventory);
        var registry = ScanInstalledPrograms(includeHidden);
        var result = registry.Items.ToList();
        var msix = LocalMsixInventory.ReadCurrentUser();
        var present = registry.Items.Select(x =>
            new InstalledApp(x.Name,x.Version,x.Publisher,InstallType:string.IsNullOrWhiteSpace(x.MsiProductCode)?"registry":"msi",
                InventoryId:x.InventoryId,InstallLocation:x.InstallLocation)).ToArray();
        var additions = LocalMsixInventory.MergeWithRegistry(msix.Items, present);
        foreach (var app in additions)
        {
            // MSIX visíveis sem regra oficial participam do inventário,
            // mas não recebem permissão de atualização/desinstalação.
            var verified = app.RecipeEligible
                ? ApplicationIdentityCatalog.Resolve(app.Name, app.Publisher)
                : null;
            result.Add(new ProgramEntry
            {
                Name = app.Name,
                Version = app.Version,
                Publisher = app.Publisher,
                InventoryOnly = true,
                InventorySource = app.Stale ? "MSIX — leitura anterior, presença não confirmada" : "Aplicativo empacotado (MSIX)",
                InventoryId = LocalMsixInventory.InventoryId(app),
                VerifiedMsixIdentity = app.RecipeEligible,
                MsixPackageFamilyName = app.PackageFamilyName,
                MsixPackageFullName = app.PackageFullName,
                MsixPublisherId = app.PublisherId,
                MsixPackageName = app.PackageName,
                MsixSystemSigned = app.SystemSigned,
                MsixInventoryComplete = msix.Status == "ok" && msix.Failures == 0 && !app.Stale,
                InstallDate=app.Stale?null:app.DeclaredDate,
                DeclaredDescription=app.Stale?"":app.DeclaredDescription,
                ObservedInstallLocation=app.Stale?"":app.ObservedLocation,
                ObservedPackageArchitecture=app.Stale?"":app.ObservedArchitecture,
                CatalogIdentity = verified?.Id ?? "",
                CatalogDisplayName = verified?.Name ?? ""
            });
        }
        // Jogos podem estar instalados sem registro Win32: o manifesto da
        // biblioteca e a identidade da instalacao, nunca uma receita executavel.
        var games = GameLibraryAudit.Inspect();
        var gameAdditions = GameLibraryAudit.UnregisteredGames(games, result);
        foreach (var game in gameAdditions)
            result.Add(new ProgramEntry
            {
                Name = game.DisplayName,
                InventoryOnly = true,
                InventorySource = "Biblioteca de jogos: " + game.Platform,
                InventoryId = "GAME|" + game.Platform + "|" + game.GameId
            });
        var managed = ReadLocal();
        AppendManaged(result, managed);
        return new UnifiedInventoryScan(result, registry, msix, additions.Count,
            games, gameAdditions.Count, managed);
    }

    // ARP x64/x86 para máquina e usuário atual. Usa nomes reais do Windows,
    // INDEPENDENTE do catálogo de atualizações. Nunca executa uninstallers.
    internal static RegistryInventoryScan ScanInstalledPrograms() => ScanInstalledPrograms(includeHidden: false);

    // Analisa entradas ARP explicitamente ocultas, apenas para revisao visual.
    // Historico de updates, entradas de nome invalido e componentes protegidos
    // nao se tornam elegiveis a desinstalacao por aparecerem nesta lista.
    internal static RegistryInventoryScan ScanHiddenWindowsProgramsForReview()
    {
        var scan = ScanInstalledPrograms(includeHidden: true);
        return scan with { Items = scan.Items.Where(item => item.HiddenFromNormalView).ToArray() };
    }

    private static RegistryInventoryScan ScanInstalledPrograms(bool includeHidden)
    {
        var entries = new List<ProgramEntry>();
        int inspected = 0, hidden = 0, updates = 0, failures = 0;
        var views = Environment.Is64BitOperatingSystem
            ? new[] { RegistryView.Registry64, RegistryView.Registry32 }
            : new[] { RegistryView.Registry32 };
        var roots = new[]
        {
            (RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
        };
        foreach (var (hive, subKey) in roots)
        foreach (var view in views)
        {
            // WOW64: HKCU Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall is shared; retain canonical first view.
            // HKLM views remain distinct. Real duplicates still block authorization.
            if (hive == RegistryHive.CurrentUser && Environment.Is64BitOperatingSystem && view == RegistryView.Registry32) continue;
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var uninstall = baseKey.OpenSubKey(subKey, writable: false);
                if (uninstall is null) continue;
                foreach (string registryKey in uninstall.GetSubKeyNames())
                {
                    inspected++;
                    try
                    {
                        using var child = uninstall.OpenSubKey(registryKey, writable: false);
                        if (child is null) { failures++; continue; }
                        string name = Convert.ToString(child.GetValue("DisplayName"))?.Trim() ?? "";
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        bool longName = name.Length > 240;
                        if (longName && !includeHidden) continue;
                        if (longName) name = name[..240];
                        string release = Convert.ToString(child.GetValue("ReleaseType")) ?? "";
                        bool updateRecord = release.Equals("Update", StringComparison.OrdinalIgnoreCase) ||
                            release.Equals("Security Update", StringComparison.OrdinalIgnoreCase) ||
                            release.Equals("Hotfix", StringComparison.OrdinalIgnoreCase) ||
                            release.Equals("Update Rollup", StringComparison.OrdinalIgnoreCase);
                        if (updateRecord) { updates++; if (!includeHidden) continue; }
                        bool systemComponent = Convert.ToInt32(child.GetValue("SystemComponent") ?? 0) == 1;
                        if (systemComponent && !ProtectedApplications.IsProtectedName(name))
                        { hidden++; if (!includeHidden) continue; }
                        bool protectedApp = longName || updateRecord || ProtectedApplications.IsInventoryOnly(name, systemComponent);
                        string publisher = Convert.ToString(child.GetValue("Publisher"))?.Trim() ?? "";
                        // ParentKeyName identifica componentes de um bundle. Um
                        // valor inseguro jamais deve permitir desinstalação isolada.
                        object? rawParent = child.GetValue("ParentKeyName");
                        object? rawBundle = child.GetValue("BundleProviderKey");
                        static bool SafeBundleValue(object? raw) => raw is null ||
                            raw is string { Length: <= 180 } value &&
                            value == value.Trim() && !value.Any(char.IsControl);
                        string parent = rawParent as string ?? "";
                        string bundle = rawBundle as string ?? "";
                        bool bundleMetadataReliable = SafeBundleValue(rawParent) &&
                            SafeBundleValue(rawBundle) &&
                            !parent.Contains('\\') && !parent.Contains('/');
                        UnifiedAppRule? known = ApplicationIdentityCatalog.Resolve(name, publisher);
                        string scope = hive == RegistryHive.CurrentUser ? "Usuário atual" : "Computador";
                        string architecture = view == RegistryView.Registry32 ? "32 bits" : "64 bits";
                        // O identificador inclui a visão real: não unir instalações
                        // diferentes só porque o nome e versão coincidem.
                        string registryIdentity = $"{hive}|{view}|{registryKey}";
                        var entry = new ProgramEntry
                        {
                            Name = name,
                            Version = Convert.ToString(child.GetValue("DisplayVersion"))?.Trim() ?? "",
                            Publisher = publisher,
                            CatalogIdentity = known?.Id ?? "",
                            CatalogDisplayName = known?.Name ?? "",
                            InventorySource = $"Registro: {scope} ({architecture})",
                            InventoryId = registryIdentity,
                            HiddenFromNormalView = systemComponent && !updateRecord && !longName &&
                                !ProtectedApplications.IsProtectedName(name),
                            BundleParentKeyName = bundleMetadataReliable ? parent : "",
                            BundleProviderKey = bundleMetadataReliable ? bundle : "",
                            BundleMetadataReliable = bundleMetadataReliable,
                            MsiProductCode = InventoryReconciler.ProductCodeFromRegistryKey(registryKey) ?? "",
                            UninstallString = protectedApp && !includeHidden ? "" :
                                Convert.ToString(child.GetValue("UninstallString")) ?? "",
                            DisplayIcon = Convert.ToString(child.GetValue("DisplayIcon")) ?? "",
                            DeclaredDescription = ReadArpDescription(child),
                            InstallDate = V269AppOrdering.ParseRegistryDate(child.GetValue("InstallDate", null, RegistryValueOptions.DoNotExpandEnvironmentNames)),
                            QuietUninstallString = protectedApp && !includeHidden ? "" :
                                Convert.ToString(child.GetValue("QuietUninstallString")) ?? "",
                            InstallLocation = protectedApp && !includeHidden ? "" :
                                Convert.ToString(child.GetValue("InstallLocation"))?.Trim() ?? "",
                            // A remoção de um filho pode quebrar o pacote pai.
                            // Inventário e revisão continuam, ação isolada fica bloqueada.
                            InventoryOnly = protectedApp || !bundleMetadataReliable || parent.Length != 0
                        };
                        entries.Add(entry);
                    }
                    catch (Exception) { failures++; }
                }
            }
            catch (Exception) { failures++; }
        }
        var distinct = InventoryReconciler.DistinctRegistryEntries(entries);
        return new RegistryInventoryScan(distinct.OrderBy(x => x.Name,
            StringComparer.CurrentCultureIgnoreCase).ToArray(),
            inspected, hidden, updates, failures, entries.Count - distinct.Count)
        { IncludesHiddenEntries = includeHidden };
    }

    private static string ReadArpDescription(RegistryKey key)
    {
        try
        {
            return LocalMsixInventory.NormalizeDescription(
                key.GetValue("Comments",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string);
        }
        catch(Exception){return "";} // metadado opcional não altera cobertura
    }

    internal static int AppendManaged(List<ProgramEntry> inventory, IEnumerable<ApplicationProviderResult> providers)
    {
        int added = 0;
        foreach (var row in providers.Where(p => p.Provider is "scoop" or "scoop-global" or "chocolatey")
            .SelectMany(p => p.Installations))
        {
            var identity = row.Identity;
            string id = "MANAGED|" + identity.Provider + "|" + identity.PackageId + "|" + identity.Scope;
            if (inventory.Any(a => a.InventoryId.Equals(id, StringComparison.OrdinalIgnoreCase))) continue;
            var app = new ProgramEntry { Name = identity.Name, Version = identity.InstalledVersion, Publisher = identity.Publisher,
                InventoryId = id, InventorySource = identity.Provider == "chocolatey" ? "Pacote Chocolatey (não confirma o programa)" : "Instalação Scoop",
                InventoryOnly = true, InstallLocation = identity.Location };
            inventory.Add(app); added++;
        }
        return added;
    }
    internal static IApplicationDiscoveryProvider[] LocalProviders()
    {
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        return [new ScoopDiscoveryProvider(Environment.GetEnvironmentVariable("SCOOP") ?? Path.Combine(user, "scoop")),
            new ScoopDiscoveryProvider(Environment.GetEnvironmentVariable("SCOOP_GLOBAL") ?? Path.Combine(data, "scoop"), "machine"),
            new ChocolateyDiscoveryProvider(Environment.GetEnvironmentVariable("ChocolateyInstall") ?? Path.Combine(data, "chocolatey"))];
    }
    internal static IReadOnlyList<ApplicationProviderResult> ReadLocal()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        var coordinator = new ApplicationProviderCoordinator(LocalProviders());
        try { return coordinator.DiscoverAsync(new(true), stop.Token).GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { return []; }
    }
}
