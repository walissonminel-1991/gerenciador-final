using System.Drawing;
namespace GerenciadorAplicativos;
internal sealed record GfResourceMonitorSnapshot(DateTimeOffset CapturedAtUtc,
    double? CpuPercent, double? GpuPercent, double? RamPercent, double? VramPercent,
    double? CpuTemperature, double? GpuTemperature,
    double? CpuThermalLimit = null, double? GpuThermalLimit = null,
    string? GpuIdentity = null, GfThermalEvidence? GpuThermalEvidence = null, long Generation = 0,
    GfMonitorMetricTimes? MetricTimes = null, string? GpuDisplayName = null);

internal enum GfMeterKind { Usage, Temperature, Progress, InvertedProgress }
internal enum GfMeterState { Unavailable, Running, Indeterminate, Success, Failed, Cancelled }

internal readonly record struct GfMeterFrame(double? Fraction, Color Color, GfMeterState State, bool Immediate = false,
    GfMeterKind? ScaleKind = null, double? ScalePosition = null);

internal static class GfMeterScale
{
    internal static (Color Blue, Color Green, Color Yellow, Color Red) Colors(V269Theme theme) =>
        V269VisualTokens.MeterFillColors;
    internal static (Color Blue, Color Green, Color Yellow, Color Red) InkColors(V269Theme theme) =>
        V269VisualTokens.MeterInkColors(theme);

    internal static Color Mix(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        int C(int x, int y) => (int)Math.Round(x + (y - x) * t);
        return Color.FromArgb(C(a.R, b.R), C(a.G, b.G), C(a.B, b.B));
    }

    internal static Color UsageColor(double percent, V269Theme theme) =>
        ScaleColor(GfMeterKind.Usage, percent, theme);

    internal static Color ScaleColor(GfMeterKind kind, double position, V269Theme theme) =>
        ScaleColorCore(kind,position,Colors(theme));

    internal static Color InkScaleColor(GfMeterKind kind, double position, V269Theme theme) =>
        ScaleColorCore(kind,position,InkColors(theme));

    internal static Color InkColor(GfMeterFrame frame, V269Theme theme)
    {
        var (blue,green,_,red) = InkColors(theme);
        return frame.State switch
        {
            GfMeterState.Success => green,
            GfMeterState.Failed => red,
            GfMeterState.Indeterminate => blue,
            GfMeterState.Running when frame.ScaleKind is { } kind && frame.ScalePosition is double position =>
                InkScaleColor(kind,position,theme),
            _ => V269VisualTokens.ForTheme(theme).SecondaryText
        };
    }

    private static Color ScaleColorCore(GfMeterKind kind,double position,
        (Color Blue,Color Green,Color Yellow,Color Red) colors)
    {
        position = Math.Clamp(position,0,100);
        var (blue,green,yellow,red) = colors;
        return kind switch
        {
            GfMeterKind.Progress => blue,
            GfMeterKind.InvertedProgress => position <= 35 ? Mix(red,yellow,position/35) :
                Mix(yellow,blue,(position-35)/65),
            _ => position <= 40 ? blue : position <= 60 ? Mix(blue,green,(position-40)/20)
                : position <= 75 ? Mix(green,yellow,(position-60)/15) : Mix(yellow,red,(position-75)/25)
        };
    }

    // Limites térmicos pertencem ao mesmo componente e ao mesmo tipo de sensor.
    // Valores genéricos são apenas referência cromática, nunca diagnóstico.
    internal static bool ValidThermalLimit(double? limit) =>
        limit is double l && double.IsFinite(l) && l >= 70 && l <= 125;

    internal static double ThermalIndex(double celsius, double? limit)
    {
        double green = ValidThermalLimit(limit) ? limit!.Value - 25 : 60;
        double yellow = ValidThermalLimit(limit) ? limit!.Value - 10 : 78;
        double red = ValidThermalLimit(limit) ? limit!.Value : 95;
        return celsius <= 40 ? 40 : celsius <= green ? 40 + 20 * (celsius - 40) / (green - 40)
            : celsius <= yellow ? 60 + 15 * (celsius - green) / (yellow - green)
            : Math.Min(100, 75 + 25 * (celsius - yellow) / (red - yellow));
    }

    internal static bool Valid(double? value, GfMeterKind kind) =>
        value is double v && double.IsFinite(v) &&
        (kind == GfMeterKind.Temperature ? v >= -40 && v <= 150 : v >= 0 && v <= 100);

