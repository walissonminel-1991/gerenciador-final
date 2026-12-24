using System.Globalization;
namespace GerenciadorAplicativos;
internal static class V269AppOrdering
{
    internal static DateOnly? ParseRegistryDate(object? value) =>
        value is string s && s.Length == 8 &&
        DateOnly.TryParseExact(s, "yyyyMMdd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) && date.Year>=1980 ? date : null;

    }
