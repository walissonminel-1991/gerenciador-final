namespace GerenciadorAplicativos;

// Estado da apresentação por categoria; não autoriza nem executa limpeza.
// A sessão do host conserva os resultados sem exigir rótulos WinForms.
internal sealed class CleanupPresentationState
{
    private readonly Dictionary<string, string> _rows = new(StringComparer.Ordinal);
    internal string Summary { get; set; } = string.Empty;
    internal string Get(string task) => _rows.TryGetValue(task, out var text) ? text : "Aguardando análise";
    internal void Set(string task, string text) => _rows[task] = text;
    internal bool IsWorking(string task, bool preview) =>
        Get(task).StartsWith(preview ? "Analisando" : "Limpando", StringComparison.Ordinal);
}
