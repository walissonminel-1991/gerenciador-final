using System.Drawing;
using System.Windows.Forms;

namespace GerenciadorAplicativos;

internal sealed partial class MainForm
{
    // Mantem a rolagem somente na pagina. O painel de discos exige uma
    // segunda medicao depois que o Windows entrega as unidades locais.
    private Action? _relayoutCleaning;
    private Action? _relayoutRepair;
    private Action? _relayoutSystem;

    private Action? _fitV269CleanupDiskSection;
    private TableLayoutPanel? _v269CleanupDiskSection;
    private int DiskPanelHeight(int width)
    {
        if (_diskCards is not { IsDisposed: false } disks || _diskSummary is not { IsDisposed: false } summary) return 0;
        _fitV269CleanupDiskSection?.Invoke();
        int S(int x) => V269AppTable.Scale(x,_v269Appearance.InterfacePercent,DeviceDpi);
        int reportHeight=CleanupReportHeight(width);
        var section=_v269CleanupDiskSection;
        if(section is not null)
        {
            int summaryHeight=disks.Content.Controls.Count>0&&!_refreshingDisks&&
                !summary.Text.StartsWith("Não foi possível",StringComparison.Ordinal)?0:
                Math.Max(S(12),summary.Font.Height+2);
            if(section.RowStyles[4].Height!=summaryHeight)section.RowStyles[4].Height=summaryHeight;
        }
        int fixedRows=section is null?S(160):section.Padding.Vertical+
            section.RowStyles.Cast<RowStyle>().Where((row,index)=>index!=3&&index!=5).Sum(row=>(int)Math.Ceiling(row.Height));
        int area=Math.Max(1,width-(section?.Padding.Horizontal??S(26))-disks.Content.Padding.Horizontal);
        int cards=disks.Content.Controls.OfType<V269CleanupDiskCard>()
            .Sum(card=>card.HeightForWidth(area)+S(8));
        return fixedRows + reportHeight + Math.Max(S(6),cards+disks.Content.Padding.Vertical);
    }

