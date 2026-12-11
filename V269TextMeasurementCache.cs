using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace GerenciadorAplicativos;

// Uma instância por superfície/cartão; chaves incluem fonte por identidade,
// texto, DPI e todas as restrições/flags da medição GDI.
internal sealed class V269TextMeasurementCache
{
    private readonly LayoutMeasurementCache<Key, Size> _cache = new(64);

    private readonly record struct Key(string Text, Font Font, int Dpi, Size Constraint, TextFormatFlags Flags, bool Unbounded)
    {
        public bool Equals(Key other) => Text == other.Text && ReferenceEquals(Font, other.Font) &&
            Dpi == other.Dpi && Constraint == other.Constraint && Flags == other.Flags && Unbounded == other.Unbounded;
        public override int GetHashCode() => HashCode.Combine(Text, RuntimeHelpers.GetHashCode(Font), Dpi, Constraint, Flags, Unbounded);
    }

    internal Size Measure(string text, Font font, int dpi, Size constraint, TextFormatFlags flags) =>
        _cache.GetOrMeasure(new(text, font, dpi, constraint, flags, false),
            static key => TextRenderer.MeasureText(key.Text, key.Font, key.Constraint, key.Flags));

    // Preservar o overload original sem restrição, inclusive os flags implícitos.
    internal Size Measure(string text, Font font, int dpi) =>
        _cache.GetOrMeasure(new(text, font, dpi, Size.Empty, TextFormatFlags.Default, true),
            static key => TextRenderer.MeasureText(key.Text, key.Font));
}
