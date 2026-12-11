using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GerenciadorAplicativos;

// Novos viewports são independentes de DarkLogView. O controle negativo
// histórico do Lote 4 continua podendo substituir apenas a classe de log,
// compilar e detectar a sobreposição genuína, sem apagar estes tipos.
// Reutiliza a barra temática e a rolagem de linhas do editor nativo,
// sem substituir o TextBox acessível, seleção, cópia ou teclado.
internal sealed class V269TextScrollHost : Panel
{
    private readonly TextBox _editor;
    private readonly DarkVScrollBar _scroll = new() { Name = "V269TextScroll", Visible = false, AccessibleName = "Rolagem do texto" };
    private bool _ownScroll = true, _arranging, _scheduled;
    private long _scheduleGeneration;
    private V269Theme _theme = V269Theme.AzulGf;
    private long _layoutRevision;
    private readonly LayoutReflowStamp<ReflowKey, ReflowGeometry> _reflowStamp = new();
    private readonly record struct ReflowKey(long Revision, Size Viewport, int Dpi, int EditorDpi,
        int ScrollWidth, bool OwnScroll, bool WordWrap, bool Multiline, BorderStyle Border,
        RightToLeft Direction, ScrollBars ScrollBars, HorizontalAlignment TextAlign);
    private readonly record struct ReflowGeometry(Rectangle Editor, Size EditorClient,
        Rectangle Scroll, bool ScrollVisible, int Maximum);

    private ReflowKey CurrentReflowKey() => new(_layoutRevision, ClientSize, DeviceDpi,
        _editor.DeviceDpi, _scroll.Width, _ownScroll, _editor.WordWrap, _editor.Multiline,
        _editor.BorderStyle, _editor.RightToLeft, _editor.ScrollBars, _editor.TextAlign);
    private ReflowGeometry CurrentReflowGeometry() => new(_editor.Bounds, _editor.ClientSize,
        _scroll.Bounds, _scroll.Visible, _scroll.MaximumValue);

    private void InvalidateReflow()
    {
        ++_layoutRevision;
        _reflowStamp.Invalidate();
    }

    internal V269TextScrollHost(TextBox editor)
    {
        _editor = editor;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        _editor.Dock = DockStyle.None;
        _editor.ScrollBars = ScrollBars.None;
        Controls.Add(_editor);
        Controls.Add(_scroll);
        _scroll.ApplyAppScrollTheme(_theme);
        _scroll.ValueChanged += (_, _) => { if (!_arranging) ScrollTo(_scroll.Value); };
        _editor.TextChanged += (_, _) => { InvalidateReflow(); Reflow(); };
        _editor.FontChanged += (_, _) => { InvalidateReflow(); Reflow(); };
        _editor.HandleCreated += (_, _) => { InvalidateReflow(); Reflow(); };
        _editor.HandleDestroyed += (_, _) => { InvalidateReflow(); CancelScheduledPosition(); };
        DpiChangedAfterParent += (_, _) => { InvalidateReflow(); Reflow(); };
        _editor.DpiChangedAfterParent += (_, _) => { InvalidateReflow(); Reflow(); };
        _editor.MouseWheel += (_, _) => SchedulePosition();
        _editor.KeyUp += (_, _) => SchedulePosition();
        _editor.MouseUp += (_, _) => SchedulePosition();
        SizeChanged += (_, _) => Reflow();
        VisibleChanged += (_, _) => Reflow();
    }

    internal void Configure(V269Theme theme, bool ownScroll = true)
    {
        if (_theme != theme)
        {
            _theme = theme;
            _scroll.ApplyAppScrollTheme(theme);
        }
        if (_ownScroll != ownScroll)
        {
            _ownScroll = ownScroll;
            CancelScheduledPosition();
            Reflow();
        }
    }