    // A pagina inteira rola quando necessario, mas nunca acrescenta barras
    // independentes a conjuntos de ferramentas e a unidades.
    private Control ScrollablePage(Control content, Func<int, int> minimumHeight,
        bool trackCleaning = false, bool trackRepair = false, bool trackSystem = false)
    {
        var host = new DarkScrollableFlow { Dock = DockStyle.Fill, Margin = Padding.Empty,
            IsPageViewport = true, BackColor = AppServices.Background };
        bool themedTools = trackCleaning || trackRepair || trackSystem;
        if (themedTools)
        {
            host.Name = trackCleaning ? "V269CleanupViewport" : trackRepair ? "V269RepairViewport" : "V269SystemViewport";
            host.ApplyCleanupSurface(_v269Appearance.Theme);
        }
        host.Content.Padding = Padding.Empty;
        host.Content.WrapContents = false;
        content.Dock = DockStyle.None;
        content.Margin = Padding.Empty;
        host.Content.Controls.Add(content);
        bool arranging = false;
        bool selectionPending = false;
        Size lastArrangedSize = Size.Empty;
        void Arrange(string origin)
        {
            if (arranging || host.IsDisposed || (trackSystem && !host.Visible)) return;
            // Views inativas não precisam medir dados ou responder ao resize.
            // A inicialização e a aba selecionada (inclusive na bandeja) mantêm
            // o percurso anterior; VisibleChanged mede os dados atuais ao retornar.
            if (!host.Visible && origin != "Initialize" &&
                ((trackCleaning && _nav.SelectedPage != V269Page.Limpeza) ||
                 (trackRepair && _nav.SelectedPage != V269Page.Reparo))) return;
            if (themedTools && _nav.IsPageLayoutTransition)
            {
                // VisibleChanged pode preceder o Dock definitivo da página.
                // A seleção faz todas as mudanças de geometria numa transação
                // síncrona; medir uma vez ao finalizar, com os dados atuais.
                selectionPending = true;
                return;
            }
            arranging = true;
            try
            {
                // Evita barras que surgiam so porque o quadro interno tinha
                // 3 px de margem tecnica. A largura usa o espaco efetivo,
                // mas nao desativa a rolagem quando o conteudo ultrapassa.
                int scrollbar = (int)Math.Ceiling(14d * host.DeviceDpi / 96d);
                int width = Math.Max(1, host.ClientSize.Width - (themedTools ? 0 : scrollbar));
                int MeasureAt(int available, string pass)
                {
                    host.RecordPageMeasurement(origin, pass, available, content.Width);
                    // Mudar Width pode disparar layout antes de PerformLayout.
                    // Processar ambos como um passe para esta largura.
                    if (themedTools && content.Width != available)
                    {
                        content.SuspendLayout();
                        try { content.Width = available; }
                        finally { content.ResumeLayout(false); }
                    }
                    else if (content.Width != available) content.Width = available;
                    content.PerformLayout();
                    return minimumHeight(available);
                }
                int required=MeasureAt(width,"candidate");
                if(themedTools && required>host.ClientSize.Height)
                {
                    // Só reservar a largura real da barra quando existe overflow.
                    width=Math.Max(1,host.ClientSize.Width-host.CleanupScrollbarWidth);
                    required=MeasureAt(width,"overflow");
                }
                void SetHeight(int minimum, int viewportHeight)
                {
                    int target = Math.Max(viewportHeight, minimum);
                    if (content.Height != target) content.Height = target;
                }
                SetHeight(required, host.ClientSize.Height);
                host.Reflow();
                if (themedTools)
                {
                    // Dock da barra pode atualizar o viewport depois da
                    // medição. Reconciliar com a área efetivamente atribuída
                    // pelo WinForms antes de concluir a transação visual.
                    for (int attempt = 0; attempt < 2; attempt++)
                    {
                        host.PerformLayout();
                        int actual = host.CleanupViewportWidth;
                        if (actual <= 0 || content.Width == actual) break;
                        SetHeight(MeasureAt(actual,"reconcile"), host.CleanupViewportHeight);
                        host.Reflow();
                    }
                    if (host.Content.Width != host.CleanupViewportWidth) host.Reflow();
                }
                lastArrangedSize = host.ClientSize;
            }
            finally { arranging = false; }
        }
        host.SizeChanged += (_, _) =>
        {
            // Um resize do viewport filho pode ter medido esta mesma
            // dimensão antes de SizeChanged chegar ao host. Não repetir
            // somente quando a geometria já está reconciliada.
            if (themedTools && !_nav.IsPageLayoutTransition &&
                host.ClientSize == lastArrangedSize &&
                content.Width == host.CleanupViewportWidth &&
                content.Height >= host.CleanupViewportHeight) return;
            Arrange("SizeChanged");
        };
        if (themedTools)
        {
            host.ToolViewportResized += (_, _) =>
            {
                if (!host.Visible || content.Width == host.CleanupViewportWidth) return;
                // Se a dimensão externa mudou, seu SizeChanged será a
                // autoridade. Se só o viewport interno mudou, reconciliar.
                if (!_nav.IsPageLayoutTransition && host.ClientSize != lastArrangedSize) return;
                Arrange("ToolViewportResized");
            };
            void CommitSelection(object? sender, EventArgs args)
            {
                bool pending = selectionPending;
                selectionPending = false;
                if (pending && host.Visible && !host.IsDisposed)
                    Arrange("SelectionCommitted");
            }
            _nav.PageLayoutCommitted += CommitSelection;
            host.Disposed += (_, _) => _nav.PageLayoutCommitted -= CommitSelection;
        }
        host.VisibleChanged += (_, _) =>
        {
            if (IsTrayTransitioning || !host.Visible) return;
            Arrange("VisibleChanged");
        };
        host.DpiChangedAfterParent += (_, _) => Arrange("DpiChanged");
        if (trackCleaning) _relayoutCleaning = () => Arrange("Content");
        if (trackRepair) _relayoutRepair = () => Arrange("Content");
        if (trackSystem) _relayoutSystem = () => Arrange("Content");
        Arrange("Initialize");
        return host;
    }

    private static int ToolsHeight(Control tools, int width)
    {
        var host = (DarkScrollableFlow)tools;
        return host.MeasureContentHeight(Math.Max(1, width - 16)) + host.Margin.Vertical;
    }
}
