using GerenciadorAplicativos;

internal static class Work2AppProjectionTests
{
    internal static void Run(Action<bool, string> check)
    {
        var gate = new AppListProjection();
        int calls = 0, inventory = 0, shown = -1;
        void Project() { calls++; shown = inventory; }
        check(!gate.Flush(true, Project) && calls == 0, "Entrada limpa não projeta novamente.");
        for (int i = 1; i <= 100; i++)
        {
            inventory = i;
            gate.MarkDirty();
            check(!gate.Flush(false, Project) && calls == 0, "Página oculta não projeta inventário.");
        }
        check(gate.Flush(true, Project) && shown == 100 && calls == 1, "Entrada projeta uma vez o estado vigente.");
        check(!gate.Flush(true, Project) && calls == 1, "Reentrada sem mudanças não reprojeta.");
        inventory = 101;
        gate.MarkDirty();
        check(gate.Flush(true, Project) && shown == 101 && calls == 2, "Página ativa recebe atualização imediata.");
        gate.MarkDirty();
        bool failed = false;
        try { gate.Flush(true, () => throw new InvalidOperationException("synthetic")); }
        catch (InvalidOperationException ex) when (ex.Message == "synthetic") { failed = true; }
        check(failed && gate.Flush(true, Project) && calls == 3, "Falha preserva atualização pendente para nova tentativa.");
        gate.MarkDirty();
        check(gate.Flush(true, () => { gate.MarkDirty(); check(!gate.Flush(true, Project), "Reentrada não duplica projeção em curso."); }), "Projeção externa concluída.");
        check(gate.Flush(true, Project) && calls == 4 && !gate.Flush(true, Project), "Invalidar durante projeção não perde atualização.");
    }
}