    private const int EM_GETLINECOUNT = 0x00BA, EM_GETFIRSTVISIBLELINE = 0x00CE, EM_LINESCROLL = 0x00B6;
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wp, IntPtr lp);
    private int Query(int msg) => SendMessage(_editor.Handle, msg, IntPtr.Zero, IntPtr.Zero).ToInt32();
    private void ScrollTo(int line)
    {
        if (!_editor.IsHandleCreated) return;
        int delta = line - Query(EM_GETFIRSTVISIBLELINE);
        if (delta != 0) SendMessage(_editor.Handle, EM_LINESCROLL, IntPtr.Zero, (IntPtr)delta);
    }
    internal void Reflow()
    {
        if (_arranging || IsDisposed || Disposing || _editor.IsDisposed || _editor.Disposing ||
            !_editor.IsHandleCreated || !Visible) return;
        _arranging = true;
        try
        {
            var key = CurrentReflowKey();
            if (_reflowStamp.Matches(key, CurrentReflowGeometry()))
            {
                // O texto e a geometria já estão reconciliados. Sincronizar
                // a posição nativa sem alargar e estreitar o editor novamente.
                int firstVisible = Query(EM_GETFIRSTVISIBLELINE);
                SynchronizeAfterReflow(firstVisible, firstVisible);
                return;
            }
            _reflowStamp.Invalidate();
            int width = Math.Max(1, ClientSize.Width), height = Math.Max(1, ClientSize.Height);
            int first = Query(EM_GETFIRSTVISIBLELINE);
            // Medir primeiro sem reservar barra: nunca sustentar overflow
            // artificial causado pela própria largura da barra.
            var full = new Rectangle(0, 0, width, height);
            if (_editor.Bounds != full) _editor.Bounds = full;
            int page = Math.Max(1, (_editor.ClientSize.Height - 2) / Math.Max(1,_editor.Font.Height));
            int lines = Query(EM_GETLINECOUNT);
            bool overflow = _ownScroll && lines > page;
            if (overflow)
            {
                int scrollbarWidth = _scroll.Width;
                int editorWidth = Math.Max(1, width - scrollbarWidth);
                if (_editor.Width != editorWidth) _editor.Width = editorWidth;
                var scrollBounds = new Rectangle(width - scrollbarWidth, 0, scrollbarWidth, height);
                if (_scroll.Bounds != scrollBounds) _scroll.Bounds = scrollBounds;
                lines = Query(EM_GETLINECOUNT);
            }
            _scroll.SetMetrics(overflow ? lines : 0,page);
            SynchronizeAfterReflow(first);
            // Um evento de texto, fonte, DPI ou HWND durante a transação
            // invalida esta medição. Não publicar um stamp obsoleto.
            if (key == CurrentReflowKey()) _reflowStamp.Commit(key, CurrentReflowGeometry());
        }
        finally { _arranging = false; }
    }

    private void SynchronizeAfterReflow(int first, int? knownCurrent = null)
    {
        int target = _ownScroll ? Math.Clamp(first, 0, _scroll.MaximumValue) : 0;
        int current = knownCurrent ?? Query(EM_GETFIRSTVISIBLELINE);
        if (current != target)
        {
            SendMessage(_editor.Handle, EM_LINESCROLL, IntPtr.Zero, (IntPtr)(target - current));
            current = Query(EM_GETFIRSTVISIBLELINE);
        }
        _scroll.Value = current;
    }
    private bool CanSynchronizePosition() =>
        !IsDisposed && !Disposing && IsHandleCreated && Visible && _ownScroll &&
        !_editor.IsDisposed && !_editor.Disposing && _editor.IsHandleCreated &&
        _editor.Visible && !_arranging;

    private void CancelScheduledPosition()
    {
        _scheduleGeneration++;
        _scheduled=false;
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        // Uma mensagem enviada ao HWND antigo pode nunca ser despachada.
        // Invalidar sua identidade sem interferir na próxima solicitação.
        CancelScheduledPosition();
        base.OnHandleDestroyed(e);
    }

    private void SchedulePosition()
    {
        if (_scheduled || !CanSynchronizePosition()) return;
        long generation=++_scheduleGeneration;
        _scheduled = true;
        try
        {
            BeginInvoke((Action)(() => ApplyScheduledPosition(generation)));
        }
        catch (InvalidOperationException)
        {
            if(generation==_scheduleGeneration)_scheduled=false;
        }
    }

    private void ApplyScheduledPosition(long generation)
    {
        // Uma entrega antiga não pode consumir a reserva de outra geração.
        if(generation!=_scheduleGeneration)return;
        _scheduled = false;
        if (!CanSynchronizePosition()) return;
        _arranging = true;
        try { _scroll.Value = Query(EM_GETFIRSTVISIBLELINE); }
        finally { _arranging = false; }
    }
}

// Viewport de revisão WUA: conteúdo de altura mínima e controles
// originais, com rolagem externa somente se a janela não comportar tudo.
internal sealed class V269ReviewScrollHost : Panel
{
    private readonly Panel _viewport = new() { Dock = DockStyle.Fill, AutoScroll = false };
    private readonly DarkVScrollBar _scroll = new() { Name = "V269ReviewScroll", Dock = DockStyle.Right, Visible = false, AccessibleName = "Rolagem da revisão" };
    private readonly Control _content;
    private readonly int _minimumHeight;
    private readonly WheelDeltaAccumulator _wheel = new();
    private readonly HashSet<Control> _tracked = new();
    private bool _arranging;

