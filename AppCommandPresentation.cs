namespace GerenciadorAplicativos;

// Estado exclusivamente visual, sem autoridade sobre operações ou tokens.
internal sealed class AppCommandPresentation
{
    internal string Text { get; private set; } = "Verificar";
    internal bool Enabled { get; private set; } = true;
    internal bool ActionsEnabled { get; set; } = true;

    internal void Update(string? text, bool? enabled)
    {
        if (text is not null) Text = text;
        if (enabled is bool value) Enabled = value;
    }
}
