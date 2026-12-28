using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
namespace GerenciadorAplicativos;
internal sealed record ResidualAppIdentity(string Name, string Publisher, string Version,
    string InventoryId, string InstallLocation, string MsiProductCode,
    string UninstallString, string QuietUninstallString)
{
    internal static ResidualAppIdentity From(ProgramEntry app) => new(app.Name, app.Publisher,
        app.Version, app.InventoryId, app.InstallLocation, app.MsiProductCode,
        app.UninstallString, app.QuietUninstallString);
    internal ProgramEntry Entry() => new() { Name = Name, Publisher = Publisher, Version = Version,
        InventoryId = InventoryId, InstallLocation = InstallLocation, MsiProductCode = MsiProductCode,
        UninstallString = UninstallString, QuietUninstallString = QuietUninstallString };
    internal string TechnicalId => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(InventoryId + "|" + Name + "|" + Publisher)))[..16];
}
internal sealed record ResidualKeyLocation(RegistryHive Hive, RegistryView View, string Subkey);
internal sealed record ResidualProblem(string Stage, string Reason, int Error = 0, string Detail = "", int Depth = -1, string Location = "");
internal sealed record ResidualRegistryObservation(string Phase, RegistryHive Hive, RegistryView View,
    string State, string Step = "", int Depth = -1, int Error = 0, string Subkey = "");
internal sealed record ResidualRootEvidence(string Path, IReadOnlyList<InstallerFileGuard.DirectoryIdentity> Chain);
internal sealed record ResidualUninstallContext(ResidualAppIdentity App, string Policy,
    IReadOnlyList<ResidualRootEvidence> Roots, IReadOnlyList<ResidualKeyLocation> Keys,
    IReadOnlyList<string> Processes, int Preserved, IReadOnlyList<ResidualProblem> Problems,
    IReadOnlyList<ResidualRegistryObservation>? RegistryChecks = null);
internal sealed record ResidualFileEvidence(string Id, string Path, long Bytes, string Digest,
    InstallerFileGuard.FileIdentity Identity, IReadOnlyList<InstallerFileGuard.DirectoryIdentity> Parents);
internal sealed record ResidualDirectoryEvidence(string Id, string Path,
    IReadOnlyList<InstallerFileGuard.DirectoryIdentity> Chain);
internal sealed record ResidualKeyEvidence(string Id, RegistryHive Hive, RegistryView View,
    string Subkey, string Digest, int Entries);
internal sealed record IntegratedResidualPlan(ResidualUninstallContext Context,
    IReadOnlyList<ResidualFileEvidence> Files, IReadOnlyList<ResidualDirectoryEvidence> Directories,
    IReadOnlyList<ResidualKeyEvidence> Keys, int Preserved, bool Complete,
    IReadOnlyList<ResidualProblem> Problems, IReadOnlyList<ResidualRegistryObservation>? RegistryChecks = null)
{
    internal int Eligible => Files.Count + Directories.Count + Keys.Count;
    // Complete protege a selecao executavel; Conclusive descreve a cobertura,
    // inclusive quando outra parte acessivel da selecao pode ser limpa.
    internal bool Conclusive => Complete && Problems.All(p => p.Reason is
        "personal_or_shared_root" or "shared_root" or "link_preserved" or
        "personal_folder_preserved" or "personal_or_unknown_file" or "ownership_not_proven" or "personal_registry_preserved");
    internal ResidualAssessment Assessment => !Conclusive ? ResidualAssessment.Inconclusive :
        Eligible > 0 ? ResidualAssessment.Removable : Preserved > 0 ? ResidualAssessment.Preserved : ResidualAssessment.None;
}
internal enum ResidualAssessment { None, Removable, Preserved, Inconclusive }
internal sealed record ResidualScope(string Policy, IReadOnlyList<string> Roots,
    IReadOnlyList<ResidualKeyLocation> Keys, IReadOnlyList<string> Processes);

