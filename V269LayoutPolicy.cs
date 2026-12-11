namespace GerenciadorAplicativos;

// Política sem HWND, GDI, serviços ou dependências Windows.
// Este mesmo arquivo é compilado pelo produto e pelo teste net10.0.
internal sealed partial class V269AdaptiveToolbar
{
    internal enum Mode { Inline, Overflow, TwoRows, Stacked }
    internal readonly record struct Plan(Mode Mode, int Verify, int Sort, int Details,
        int More, int Rows, bool SortInMenu);

    internal static Plan Measure(int width, int verify, int search, int sort,
        int details, int sortPreferred, bool showDetails, int more = 44)
    {
        int d = showDetails ? details : 0;
        if (width >= verify + search + sort + d)
            return new(Mode.Inline, verify,
                Math.Min(Math.Max(sort, sortPreferred), width - verify - search - d), d, 0, 1, false);
        if (width >= verify + search + d + more)
            return new(Mode.Overflow, verify, 0, d, more, 1, true);
        int first = Math.Max(verify, d);
        if (width >= first + Math.Max(search, sort))
            return new(Mode.TwoRows, first, 0, 0, 0, 2, false);
        // Em largura insuficiente para o combo, usar o menu também no modo
        // empilhado. Não comprimir os nomes das opções até ficarem ilegíveis.
        return new(Mode.Stacked, 0, 0, 0, 0, showDetails ? 4 : 3, width < sort);
    }
}

internal static class V269LayoutPolicy
{
    // Keep the navigation actions visible before allocating space to the optional footer.
    internal static (int RowHeight, int RequiredHeight, bool Scroll, bool Footer) FitNavigationRows(
        int available, int fixedHeight, int count, int desiredRow, int minimumRow, int footerHeight)
    {
        bool footer = footerHeight > 0 && fixedHeight + count * minimumRow + footerHeight <= available;
        int fixedBudget = fixedHeight + (footer ? footerHeight : 0);
        int row = Math.Max(minimumRow, Math.Min(desiredRow, (available - fixedBudget) / count));
        int required = fixedBudget + count * row;
        return (row, required, required > available, footer);
    }

    internal static (int RowHeight, int RequiredHeight, bool Scroll) NavigationViewport(
        int available, int fixedHeight, int count, int requestedRow, int minimumRow)
    {
        int row = Math.Max(requestedRow, minimumRow);
        int required = fixedHeight + count * row;
        return (row, required, required > available);
    }
}
