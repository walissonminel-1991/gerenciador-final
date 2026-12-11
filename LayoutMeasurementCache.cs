namespace GerenciadorAplicativos;

// Cache local e limitado de medidas puras. Nenhuma decisão operacional.
internal sealed class LayoutMeasurementCache<TKey, TValue> where TKey : notnull
{
    private readonly Dictionary<TKey, TValue> _values = new();
    private readonly int _capacity;

    internal LayoutMeasurementCache(int capacity)
    {
        if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
        _capacity = capacity;
    }

    internal int Count => _values.Count;

    internal TValue GetOrMeasure(TKey key, Func<TKey, TValue> measure)
    {
        if (_values.TryGetValue(key, out var value)) return value;
        // Falhas não produzem medidas válidas nem descartam o cache existente.
        value = measure(key);
        if (_values.Count >= _capacity) _values.Clear();
        _values[key] = value;
        return value;
    }
}