internal static class IntegratedResidualPolicy
{
    internal static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
    internal static bool Within(string root, string target) =>
        Paths.Equals(root.TrimEnd('\\'), target.TrimEnd('\\')) ||
        target.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    internal static ResidualScope Build(ResidualAppIdentity identity)
    {
#if GF_PROGRESSIVE
        if (SyntheticScope is not null) return SyntheticScope(identity);
#endif
        var app = identity.Entry();
        if (ProtectedApplications.IsProtectedName(app.Name) || ProtectedApplications.IsExcludedFromManagement(app.Name) ||
            string.IsNullOrWhiteSpace(app.InventoryId))
            return new("unsupported", [], [], []);
        var known = ApplicationIdentityCatalog.Resolve(app.Name, app.Publisher);
        if(ReviewedUnsignedInstalledExe.MatchRegistration(app) is not null)
            return new("gimp-reviewed-root",[ReviewedUnsignedInstalledExe.Root,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"GIMP")],
                [],["gimp","gimp-3","gimp-3.2","gimp-console","gimp-console-3","gimp-console-3.2"]);
        if(ObsRegisteredRoot(identity) is {} obsRoot)
            return new("obs-registered-root",[obsRoot,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"obs-studio")],
                [new(RegistryHive.LocalMachine,RegistryView.Registry64,@"Software\OBS Studio")],["obs64","obs32"]);
        if(KritaRoot(identity) is {} kritaRoot)
            return new("krita-registered-root",[kritaRoot],[],["krita"]);
        if(ReviewedSquirrelProfiles.KnownInventory(identity.InventoryId))
            return ReviewedSquirrelProfiles.Registration(app)==ReviewedSquirrelProfiles.Target
                ?new(ReviewedSquirrelProfiles.ResidualPolicy,[ReviewedSquirrelProfiles.Root],[],["GitHubDesktop","Update","squirrel"])
                :new("unsupported",[],[],[]);
        if(ReviewedInnoProfiles.Registration(identity) is {} profile)
            return new("reviewed-inno-profile-root",[profile.Root],[],profile.Files.Where(x=>x.RelativePath.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)).Select(x=>Path.GetFileNameWithoutExtension(x.RelativePath)).ToArray());
        if(ReviewedMsiRemovalFirst.Registration(identity) is {} tracked)
            return new(tracked.Family.PolicyTag,[tracked.Root],[],new[]{Path.GetFileNameWithoutExtension(tracked.Recipe.RelativeBinary)}.Concat((tracked.Family.Companions??[]).Select(c=>Path.GetFileNameWithoutExtension(c.RelativeFile))).ToArray());
        // Reviewed MSI identity and specific technical UI state, not the entire
        // vendor registry root. TortoiseGit keeps personal tool choices/history.
        if(known?.Id=="tortoisegit"&&app.Name==PortableReviewedMsi.TortoiseGit.ProductName&&
            app.Version==PortableReviewedMsi.TortoiseGit.Version&&app.Publisher==PortableReviewedMsi.TortoiseGit.Publisher&&
            app.InventoryId.Equals("LocalMachine|Registry64|"+PortableReviewedMsi.TortoiseGit.ProductCode,StringComparison.OrdinalIgnoreCase)&&
            app.MsiProductCode.Equals(PortableReviewedMsi.TortoiseGit.ProductCode,StringComparison.OrdinalIgnoreCase))
            return new("tortoisegit-ui-state",[],[new(RegistryHive.CurrentUser,RegistryView.Registry64,
                @"Software\TortoiseGit\StatusColumns")],["TortoiseGitProc","TortoiseGitMerge","TortoiseGitBlame","TGitCache"]);
        if (known?.CleanupPolicy is null && app.Publisher.Equals("Microsoft Corporation", StringComparison.OrdinalIgnoreCase))
            return new("unsupported_system_scope", [], [], []);
        var rule = UninstallRuleCatalog.Rules.SingleOrDefault(r => r.Id == known?.CleanupPolicy);
        var roots = rule?.Folders.ToList() ?? [];
        var keys = new List<ResidualKeyLocation>();
        // O catálogo embutido declara somente resíduos exclusivos por usuário.
        // Uma instalação para toda a máquina NÃO concede autoridade para ler
        // ou remover chaves de mesmo nome em HKLM. Em HKCU, Software\Produto
        // usa a visão compartilhada; consultar apenas Registry64 evita duplicação.
        foreach (string key in rule?.RegistryKeys ?? [])
            keys.Add(new(RegistryHive.CurrentUser, RegistryView.Registry64, key));
        string? install = DedicatedInstallRoot(identity, known);
        if (install is not null)
        {
            roots.Add(install);
            // Sem receita: nome exato + comando dentro da instalacao dedicada.
            // A chave ainda exigira um valor de caminho corroborante ANTES e
            // DEPOIS da desinstalacao; nome semelhante sozinho nao autoriza.
            string product = Path.GetFileName(install);
            if (rule is null && SafeProductLeaf(product))
                // A path value does not establish exclusive ownership of an
                // entire machine key. HKLM needs its own reviewed policy;
                // registered-install only probes the current user's shared view.
                keys.Add(new(RegistryHive.CurrentUser, RegistryView.Registry64, @"Software\" + product));
        }
        // Locais canonicos mantidos pelas politicas anteriores, agora no mesmo motor.
        string? leaf = rule?.Id switch { "notepadpp" => "Notepad++", "sumatrapdf" => "SumatraPDF",
            "7zip" => "7-Zip", _ => null };
        if (leaf is not null)
            foreach (var location in new[] { Environment.SpecialFolder.ProgramFiles,
                Environment.SpecialFolder.ProgramFilesX86 })
                roots.Add(Path.Combine(Environment.GetFolderPath(location), leaf));
        string[] processes = known?.Id switch
        {
            "notepadpp" => ["notepad++"], "sumatrapdf" => ["SumatraPDF", "Sumatra-Uninstaller"],
            "sevenzip" => ["7zFM", "7zG", "7z", "7za", "7zr"],
            "obs" => ["obs64", "obs32"],
            "audacity" => ["audacity"], "foobar2000" => ["foobar2000"], _ => []
        };
        return new(rule?.Id ?? (install is null ? "unsupported" : "registered-install"),
            roots.Distinct(Paths).ToArray(), keys.ToArray(), processes);
    }

    // Sem receita: somente uma instalacao dedicada, corroborada pelo comando
    // registrado, nome exato do produto e base conhecida. Nao inventa chaves
    // nem pastas de perfil por semelhanca de nomes.
    internal static string? DedicatedInstallRoot(ResidualAppIdentity app, UnifiedAppRule? known)
    {
        try
        {
            string raw = app.InstallLocation;
            if (string.IsNullOrWhiteSpace(raw))
            {
                var commands = new[] { app.UninstallString, app.QuietUninstallString }
                    .Select(value => UninstallCommand.TryParse(value, out var command) && command.ProductCode is null
                        ? Path.GetDirectoryName(command.FileName) : null)
                    .Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(Paths).ToArray();
                if (commands.Length != 1) return null;
                raw = commands[0]!;
            }
            string path = InstallerFileGuard.ValidateLocalPath(raw).TrimEnd('\\');
            string? parent = Path.GetDirectoryName(path);
            string[] bases = [Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs")];
            if (!bases.Any(b => !string.IsNullOrWhiteSpace(b) && Paths.Equals(b, parent))) return null;
            string leaf = Path.GetFileName(path);
            if (new[] { "Common Files", "WindowsApps", "Microsoft", "Windows", "Shared", "Packages",
                "Windows Defender", "Windows Defender Advanced Threat Protection", "Windows NT", "Windows Mail",
                "Windows Media Player", "Windows Photo Viewer", "NVIDIA Corporation", "Intel", "AMD", "Realtek" }.Contains(leaf, Paths))
                return null;
            string product = Regex.Replace(app.Name, @"\s*\((?:x64|x86|64-bit(?: x64)?|32-bit(?: x86)?)\)$", "",
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            product = Regex.Replace(product, @"\s+v?\d+(?:\.\d+){1,4}$", "",
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            static string Normalize(string value) => new(value.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
            if (Normalize(leaf).Length < 4 ||
                (Normalize(leaf) != Normalize(product) && Normalize(leaf) != Normalize(known?.Name ?? ""))) return null;
            if (!new[] { app.UninstallString, app.QuietUninstallString }.Any(raw =>
                UninstallCommand.TryParse(raw, out var command) && command.ProductCode is null &&
                Within(path, command.FileName))) return null;
            return path;
        }
        catch (Exception ex) when (IntegratedResidualCleanup.Expected(ex)) { return null; }
    }

    internal static string? InkscapeRoot(ResidualAppIdentity identity)
    {
        var policy=ReviewedMsiRemovalFirst.Inkscape;
        var r=new[]{policy.Previous,policy.Target}.SingleOrDefault(x=>identity.Name==x.ProductName&&identity.Publisher==x.Publisher&&identity.Version==x.Version&&
            Paths.Equals(identity.InventoryId,"LocalMachine|Registry64|"+x.ProductCode)&&Paths.Equals(identity.MsiProductCode,x.ProductCode));
        if(r is null)return null;
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),r.RelativeRoot);
        return Paths.Equals(identity.InstallLocation.TrimEnd('\\'),root)?root:null;
    }
    internal static string? ObsRegisteredRoot(ResidualAppIdentity identity)
    {
        var recipe=VerifiedUpdaters.ObsRecipe();
        var a=identity.Entry();
        var layout=UpdateInstallationContract.For(recipe.Identifier);
        if(layout is null||a.Name!="OBS Studio"||a.Version!=recipe.Version||
            !VerifiedUpdaters.MatchesInstalledPublisher(recipe.Identifier,a.Publisher)||
            !Paths.Equals(a.InventoryId,"LocalMachine|Registry32|OBS Studio")||
            a.MsiProductCode.Length!=0||
            (!string.IsNullOrWhiteSpace(a.InstallLocation)&&!UpdateInstallationContract.SamePath(a.InstallLocation,layout.Root))||
            !UninstallCommand.TryParse(a.UninstallString,out var command)||command.ProductCode is not null||
            !Paths.Equals(command.FileName,layout.Uninstaller)||command.Arguments.Length!=0||
            !UninstallCommand.TryParse(a.QuietUninstallString,out var quiet)||quiet.ProductCode is not null||
            !Paths.Equals(quiet.FileName,layout.Uninstaller)||quiet.Arguments!="/S")return null;
        return layout.Root;
    }
    internal static string? KritaRoot(ResidualAppIdentity identity)
    {
        var a=identity.Entry();
        if(a.Publisher!="Krita Foundation"||a.InventoryId!="LocalMachine|Registry64|Krita_x64"||
            a.MsiProductCode.Length!=0||!SignedAutomaticCatalog.RegisteredNameMatches(a.Name,a.Version,"Krita"))return null;
        var expected=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Krita (x64)");
        return Paths.Equals(a.InstallLocation.TrimEnd('\\'),expected)&&
            UninstallCommand.TryParse(a.UninstallString,out var cmd)&&cmd.ProductCode is null&&
            Paths.Equals(cmd.FileName,Path.Combine(expected,"uninstall.exe"))?expected:null;
    }
    private static bool SafeProductLeaf(string leaf) => leaf.Length is >= 4 and <= 100 &&
        leaf.All(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-' or '_' or '+' or '.') &&
        !new[] { "Microsoft", "Windows", "Policies", "Classes", "Common", "Shared", "Software", "Mozilla", "Google" }.Contains(leaf, Paths);

    internal static bool RegistryOwned(ResidualUninstallContext context, RegistryKey key, ResidualKeyLocation? verifiedAddress=null)
    {
        if(context.Policy=="obs-registered-root")
        {
            // The actual installer leaves this HKLM64 leaf with only the default
            // install path even though ARP is HKLM32. Preserve any extra value or child.
            var root=ObsRegisteredRoot(context.App);
            if(root is null||verifiedAddress is null||
                verifiedAddress.Hive!=RegistryHive.LocalMachine||verifiedAddress.View!=RegistryView.Registry64||
                !Paths.Equals(verifiedAddress.Subkey,@"Software\OBS Studio")||
                key.GetSubKeyNames().Length!=0||key.GetValueNames() is not [""]||
                key.GetValueKind("")!=RegistryValueKind.String||
                key.GetValue("",null,RegistryValueOptions.DoNotExpandEnvironmentNames) is not string value)return false;
            return UpdateInstallationContract.SamePath(value,root);
        }
        if(context.Policy=="tortoisegit-ui-state")
        {
            // FromHandle does not retain the registry path. Authenticate the explicit address already opened by ResidualRegistryGuard.
            if(verifiedAddress is null||!IntegratedResidualPolicy.Build(context.App).Keys.Contains(verifiedAddress)||
                key.GetSubKeyNames().Length!=0)return false;
            // Reviewed 2.19.3 generated column widths/order/version only.
            // Unknown values or children preserve the entire key.
            var dwords=new HashSet<string>(["Version","logloglistVersion","logloglist","LogDlgVersion","LogDlg"],Paths);
            var strings=new HashSet<string>(["logloglist_Width","logloglist_Order","LogDlg_Width","LogDlg_Order"],Paths);
            return key.GetValueNames().All(n=>dwords.Contains(n)&&key.GetValueKind(n)==RegistryValueKind.DWord||
                strings.Contains(n)&&key.GetValueKind(n)==RegistryValueKind.String);
        }
        if (context.Policy != "registered-install") return true;
        string? install = DedicatedInstallRoot(context.App, null);
        if (install is null) return false;
        foreach (string name in new[] { "InstallPath", "InstallDir", "InstallLocation", "Path", "ExecutablePath" })
            if (key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is string value)
                try
                {
                    string path = InstallerFileGuard.ValidateLocalPath(value.Trim('"')).TrimEnd('\\');
                    if (Paths.Equals(install, path) || new[] { context.App.UninstallString, context.App.QuietUninstallString }
                        .Any(raw => UninstallCommand.TryParse(raw, out var command) && Paths.Equals(command.FileName, path)))
                        return true;
                }
                catch (Exception ex) when (IntegratedResidualCleanup.Expected(ex)) { }
        return false;
    }

    internal static bool Shared(string root, ResidualAppIdentity app, IReadOnlyCollection<ProgramEntry> inventory)
        => inventory.Any(other => !Paths.Equals(other.InventoryId, app.InventoryId) &&
            (InstallerEngineEvidence.RegistrationOverlaps(root, other) || ResidualReadSafety.PathsOverlap(root, other.InstallLocation) ||
             new[] { other.UninstallString, other.QuietUninstallString }.Any(raw =>
                 UninstallCommand.TryParse(raw, out var command) && command.ProductCode is null && Within(root, command.FileName))));

    internal static bool ProcessesClosed(ResidualUninstallContext context, IEnumerable<ResidualFileEvidence>? files = null)
    {
        try
        {
            var names = context.Processes.Concat((files ?? []).Where(f =>
                Path.GetExtension(f.Path).Equals(".exe", StringComparison.OrdinalIgnoreCase)).Select(f => Path.GetFileNameWithoutExtension(f.Path)))
                .Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(Paths);
            foreach (string name in names)
            {
                var found = Process.GetProcessesByName(name);
                try { if (found.Length != 0) return false; }
                finally { foreach (var process in found) process.Dispose(); }
            }
            return true;
        }
        catch (Exception ex) when (IntegratedResidualCleanup.Expected(ex)) { return false; }
    }

    internal static bool PersonalDirectory(string path) => new[] { "backup", "backups", "recordings", "documents",
        "downloads", "pictures", "music", "videos", "playlists", "saved games", "saves", "projects",
        "steamapps", "games", "gog games", "epic games", "userdata", "libraries", "credentials", "passwords", "wallets",
        "profiles", "profile", "local storage", "session storage", "databases", "cookies", "webstorage" }
        .Contains(Path.GetFileName(path), Paths);

    internal static bool EligibleFile(string path)
    {
        string name = Path.GetFileName(path);
        if (Regex.IsMatch(name, @"^(?:credentials?|passwords?|secrets?|wallets?|logins?|tokens?|accounts?)[._-]",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return false;
        if (name.Equals("SumatraPDF-settings.txt", StringComparison.OrdinalIgnoreCase)) return true;
        // Formatos pessoais, bancos de credenciais, projetos e tipos desconhecidos
        // sao preservados inclusive dentro de uma pasta dedicada ao aplicativo.
        if (new[] { "config.xml", "langs.xml", "shortcuts.xml", "session.xml", "stylers.xml", "contextMenu.xml",
            "nativeLang.xml", "settings.json", "config.json", "global.json", "package.json", "package-lock.json", "preferences.json" }.Contains(name, Paths) ||
            name.EndsWith(".runtimeconfig.json", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith(".deps.json", StringComparison.OrdinalIgnoreCase)) return true;
        return new[] { ".exe", ".dll", ".pdb", ".ini", ".cfg", ".config",
            ".log", ".tmp", ".cache", ".manifest", ".pak", ".qm", ".mo", ".mui" }
            .Contains(Path.GetExtension(name), Paths);
    }
#if GF_PROGRESSIVE
    internal static Func<ResidualAppIdentity, ResidualScope>? SyntheticScope;
#endif
}
internal enum ResidualItemState { Deleted, Absent, Preserved, Failed, AccessDenied, Cancelled }
internal sealed record ResidualItemResult(string Id, string Kind, ResidualItemState State, string Reason, int Error = 0);
internal sealed record IntegratedCleanupResult(string AppId, IReadOnlyList<ResidualItemResult> Items,
    int IntentionallyPreserved, bool Cancelled, bool Verified, IReadOnlyList<ResidualProblem> Problems)
{
    internal int Files => Items.Count(i => i.Kind == "file" && i.State == ResidualItemState.Deleted);
    internal int Directories => Items.Count(i => i.Kind == "directory" && i.State == ResidualItemState.Deleted);
    internal int Keys => Items.Count(i => i.Kind == "registry" && i.State == ResidualItemState.Deleted);
    internal int Failed => Items.Count(i => i.State is ResidualItemState.Failed or ResidualItemState.AccessDenied);
    internal int Preserved => IntentionallyPreserved + Items.Count(i => i.State is not (ResidualItemState.Deleted or ResidualItemState.Absent));
    internal string[] ElevationIds => Items.Where(i => i.State == ResidualItemState.AccessDenied).Select(i => i.Id).ToArray();
}

internal static class IntegratedResidualCleanup
{
    internal const int MaxItems = 5000;
    private const long MaxBytes = 256L * 1024 * 1024;
    internal static bool Expected(Exception ex) => ex is IOException or InvalidDataException or UnauthorizedAccessException or
        System.Security.SecurityException or InvalidOperationException or ArgumentException or
        NotSupportedException or Win32Exception or CryptographicException;
    internal static int Error(Exception ex) => ex is Win32Exception w ? w.NativeErrorCode :
        ex.InnerException is Win32Exception inner ? inner.NativeErrorCode :
        ((uint)ex.HResult & 0xFFFF0000u) == 0x80070000u ? ex.HResult & 0xFFFF : 0;
    private static string Reason(Exception ex, string fallback) => ex is InvalidDataException &&
        new[] { "registry_changed", "file_changed", "directory_changed", "directory_not_empty", "personal_boundary",
            "inventory_changed", "application_present_or_unknown", "application_running", "root_changed", "scan_budget",
            "scan_depth", "shared_or_size_limit" }.Contains(ex.Message, StringComparer.Ordinal)
            ? ex.Message : Error(ex) is 32 or 33 ? "sharing_violation" : Error(ex) == 6800 ? "registry_transaction_conflict" : fallback;
    internal static string Audit(ResidualAppIdentity app, string stage, string state,
        int files = 0, int folders = 0, int keys = 0, int kept = 0, int failed = 0,
        int error = 0, string reason = "none", long milliseconds = 0, bool cancelled = false, string detail = "none", int depth = -1) =>
        FormattableString.Invariant($"DESINSTALACAO.RESIDUOS app={app.TechnicalId} etapa={stage} estado={state} arquivos={files} pastas={folders} chaves={keys} preservados={kept} falhas={failed} erro_windows={error} motivo={reason} duracao_ms={milliseconds} cancelamento={(cancelled ? 1 : 0)} leitura={detail} nivel={depth}");

    internal static string RegistryStage(ResidualKeyEvidence key) => RegistryStage(key.Hive, key.View);
    internal static string RegistryStage(RegistryHive hive, RegistryView view) =>
        (hive == RegistryHive.LocalMachine ? "hklm" : "hkcu") +
        (view == RegistryView.Registry32 ? "32" : "64");

    internal static ResidualUninstallContext Prepare(ProgramEntry app, UninstallSnapshot inventory,
        CancellationToken token = default)
    {
        var identity = ResidualAppIdentity.From(app);
        var scope = IntegratedResidualPolicy.Build(identity);
        var roots = new List<ResidualRootEvidence>();
        var keys = new List<ResidualKeyLocation>();
        var problems = new List<ResidualProblem>();
        var checks = new List<ResidualRegistryObservation>();
        int preserved = 0;
        if (!inventory.Complete || inventory.Items.Count(p => UninstallBatch.SameRegistration(app, p)) != 1)
            return new(identity, scope.Policy, [], [], scope.Processes, 0, [new("prepare", "inventory_incomplete_or_changed")]);
        if(ReviewedMsiRemovalFirst.Registration(identity) is {} tracked&&scope.Policy==tracked.Family.PolicyTag)
        {
            try{
                if(!ReviewedMsiRemovalFirst.MetadataMatches(tracked.Recipe,MsiPackageEvidence.Installed(tracked.Recipe.ProductCode,"machine"))||
                    !ReviewedMsiRemovalFirst.BinaryMatches(tracked.Family,tracked.Recipe.Version,Path.Combine(tracked.Root,tracked.Recipe.RelativeBinary))||
                    IntegratedResidualPolicy.Shared(tracked.Root,identity,inventory.Items))
                    return new(identity,scope.Policy,[],[],scope.Processes,0,[new("prepare","registered_identity_unproven")]);
                foreach(var personal in tracked.Family.PersonalRoots??[])
                    foreach(var path in new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),personal),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),personal)})
                        if(!Missing(path)){preserved++;problems.Add(new("prepare","personal_or_shared_root",Location:path));}
            }catch(Exception ex)when(Expected(ex)){return new(identity,scope.Policy,[],[],scope.Processes,0,[new("prepare","registered_identity_unproven")]);}
        }
        if(scope.Policy==ReviewedSquirrelProfiles.ResidualPolicy)
        {
            if(ReviewedSquirrelProfiles.MatchInstalled(app,inventory.Items)!=ReviewedSquirrelProfiles.Target||
                IntegratedResidualPolicy.Shared(ReviewedSquirrelProfiles.Root,identity,inventory.Items))
                return new(identity,scope.Policy,[],[],scope.Processes,0,[new("prepare","registered_identity_unproven")]);
            var personal=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),ReviewedSquirrelProfiles.Name);
            if(!Missing(personal)){preserved++;problems.Add(new("prepare","personal_or_shared_root",Location:personal));}
        }
        if(scope.Policy=="reviewed-inno-profile-root"&&
            (ReviewedInnoProfiles.Registration(identity) is not {} profile||ReviewedInnoProfiles.MatchInstalled(profile,app,inventory.Items) is null||
             IntegratedResidualPolicy.Shared(profile.Root,identity,inventory.Items)))
            return new(identity,scope.Policy,[],[],scope.Processes,0,[new("prepare","registered_identity_unproven")]);
        if(scope.Policy=="gimp-reviewed-root"&&(!ReviewedUnsignedInstalledExe.MatchInstalled(app,inventory.Items)||
            IntegratedResidualPolicy.Shared(ReviewedUnsignedInstalledExe.Root,identity,inventory.Items)))
            return new(identity,scope.Policy,[],[],scope.Processes,0,[new("prepare","registered_identity_unproven")]);
        if(scope.Policy=="obs-registered-root")
        {
            var recipe=VerifiedUpdaters.ObsRecipe();
            var root=IntegratedResidualPolicy.ObsRegisteredRoot(identity);
            if(root is null||!UpdateInstallationContract.IsSafe(recipe,app,inventory.Items)||
                IntegratedResidualPolicy.Shared(root,identity,inventory.Items)||
                inventory.Items.Any(candidate=>PortableReviewedExe.RelatedManaged(recipe,candidate)))
                return new(identity,scope.Policy,[],[],scope.Processes,0,[new("prepare","registered_identity_unproven")]);
        }
        if(scope.Policy=="krita-registered-root")
        {
            // Authenticate the installed binary BEFORE the uninstaller deletes it.
            var local=AutomaticAppInstallation.ReadByRegisteredCode(app,"Krita",out _);
            if(local is null||!local.Current(inventory.Items)||!IntegratedResidualPolicy.Paths.Equals(local.Root,scope.Roots.Single()))
                return new(identity,scope.Policy,[],[],scope.Processes,0,[new("prepare","registered_identity_unproven")]);
            foreach(var path in new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"krita"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"krita"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"kritarc")})
            {
                try{if(!Missing(path)){preserved++;problems.Add(new("prepare","personal_or_shared_root",Location:path));}}
                catch(Exception ex)when(Expected(ex)){problems.Add(new("prepare","preserved_scope_unreadable",Error(ex),Location:path));}
            }
        }
        if(scope.Policy=="tortoisegit-ui-state")
        {
            try
            {
                using var hive=RegistryKey.OpenBaseKey(RegistryHive.CurrentUser,RegistryView.Registry64);
                using var root=ResidualRegistryGuard.Open(hive,@"Software\TortoiseGit",RegistryView.Registry64);
                if(root!=null)
                {
                    foreach(var child in root.GetSubKeyNames().Where(n=>!n.Equals("StatusColumns",StringComparison.OrdinalIgnoreCase)))
                    {preserved++;problems.Add(new("prepare","personal_registry_preserved"));}
                    if(root.GetValueNames().Length>0){preserved++;problems.Add(new("prepare","personal_registry_preserved"));}
                }
            }
            catch(Exception ex) when(Expected(ex)){problems.Add(new("prepare","preserved_scope_unreadable",Error(ex)));}
        }
        foreach (string path in scope.Roots)
        {
            token.ThrowIfCancellationRequested();
            if (!ResidualPersonalDataBoundary.IsOutside(path) || IntegratedResidualPolicy.Shared(path, identity, inventory.Items))
            { preserved++; problems.Add(new("prepare", "personal_or_shared_root", Location: path)); continue; }
            try
            {
                if (Missing(path)) continue;
                using var held = InstallerFileGuard.PinDirectory(path, allowLeafWrites: true);
                roots.Add(new(path, held.Identities()));
            }
            catch (Exception ex) when (Expected(ex))
            { preserved++; problems.Add(new("prepare", "root_unverifiable", Error(ex), Location: path)); }
        }
        foreach (var address in scope.Keys)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                using var hive = RegistryKey.OpenBaseKey(address.Hive, address.View);
                using var key = ResidualRegistryGuard.Open(hive, address.Subkey, address.View);
                // A politica conhecida e reconsultada apos o fornecedor: uma
                // chave ausente agora pode ser criada durante a desinstalacao.
                if (key is null)
                {
                    checks.Add(new("prepare", address.Hive, address.View, "absent", Subkey: address.Subkey));
                    if (scope.Policy is not ("registered-install" or "obs-registered-root")) keys.Add(address);
                    continue;
                }
                var probe = new ResidualUninstallContext(identity, scope.Policy, roots, [], scope.Processes, 0, []);
                if ((scope.Policy == "registered-install" && roots.Count == 0) || !IntegratedResidualPolicy.RegistryOwned(probe, key,address))
                {
                    preserved++; problems.Add(new("prepare", "ownership_not_proven", Location: address.Subkey));
                    checks.Add(new("prepare", address.Hive, address.View, "preserved", Subkey: address.Subkey)); continue;
                }
                if (!ResidualRegistryGuard.Fingerprint(key, address.View, out _, out _, out var failure))
                {
                    preserved++; problems.Add(RegistryProblem("prepare", address, failure!));
                    checks.Add(RegistryObservation("prepare", address, failure!)); continue;
                }
                checks.Add(new("prepare", address.Hive, address.View, "verified", Subkey: address.Subkey));
                // Somente reter o alvo se sua leitura integral foi comprovada.
                // Falha de fingerprint no preflight não autoriza nova captura.
                keys.Add(address);
            }
            catch (Exception ex) when (Expected(ex))
            {
                // Sem leitura/propriedade comprovada, nenhuma autoridade nova.
                var failure = ResidualRegistryGuard.Failure(ex, "ownership_or_open");
                problems.Add(RegistryProblem("prepare", address, failure));
                checks.Add(RegistryObservation("prepare", address, failure));
            }
        }
        if (scope.Roots.Count + scope.Keys.Count == 0) problems.Add(new("prepare", "coverage_unsupported"));
        return new(identity, scope.Policy, roots.AsReadOnly(), keys.AsReadOnly(), scope.Processes,
            preserved, problems.AsReadOnly(), checks.AsReadOnly());
    }

    internal static IntegratedResidualPlan Capture(ResidualUninstallContext context,
        UninstallSnapshot inventory, CancellationToken token = default)
    {
        var files = new List<ResidualFileEvidence>();
        var folders = new List<ResidualDirectoryEvidence>();
        var keys = new List<ResidualKeyEvidence>();
        var problems = context.Problems.ToList();
        var checks = new List<ResidualRegistryObservation>();
        int preserved = context.Preserved, visited = 0;
        long bytes = 0;
        var clock = Stopwatch.StartNew();
        void Budget()
        {
            token.ThrowIfCancellationRequested();
            if (++visited > MaxItems || clock.Elapsed > TimeSpan.FromSeconds(12))
                throw new InvalidDataException("scan_budget");
        }
        IntegratedResidualPlan Block(string reason) => new(context, [], [], [], preserved, false,
            problems.Append(new ResidualProblem("capture", reason)).ToArray(), checks.AsReadOnly());
        if (!ValidContext(context) || !inventory.Complete ||
            UninstallResiduals.StillInstalled(context.App.Entry(), inventory.Items)) return Block("application_present_or_unknown");
        if (!IntegratedResidualPolicy.ProcessesClosed(context)) return Block("application_running");
        if (context.Policy == "registered-install" && IntegratedResidualPolicy.Build(context.App).Roots.Any(r =>
            IntegratedResidualPolicy.Shared(r, context.App, inventory.Items))) return Block("shared_root");
        try
        {
            bool Visit(string path, ResidualRootEvidence root, int depth)
            {
                Budget();
                if (depth > 16) throw new InvalidDataException("scan_depth");
                if (!IntegratedResidualPolicy.Within(root.Path, path) || !ResidualPersonalDataBoundary.IsOutside(path))
                    throw new InvalidDataException("personal_boundary");
                using var lease = InstallerFileGuard.PinDirectory(path, allowLeafWrites: true);
                var chain = lease.Identities();
                if (!chain.Take(root.Chain.Count).SequenceEqual(root.Chain)) throw new InvalidDataException("root_changed");
                bool emptyAfter = true;
                foreach (string child in Directory.EnumerateFileSystemEntries(path))
                {
                    Budget();
                    var attr = File.GetAttributes(child);
                    if ((attr & FileAttributes.ReparsePoint) != 0)
                    { preserved++; emptyAfter = false; problems.Add(new("capture", "link_preserved", Location: child)); continue; }
                    if ((attr & FileAttributes.Directory) != 0)
                    {
                        if (IntegratedResidualPolicy.PersonalDirectory(child))
                        { preserved++; emptyAfter = false; problems.Add(new("capture", "personal_folder_preserved", Location: child)); }
                        else emptyAfter &= Visit(child, root, depth + 1);
                        continue;
                    }
                    if (!(context.Policy==ReviewedSquirrelProfiles.ResidualPolicy?ReviewedSquirrelProfiles.ResidualPath(child):IntegratedResidualPolicy.EligibleFile(child)))
                    { preserved++; emptyAfter = false; problems.Add(new("capture", "personal_or_unknown_file", Location: child)); continue; }
                    try
                    {
                        using var handle = InstallerFileGuard.OpenResidual(child);
                        var identity = InstallerFileGuard.ReadIdentity(handle);
                        long budget=context.Policy==ReviewedSquirrelProfiles.ResidualPolicy?ReviewedSquirrelProfiles.ResidualBudget:MaxBytes;
                        if (identity.Links != 1 || identity.Size > (ulong)MaxBytes || bytes > budget - (long)identity.Size)
                            throw new InvalidDataException("shared_or_size_limit");
                        string digest=Convert.ToHexString(SHA256.HashData(handle));
                        if(context.Policy==ReviewedSquirrelProfiles.ResidualPolicy&&!ReviewedSquirrelProfiles.ResidualMatches(child,(long)identity.Size,digest))
                        {preserved++;emptyAfter=false;problems.Add(new("capture","ownership_not_proven",Location:child));continue;}
                        bytes += (long)identity.Size;
                        files.Add(new("f" + files.Count, child, (long)identity.Size,
                            digest, identity, chain));
                    }
                    catch (Exception ex) when (Expected(ex))
                    { preserved++; emptyAfter = false; problems.Add(new("capture", "file_unverifiable", Error(ex), Location: child)); }
                }
                if (emptyAfter) folders.Add(new("d" + folders.Count, path, chain));
                return emptyAfter;
            }
            foreach (var root in context.Roots)
            {
                Budget();
                if (IntegratedResidualPolicy.Shared(root.Path, context.App, inventory.Items))
                { preserved++; problems.Add(new("capture", "shared_root", Location: root.Path)); continue; }
                try { if (!Missing(root.Path)) Visit(root.Path, root, 0); }
                catch (Exception ex) when (ex is UnauthorizedAccessException || ex is Win32Exception { NativeErrorCode: 5 })
                { preserved++; problems.Add(new("capture", "root_unreadable", Error(ex), Location: root.Path)); }
            }
            foreach (string path in IntegratedResidualPolicy.Build(context.App).Roots.Except(context.Roots.Select(r => r.Path), IntegratedResidualPolicy.Paths))
            {
                Budget();
                if (!ResidualPersonalDataBoundary.IsOutside(path)) continue;
                try
                {
                    if (!Missing(path)) { preserved++; problems.Add(new("capture", "root_without_preuninstall_identity", Location: path)); }
                }
                catch (Exception ex) when (Expected(ex))
                { problems.Add(new("capture", "root_unreadable", Error(ex), Location: path)); }
            }
            foreach (var location in context.Keys)
            {
                Budget();
                try
                {
                    using var hive = RegistryKey.OpenBaseKey(location.Hive, location.View);
                    using var key = ResidualRegistryGuard.Open(hive, location.Subkey, location.View);
                    if (key is null) { checks.Add(new("capture", location.Hive, location.View, "absent", Subkey: location.Subkey)); continue; }
                    if (!IntegratedResidualPolicy.RegistryOwned(context, key,location))
                    {
                        preserved++; problems.Add(new("capture", "ownership_not_proven", Location: location.Subkey));
                        checks.Add(new("capture", location.Hive, location.View, "preserved", Subkey: location.Subkey)); continue;
                    }
                    if (!ResidualRegistryGuard.Fingerprint(key, location.View, out string digest, out int entries, out var failure))
                    {
                        preserved++; problems.Add(RegistryProblem("capture", location, failure!));
                        checks.Add(RegistryObservation("capture", location, failure!)); continue;
                    }
                    checks.Add(new("capture", location.Hive, location.View, "verified", Subkey: location.Subkey));
                    keys.Add(new("k" + keys.Count, location.Hive, location.View, location.Subkey, digest, entries));
                }
                catch (Exception ex) when (Expected(ex))
                {
                    var failure = ResidualRegistryGuard.Failure(ex, "ownership_or_open");
                    problems.Add(RegistryProblem("capture", location, failure));
                    checks.Add(RegistryObservation("capture", location, failure));
                }
            }
            return new(context, files.AsReadOnly(), folders.AsReadOnly(), keys.AsReadOnly(), preserved,
                true, problems.Distinct().ToArray(), checks.AsReadOnly());
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (Expected(ex))
        { return new(context, [], [], [], preserved, false,
            problems.Append(new ResidualProblem("capture", Reason(ex, "scan_incomplete"), Error(ex))).ToArray(), checks.AsReadOnly()); }
    }

    private static ResidualProblem RegistryProblem(string phase, ResidualKeyLocation key, ResidualRegistryFailure failure) =>
        new(phase + "_" + RegistryStage(key.Hive, key.View), "registry_unreadable", failure.Error, failure.Step, failure.Depth,
            RegistryStage(key.Hive, key.View).ToUpperInvariant() + "\\" + key.Subkey);
    private static ResidualRegistryObservation RegistryObservation(string phase, ResidualKeyLocation key, ResidualRegistryFailure failure) =>
        new(phase, key.Hive, key.View, "unreadable", failure.Step, failure.Depth, failure.Error, key.Subkey);

    internal static bool ValidContext(ResidualUninstallContext context)
    {
        var scope = IntegratedResidualPolicy.Build(context.App);
        return context.Policy == scope.Policy && context.Roots.Count <= 20 && context.Keys.Count <= 40 &&
            (context.Policy != "registered-install" || context.Keys.Count == 0 || context.Roots.Count > 0) &&
            context.Roots.All(r => scope.Roots.Contains(r.Path, IntegratedResidualPolicy.Paths) &&
                r.Chain.Count is > 0 and <= 40 && r.Chain[^1].Path.Equals(r.Path, StringComparison.OrdinalIgnoreCase)) &&
            context.Keys.All(k => scope.Keys.Contains(k)) &&
            scope.Processes.All(p => context.Processes.Contains(p, IntegratedResidualPolicy.Paths));
    }

    internal static bool ValidPlan(IntegratedResidualPlan plan)
    {
        if (!plan.Complete || !ValidContext(plan.Context) || plan.Eligible > MaxItems || plan.Preserved < 0) return false;
        bool Own(string path) => plan.Context.Roots.Any(r => IntegratedResidualPolicy.Within(r.Path, path));
        bool Digest(string value) => value.Length == 64 && value.All(Uri.IsHexDigit);
        var all = plan.Files.Select(f => (f.Id, f.Path)).Concat(plan.Directories.Select(d => (d.Id, d.Path)))
            .Concat(plan.Keys.Select(k => (k.Id, k.Hive + "|" + k.View + "|" + k.Subkey))).ToArray();
        return all.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() == all.Length &&
            all.Select(x => x.Item2).Distinct(IntegratedResidualPolicy.Paths).Count() == all.Length &&
            plan.Files.All(f => f.Id.StartsWith('f') && Own(f.Path) && (plan.Context.Policy==ReviewedSquirrelProfiles.ResidualPolicy?ReviewedSquirrelProfiles.ResidualMatches(f.Path,f.Bytes,f.Digest):IntegratedResidualPolicy.EligibleFile(f.Path)) &&
                Digest(f.Digest) && f.Bytes is >= 0 and <= MaxBytes && f.Identity.Links == 1 &&
                f.Parents.Count is > 0 and <= 40 && f.Parents[^1].Path.Equals(Path.GetDirectoryName(f.Path), StringComparison.OrdinalIgnoreCase)) &&
            plan.Directories.All(d => d.Id.StartsWith('d') && Own(d.Path) &&
                !IntegratedResidualPolicy.PersonalDirectory(d.Path) && d.Chain.Count is > 0 and <= 40 &&
                d.Chain[^1].Path.Equals(d.Path, StringComparison.OrdinalIgnoreCase)) &&
            plan.Keys.All(k => k.Id.StartsWith('k') && Digest(k.Digest) && k.Entries is > 0 and <= 3000 &&
                plan.Context.Keys.Contains(new(k.Hive, k.View, k.Subkey)));
    }

    internal static async Task<IntegratedCleanupResult> DeleteAsync(IntegratedResidualPlan plan, bool consent,
        Func<Task<UninstallSnapshot>> inventory, CancellationToken token = default,
        IReadOnlyCollection<string>? onlyIds = null, Action<string>? audit = null)
    {
        var clock = Stopwatch.StartNew();
        var results = new List<ResidualItemResult>();
        var problems = new List<ResidualProblem>();
        bool cancelled = false;
        var targets = plan.Files.Select(f => (f.Id, Kind: "file"))
            .Concat(plan.Keys.Select(k => (k.Id, Kind: "registry")))
            .Concat(plan.Directories.OrderByDescending(d => d.Path.Length).Select(d => (d.Id, Kind: "directory")))
            .Where(t => onlyIds is null || onlyIds.Contains(t.Id, StringComparer.Ordinal)).ToArray();
        void Set(string id, string kind, ResidualItemState state, string reason, int error = 0)
        {
            results.Add(new(id, kind, state, reason, error));
            var address = kind == "registry" ? plan.Keys.FirstOrDefault(k => k.Id == id) : null;
            string stage = address is null ? kind : RegistryStage(address);
            audit?.Invoke(Audit(plan.Context.App, stage, state.ToString(), error: error, reason: reason));
        }
        if (!RemovalSafetyContract.MayDeleteResidues(consent, ValidPlan(plan),
            plan.Complete, ValidContext(plan.Context)) ||
            onlyIds?.Any(id => !targets.Any(t => t.Id == id)) == true)
        {
            foreach (var t in targets) Set(t.Id, t.Kind, ResidualItemState.Preserved, consent ? "invalid_plan" : "declined");
            return new(plan.Context.App.TechnicalId, results, plan.Preserved, false, false, []);
        }
        // Armar antes da consulta fecha a janela consulta -> inicio do monitor.
        using var monitor = new ResidualRegistrationMonitor();
        UninstallSnapshot? current = null;
        long lastInventory = 0;
        async Task Guard(bool force = false)
        {
            token.ThrowIfCancellationRequested();
            if (force || current is null || monitor.Changed || clock.ElapsedMilliseconds - lastInventory >= 1500)
            {
                monitor.Rearm();
                current = await inventory().ConfigureAwait(false);
                lastInventory = clock.ElapsedMilliseconds;
                token.ThrowIfCancellationRequested();
                if (monitor.Changed) throw new InvalidDataException("inventory_changed");
            }
            if (!current.Complete || UninstallResiduals.StillInstalled(plan.Context.App.Entry(), current.Items) ||
                plan.Context.Roots.Any(r => IntegratedResidualPolicy.Shared(r.Path, plan.Context.App, current.Items)))
                throw new InvalidDataException("application_present_or_unknown");
            if (!IntegratedResidualPolicy.ProcessesClosed(plan.Context, plan.Files))
                throw new InvalidDataException("application_running");
        }
        try
        {
            await Guard(true).ConfigureAwait(false);
            foreach (var target in targets)
            {
                await Guard().ConfigureAwait(false);
                try
                {
#if GF_PROGRESSIVE
                    BeforeTarget?.Invoke(target.Id);
#endif
                    // O teste e o worker atravessam a mesma segunda barreira.
                    await Guard().ConfigureAwait(false);
                    if (target.Kind == "file")
                    {
                        var file = plan.Files.Single(f => f.Id == target.Id);
                        if (Missing(file.Path)) { Set(target.Id, target.Kind, ResidualItemState.Absent, "already_absent"); continue; }
                        if (!ResidualPersonalDataBoundary.IsOutside(file.Path)) throw new InvalidDataException("personal_boundary");
                        using (var parents = InstallerFileGuard.PinDirectory(Path.GetDirectoryName(file.Path)!, allowLeafWrites: true))
                        using (var handle = InstallerFileGuard.OpenResidual(file.Path, deleteAccess: true))
                        {
                            if (!parents.Identities().SequenceEqual(file.Parents) ||
                                InstallerFileGuard.ReadIdentity(handle) != file.Identity ||
                                Convert.ToHexString(SHA256.HashData(handle)) != file.Digest)
                                throw new InvalidDataException("file_changed");
                            await Guard().ConfigureAwait(false);
                            token.ThrowIfCancellationRequested();
                            if (InstallerFileGuard.ReadIdentity(handle) != file.Identity)
                                throw new InvalidDataException("file_changed");
                            InstallerFileGuard.MarkResidualForDeletion(handle);
                        }
                        if (!Missing(file.Path)) throw new IOException("file_remains");
                    }
                    else if (target.Kind == "registry")
                    {
                        var key = plan.Keys.Single(k => k.Id == target.Id);
                        using (var hive = RegistryKey.OpenBaseKey(key.Hive, key.View))
                        using (var held = ResidualRegistryGuard.Open(hive, key.Subkey, key.View))
                        {
                            if (held is null) { Set(target.Id, target.Kind, ResidualItemState.Absent, "already_absent"); continue; }
                            if (!IntegratedResidualPolicy.RegistryOwned(plan.Context, held,new(key.Hive,key.View,key.Subkey)))
                                throw new InvalidDataException("registry_changed");
                        }
                        ResidualRegistryGuard.Delete(key, token);
                        if (!KeyMissing(key)) throw new IOException("registry_remains");
                    }
                    else
                    {
                        var directory = plan.Directories.Single(d => d.Id == target.Id);
                        if (Missing(directory.Path)) { Set(target.Id, target.Kind, ResidualItemState.Absent, "already_absent"); continue; }
                        if (!ResidualPersonalDataBoundary.IsOutside(directory.Path)) throw new InvalidDataException("personal_boundary");
                        if (Directory.EnumerateFileSystemEntries(directory.Path).Any())
                        {
                            bool needsElevation = results.Any(r => r.State == ResidualItemState.AccessDenied &&
                                (plan.Files.Any(f => f.Id == r.Id && IntegratedResidualPolicy.Within(directory.Path, f.Path)) ||
                                 plan.Directories.Any(d => d.Id == r.Id && IntegratedResidualPolicy.Within(directory.Path, d.Path))));
                            Set(target.Id, target.Kind, needsElevation ? ResidualItemState.AccessDenied : ResidualItemState.Preserved,
                                needsElevation ? "permission_dependency" : "directory_not_empty", needsElevation ? 5 : 0);
                            continue;
                        }
                        InstallerFileGuard.DeleteEmptyResidualDirectory(directory.Path, directory.Chain, token);
                        if (!Missing(directory.Path)) throw new IOException("directory_remains");
                    }
                    Set(target.Id, target.Kind, ResidualItemState.Deleted, "absence_verified");
                }
                catch (Exception ex) when (Expected(ex))
                {
                    int error = Error(ex);
                    bool access = ex is UnauthorizedAccessException or System.Security.SecurityException || error == 5;
                    string failureReason = ex is ResidualFileDeleteException deletion
                        ? deletion.Step + (access ? "_access_denied" :
                            error is 32 or 33 ? "_sharing_violation" : "_windows_error")
                        : access ? "permission_required"
                        : Reason(ex, ex is InvalidDataException ? "target_changed_or_unsafe" : "operation_failed");
                    Set(target.Id, target.Kind, access ? ResidualItemState.AccessDenied :
                        ex is InvalidDataException ? ResidualItemState.Preserved : ResidualItemState.Failed,
                        failureReason, error);
                }
            }
            await Guard(true).ConfigureAwait(false);
            // Conferencia final separada da chamada de exclusao. Exists() nao e
            // prova de ausencia quando o Windows negou acesso.
            for (int i = 0; i < results.Count; i++)
            {
                var item = results[i];
                if (item.State is not (ResidualItemState.Deleted or ResidualItemState.Absent)) continue;
                bool absent;
                try
                {
                    absent = item.Kind == "registry" ? KeyMissing(plan.Keys.Single(k => k.Id == item.Id)) :
                        Missing(item.Kind == "file" ? plan.Files.Single(f => f.Id == item.Id).Path :
                            plan.Directories.Single(d => d.Id == item.Id).Path);
                }
                catch (Exception ex) when (Expected(ex)) { absent = false; problems.Add(new("verify", "absence_unverifiable", Error(ex))); }
                if (!absent)
                {
                    results[i] = item with { State = ResidualItemState.Failed, Reason = "target_reappeared" };
                    audit?.Invoke(Audit(plan.Context.App, "verify", "failed", failed: 1, reason: "target_reappeared"));
                }
            }
        }
        catch (OperationCanceledException) { cancelled = true; problems.Add(new("delete", "cancelled")); }
        catch (Exception ex) when (Expected(ex)) { problems.Add(new("delete", Reason(ex, "installation_or_inventory_changed"), Error(ex))); }
        foreach (var target in targets.Where(t => !results.Any(r => r.Id == t.Id)))
            Set(target.Id, target.Kind, cancelled ? ResidualItemState.Cancelled : ResidualItemState.Preserved,
                cancelled ? "cancelled" : "installation_or_inventory_changed");
        bool verified = !cancelled && problems.Count == 0 && results.All(i => i.State is ResidualItemState.Deleted or ResidualItemState.Absent);
        var outcome = new IntegratedCleanupResult(plan.Context.App.TechnicalId, results.AsReadOnly(),
            plan.Preserved, cancelled, verified, problems.AsReadOnly());
        audit?.Invoke(Audit(plan.Context.App, "verify", verified ? "complete" : "partial", outcome.Files,
            outcome.Directories, outcome.Keys, outcome.Preserved, outcome.Failed,
            milliseconds: clock.ElapsedMilliseconds, cancelled: cancelled));
        foreach (var issue in problems) audit?.Invoke(Audit(plan.Context.App, issue.Stage, "blocked", error: issue.Error, reason: issue.Reason));
        return outcome;
    }

    private static bool KeyMissing(ResidualKeyEvidence item)
    {
        using var hive = RegistryKey.OpenBaseKey(item.Hive, item.View);
        using var key = ResidualRegistryGuard.Open(hive, item.Subkey, item.View);
        return key is null;
    }
    internal static bool Missing(string path)
    {
        try { _ = File.GetAttributes(path); return false; }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return true; }
    }
}
internal sealed class ResidualRegistryReadException(string step, int depth, Exception cause)
    : IOException("Registry inspection failed at " + step, cause)
{
    internal string Step { get; } = step;
    internal int Depth { get; } = depth;
}
internal sealed record ResidualRegistryFailure(string Step, int Depth, int Error);

