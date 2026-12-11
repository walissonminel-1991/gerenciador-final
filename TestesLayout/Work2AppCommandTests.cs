using GerenciadorAplicativos;

internal static class Work2AppCommandTests
{
    internal static void Run(Action<bool, string> check)
    {
        var state = new AppCommandPresentation();
        check(state.Text == "Verificar" && state.Enabled && state.ActionsEnabled, "Estado inicial sem view");
        foreach (string caption in new[] { "Atualizando lista...", "Cancelar consulta", "Cancelar espera", "Cancelar download", "Verificar" })
        foreach (bool enabled in new[] { false, true })
        foreach (bool actions in new[] { false, true })
        {
            state.ActionsEnabled = actions;
            state.Update(caption, enabled);
            check(state.Text == caption && state.Enabled == enabled && state.ActionsEnabled == actions, "Projeção preserva comando e trava independentes");
            state.Update(null, !enabled);
            check(state.Text == caption && state.Enabled != enabled && state.ActionsEnabled == actions, "Atualizar habilitação não altera legenda nem trava");
            state.Update("Verificar", null);
            check(state.Text == "Verificar" && state.Enabled != enabled && state.ActionsEnabled == actions, "Atualizar legenda não libera operação");
        }
    }
}
