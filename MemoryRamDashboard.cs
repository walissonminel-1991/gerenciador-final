using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace GerenciadorAplicativos;

// Grafico GDI leve (sem WebView, servicos, bibliotecas externas ou consultas a PIDs).
internal sealed class MemoryRamChart : Control
{
    private V269AppearanceOptions _options=V269AppearanceOptions.Default;
    private int _appearanceDpi;
    internal void ApplyOptions(V269AppearanceOptions options)
    {
        var next=options.Normalize();
        var background=V269AppTable.EmptySurface(next.Theme);
        bool changed=_options.Theme!=next.Theme||_options.InterfacePercent!=next.InterfacePercent||
            _appearanceDpi!=DeviceDpi||BackColor!=background;
        _options=next;
        _appearanceDpi=DeviceDpi;
        if(BackColor!=background)BackColor=background;
        if(changed)Invalidate();
    }
    private MemoryRamSample[] _samples = Array.Empty<MemoryRamSample>();
    internal int SampleCount => _samples.Length;
    private int S(int n)=>V269AppTable.Scale(n,_options.InterfacePercent,DeviceDpi);
    internal Rectangle PlotArea => new(S(9),S(11),Math.Max(1,Width-2*S(9)),Math.Max(1,Height-S(11)-S(12)));

    internal MemoryRamChart()
    {
        Name = "MemoryRamChart";
        BackColor = Color.FromArgb(25, 34, 44);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    internal void SetSamples(IReadOnlyList<MemoryRamSample> samples)
    {
        // O desenho nunca guarda mais de 90 pontos. A cópia permanece
        // privada, inclusive quando a lista de origem é alterada depois.
        int count=Math.Min(samples.Count,MemoryRamHistory.Capacity);
        int start=samples.Count-count;
        bool changed=_samples.Length!=count;
        if(changed)_samples=count==0?Array.Empty<MemoryRamSample>():new MemoryRamSample[count];
        for(int i=0;i<count;i++)
        {
            var sample=samples[start+i];
            if(!changed&&_samples[i].UsedPercent!=sample.UsedPercent)changed=true;
            _samples[i]=sample;
        }
        // Timestamps e bytes continuam atualizados; apenas a pintura
        // depende da sequência de percentuais e do número de pontos.
        if(changed)Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var area = PlotArea;
        var palette=V269VisualTokens.ForTheme(_options.Theme);
        using var grid = new Pen(palette.Border, 1);
        foreach (int percentage in new[] { 0, 25, 50, 75, 100 })
        {
            float y = area.Bottom - area.Height * percentage / 100f;
            g.DrawLine(grid, area.Left, y, area.Right, y);
        }
        if (_samples.Length == 0)
        {
            using var f = new Font("Segoe UI", 9F);
            using var text=new SolidBrush(palette.SecondaryText);
            g.DrawString("Aguardando leitura de RAM...", f,text,area.Left+8,area.Top+8);
            return;
        }

        var points = new PointF[_samples.Length];
        for (int i = 0; i < points.Length; i++)
        {
            float x = area.Left + (points.Length == 1 ? 0 :
                i * area.Width / (float)(points.Length - 1));
            float y = area.Bottom - (float)(_samples[i].UsedPercent / 100d) * area.Height;
            points[i] = new PointF(x, y);
        }
        using var line = new Pen(palette.Accent, 2.3F);
        if (points.Length > 1) g.DrawLines(line, points);
        else
        {
            using var dot = new SolidBrush(palette.Accent);
            g.FillEllipse(dot, points[0].X - 2.5F, points[0].Y - 2.5F, 5, 5);
        }
    }
}

internal sealed partial class MainForm
{
    private Control? _memoryDashboardView;
    private MemoryRamChart? _memoryChart;
    private MemoryRamHistory _memoryHistory => _memorySamplingSession.History;
    private Label? _memoryUsageLabel;
    private Label? _memoryReadyLabel;
    private Label? _memoryCleanedLabel;
    private Label? _memoryCandidatesLabel;
    private readonly SafeMemoryOptimizationPolicy _memoryCleanupPolicy = new();
    private readonly AppCacheCleanupCounter _appCacheCounter = new();
    private readonly WindowsLowMemorySignal _memoryPressureSignal = new();
    private Button? _autoMemoryButton;
    private MemoryTrimTarget? _memoryAuthorizedTarget;
    private int _memoryTrimOperations;
    private WindowsMemoryDetails? _windowsMemoryDetails;

