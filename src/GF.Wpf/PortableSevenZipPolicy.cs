using System.Diagnostics;
namespace GerenciadorAplicativos;
internal static class PortableSevenZipPolicy {
private const string SevenZipDigest = "9B697F65ECC2D9B0152F5EE96D72DDE522A7827690349D9307935DACF40F42EC";
    private const string SevenZipId = "sevenzip-exe-x64-26.06";
    private static readonly Version SevenZipTarget = new(26, 6, 0, 0);
    private static readonly Uri SevenZipExe = new("https://github.com/ip7z/7zip/releases/download/26.06/7z2606-x64.exe");
    internal static string Digest => SevenZipDigest; internal static Version Target => SevenZipTarget; internal static Uri Url => SevenZipExe; internal static string TargetLabel => SevenZipTarget.Major.ToString(System.Globalization.CultureInfo.InvariantCulture)+"."+SevenZipTarget.Minor.ToString("D2",System.Globalization.CultureInfo.InvariantCulture);
internal static bool IsSevenZipRegistryCandidate(PortableApp entry)
    {
        var match = System.Text.RegularExpressions.Regex.Match(entry.Name,
            @"^7-Zip\s+(?<version>\d+(?:\.\d+){1,3})\s+\(x64\)$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase |
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        if (!match.Success || !entry.Publisher.Equals("Igor Pavlov", StringComparison.OrdinalIgnoreCase) ||
            !entry.InventoryId.Equals("LocalMachine|Registry64|7-Zip", StringComparison.OrdinalIgnoreCase) ||
            !TryVersion(match.Groups["version"].Value, out var named) ||
            !TryVersion(entry.Version, out var installed) || installed != named)
            return false;
        string canonical = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "7-Zip");
        string registered = entry.InstallLocation.Trim().TrimEnd(Path.DirectorySeparatorChar);
        string uninstaller = entry.UninstallString.Trim().Trim('"');
        return registered.Equals(canonical, StringComparison.OrdinalIgnoreCase) &&
            uninstaller.Equals(Path.Combine(canonical, "Uninstall.exe"), StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsSevenZipExeInstallation(PortableApp entry)
    {
        if (!IsSevenZipRegistryCandidate(entry)) return false;
        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "7-Zip");
        try
        {
            if (!Directory.Exists(directory) ||
                (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) return false;
            foreach (string name in new[] { "7zFM.exe", "7z.exe", "7z.dll", "Uninstall.exe" })
            {
                string file = Path.Combine(directory, name);
                if (!File.Exists(file) || (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) return false;
            }
            // EXE sem arquivo funcional corresponde ao incidente real de instalacao quebrada.
            var information = FileVersionInfo.GetVersionInfo(Path.Combine(directory, "7zFM.exe"));
            return TryVersion(information.FileVersion, out var actual) &&
                TryVersion(entry.Version, out var expected) && actual == expected;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            ArgumentException or NotSupportedException) { return false; }
    }

    internal static bool SingleSevenZipRegistration(PortableApp chosen, IEnumerable<PortableApp> inventory)
    {
        if (!IsSevenZipExeInstallation(chosen)) return false;
        var family = inventory.Where(x => x.Name.StartsWith("7-Zip", StringComparison.OrdinalIgnoreCase) &&
            (x.Name.Length == 5 || !char.IsLetterOrDigit(x.Name[5]))).ToArray();
        return family.Length == 1 &&
            family[0].InventoryId.Equals(chosen.InventoryId, StringComparison.OrdinalIgnoreCase);
    }

    internal static bool TryVersion(string? value, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        var parts = (value ?? "").Trim().TrimStart('v', 'V').Split('.');
        if (parts.Length < 2 || parts.Length > 4 || parts.Any(x => !int.TryParse(x, out int n) || n < 0))
            return false;
        string padded = string.Join(".", parts.Concat(Enumerable.Repeat("0", 4 - parts.Length)));
        if (!Version.TryParse(padded, out var parsed) || parsed is null) return false;
        version = parsed;
        return true;
    }

    }