using Windows.Management.Deployment;

namespace GerenciadorAplicativos;

// A leitura de aplicativos da Microsoft Store é separada do catálogo de
// receitas. Ter um pacote instalado NÃO concede permissão de atualizar ou
// remover. Para todas as identidades não auditadas: somente inventário.
internal sealed record LocalMsixApp(string Name, string Version, string Publisher,
    string PackageName, bool RecipeEligible = false, bool Stale = false, string PackageFamilyName = "",
    string PackageFullName = "", string PublisherId = "", bool? SystemSigned = null)
{
    internal DateOnly? DeclaredDate { get; init; }
    internal string DeclaredDescription { get; init; } = "";
    internal string ObservedLocation { get; init; } = "";
    internal string ObservedArchitecture { get; init; } = "";
}
internal sealed record LocalMsixResult(IReadOnlyList<LocalMsixApp> Items, int Seen,
    string Status, int Launchable = 0, int Filtered = 0, int Failures = 0,
    bool Retried = false, string FailureStage = "", string Apartment = "",
    IReadOnlyList<string>? ObservedMainPackageFullNames = null);
internal sealed record LocalMsixObservation(LocalMsixApp? App, bool Launchable = false);

internal static class LocalMsixInventory
{
    // PackageName sozinho não identifica o editor: a FamilyName contém o
    // PublisherId e distingue famílias que coexistem com o mesmo nome técnico.
    // Para fixtures legadas sem FamilyName, manter uma identidade consultiva
    // pelo nome; nenhuma identidade sintética ganha elegibilidade de receita.
    internal static string IdentityKey(LocalMsixApp app) =>
        string.IsNullOrWhiteSpace(app.PackageFamilyName)
            ? "name:" + app.PackageName : "family:" + app.PackageFamilyName;

    internal static string InventoryId(LocalMsixApp app) => "MSIX|" +
        (string.IsNullOrWhiteSpace(app.PackageFamilyName) ? app.PackageName : app.PackageFamilyName);

