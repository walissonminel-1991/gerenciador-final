namespace GerenciadorAplicativos;

internal sealed record DriverPackageLink(string InfName, int Devices, int Versions, bool ConflictingSignatures);
internal sealed record DriverPackageLinkResult(IReadOnlyList<DriverPackageLink> Packages, int WithoutInf, bool Partial);

// Apenas vinculos relatados pelo WMI; nao equivale ao Driver Store completo.
internal static class DriverPackageLinks
{
    internal static bool IsValidInf(string name) => name.Length is > 4 and <= 255 &&
        char.IsAsciiLetterOrDigit(name[0]) && !name.Contains("..", StringComparison.Ordinal) &&
        name.EndsWith(".inf", StringComparison.OrdinalIgnoreCase) &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');
    // Observed from native DEVPKEY_Device_DriverInfPath on actual devnodes:
    // oem<digits>.--- is not an INF and its meaning is not inferred. Preserve
    // it as an opaque association, not a file/path and never an eligible package.
    // Any numeric OEM identity collision is ambiguous and must be protected.
    private static bool OemIndex(string name,string suffix,out uint index)
    {
        index=0;
        if(name.Length<=3+suffix.Length||name.Length>255||
           !name.StartsWith("oem",StringComparison.OrdinalIgnoreCase)||
           !name.EndsWith(suffix,StringComparison.OrdinalIgnoreCase))return false;
        var digits=name.AsSpan(3,name.Length-3-suffix.Length);
        foreach(char c in digits)if(!char.IsAsciiDigit(c))return false;
        return uint.TryParse(digits,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out index);
    }
    internal static bool IsOpaqueOemBinding(string name)=>OemIndex(name,".---",out _);
    internal static bool MayBindPackage(string binding,string inf)
    {
        if(!IsValidInf(inf))return false;
        if(binding.Equals(inf,StringComparison.OrdinalIgnoreCase))return true;
        // Numeric aliases are possible bindings for the removal guard, not
        // proof of equal packages. Never delete on a spelling difference.
        return (OemIndex(binding,".---",out uint ambiguous)||OemIndex(binding,".inf",out ambiguous))&&
            OemIndex(inf,".inf",out uint published)&&ambiguous==published;
    }
    internal static DriverPackageLinkResult Analyze(DriverInventoryResult inventory)
    {
        // Dispositivos PnP sem linha em Win32_PnPSignedDriver nao sao
        // associacoes de pacote e nao devem inflar o contador de INFs ausentes.
        var signedEntries = inventory.Items.Where(d => !d.WithoutSignedDriverAssociation).ToArray();
        var eligible = signedEntries.Where(d => IsValidInf(d.InfName)).ToArray();
        var packages = eligible.GroupBy(d => d.InfName, StringComparer.OrdinalIgnoreCase)
            .Select(g => new DriverPackageLink(g.Key,
                g.Select(d => d.DeviceId).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                g.Select(d => d.Version).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                g.Any(d => d.Signed == true) && g.Any(d => d.Signed == false)))
            .OrderBy(x => x.InfName, StringComparer.OrdinalIgnoreCase).ToArray();
        bool conflictingDevice=signedEntries.Where(d=>!string.IsNullOrWhiteSpace(d.DeviceId))
            .GroupBy(d=>d.DeviceId.Trim(),StringComparer.OrdinalIgnoreCase)
            .Any(g=>g.Select(d=>d.InfName.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Skip(1).Any());
        bool incomplete=inventory.Partial||signedEntries.Any(d=>string.IsNullOrWhiteSpace(d.DeviceId))||
            conflictingDevice||packages.Any(p=>p.Versions>1||p.ConflictingSignatures);
        return new(packages, signedEntries.Length - eligible.Length, incomplete);
    }
}
