namespace GerenciadorAplicativos;
internal static class PortableOperationStatus
{
    // Only the footer is shortened; results, full state and history are intact.
    // Runs only when state changes; no per-navigation parsing.
    internal static string FooterSummary(string value)
    {
        int end=value.AsSpan().IndexOfAny('\r','\n');
        return end<0?value:value[..end];
    }
}