internal static class ResidualRegistryGuard
{
    // Inspecao: KEY_QUERY_VALUE | KEY_ENUMERATE_SUB_KEYS. Nao exigir
    // READ_CONTROL/KEY_NOTIFY para ler; negacao continua sendo erro 5.
    private const int Read = 0x00009, Write = 0x20006, DeleteRight = 0x10000;

    internal static RegistryKey? Open(RegistryKey parent, string child, RegistryView view,
        SafeFileHandle? transaction = null, bool writable = false)
    {
        var parts = child.Split('\\');
        if (parts.Any(p => p.Length == 0 || p is "." or "..")) throw new InvalidDataException("registry_path");
        RegistryKey? current = null;
        try
        {
            for (int i = 0; i < parts.Length; i++)
            {
                RegistryKey? next;
                try { next = OpenSingle(current ?? parent, parts[i], view, transaction, writable && i == parts.Length - 1); }
                catch (Exception ex) when (IntegratedError(ex))
                { throw new ResidualRegistryReadException(i == parts.Length - 1 ? "open_leaf" : "open_parent", i, ex); }
                current?.Dispose(); current = next;
                if (current is null) return null;
                try
                {
                    if (current.GetValueNames().Contains("SymbolicLinkValue", StringComparer.OrdinalIgnoreCase))
                        throw new InvalidDataException("registry_link");
                }
                catch (Exception ex) when (IntegratedError(ex))
                { throw new ResidualRegistryReadException("link_check", i, ex); }
            }
            var result = current; current = null; return result;
        }
        finally { current?.Dispose(); }
    }