    private static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Microsoft.WindowsTerminal"] = "Windows Terminal",
        ["Microsoft.OutlookForWindows"] = "Outlook for Windows"
    };

    // Identidades que podem participar das receitas oficiais existentes.
    // Qualquer outro pacote é APENAS um programa identificado.
    internal static LocalMsixApp? Recognize(string packageName, string publisherId,
        ushort major, ushort minor, ushort build, ushort revision)
    {
        if (publisherId != "8wekyb3d8bbwe" ||
            !Known.TryGetValue(packageName, out var title))
            return null;
        return new LocalMsixApp(title, $"{major}.{minor}.{build}.{revision}",
            "Microsoft Corporation", packageName, RecipeEligible: true);
    }

    internal static LocalMsixApp? Describe(string packageName, string publisherId,
        string? friendlyName, string? publisher, bool isFramework, bool isResource,
        bool hasLaunchableApp, ushort major, ushort minor, ushort build, ushort revision)
    {
        // O catálogo verificado continua sendo a única autorização de receitas.
        var trusted = Recognize(packageName, publisherId, major, minor, build, revision);
        if (trusted is not null) return trusted;
        // Não listar runtimes, frameworks, idiomas ou dependências do Windows.
        if (isFramework || isResource || !hasLaunchableApp) return null;
        string name = (friendlyName ?? "").Trim();
        if (name.Length is < 2 or > 120 ||
            name.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase) ||
            name.Contains('{') || name.Contains('}') || name.Any(char.IsControl) ||
            string.IsNullOrWhiteSpace(packageName)) return null;
        string maker = (publisher ?? "").Trim();
        if (maker.Length > 120 || maker.Any(char.IsControl))
            maker = "";
        return new LocalMsixApp(name, $"{major}.{minor}.{build}.{revision}",
            maker, packageName, RecipeEligible: false);
    }

    // REGDB_E_CLASSNOTREG e ERROR_KEY_DELETED podem indicar ativacao WinRT ou
    // Registro do usuario momentaneamente indisponivel. Uma unica nova tentativa ANTES de observar pacotes, sem PowerShell, processo
    // auxiliar, elevacao ou acesso a outros perfis. Se persistir, falha
    // explicitamente: lista MSIX vazia nunca significa zero apps instalados.
    private static readonly LocalMsixSnapshot Snapshot = new();
    internal static LocalMsixResult ReadCurrentUser() =>
        Snapshot.Read(() => ReadWithRetry(() => ReadOnce(null), () => Thread.Sleep(250)));

    // Apenas para autorizacao e confirmacao de remocao: nenhuma retencao de
    // leituras anteriores. A fonte deve responder integralmente nesta chamada.
    internal static LocalMsixResult ReadCurrentUserFamilyFresh(string packageFamilyName) =>
        ReadWithRetry(() => ReadOnce(packageFamilyName), () => Thread.Sleep(250));

    internal static LocalMsixResult ReadWithRetry(Func<LocalMsixResult> read,
        Action? beforeRetry = null)
    {
        var first = read();
        // Uma enumeração já iniciada tem evidência parcial útil. Não a trocar
        // por outra tentativa que pode falhar antes do primeiro pacote.
        if (!IsTransientMsixFailure(first.Status) || first.Seen != 0 || first.Items.Count != 0)
            return first;
        // Falhas COM 0x80040154/0x800703FA podem ser transitorias: um
        // intervalo curto evita repetir imediatamente a mesma ativacao
        // enquanto o Registro/COM ainda esta sendo atualizado. Apenas em
        // worker de inventario, sem bloquear a thread da interface.
        beforeRetry?.Invoke();
        var second = read();
        return second with { Retried = true };
    }

    // Confirmação operacional nunca usa retenção ou observação parcial.
    // A identidade de publisherId já foi verificada por Recognize; nome/editor
    // de exibição de um pacote genérico não substituem essa autorização.
    internal static Version? ConfirmedMicrosoftVersion(LocalMsixResult scan, string packageName)
    {
        if (scan.Status != "ok" || scan.Failures != 0 || !Known.ContainsKey(packageName)) return null;
        var item = scan.Items.FirstOrDefault(x => !x.Stale && x.RecipeEligible &&
            x.PackageName.Equals(packageName, StringComparison.OrdinalIgnoreCase) &&
            x.Publisher.Equals("Microsoft Corporation", StringComparison.Ordinal));
        return item is not null && Version.TryParse(item.Version, out var version) ? version : null;
    }

    internal static bool IsClassNotRegistered(string status) =>
        string.Equals(status, "COMException(0x80040154)", StringComparison.Ordinal);

    // 0x800703FA = ERROR_KEY_DELETED: uma segunda consulta pode se recuperar,
    // mas jamais declarar ausencia de aplicativos quando ambos acessos falham.
    internal static bool IsTransientMsixFailure(string status) =>
        IsClassNotRegistered(status) ||
        string.Equals(status, "COMException(0x800703FA)", StringComparison.Ordinal);

    private static LocalMsixResult ReadOnce(string? packageFamilyName)
    {
        PackageManager manager;
        try
        {
            manager = new PackageManager();
        }
        catch (Exception ex) { return Failed(ex, "activation"); }

        IEnumerable<Windows.ApplicationModel.Package> packages;
        try
        {
            // Usuário corrente; não requer permissões administrativas nem
            // enumeração de apps privados instalados em outros perfis.
            packages = packageFamilyName is null
                ? manager.FindPackagesForUser(string.Empty)
                : manager.FindPackagesForUserWithPackageTypes(
                    string.Empty, packageFamilyName, PackageTypes.Main);
        }
        catch (Exception ex) { return Failed(ex, "query"); }

        List<string>? observedMainPackages = packageFamilyName is null ? null : new();
        var scan = ReadPackages(packages, package =>
        {
            var id = package.Id;
            // A presença da família independe de ícone, nome ou entrada iniciável.
            if (observedMainPackages is not null)
            {
                string fullName = id.FullName;
                if (string.IsNullOrWhiteSpace(fullName))
                    throw new InvalidOperationException("Nome completo do pacote MSIX indisponível.");
                observedMainPackages.Add(fullName);
            }
            var v = id.Version;
            var candidate = Recognize(id.Name, id.PublisherId,
                v.Major, v.Minor, v.Build, v.Revision);
            if (candidate is not null) return new(candidate with
            { PackageFamilyName = id.FamilyName, PackageFullName = id.FullName, PublisherId = id.PublisherId,
                DeclaredDate=ReadDeclaredDate(package),ObservedLocation=ReadObservedLocation(package),
                ObservedArchitecture=ReadObservedArchitecture(package),
                DeclaredDescription=packageFamilyName is null?ReadDescription(package):"" });
            if (package.IsFramework || package.IsResourcePackage) return new(null);
            // Apenas apps efetivamente listados pelo Windows para o usuário.
            var entries = package.GetAppListEntries();
            var app = entries.FirstOrDefault();
            if (app is null) return new(null);
            var described = Describe(id.Name, id.PublisherId,
                app.DisplayInfo.DisplayName, package.PublisherDisplayName,
                package.IsFramework, package.IsResourcePackage, true,
                v.Major, v.Minor, v.Build, v.Revision);
            return new(described is null ? null : described with
            {
                PackageFamilyName = id.FamilyName, PackageFullName = id.FullName,
                PublisherId = id.PublisherId, SystemSigned = ReadSystemSignature(package),
                DeclaredDate=ReadDeclaredDate(package),ObservedLocation=ReadObservedLocation(package),
                ObservedArchitecture=ReadObservedArchitecture(package),
                DeclaredDescription=packageFamilyName is null?ReadDescription(entries):""
            },
                Launchable: true);
        });
        return scan with { ObservedMainPackageFullNames = observedMainPackages };
    }

    // Informações consultivas publicadas pelo aplicativo; não interpretar
    // recursos não resolvidos nem comandos. Não misturar entradas distintas.
    internal static string NormalizeDescription(string? value)
    {
        if(string.IsNullOrWhiteSpace(value)||value.Length>600||
            value.Any(c=>char.IsControl(c)&&c is not ('\r' or '\n' or '\t'))||
            value.Any(c=>char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format))return "";
        string text=string.Join(" ",value.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
        return text.StartsWith("ms-resource:",StringComparison.OrdinalIgnoreCase)||
            text.StartsWith("@{",StringComparison.Ordinal)?"":text;
    }
    private static string ReadDescription(Windows.ApplicationModel.Core.AppListEntry app)
    {
        try{return NormalizeDescription(app.DisplayInfo.Description);}
        catch(Exception){return "";}
    }
    private static string ReadDescription(Windows.ApplicationModel.Package package)
    {
        try { return ReadDescription(package.GetAppListEntries()); }
        catch (Exception) { return ""; }
    }
    private static string ReadDescription(IEnumerable<Windows.ApplicationModel.Core.AppListEntry> source)
    {
        // Use the already observed native app-list snapshot on generic
        // packages. A second Package.GetAppListEntries call is a redundant
        // WinRT query and may disagree with the first during package updates.
        // Keep the original ambiguity rule and exception fallback.
        try
        {
            var entries = source.Take(2).ToArray();
            return entries.Length == 1 ? ReadDescription(entries[0]) : "";
        }
        catch (Exception) { return ""; }
    }
    // Microsoft Package.InstalledDate documenta instalação OU última
    // atualização. Nunca interpretar como data original comprovada.
    private static DateOnly? ReadDeclaredDate(Windows.ApplicationModel.Package package)
    {
        try{return NormalizeDeclaredDate(package.InstalledDate);}
        catch(Exception){return null;}
    }
    internal static DateOnly? NormalizeDeclaredDate(DateTimeOffset observed)=>V269AppOrdering.NormalizePackageDate(observed);
    private static string ReadObservedLocation(Windows.ApplicationModel.Package package)
    {try{return package.InstalledLocation?.Path??"";}catch(Exception){return "";}}
    private static string ReadObservedArchitecture(Windows.ApplicationModel.Package package)
    {try{return package.Id.Architecture.ToString();}catch(Exception){return "";}}

    private static bool? ReadSystemSignature(Windows.ApplicationModel.Package package)
    {
        try { return package.SignatureKind == Windows.ApplicationModel.PackageSignatureKind.System; }
        catch (Exception) { return null; } // Mantém visível, sem autorizar remoção.
    }

    // A enumeração COM é preguiçosa: MoveNext pode falhar DEPOIS de produzir
    // itens. Preservar o que foi observado, sempre com cobertura parcial.
    internal static LocalMsixResult ReadPackages<T>(IEnumerable<T> packages,
        Func<T, LocalMsixObservation> describe)
    {
        var found = new Dictionary<string, LocalMsixApp>(StringComparer.OrdinalIgnoreCase);
        int seen = 0, launchable = 0, filtered = 0, failures = 0;
        string failureStage = "";
        try
        {
            foreach (var package in packages)
            {
                seen++;
                if (seen > 2400) { failures++; failureStage = "limit"; break; }
                try
                {
                    var observation = describe(package);
                    if (observation.Launchable) launchable++;
                    var candidate = observation.App;
                    if (candidate is null) { filtered++; continue; }
                    string identity = IdentityKey(candidate);
                    if (found.TryGetValue(identity, out var previous) &&
                        Matching.CompareVersions(candidate.Version, previous.Version) is <= 0)
                        continue;
                    found[identity] = candidate;
                }
                catch (Exception)
                {
                    failures++; // não invalidar as outras identidades MSIX
                    failureStage = "package";
                }
            }
            return new LocalMsixResult(found.Values.ToArray(), seen, "ok",
                launchable, filtered, failures, FailureStage: failureStage,
                Apartment: Thread.CurrentThread.GetApartmentState().ToString());
        }
        catch (Exception ex)
        {
            return new LocalMsixResult(found.Values.ToArray(), seen, FailureStatus(ex),
                launchable, filtered, failures + 1, FailureStage: "enumeration",
                Apartment: Thread.CurrentThread.GetApartmentState().ToString());
        }
    }

    private static LocalMsixResult Failed(Exception ex, string stage) =>
        new([], 0, FailureStatus(ex), Failures: 1, FailureStage: stage,
            Apartment: Thread.CurrentThread.GetApartmentState().ToString());

    internal static string FailureStatus(Exception ex)
    {
        // A projeção pode envolver a falha de ativação em TypeInitializationException.
        // Desembrulhar somente wrappers conhecidos, sem mensagens, stack ou SID.
        for (int depth = 0; depth < 4 && ex.InnerException is not null &&
            ex is TypeInitializationException or System.Reflection.TargetInvocationException; depth++)
            ex = ex.InnerException;
        return ex is System.Runtime.InteropServices.COMException com
            ? $"COMException(0x{unchecked((uint)com.HResult):X8})"
            : ex.GetType().Name;
    }

    internal static IReadOnlyList<LocalMsixApp> MergeWithRegistry(
        IReadOnlyList<LocalMsixApp> packages, IReadOnlyList<InstalledApp> registry)
    {
        // Name/publisher/version alone do not identify an installation.
        // Keep the authoritative Store package when an ARP alias exists.
        // Suppress only an already materialized, positively identified MSIX row.
        return packages.Where(p => !registry.Any(r =>
            r.InventoryId.StartsWith("MSIX|",StringComparison.OrdinalIgnoreCase)&&IsProvenRegistryAlias(p,r))).ToArray();
    }
    internal static bool IsProvenRegistryAlias(LocalMsixApp package,InstalledApp registry)
    {
        if(package.Stale||string.IsNullOrWhiteSpace(package.PackageFamilyName)||
           string.IsNullOrWhiteSpace(package.PackageFullName)||string.IsNullOrWhiteSpace(package.Publisher)||
           string.IsNullOrWhiteSpace(registry.Publisher)||string.IsNullOrWhiteSpace(package.Version)||
           !registry.Publisher.Trim().Equals(package.Publisher.Trim(),StringComparison.OrdinalIgnoreCase)||
           !registry.Version.Trim().Equals(package.Version.Trim(),StringComparison.OrdinalIgnoreCase)||
           registry.InstallType.Equals("msi",StringComparison.OrdinalIgnoreCase))return false;
        // A duplicate already labelled MSIX must carry the same family and
        // exact package location. For ARP, accept only the exact package-full
        // name in the current-user registry key, not a guessed family alias.
        var id=registry.InventoryId.Split('|');
        bool exact=id.Length==2&&id[0].Equals("MSIX",StringComparison.OrdinalIgnoreCase)&&
            id[1].Equals(package.PackageFamilyName,StringComparison.OrdinalIgnoreCase);
        bool arp=id.Length==3&&id[0].Equals("CurrentUser",StringComparison.OrdinalIgnoreCase)&&
            id[1] is "Registry32" or "Registry64"&&id[2].Equals(package.PackageFullName,StringComparison.OrdinalIgnoreCase);
        if(!exact&&!arp)return false;
        // Lexical comparison only: no directory traversal, environment
        // expansion, UNC path, or false equivalence via a relative path.
        static string? Location(string path)
        {
            string value=path.Trim().Trim('"').Replace('/','\\').TrimEnd('\\');
            if(value.Length<4||!char.IsAsciiLetter(value[0])||value[1]!=':'||value[2]!='\\'||
               value[3..].Split('\\').Any(part=>part.Length==0||part is "." or ".."||
                   part.Any(c=>char.IsControl(c)||c is ':' or '*' or '?' or '"' or '<' or '>' or '|')))return null;
            return value;
        }
        string? left=Location(package.ObservedLocation),right=Location(registry.InstallLocation);
        return left is not null&&right is not null&&left.Equals(right,StringComparison.OrdinalIgnoreCase);
    }

}