    private double? _v269RamUsagePercent;
    private GfDynamicProgressBar? _v269RamMeter;

    private void RefreshV269RamMeter(bool appearanceChanged = false)
    {
        if (_v269RamMeter is not { IsDisposed: false } meter) return;
        if (appearanceChanged)
        {
            meter.BackColor = V269VisualTokens.ForTheme(_v269Appearance.Theme).Card;
            meter.Configure(_v269Appearance.Theme, CanAnimateV269);
        }
        meter.Present(GfMeterScale.Frame(GfMeterKind.Usage, _v269RamUsagePercent, _v269Appearance.Theme),
            _v269RamUsagePercent is double usage ? $"{usage:0.#}% de memória física em uso" : "Uso da memória indisponível");
    }
    private Control BuildMemoryRamDashboard()
    {
        var usage = _memoryUsageLabel = new Label();
        var ready = _memoryReadyLabel = new Label();
        var cleaned = _memoryCleanedLabel = new Label();
        var candidates = _memoryCandidatesLabel = new Label();
        var root=new V269CleanupSection
        {
            Name="MemoryRamDashboard",Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,
            Margin=new Padding(0,0,0,7),Padding=new Padding(12),BackColor=Color.Transparent
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int height in new[]{30,27,10,88,29,38})root.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
        var header=new V269ModuleHeading("Memória RAM","memory"){Dock=DockStyle.Fill};
        header.Click+=(_,_)=>SetSystemView("memory");root.Controls.Add(header,0,0);
        var top=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,BackColor=Color.Transparent};
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,53));top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,47));
        var text=new Label{Name="V269RamUsageCaption",Text="Uso da memória física nesta sessão",ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
        top.Controls.Add(text,0,0);
        usage.Name="MemoryUsed";usage.Text="Aguardando leitura";usage.ForeColor=Ink;usage.Dock=DockStyle.Fill;usage.TextAlign=ContentAlignment.MiddleRight;
        top.Controls.Add(usage,1,0);root.Controls.Add(top,0,1);
        _v269RamMeter = new GfDynamicProgressBar
        {
            Name = "V269RamUsageMeter", AccessibleName = "Uso da memória física",
            Dock = DockStyle.Fill, Margin = new Padding(0,1,0,1)
        };
        RefreshV269RamMeter(appearanceChanged: true);
        root.Controls.Add(_v269RamMeter,0,2);
        _memoryChart=new MemoryRamChart{Dock=DockStyle.Fill,Margin=new Padding(0,3,0,3)};
        root.Controls.Add(_memoryChart,0,3);
        var stats=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,BackColor=Color.Transparent};
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));
        ready.Name="MemoryAvailable";ready.Text="Disponível: aguardando";ready.Dock=DockStyle.Fill;ready.ForeColor=Muted;
        candidates.Name="MemoryCandidates";candidates.Text="Cache do Windows: aguardando";candidates.Dock=DockStyle.Fill;candidates.ForeColor=Muted;
        stats.Controls.Add(ready,0,0);stats.Controls.Add(candidates,1,0);root.Controls.Add(stats,0,4);
        var commands=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=Padding.Empty,BackColor=Color.Transparent};
        commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));commands.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,126));
        commands.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,78));commands.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,47));
        cleaned.Name="MemoryCleaned";cleaned.Text="Cache GF: 0 KB";cleaned.ForeColor=Muted;cleaned.Dock=DockStyle.Fill;
        commands.Controls.Add(cleaned,0,0);
        var manual=new V269CleanupButton("Aliviar RAM","brush",true){Name="MemoryManualOptimization",Dock=DockStyle.Fill,Margin=new Padding(2,2,2,2)};
        manual.Click+=async (_,_)=>{SetSystemView("memory");await RunUserMemoryOptimization();};
        _actionControls.Add(manual);commands.Controls.Add(manual,1,0);
        var automaticLabel=new Label{Name="V269RamAutomaticCaption",Text="Automático",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight,ForeColor=Muted};
        commands.Controls.Add(automaticLabel,2,0);
        _autoMemoryButton=new V269SystemSwitch("MemoryAutoOptimization","Controle automático da RAM"){Dock=DockStyle.None,Anchor=AnchorStyles.Left,Size=new Size(43,24)};
        ((V269SystemSwitch)_autoMemoryButton).SetState(_memoryCleanupPolicy.AutomaticEnabled);
        _autoMemoryButton.Click+=(_,_)=>{SetSystemView("memory");_memoryCleanupPolicy.AutomaticEnabled=!_memoryCleanupPolicy.AutomaticEnabled;
            ((V269SystemSwitch)_autoMemoryButton).SetState(_memoryCleanupPolicy.AutomaticEnabled);UpdateMemoryCacheLabels();};
        _actionControls.Add(_autoMemoryButton);commands.Controls.Add(_autoMemoryButton,3,0);root.Controls.Add(commands,0,5);
        // A ferramenta nativa e as informações completas permanecem acessíveis pelo menu de contexto.
        var menu=new ContextMenuStrip();
        var taskManager=menu.Items.Add("Abrir Gerenciador de Tarefas");
        taskManager.Click+=(_,_)=>{try{Process.Start(new ProcessStartInfo(WindowsSystemTools.Resolve("taskmgr.exe")){UseShellExecute=true});}catch(Exception ex){ReportError(ex);}};
        root.ContextMenuStrip=menu;_memoryChart.ContextMenuStrip=menu;
        root.Disposed+=(_,_)=>menu.Dispose();
        int mode=-1;
        bool fitting=false;
        var textMeasurements=new V269TextMeasurementCache();
        void Fit()
        {
            if(root.Width<=0||fitting||root.IsDisposed)return;
            fitting=true;
            try
            {
                int S(int n)=>V269AppTable.Scale(n,_v269Appearance.InterfacePercent,root.DeviceDpi);
                int body=Math.Max(1,root.ClientSize.Width-root.Padding.Horizontal);
                int WidthFor(Control control,string value)=>textMeasurements.Measure(value,control.Font,control.DeviceDpi,Size.Empty,
                    TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding).Width;
                int LabelHeight(Label label,int cell,string reserve)
                {
                    int width=Math.Max(1,cell-label.Margin.Horizontal-label.Padding.Horizontal);
                    int Measure(string value)=>textMeasurements.Measure(value,label.Font,label.DeviceDpi,new Size(width,1000),
                        TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl).Height;
                    return Math.Max(Measure(label.Text),Measure(reserve))+label.Margin.Vertical+label.Padding.Vertical+S(4);
                }
                // Reservar largura e altura para os dados, sem cortar textos nem
                // recalcular a geometria a cada leitura numérica normal.
                int manualWidth=Math.Max(S(126),WidthFor(manual,manual.Text)+S(34)+manual.Margin.Horizontal);
                int automaticWidth=Math.Max(S(78),WidthFor(automaticLabel,automaticLabel.Text)+automaticLabel.Margin.Horizontal+S(4));
                int switchWidth=S(47);
                int nextMode=body>=manualWidth+automaticWidth+switchWidth+S(150)?0:
                    body>=manualWidth+automaticWidth+switchWidth?1:2;
                var switchSize=new Size(S(43),S(24));
                int statusWidth=nextMode==0?Math.Max(1,body-manualWidth-automaticWidth-switchWidth):body;
                int statusHeight=LabelHeight(cleaned,statusWidth,"Ajustes de RAM: 999 · Cache GF: 999.999 KB");
                int actionHeight=Math.Max(S(34),Math.Max(manual.Font.Height+manual.Margin.Vertical+S(10),
                    Math.Max(LabelHeight(automaticLabel,nextMode==2?Math.Max(1,body-switchWidth):automaticWidth,"Automático"),switchSize.Height+S(4))));
                int[] rowHeights=nextMode==0?[Math.Max(statusHeight,actionHeight)]:
                    nextMode==1?[statusHeight,actionHeight]:[statusHeight,actionHeight,actionHeight];
                int manualColumn=nextMode==0?manualWidth:0, automaticColumn=nextMode==2?0:automaticWidth;
                bool commandsChanged=mode!=nextMode||commands.ColumnStyles[1].Width!=manualColumn||
                    commands.ColumnStyles[2].Width!=automaticColumn||commands.ColumnStyles[3].Width!=switchWidth||
                    _autoMemoryButton.Size!=switchSize||commands.RowStyles.Count!=rowHeights.Length;
                for(int i=0;!commandsChanged&&i<rowHeights.Length;i++)
                    commandsChanged=commands.RowStyles[i].Height!=rowHeights[i];
                if(commandsChanged)
                {
                    commands.SuspendLayout();
                    try
                    {
                        if(mode!=nextMode)
                        {
                            mode=nextMode;
                            foreach(Control c in commands.Controls)commands.SetColumnSpan(c,1);
                            commands.RowCount=mode+1;
                            commands.SetCellPosition(cleaned,new TableLayoutPanelCellPosition(0,0));
                            commands.SetColumnSpan(cleaned,mode==0?1:4);
                            commands.SetCellPosition(manual,new TableLayoutPanelCellPosition(mode==0?1:0,mode==0?0:1));
                            commands.SetColumnSpan(manual,mode==0?1:mode==1?2:4);
                            commands.SetCellPosition(automaticLabel,new TableLayoutPanelCellPosition(mode==2?0:2,mode==0?0:mode));
                            commands.SetColumnSpan(automaticLabel,mode==2?3:1);
                            commands.SetCellPosition(_autoMemoryButton,new TableLayoutPanelCellPosition(3,mode==0?0:mode));
                            commands.RowStyles.Clear();
                            for(int i=0;i<commands.RowCount;i++)commands.RowStyles.Add(new RowStyle(SizeType.Absolute,1));
                        }
                        void Col(int index,int size){if(commands.ColumnStyles[index].Width!=size)commands.ColumnStyles[index].Width=size;}
                        Col(1,manualColumn);Col(2,automaticColumn);Col(3,switchWidth);
                        if(_autoMemoryButton.Size!=switchSize)_autoMemoryButton.Size=switchSize;
                        for(int i=0;i<rowHeights.Length;i++)
                            if(commands.RowStyles[i].Height!=rowHeights[i])commands.RowStyles[i].Height=rowHeights[i];
                    }
                    finally{commands.ResumeLayout(true);}
                }
                void Row(int index,int height){if(root.RowStyles[index].Height!=height)root.RowStyles[index].Height=height;}
                Row(5,rowHeights.Sum());
                Row(0,Math.Max(S(30),header.Font.Height+S(8)));
                int left=body*53/100;
                Row(1,Math.Max(S(27),Math.Max(LabelHeight(text,left,text.Text),
                    LabelHeight(usage,body-left,"9.999,99 GB / 9.999,99 GB (100%)"))));
                Row(2,S(10));
                // A altura anterior de 49px deixava apenas 20px de plot a 96 DPI.
                // Reservar área útil real para as amostras, com margens escaladas.
                Row(3,S(88));
                var chartMargin=new Padding(0,S(3),0,S(3));
                if(_memoryChart.Margin!=chartMargin)_memoryChart.Margin=chartMargin;
                int statsLeft=body*42/100;
                Row(4,Math.Max(S(29),Math.Max(
                    LabelHeight(ready,statsLeft,"Disponível: 9.999,99 GB"),
                    LabelHeight(candidates,body-statsLeft,"Detalhes do cache do Windows não disponíveis."))));
            }
            finally { fitting=false; }
        }
        root.SizeChanged+=(_,_)=>Fit();root.Tag=(Action)Fit;Fit();
        _memoryDashboardView=root;
        if (_memoryHistory.Samples.LastOrDefault() is { } latest) PresentMemoryRamSample(latest);
        return root;
    }

    internal void PreviewMemoryRamForTests(MemoryRamSample sample) =>
        _memorySamplingSession.Collect(() => sample, value =>
        {
            _windowsMemoryDetails = WindowsMemoryDetailsReader.Capture();
            PresentMemoryRamSample(value);
        });

    private void PresentMemoryRamSample(MemoryRamSample sample)
    {
        if (IsDisposed || Disposing || _memoryUsageLabel is not { IsDisposed: false } usage ||
            _memoryReadyLabel is not { IsDisposed: false } ready) return;
        _memoryChart?.SetSamples(_memoryHistory.Samples);
        _v269RamUsagePercent = sample.TotalBytes > 0 && GfMeterScale.Valid(sample.UsedPercent, GfMeterKind.Usage)
            ? sample.UsedPercent : null;
        RefreshV269RamMeter();
        static string GiB(ulong bytes) =>
            (bytes / 1073741824d).ToString("N2", CultureInfo.CurrentCulture) + " GB";
        usage.Text = $"{GiB(sample.UsedBytes)} / {GiB(sample.TotalBytes)} ({sample.UsedPercent:N0}%)";
        ready.Text = $"Disponível: {GiB(sample.AvailableBytes)}";
        // Nao inferir limpeza de oscilacoes normais de memoria do Windows.
        UpdateMemoryCacheLabels();
    }

    private void UpdateMemoryCacheLabels()
    {
        if (_memoryCleanedLabel is not { IsDisposed: false } cleaned ||
            _memoryCandidatesLabel is not { IsDisposed: false } candidates) return;
        cleaned.Text = $"Ajustes de RAM: {_memoryTrimOperations} · Cache GF: {_appCacheCounter.DiscardedBufferBytes / 1024d:N0} KB";
        if (_windowsMemoryDetails is { } info)
        {
            string cache = (info.CacheBytes / 1073741824d).ToString("N1", CultureInfo.CurrentCulture);
            string committed = (info.CommittedBytes / 1073741824d).ToString("N1", CultureInfo.CurrentCulture);
            candidates.Text = $"Cache: {cache} GB";
            candidates.AccessibleDescription=$"Memória comprometida: {committed} GB. Cache inclui dados em espera, reutilizáveis pelo Windows. Memória comprometida não é igual à memória física ocupada.";
        }
        else
        {
            candidates.Text = "Detalhes do cache do Windows não disponíveis.";
            candidates.AccessibleDescription = candidates.Text;
        }
        if (_autoMemoryButton is not null)
            _autoMemoryButton.AccessibleDescription = _memoryAuthorizedTarget is null
                ? "Escolha um aplicativo em Aliviar RAM para autorizar ajustes automáticos nesta sessão."
                : "Automático autorizado somente para: " + _memoryAuthorizedTarget.Name;
    }

    private void RunSafeMemoryCleanup(bool automatic)
    {
        if (IsDisposed) return;
        // O único texto descartado é do próprio painel de registro.
        // Eventos técnicos persistidos em arquivo não são alterados.
        long bytes = _log.CompactOldLog();
        _memoryHistory.TrimToRecent(30);
        _memoryChart?.SetSamples(_memoryHistory.Samples);
        _appCacheCounter.Register(bytes);
        _memoryCleanupPolicy.RecordRun(DateTime.UtcNow);
        UpdateMemoryCacheLabels();
        if (!automatic)
            Status(bytes > 0
                ? "Cache interno antigo descartado. RAM física liberada não é mensurada."
                : "Sem cache interno antigo elegível para descarte.");
        DiagnosticTrace.Write($"RAM.CACHE_INTERNO modo={(automatic ? "auto" : "manual")} bytes_descartados={bytes}");
    }

    private async Task RunUserMemoryOptimization()
    {
        if (IsDisposed || _busy) return;
        var candidate = SelectiveMemoryTrim.ChooseCandidate();
        if (candidate is null)
        {
            Status("Nenhum aplicativo em segundo plano adequado para aliviar RAM agora.");
            PresentV269ModuleResult(V269Page.Sistema,"Aliviar RAM","Nenhum aplicativo adequado para aliviar RAM agora.",false);
            return;
        }
        if (!await ConfirmV269Async("Aliviar RAM de aplicativo em segundo plano",
            "Permitir que o Windows reduza temporariamente a RAM de " + candidate.Name +
            " (PID " + candidate.Pid + ")?\n\n" + candidate.Executable +
            "\n\nO aplicativo não será fechado e arquivos não serão apagados. " +
            "Ele poderá ficar mais lento ao reutilizar dados. Se o automático estiver ligado, " +
            "somente este mesmo processo poderá ser ajustado sob pressão de memória nesta sessão."))
            return;
        _memoryAuthorizedTarget = candidate;
        bool changed = SelectiveMemoryTrim.TryTrimAuthorized(candidate, out string message);
        if (changed) _memoryTrimOperations++;
        _memoryCleanupPolicy.RecordRun(DateTime.UtcNow);
        Status(message);
        PresentV269ModuleResult(V269Page.Sistema,"Aliviar RAM",message,changed);
        DiagnosticTrace.Write("RAM.PROCESSO_ESCOLHIDO resultado=" + (changed ? "ok" : "indisponivel"));
        UpdateMemoryCacheLabels();
    }

    private void EvaluateAutomaticMemoryCleanup(MemoryRamSample sample)
    {
        if (!_memoryCleanupPolicy.ShouldOptimize(sample, _memoryPressureSignal.IsLow(), DateTime.UtcNow)) return;
        // Nunca descobre novos processos nem atinge programas nao autorizados automaticamente.
        if (_memoryAuthorizedTarget is not null)
        {
            bool ok = SelectiveMemoryTrim.TryTrimAuthorized(_memoryAuthorizedTarget, out _);
            if (ok) _memoryTrimOperations++;
            DiagnosticTrace.Write("RAM.PROCESSO_AUTORIZADO resultado=" + (ok ? "ok" : "indisponivel"));
            if (!ok) _memoryAuthorizedTarget = null;
        }
        RunSafeMemoryCleanup(true);
    }
}