    private static RegistryKey? OpenSingle(RegistryKey parent, string child, RegistryView view,
        SafeFileHandle? transaction, bool writable)
    {
        int rights = Read | (int)view | (writable ? Write | DeleteRight : 0);
        // OpenBaseKey marks predefined roots writable in .NET. Its .Handle
        // getter reopens the ROOT with KEY_READ | KEY_WRITE. That incidental
        // write request fails for a standard user before our read-only P/Invoke.
        // Use a borrowed predefined HKEY; never request or close a root handle.
        using var predefined = Predefined(parent);
        var parentHandle = predefined ?? parent.Handle;
        int error = transaction is null
            ? RegOpenKeyExW(parentHandle, child, 8, rights, out var handle)
            : RegOpenKeyTransactedW(parentHandle, child, 8, rights, out handle, transaction, IntPtr.Zero);
        if (error == 2) { handle?.Dispose(); return null; }
        if (error != 0) { handle?.Dispose(); throw new Win32Exception(error); }
        return RegistryKey.FromHandle(handle, view);
    }

    private static SafeRegistryHandle? Predefined(RegistryKey key) => key.Name switch
    {
        "HKEY_CURRENT_USER" => new SafeRegistryHandle((IntPtr)(int)RegistryHive.CurrentUser, ownsHandle: false),
        "HKEY_LOCAL_MACHINE" => new SafeRegistryHandle((IntPtr)(int)RegistryHive.LocalMachine, ownsHandle: false),
        _ => null
    };
    private static bool IntegratedError(Exception ex) => ex is IOException or UnauthorizedAccessException or
        System.Security.SecurityException or InvalidOperationException or ArgumentException or Win32Exception;
    internal static ResidualRegistryFailure Failure(Exception ex, string fallback = "fingerprint", int depth = 0)
    {
        if (ex is ResidualRegistryReadException read)
            return Failure(read.InnerException!, read.Step, read.Depth);
        int error = ex is Win32Exception win ? win.NativeErrorCode :
            ((uint)ex.HResult & 0xFFFF0000u) == 0x80070000u ? ex.HResult & 0xffff : 0;
        return new(fallback, depth, error);
    }
    internal static bool Fingerprint(RegistryKey key, RegistryView view, out string digest, out int entries,
        SafeFileHandle? transaction = null, bool reserve = false) =>
        Fingerprint(key, view, out digest, out entries, out _, transaction, reserve);