    internal V269ReviewScrollHost(Control content, int minimumHeight)
    {
        _content = content;
        _minimumHeight = minimumHeight;
        Dock = DockStyle.Fill;
        AutoScroll = false;
        _content.Dock = DockStyle.None;
        _viewport.Controls.Add(_content);
        Controls.Add(_viewport);
        Controls.Add(_scroll);
        _scroll.BringToFront();
        _scroll.ApplyAppScrollTheme(V269Theme.AzulGf);
        _scroll.ValueChanged += (_, _) => _content.Top = -_scroll.Value;
        SizeChanged += (_, _) => Reflow();
        DpiChangedAfterParent += (_, _) => Reflow();
        VisibleChanged += (_, _) => Reflow();
        _viewport.SizeChanged += (_, _) => Reflow();
        Track(_viewport);
        Reflow();
    }

    private void Track(Control control)
    {
        if (!_tracked.Add(control)) return;
        // Preservar roda/teclado nativos dos editores e listas.
        if (control is not (TextBoxBase or ListBox or V269TextScrollHost or DarkVScrollBar))
            control.MouseWheel += OnTrackedWheel;
        if (control is Button or CheckBox or ListBox or TextBoxBase)
            control.Enter += OnTrackedEnter;
        control.ControlAdded += OnTrackedAdded;
        control.ControlRemoved += OnTrackedRemoved;
        control.Disposed += OnTrackedDisposed;
        foreach (Control child in control.Controls) Track(child);
    }

    private void Untrack(Control control)
    {
        if (!_tracked.Remove(control)) return;
        control.MouseWheel -= OnTrackedWheel;
        control.Enter -= OnTrackedEnter;
        control.ControlAdded -= OnTrackedAdded;
        control.ControlRemoved -= OnTrackedRemoved;
        control.Disposed -= OnTrackedDisposed;
        foreach (Control child in control.Controls) Untrack(child);
    }

    private void OnTrackedAdded(object? sender, ControlEventArgs e)
    {
        if (!Disposing && !IsDisposed && e.Control is { } child) Track(child);
    }

    private void OnTrackedRemoved(object? sender, ControlEventArgs e)
    {
        if (e.Control is { } child) Untrack(child);
    }

    private void OnTrackedDisposed(object? sender, EventArgs e)
    {
        if (sender is Control control) Untrack(control);
    }

    private void OnTrackedWheel(object? sender, MouseEventArgs e)
    {
        if (IsDisposed || Disposing || sender is not Control control || !_tracked.Contains(control)) return;
        int notches = _wheel.Consume(e.Delta);
        if (notches != 0)
            _scroll.Value = (int)Math.Clamp((long)_scroll.Value-85L*notches,0,_scroll.MaximumValue);
    }

    private void OnTrackedEnter(object? sender, EventArgs e)
    {
        if (IsDisposed || Disposing || sender is not Control control || !_tracked.Contains(control) ||
            !control.Visible || !control.IsHandleCreated) return;
        var bounds = _content.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
        if (bounds.Top < _scroll.Value) _scroll.Value = bounds.Top;
        else if (bounds.Bottom > _scroll.Value + _viewport.ClientSize.Height)
            _scroll.Value = bounds.Bottom - _viewport.ClientSize.Height;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            foreach (Control control in _tracked.ToArray()) Untrack(control);
        base.Dispose(disposing);
    }

    internal void Configure(V269Theme theme) { _scroll.ApplyAppScrollTheme(theme); Reflow(); }

    private void Reflow()
    {
        if (_arranging || IsDisposed || Disposing) return;
        _arranging = true;
        try
        {
            int height = Math.Max(1, ClientSize.Height);
            int required = Math.Max(height,(int)Math.Ceiling(_minimumHeight * DeviceDpi / 96d));
            _scroll.SetMetrics(required,height);
            int width = Math.Max(1,ClientSize.Width - (required > height ? _scroll.Width : 0));
            _content.Bounds = new Rectangle(0,-_scroll.Value,width,required);
        }
        finally { _arranging = false; }
    }
}

internal static class V269ScrollThemeExtensions
{
    internal static void ApplyScrollTheme(this DarkLogView view,V269Theme theme)
    {
        void Apply(Control control)
        {
            if (control is DarkVScrollBar bar) bar.ApplyAppScrollTheme(theme);
            foreach (Control child in control.Controls) Apply(child);
        }
        Apply(view);
        view.PerformLayout();
    }
}
