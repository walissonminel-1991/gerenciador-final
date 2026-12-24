namespace GerenciadorAplicativos;
internal sealed record V269CpuNominal(string Microarchitecture, int BaseMhz,
    int BoostMhz, int? L3MiB, string? Socket, uint Cores, uint Threads, string Source);

internal static class V269CpuSpecCatalog
{
    private const string Release = "https://www.amd.com/en/newsroom/press-releases/2022-3-15-amd-launches-the-ultimate-gaming-processor-brings.html";
    private const string Support = "https://www.amd.com/en/support/downloads/drivers.html/processors/ryzen/ryzen-5000-series/";
    private static readonly Dictionary<string, V269CpuNominal> Models = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AMD Ryzen 7 5700X"] = new("Zen 3 (Vermeer)",3400,4600,32,"AM4",8,16,Support+"amd-ryzen-7-5700x.html"),
        ["AMD Ryzen 5 5600"] = new("Zen 3 (Vermeer)",3500,4400,32,"AM4",6,12,Support+"amd-ryzen-5-5600.html"),
        ["AMD Ryzen 5 5600X"] = new("Zen 3 (Vermeer)",3700,4600,32,"AM4",6,12,Support+"amd-ryzen-5-5600x.html"),
        ["AMD Ryzen 5 5600G"] = new("Zen 3 (Cezanne)",3900,4400,16,"AM4",6,12,Support+"amd-ryzen-5-5600g.html"),
        ["AMD Ryzen 5 5500"] = new("Zen 3",3600,4200,null,null,6,12,Release),
        ["AMD Ryzen 5 4500"] = new("Zen 2",3600,4100,null,null,6,12,Release),
        ["AMD Ryzen 3 4100"] = new("Zen 2",3800,4000,null,null,4,8,Release),
        ["AMD Ryzen 5 4600G"] = new("Zen 2",3700,4200,null,null,6,12,Release)
    };

    internal static V269CpuNominal? Resolve(WindowsCpuSocket cpu)
    {
        if (cpu.ReportedArchitecture != "x64" || cpu.ReportedName is not { } raw ||
            cpu.PhysicalCores is not { } cores || cpu.LogicalProcessors is not { } threads)
            return null;
        string name = string.Join(" ", raw.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        // Aceitar somente sufixos conhecidos do identificador WMI.
        string coreSuffix = " " + cores + "-Core Processor";
        if (name.EndsWith(coreSuffix, StringComparison.OrdinalIgnoreCase))
            name = name[..^coreSuffix.Length];
        else if (name.EndsWith(" with Radeon Graphics", StringComparison.OrdinalIgnoreCase))
            name = name[..^" with Radeon Graphics".Length];
        if (!Models.TryGetValue(name, out var value) || cores != value.Cores ||
            threads != value.Threads) return null;
        return value;
    }
}

internal sealed record V269BoardNominal(string Chipset, string Socket, string Source);
internal static class V269BoardSpecCatalog
{
    internal static V269BoardNominal? Resolve(WindowsMotherboard board)
    {
        if (board.Manufacturer is { } msi && (msi.Equals("Micro-Star International Co., Ltd.",StringComparison.OrdinalIgnoreCase)||msi.Equals("MSI",StringComparison.OrdinalIgnoreCase))&&
            (string.Equals(board.Product,"MPG B550 GAMING PLUS (MS-7C56)",StringComparison.OrdinalIgnoreCase)||string.Equals(board.Product,"MPG B550 GAMING PLUS",StringComparison.OrdinalIgnoreCase)))
            return new("AMD B550","AM4","https://www.msi.com/Motherboard/MPG-B550-GAMING-PLUS/Specification");
        if (board.Manufacturer is not { } manufacturer ||
            !(manufacturer.Equals("ASUSTeK COMPUTER INC.", StringComparison.OrdinalIgnoreCase) ||
              manufacturer.Equals("ASUS", StringComparison.OrdinalIgnoreCase)))
            return null;
        if (string.Equals(board.Product, "TUF GAMING B550-PLUS", StringComparison.OrdinalIgnoreCase))
            return new("AMD B550", "AM4", "https://www.asus.com/us/motherboards-components/motherboards/all-series/tuf-gaming-b550-plus/techspec/");
        if (string.Equals(board.Product, "TUF GAMING B550-PLUS (WI-FI)", StringComparison.OrdinalIgnoreCase))
            return new("AMD B550", "AM4", "https://www.asus.com/us/motherboards-components/motherboards/all-series/tuf-gaming-b550-plus-wi-fi/techspec/");
        return null;
    }
}