    internal static bool Fingerprint(RegistryKey key, RegistryView view, out string digest, out int entries,
        out ResidualRegistryFailure? failure, SafeFileHandle? transaction = null, bool reserve = false)
    {
        ResidualRegistryFailure? observed = null;
        bool complete = RegistryTreeFingerprint.TryCapture(key, 3000, out digest, out entries,
            openChild: (parent, name) => Open(parent, name, view, transaction, writable: reserve),
            beforeKey: reserve ? Reserve : null, throwOnFailure: reserve,
            onFailure: (step, depth, ex) => observed = ex is ResidualRegistryReadException read
                ? new("open_child", depth + read.Depth, Failure(ex).Error) : Failure(ex, step, depth));
        failure = observed;
        return complete;
    }

    // Uma abertura transacionada somente para leitura NAO impede que uma
    // escrita externa posterior seja incorporada antes da primeira escrita.
    // Reservar cada chave por uma escrita/remoção privada na transacao adquire
    // a barreira de escrita antes do hash. O marcador nunca fica visivel fora
    // da transacao e nao altera o conteudo usado no fingerprint.
    private static void Reserve(RegistryKey key)
    {
        string marker;
        do { marker = "__GF_CLEANUP_" + Guid.NewGuid().ToString("N"); }
        while (key.GetValueNames().Contains(marker, StringComparer.OrdinalIgnoreCase));
        int error = RegSetValueExW(key.Handle, marker, 0, 4, [0, 0, 0, 0], 4);
        if (error != 0) throw new Win32Exception(error);
        error = RegDeleteValueW(key.Handle, marker);
        if (error != 0) throw new Win32Exception(error);
    }

