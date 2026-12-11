namespace GerenciadorAplicativos;

// Política dimensional pura: recebe as medidas físicas do host e não acessa HWND.
internal static class V269SystemHeaderPolicy
{
    internal readonly record struct Plan(int Columns, int Rows, int SearchWidth, int HistoryWidth, int Height);

    internal static Plan Measure(int width, int wideThreshold, int mediumThreshold,
        int searchWidth, int historyWidth, int rowHeight)
    {
        int columns = width >= wideThreshold ? 3 : width >= mediumThreshold ? 2 : 1;
        int rows = 4 - columns;
        return new(columns, rows, columns == 3 ? searchWidth : 0,
            columns == 3 ? historyWidth : 0, rows * rowHeight);
    }
}
