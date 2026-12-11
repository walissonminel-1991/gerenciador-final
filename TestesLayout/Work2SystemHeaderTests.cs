using GerenciadorAplicativos;

internal static class Work2SystemHeaderTests
{
    internal static void Run(Action<bool, string> check)
    {
        foreach (int scale in new[] { 90, 100, 110 })
        foreach (int dpi in new[] { 96, 120, 144, 192 })
        foreach (int fontHeight in new[] { 14, 25, 45 })
        {
            int S(int n) => Math.Max(1, (int)Math.Round(n * scale * dpi / 9600d));
            int row = Math.Max(S(34), fontHeight + S(10));
            V269SystemHeaderPolicy.Plan Measure(int width) =>
                V269SystemHeaderPolicy.Measure(width,S(475),S(270),S(174),S(98),row);
            foreach (int width in new[] { 1, S(270)-1, S(270), S(475)-1, S(475), S(475)+100 })
            {
                var plan = Measure(width);
                int expected = width >= S(475) ? 3 : width >= S(270) ? 2 : 1;
                check(plan.Columns == expected && plan.Rows == 4-expected && plan.Height == plan.Rows * row,
                    "Cabeçalho conserva transições e altura em DPI/escala/fonte.");
                check(plan.SearchWidth == (expected == 3 ? S(174) : 0) && plan.HistoryWidth == (expected == 3 ? S(98) : 0),
                    "Larguras físicas só reservadas no modo horizontal.");
                check(plan == Measure(width), "Plano idêntico não exige nova aplicação.");
            }
            check(Measure(S(475)) == Measure(S(475)+100), "Viewport maior no mesmo modo não reconstrói cabeçalho.");
        }
        var normal=V269SystemHeaderPolicy.Measure(1000,475,270,174,98,34);
        var scaled=V269SystemHeaderPolicy.Measure(1000,594,338,218,123,43);
        check(normal.Columns==scaled.Columns && normal!=scaled && scaled.SearchWidth==218 && scaled.HistoryWidth==123,
            "Mudança de DPI no mesmo modo invalida larguras antigas.");
        var largerFont=V269SystemHeaderPolicy.Measure(1000,475,270,174,98,50);
        check(normal.Columns==largerFont.Columns && normal!=largerFont && largerFont.Height==50,
            "Mudança de fonte no mesmo modo invalida altura antiga.");
    }
}
