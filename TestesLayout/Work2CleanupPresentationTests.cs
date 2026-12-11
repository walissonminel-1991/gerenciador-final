using GerenciadorAplicativos;

internal static class Work2CleanupPresentationTests
{
    internal static void Run(Action<bool, string> check)
    {
        var state = new CleanupPresentationState();
        string[] keys = ["clean-user-temp", "clean-windows-temp", "clear-update-cache", "clean-directx-cache", "empty-recycle-bin"];
        foreach (string key in keys)
            check(state.Get(key) == "Aguardando análise" && !state.IsWorking(key, true) && !state.IsWorking(key, false), "Estado inicial sem controles");
        foreach (string key in keys)
        {
            state.Set(key, "Analisando…");
            check(state.IsWorking(key, true) && !state.IsWorking(key, false), "Progresso de análise por categoria");
            state.Set(key, "Prévia · 42 arquivos");
            check(!state.IsWorking(key, true) && state.Get(key) == "Prévia · 42 arquivos", "Resultado impede progresso atrasado");
            state.Set(key, "Limpando…");
            check(state.IsWorking(key, false) && !state.IsWorking(key, true), "Progresso de execução por categoria");
            foreach (string final in new[] { "Concluída", "Cancelada", "Resultado inconclusivo", "Parcial", "Pasta ausente" })
            {
                state.Set(key, final);
                check(state.Get(key) == final && !state.IsWorking(key, false) && !state.IsWorking(key, true), "Resultado preservado sem inferir execução");
            }
        }
        state.Set(keys[0], "Analisando · 12 examinados");
        foreach (string other in keys.Skip(1))
            check(state.Get(other) == "Pasta ausente" && !state.IsWorking(other, true), "Categorias independentes");
        state.Summary = "Prévia incompleta";
        check(state.Summary == "Prévia incompleta" && state.Get(keys[0]) == "Analisando · 12 examinados", "Resumo independente dos resultados");
    }
}