    internal static bool Delete(ResidualKeyEvidence item, CancellationToken token)
    {
        using var transaction = CreateTransaction(IntPtr.Zero, IntPtr.Zero, 0, 0, 0, 10000, null);
        if (transaction.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            using var hive = RegistryKey.OpenBaseKey(item.Hive, item.View);
            using var key = Open(hive, item.Subkey, item.View, transaction, writable: true);
            if (key is null) return false;
            if (!Fingerprint(key, item.View, out string digest, out int entries, transaction, reserve: true) ||
                digest != item.Digest || entries != item.Entries)
                throw new InvalidDataException("registry_changed");
#if GF_PROGRESSIVE
            BeforeCommit?.Invoke(item);
#endif
            token.ThrowIfCancellationRequested();
            // RegDeleteTree no handle transacionado remove o conteudo. A chave
            // raiz exige RegDeleteKeyTransacted, nunca Registry.DeleteSubKeyTree.
            int error = RegDeleteTreeW(key.Handle, null);
            if (error != 0) throw new Win32Exception(error);
            using var rootHandle = Predefined(hive)!;
            error = RegDeleteKeyTransactedW(rootHandle, item.Subkey, (int)item.View, 0, transaction, IntPtr.Zero);
            if (error != 0) throw new Win32Exception(error);
            token.ThrowIfCancellationRequested();
            if (!CommitTransaction(transaction)) throw new Win32Exception(Marshal.GetLastWin32Error());
            return true;
        }
        finally { RollbackTransaction(transaction); } // inocuo apos commit; fecha tambem em cancelamento
    }

#if GF_PROGRESSIVE
    internal static Action<ResidualKeyEvidence>? BeforeCommit;
#endif

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegOpenKeyExW(SafeRegistryHandle key, string subkey, int options,
        int access, out SafeRegistryHandle result);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegOpenKeyTransactedW(SafeRegistryHandle key, string subkey, int options,
        int access, out SafeRegistryHandle result, SafeFileHandle transaction, IntPtr extended);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegDeleteTreeW(SafeRegistryHandle key, string? subkey);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegSetValueExW(SafeRegistryHandle key, string name, int reserved, int type, byte[] data, int bytes);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegDeleteValueW(SafeRegistryHandle key, string name);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegDeleteKeyTransactedW(SafeRegistryHandle key, string subkey,
        int view, int reserved, SafeFileHandle transaction, IntPtr extended);
    [DllImport("ktmw32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern SafeFileHandle CreateTransaction(IntPtr security, IntPtr id, int options,
        int isolation, int flags, int timeout, string? description);
    [DllImport("ktmw32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CommitTransaction(SafeFileHandle transaction);
    [DllImport("ktmw32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RollbackTransaction(SafeFileHandle transaction);
}

// Quatro notificacoes recursivas substituem um inventario completo por arquivo.
// Qualquer mudanca invalida a fotografia e exige nova consulta antes de excluir.
internal sealed class ResidualRegistrationMonitor : IDisposable
{
    private readonly List<(RegistryKey Key, EventWaitHandle Event)> watches = [];
    internal ResidualRegistrationMonitor()
    {
        try
        {
            foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                // Observar o pai tambem detecta a criacao de Uninstall ausente.
                var key = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall") ??
                    root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion");
                if (key is null) throw new IOException("inventory_watch_unavailable");
                var signal = new EventWaitHandle(false, EventResetMode.ManualReset);
                watches.Add((key, signal));
                Arm(key, signal);
            }
        }
        catch { Dispose(); throw; }
    }
    internal bool Changed => watches.Any(w => w.Event.WaitOne(0));
    internal void Rearm()
    {
        foreach (var w in watches)
            if (w.Event.WaitOne(0)) { w.Event.Reset(); Arm(w.Key, w.Event); }
    }
    private static void Arm(RegistryKey key, EventWaitHandle signal)
    {
        int error = RegNotifyChangeKeyValue(key.Handle, true, 0x1000000F, signal.SafeWaitHandle, true);
        if (error != 0) throw new Win32Exception(error);
    }
    public void Dispose()
    {
        foreach (var w in watches) { w.Key.Dispose(); w.Event.Dispose(); }
        watches.Clear();
    }
    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key,
        [MarshalAs(UnmanagedType.Bool)] bool subtree, int filter, SafeWaitHandle signal,
        [MarshalAs(UnmanagedType.Bool)] bool asynchronous);
}

internal static class ResidualReadSafety {
    internal static bool IsLocalAbsolute(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
            path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal) ||
            path.Contains('\0') || path.Split('\\', '/').Any(p => p is "." or "..")) return false;
        return !OperatingSystem.IsWindows() ||
            (path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' &&
             path[2] == '\\' && !path[2..].Contains(':'));
    }
    internal static bool PathsOverlap(string? first, string? second)
    {
        if (!IsLocalAbsolute(first) || !IsLocalAbsolute(second)) return false;
        try
        {
            string a = Path.GetFullPath(first!).TrimEnd('\\', '/');
            string b = Path.GetFullPath(second!).TrimEnd('\\', '/');
            return a.Equals(b, StringComparison.OrdinalIgnoreCase) ||
                a.StartsWith(b + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                b.StartsWith(a + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException) { return false; }
    }
}
internal static class UninstallResiduals {
    internal static bool StillInstalled(ProgramEntry original, IReadOnlyCollection<ProgramEntry> installed)
    {
        if (installed.Any(p =>
            (!string.IsNullOrWhiteSpace(original.MsiProductCode) &&
                original.MsiProductCode.Equals(p.MsiProductCode, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(original.InventoryId) &&
                original.InventoryId.Equals(p.InventoryId, StringComparison.OrdinalIgnoreCase)) ||
            ResidualReadSafety.PathsOverlap(original.InstallLocation, p.InstallLocation))) return true;
        // Mesmo ID em todas as etapas: se uma variante continua instalada,
        // o software NÃO está removido e nenhum resíduo pode ser apagado.
        var identity = ApplicationIdentityCatalog.Resolve(original.Name, original.Publisher);
        if(identity?.Id=="tortoisegit"&&installed.Any(p=>p.Name.StartsWith("TortoiseGit",StringComparison.OrdinalIgnoreCase)))return true;
        if (identity is not null &&
            (ApplicationIdentityCatalog.IsStillInstalled(original.Name, original.Publisher,
                installed.Select(p => (p.Name, p.Publisher))) ||
             installed.Any(p => identity.Names.Any(n =>
                 ApplicationIdentityCatalog.NameMatches(p.Name, n)))))
            return true;
        // Fallback conservador para instalações não classificadas.
        if (original.Name.StartsWith("Notepad++", StringComparison.OrdinalIgnoreCase))
            return installed.Any(p => p.Name.StartsWith("Notepad++", StringComparison.OrdinalIgnoreCase));
        if (original.Name.Equals("SumatraPDF", StringComparison.OrdinalIgnoreCase))
            return installed.Any(p => p.Name.Equals("SumatraPDF", StringComparison.OrdinalIgnoreCase));
        return installed.Any(p => p.Name.Equals(original.Name, StringComparison.OrdinalIgnoreCase));
    }

}
