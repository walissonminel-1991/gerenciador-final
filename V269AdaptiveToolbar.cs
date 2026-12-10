using System.Drawing;
using System.Windows.Forms;

namespace GerenciadorAplicativos;

// Política Priority+: ações de consulta/cancelamento e detalhes permanecem
// diretas; a ordenação secundária passa ao menu nativo quando necessário.
internal sealed class V269AdaptiveToolbar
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

    private (Plan Plan, int Height, bool Details)? _last;
    private bool _applying;
    private V269AppToolbarButton? _more;
    private ContextMenuStrip? _openMenu;
    private V269AppearanceOptions? _moreAppearance;

    // Menu construído sob demanda; as opções e os handlers continuam
    // pertencendo ao ComboBox original. Nenhum estado paralelo de ordenação.
    internal static ContextMenuStrip CreateSortMenu(ComboBox sort)
    {
        var menu = new ContextMenuStrip { AccessibleName = "Mais opções de ordenação" };
        var caption = new ToolStripLabel("Ordenar por") { Enabled = false };
        menu.Items.Add(caption);
        for (int i = 0; i < sort.Items.Count; i++)
        {
            int index = i;
            object option = sort.Items[i];
            var item = new ToolStripMenuItem(sort.GetItemText(option))
            {
                Checked = sort.SelectedIndex == index,
                Enabled = sort.Enabled
            };
            item.Click += (_, _) =>
            {
                if (!sort.IsDisposed && sort.Enabled && index < sort.Items.Count &&
                    Equals(sort.Items[index], option))
                    sort.SelectedIndex = index;
            };
            menu.Items.Add(item);
        }
        return menu;
    }

    private V269AppToolbarButton EnsureMore(TableLayoutPanel bar, ComboBox sort)
    {
        if (_more is not null) return _more;
        var more = new V269AppToolbarButton("…")
        {
            Name = bar.Name + "Overflow", AccessibleName = "Mais opções de ordenação",
            AccessibleDescription = "Abre todas as opções de ordenação disponíveis",
            Margin = new Padding(3, 3, 0, 3), Visible = false,
            Enabled = sort.Enabled, TabStop = false
        };
        _more = more;
        bar.ColumnCount = 5;
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));
        bar.Controls.Add(more, 4, 0);
        sort.EnabledChanged += (_, _) =>
        {
            if (!more.IsDisposed) more.Enabled = sort.Enabled;
        };
        more.Click += (_, _) =>
        {
            if (!sort.Enabled || sort.IsDisposed) return;
            _openMenu?.Dispose();
            var menu = CreateSortMenu(sort);
            _openMenu = menu;
            // Manter o menu fechado até o próximo uso ou Dispose do host.
            // Não destruir o HWND no meio da notificação nativa Closed.
            menu.Show(more, new Point(0, more.Height));
        };
        bar.Disposed += (_, _) =>
        {
            var menu = _openMenu;
            _openMenu = null;
            menu?.Dispose();
        };
        return more;
    }

    internal void Fit(TableLayoutPanel root, TableLayoutPanel bar, Control verify,
        Control search, ComboBox sort, Control details, bool showDetails,
        V269AppearanceOptions appearance, params string[] verifyCaptions)
    {
        if (_applying || root.IsDisposed || bar.IsDisposed) return;
        int S(int n) => V269AppTable.Scale(n, appearance.InterfacePercent, root.DeviceDpi);
        int TextWidth(Control control, string text) =>
            TextRenderer.MeasureText(text, control.Font, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
        // Reservar também as legendas transitórias de cancelamento.
        int verifyWidth = Math.Max(S(115), TextWidth(verify, "Verificar") + S(33) + verify.Margin.Horizontal);
        verifyWidth = Math.Max(verifyWidth, TextWidth(verify, verify.Text) + S(22) + verify.Margin.Horizontal);
        foreach (string caption in verifyCaptions)
            verifyWidth = Math.Max(verifyWidth, TextWidth(verify, caption) + S(22) + verify.Margin.Horizontal);
        int detailsWidth = Math.Max(S(82), TextWidth(details, details.Text) + S(18) + details.Margin.Horizontal);
        int searchWidth = S(140);
        int sortWidth = Math.Max(S(120), TextWidth(sort, sort.Text) + S(36) + sort.Margin.Horizontal);
        foreach (object item in sort.Items)
            sortWidth = Math.Max(sortWidth, TextWidth(sort, sort.GetItemText(item)) + S(36) + sort.Margin.Horizontal);
        int preferred = Math.Max(S(150), sortWidth);
        int moreWidth = S(48);
        var plan = Measure(Math.Max(1, root.ClientSize.Width - root.Padding.Horizontal - bar.Margin.Horizontal),
            verifyWidth, searchWidth, sortWidth, detailsWidth, preferred, showDetails, moreWidth);
        int editorHeight = search.Controls.OfType<TextBox>().FirstOrDefault()?.PreferredHeight ?? search.Font.Height;
        int rowHeight = Math.Max(S(44), Math.Max(verify.Font.Height + verify.Margin.Vertical + S(10),
            Math.Max(details.Font.Height + details.Margin.Vertical + S(10),
            Math.Max(sort.PreferredHeight + sort.Margin.Vertical + S(6), editorHeight + search.Margin.Vertical + S(10)))));
        var next = (plan, rowHeight, showDetails);
        if (_last == next && _moreAppearance == appearance) return;

        _applying = true;
        root.SuspendLayout();
        bar.SuspendLayout();
        try
        {
            var more = EnsureMore(bar, sort);
            if (_moreAppearance != appearance)
            {
                more.ApplyOptions(appearance);
                _moreAppearance = appearance;
            }
            if (_last == next) return;
            bool focusSort = sort.ContainsFocus;
            bool focusMore = more.ContainsFocus;
            if (!plan.SortInMenu && _openMenu is { } openMenu) openMenu.Close();
            bar.RowCount = Math.Max(bar.RowCount, plan.Rows);
            bar.ColumnStyles[0].Width = plan.Verify;
            bar.ColumnStyles[2].Width = plan.Sort;
            bar.ColumnStyles[3].Width = plan.Details;
            bar.ColumnStyles[4].Width = plan.More;
            void Move(Control control, int col, int row, int span = 1)
            {
                if (bar.GetColumnSpan(control) != 1) bar.SetColumnSpan(control, 1);
                var cell = bar.GetCellPosition(control);
                if (cell.Column != col || cell.Row != row)
                    bar.SetCellPosition(control, new TableLayoutPanelCellPosition(col, row));
                if (span != 1) bar.SetColumnSpan(control, span);
            }
            details.Visible = showDetails;
            if (plan.SortInMenu && sort.IsHandleCreated && sort.DroppedDown) sort.DroppedDown = false;
            sort.Visible = !plan.SortInMenu;
            sort.TabStop = !plan.SortInMenu;
            more.Visible = plan.SortInMenu;
            more.TabStop = plan.SortInMenu;
            switch (plan.Mode)
            {
                case Mode.Inline:
                case Mode.Overflow:
                    Move(verify, 0, 0); Move(search, 1, 0);
                    Move(sort, 2, 0); Move(details, 3, 0); Move(more, 4, 0);
                    break;
                case Mode.TwoRows:
                    Move(verify, 0, 0); Move(search, 1, 0);
                    Move(sort, showDetails ? 1 : 0, 1, showDetails ? 1 : 2);
                    Move(details, showDetails ? 0 : 3, showDetails ? 1 : 0);
                    Move(more, 4, 0);
                    break;
                default:
                    Move(verify, 1, 0); Move(search, 1, 1);
                    Move(sort, plan.SortInMenu ? 2 : 1, 2);
                    Move(more, plan.SortInMenu ? 1 : 4, plan.SortInMenu ? 2 : 0);
                    Move(details, showDetails ? 1 : 3, showDetails ? 3 : 0);
                    break;
            }
            bar.RowCount = plan.Rows;
            bar.RowStyles.Clear();
            for (int i = 0; i < plan.Rows; i++)
                bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / plan.Rows));
            root.RowStyles[0].Height = rowHeight * plan.Rows;
            _last = next;
            if (focusSort && plan.SortInMenu && more.CanFocus) more.Focus();
            else if (focusMore && !plan.SortInMenu && sort.CanFocus) sort.Focus();
        }
        finally
        {
            try { bar.ResumeLayout(true); }
            finally
            {
                try { root.ResumeLayout(true); }
                finally { _applying = false; }
            }
        }
    }
}
