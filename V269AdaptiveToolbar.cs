using System.Drawing;
using System.Windows.Forms;

namespace GerenciadorAplicativos;

// Layout partilhado por Aplicativos e Drivers. As dimensões são físicas
// (mesma unidade do ClientSize e do TextRenderer). Não recria controles.
internal sealed class V269AdaptiveToolbar
{
    internal enum Mode { Inline, TwoRows, Stacked }
    internal readonly record struct Plan(Mode Mode, int Verify, int Sort, int Details, int Rows);

    internal static Plan Measure(int width, int verify, int search, int sort,
        int details, int sortPreferred, bool showDetails)
    {
        int d = showDetails ? details : 0;
        if (width >= verify + search + sort + d)
            return new(Mode.Inline, verify,
                Math.Min(Math.Max(sort, sortPreferred), width - verify - search - d), d, 1);
        int first = Math.Max(verify, d);
        if (width >= first + Math.Max(search, sort))
            return new(Mode.TwoRows, first, 0, 0, 2);
        return new(Mode.Stacked, 0, 0, 0, showDetails ? 4 : 3);
    }

    private (Plan Plan, int Height, bool Details)? _last;
    private bool _applying;

    internal void Fit(TableLayoutPanel root, TableLayoutPanel bar, Control verify,
        Control search, ComboBox sort, Control details, bool showDetails, int scale)
    {
        if (_applying || root.IsDisposed || bar.IsDisposed) return;
        int S(int n) => V269AppTable.Scale(n, scale, root.DeviceDpi);
        int TextWidth(Control control, string text) =>
            TextRenderer.MeasureText(text, control.Font, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
        int verifyWidth = Math.Max(S(115), TextWidth(verify, verify.Text) + S(22) + verify.Margin.Horizontal);
        int detailsWidth = Math.Max(S(82), TextWidth(details, details.Text) + S(18) + details.Margin.Horizontal);
        int searchWidth = S(140);
        int sortWidth = Math.Max(S(120), TextWidth(sort, sort.Text) + S(28) + sort.Margin.Horizontal);
        // Reservar a maior opção evita corte após mudar a ordenação,
        // mesmo quando a largura do painel não sofreu alteração.
        foreach (object item in sort.Items)
            sortWidth = Math.Max(sortWidth, TextWidth(sort, sort.GetItemText(item)) + S(28) + sort.Margin.Horizontal);
        int preferred = Math.Max(S(150), sortWidth);
        var plan = Measure(Math.Max(1, root.ClientSize.Width - root.Padding.Horizontal - bar.Margin.Horizontal),
            verifyWidth, searchWidth, sortWidth, detailsWidth, preferred, showDetails);
        int rowHeight = Math.Max(S(44), Math.Max(verify.Font.Height + verify.Margin.Vertical + S(10),
            Math.Max(details.Font.Height + details.Margin.Vertical + S(10),
            sort.PreferredHeight + sort.Margin.Vertical + S(6))));
        var next = (plan, rowHeight, showDetails);
        if (_last == next) return;

        _applying = true;
        root.SuspendLayout();
        bar.SuspendLayout();
        try
        {
            // Expandir antes de mover, encolher apenas depois. As mesmas
            // instâncias preservam foco, handlers e estado dos filtros.
            bar.RowCount = Math.Max(bar.RowCount, plan.Rows);
            bar.ColumnStyles[0].Width = plan.Verify;
            bar.ColumnStyles[2].Width = plan.Sort;
            bar.ColumnStyles[3].Width = plan.Details;
            void Move(Control c, int col, int row, int span = 1)
            {
                if (bar.GetColumnSpan(c) != 1) bar.SetColumnSpan(c, 1);
                var cell = bar.GetCellPosition(c);
                if (cell.Column != col || cell.Row != row)
                    bar.SetCellPosition(c, new TableLayoutPanelCellPosition(col, row));
                if (span != 1) bar.SetColumnSpan(c, span);
            }
            details.Visible = showDetails;
            switch (plan.Mode)
            {
                case Mode.Inline:
                    Move(verify, 0, 0); Move(search, 1, 0);
                    Move(sort, 2, 0); Move(details, 3, 0);
                    break;
                case Mode.TwoRows:
                    Move(verify, 0, 0); Move(search, 1, 0);
                    Move(sort, showDetails ? 1 : 0, 1, showDetails ? 1 : 2);
                    Move(details, showDetails ? 0 : 3, showDetails ? 1 : 0);
                    break;
                default:
                    Move(verify, 1, 0); Move(search, 1, 1); Move(sort, 1, 2);
                    Move(details, showDetails ? 1 : 3, showDetails ? 3 : 0);
                    break;
            }
            bar.RowCount = plan.Rows;
            bar.RowStyles.Clear();
            for (int i = 0; i < plan.Rows; i++)
                bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / plan.Rows));
            root.RowStyles[0].Height = rowHeight * plan.Rows;
            _last = next;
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