    internal static GfMeterFrame Frame(GfMeterKind kind, double? value, V269Theme theme,
        double? limit = null, GfMeterState state = GfMeterState.Running)
    {
        var (blue, green, yellow, red) = Colors(theme);
        Color neutral = V269VisualTokens.ForTheme(theme).SecondaryText;
        if (state == GfMeterState.Failed) return new(null, red, state, true);
        if (state == GfMeterState.Cancelled) return new(null, neutral, state, true);
        bool progress = kind is GfMeterKind.Progress or GfMeterKind.InvertedProgress;
        if (state == GfMeterState.Success && progress) return new(1, green, state, true);
        if (state == GfMeterState.Indeterminate && progress) return new(null, blue, state);
        if (state != GfMeterState.Running || !Valid(value, kind))
            return new(null, neutral, GfMeterState.Unavailable, true);
        double v = value!.Value;
        if (kind == GfMeterKind.Temperature)
        {
            bool known = ValidThermalLimit(limit);
            double index = ThermalIndex(v, limit);
            return new(Math.Clamp(v / (known ? limit!.Value : 95), 0, 1),
                ScaleColor(kind, index, theme), state, known && v >= limit!.Value, kind, index);
        }
        if (kind == GfMeterKind.Usage) return new(v / 100, UsageColor(v, theme), state, ScaleKind: kind, ScalePosition: v);
        // A opção invertida é explicitamente visual. Verde fica reservado ao
        // sucesso confirmado; 100% recebido de um provedor não prova conclusão.
        return new(v / 100, ScaleColor(kind, v, theme), state, ScaleKind: kind, ScalePosition: v);
    }
}

// EMA temporal; preserva número bruto separado e reinicia em ausência, troca
// de identidade ou lacuna. Limite térmico comprovado é atendido imediatamente.
internal sealed class GfMeterSmoother
{
    private double? _value;
    private DateTimeOffset? _at;
    internal void Reset() { _value = null; _at = null; }
    internal double? Update(double? raw, DateTimeOffset at, GfMeterKind kind,
        double seconds, double? thermalLimit = null)
    {
        if (!GfMeterScale.Valid(raw, kind)) { Reset(); return null; }
        double v = raw!.Value;
        if (_at is DateTimeOffset old && at <= old) return _value;
        double elapsed = _at is DateTimeOffset last ? (at - last).TotalSeconds : 0;
        bool critical = kind == GfMeterKind.Temperature && GfMeterScale.ValidThermalLimit(thermalLimit) && v >= thermalLimit!.Value;
        _value = _value is null || elapsed > 10 || critical || seconds <= 0
            ? v : _value.Value + (v - _value.Value) * (1 - Math.Exp(-elapsed / seconds));
        _at = at;
        return _value;
    }
}

// Controle nativo independente de motores. Timer exclusivamente visual,
// somente enquanto uma transição/indicador indeterminado está visível.
internal enum V269Page
{
    Inicio,
    Aplicativos,
    Drivers,
    Limpeza,
    Reparo,
    Sistema,
    Inicializacao,
    Configuracoes
}

internal enum V269DriverGlyph
{
    Chip, Monitor, Audio, Bluetooth, Ethernet, WiFi, Storage, Usb, Headset, Gamepad, Plug, Shield
}

internal static class V269DriverVisuals
{
    internal static string Category(DriverInventoryEntry item) =>
        DriverHardwareSupport.Label(DriverHardwareSupport.CategoryOf(item));

    internal static V269DriverGlyph Glyph(DriverInventoryEntry item)
    {
        var name = DriverHardwareCatalog.DisplayName(item);
        string pnp = item.ReportedPnpClass.ToUpperInvariant();
        if (pnp == "BLUETOOTH" || name.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase))
            return V269DriverGlyph.Bluetooth;
        if (pnp == "MONITOR") return V269DriverGlyph.Monitor;
        if (pnp == "USB") return V269DriverGlyph.Usb;
        if (pnp == "SECURITYDEVICES") return V269DriverGlyph.Shield;
        return DriverHardwareSupport.CategoryOf(item) switch
        {
            DriverHardwareCategory.Graphics => V269DriverGlyph.Monitor,
            DriverHardwareCategory.Audio => name.Contains("Headset", StringComparison.OrdinalIgnoreCase)
                ? V269DriverGlyph.Headset : V269DriverGlyph.Audio,
            DriverHardwareCategory.Network => name.Contains("Wireless", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Wi-Fi", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("WLAN", StringComparison.OrdinalIgnoreCase)
                    ? V269DriverGlyph.WiFi : V269DriverGlyph.Ethernet,
            DriverHardwareCategory.Storage => V269DriverGlyph.Storage,
            DriverHardwareCategory.GameInput => V269DriverGlyph.Gamepad,
            DriverHardwareCategory.Peripherals => V269DriverGlyph.Plug,
            DriverHardwareCategory.Firmware => V269DriverGlyph.Shield,
            _ => V269DriverGlyph.Chip
        };
    }

    }
internal static class StaWorker
{
    public static Task<T> Run<T>(Func<T> action)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { completion.TrySetResult(action()); }
            catch (Exception ex) { completion.TrySetException(ex); }
        }) { IsBackground = true, Name = "Gerenciador - consulta Windows" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }
}

