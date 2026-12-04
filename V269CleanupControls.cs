using System.Drawing;
using System.Drawing.Drawing2D;
using System.ComponentModel;
using System.Windows.Forms;

namespace GerenciadorAplicativos;

internal static class V269CleanupGlyph
{
    private static readonly Point[] GlyphPoints1 = new Point[] { new(7,14), new(17,14), new(20,22), new(4,22) };
    private static readonly Point[] GlyphPoints2 = new Point[] {new(3,6),new(10,6),new(12,8),new(21,8),new(21,20),new(3,20)};
    private static readonly Point[] GlyphPoints3 = new Point[]{new(5,6),new(19,6),new(18,21),new(6,21)};
    private static readonly Point[] GlyphPoints4 = new Point[]{new(9,6),new(9,3),new(15,3),new(15,6)};
    private static readonly Point[] GlyphPoints5 = new Point[]{new(13,2),new(4,14),new(11,14),new(10,22),new(20,10),new(13,10)};
    private static readonly Point[] GlyphPoints6 = new Point[]{new(12,6),new(12,12),new(16,14)};
    private static readonly Point[] GlyphPoints7 = new Point[]{new(5,3),new(14,3),new(20,9),new(20,21),new(5,21)};
    private static readonly Point[] GlyphPoints8 = new Point[]{new(14,3),new(14,9),new(20,9)};
    private static readonly Point[] GlyphPoints9 = new Point[]{new(6,10),new(12,16),new(18,10)};
    private static readonly Point[] GlyphPoints10 = new Point[]{new(3,16),new(3,21),new(21,21),new(21,16)};
    private static readonly Point[] GlyphPoints11 = new Point[]{new(4,12),new(9,17),new(20,6)};
    private static readonly Point[] GlyphPoints12 = new Point[] {new(12,2),new(20,5),new(20,13),new(17,18),new(12,22),new(7,18),new(4,13),new(4,5)};
    private static readonly Point[] GlyphPoints13 = new Point[]{new(9,12),new(11,14),new(15,10)};
    private static readonly Point[] GlyphPoints14 = new Point[]{new(3,3),new(3,9),new(9,9)};
    private static readonly Point[] GlyphPoints15 = new Point[]{new(21,21),new(21,15),new(15,15)};

    internal static void Draw(Graphics g, string kind, Rectangle bounds, V269Theme theme, Color? inkOverride = null)
    {
        var save = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(bounds.Left, bounds.Top);
            g.ScaleTransform(bounds.Width / 24f, bounds.Height / 24f);
            string blue = theme == V269Theme.Claro ? "#167bbb" : theme == V269Theme.Dark ? "#65b8ef" : "#75c4ed";
            string teal = theme == V269Theme.Claro ? "#087d82" : theme == V269Theme.Dark ? "#55cbb5" : "#6bd6b2";
            string rose=theme==V269Theme.Claro?"#ba4a5e":theme==V269Theme.Dark?"#eb8293":"#d8919f";
            string orange=theme==V269Theme.Claro?"#bc592b":theme==V269Theme.Dark?"#ee9d68":"#e8a784";
            using var pen = new Pen(inkOverride ?? V269AppTable.H(kind is "brush" or "shield" ? teal : kind=="trash"?rose:kind=="cpu"?orange:blue), 2.05f)
                { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            switch (kind)
            {
                case "brush":
                    g.DrawLine(pen, 12, 2, 12, 14);
                    g.DrawPolygon(pen, GlyphPoints1);
                    g.DrawLine(pen, 5,19,19,19);
                    foreach (int x in new[] {8,12,16}) g.DrawLine(pen,x,18,x,22);
                    break;
                case "folder":
                    g.DrawPolygon(pen,GlyphPoints2);
                    break;
                case "monitor":
                    g.DrawRectangle(pen,3,4,18,14);g.DrawLine(pen,12,18,12,22);g.DrawLine(pen,8,22,16,22);
                    break;
                case "trash":
                    g.DrawLine(pen,3,6,21,6);g.DrawPolygon(pen,GlyphPoints3);
                    g.DrawLines(pen,GlyphPoints4);
                    g.DrawLine(pen,10,10,10,17);g.DrawLine(pen,14,10,14,17);
                    break;
                case "cpu":
                    g.DrawRectangle(pen,6,6,12,12);g.DrawRectangle(pen,9,9,6,6);
                    foreach(int x in new[]{9,15}){g.DrawLine(pen,x,2,x,6);g.DrawLine(pen,x,18,x,22);g.DrawLine(pen,2,x,6,x);g.DrawLine(pen,18,x,22,x);}
                    break;
                case "power":
                    g.DrawArc(pen,4,4,16,16,-50,280);g.DrawLine(pen,12,2,12,12);break;
                case "bolt":
                    g.DrawPolygon(pen,GlyphPoints5);break;
                case "memory":
                    g.DrawRectangle(pen,2,6,20,11);
                    foreach(int x in new[]{5,10,15})g.DrawRectangle(pen,x,9,3,5);
                    foreach(int x in new[]{5,9,13,17,21})g.DrawLine(pen,x,17,x,20);break;
                case "clock":
                    g.DrawEllipse(pen,3,3,18,18);g.DrawLines(pen,GlyphPoints6);break;
                case "cloud":
                    g.DrawArc(pen,2,10,9,9,90,180);g.DrawArc(pen,7,5,10,13,190,200);g.DrawArc(pen,15,10,7,9,270,180);g.DrawLine(pen,6,19,18,19);break;
                case "document":
                    g.DrawPolygon(pen,GlyphPoints7);
                    g.DrawLines(pen,GlyphPoints8);g.DrawLine(pen,8,13,17,13);g.DrawLine(pen,8,17,17,17);break;
                case "apps":
                    for(int x=3;x<=14;x+=11)for(int y=3;y<=14;y+=11)g.DrawRectangle(pen,x,y,7,7);break;
                case "lock":
                    g.DrawArc(pen,7,2,10,12,180,180);g.DrawRectangle(pen,5,10,14,11);g.DrawLine(pen,12,14,12,17);break;
                case "download":
                    g.DrawLine(pen,12,2,12,16);g.DrawLines(pen,GlyphPoints9);
                    g.DrawLines(pen,GlyphPoints10);break;
                case "check":
                    g.DrawLines(pen,GlyphPoints11);break;
                case "search":
                    g.DrawEllipse(pen,3,3,15,15); g.DrawLine(pen,16,16,21,21);
                    break;
                case "shield":
                    g.DrawPolygon(pen,GlyphPoints12);
                    g.DrawLines(pen,GlyphPoints13);
                    break;
                case "refresh":
                    g.DrawArc(pen,4,4,16,16,195,150);g.DrawArc(pen,4,4,16,16,15,150);
                    g.DrawLines(pen,GlyphPoints14);
                    g.DrawLines(pen,GlyphPoints15);
                    break;
                default:
                    g.DrawRectangle(pen,2,5,20,14);g.DrawLine(pen,4,15,20,15);g.DrawLine(pen,4,17,6,17);
                    break;
            }
        }
        finally { g.Restore(save); }
    }
}

internal sealed class V269CleanupButton : Button
{
    private readonly string _glyph;
    private readonly bool _primary, _wrapCaption;
    private V269AppearanceOptions _options = V269AppearanceOptions.Default;
    private Font? _font;
    private (string Text, Font Font, int Dpi, int Available, int Height)? _wrappedCaption;
    private int _appearanceDpi;
    private (string Text, Font Font, int Dpi, int Width)? _captionMeasurement;
    internal V269CleanupButton(string caption, string glyph, bool primary = false, bool wrapCaption = false)
    {
        _glyph = glyph; _primary = primary; _wrapCaption = wrapCaption; Text = caption; AccessibleName = caption;
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; UseVisualStyleBackColor = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        // ButtonBase é Opaque por padrão. Nosso OnPaint não cobre o fundo inteiro.
        SetStyle(ControlStyles.Opaque, false);
        BackColor = Color.Transparent;
        ApplyOptions(_options);
    }
    private int S(int x) => V269AppTable.Scale(x, _options.InterfacePercent, DeviceDpi);
    internal void ApplyOptions(V269AppearanceOptions options)
    {
        options = options.Normalize();
        if (_font is not null && ReferenceEquals(Font,_font) &&
            _appearanceDpi == DeviceDpi && _options == options) return;
        _options = options;
        _appearanceDpi = DeviceDpi;
        float size = 9f * _options.TextPercent / 100f;
        if (_font is null || Math.Abs(_font.Size - size) > .01f)
        {
            var old = _font; _font = new Font("Segoe UI", size, FontStyle.Bold);
            Font = _font; old?.Dispose();
        }
        Invalidate();
    }
    private const TextFormatFlags CaptionFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
    internal int NaturalCaptionWidth
    {
        get
        {
            // A largura natural não depende da geometria atual do cartão.
            // Texto, fonte e DPI precisam coincidir para reutilizar a medição.
            string caption = Text;
            Font font = Font;
            int dpi = DeviceDpi;
            if (_captionMeasurement is { } cached && cached.Text == caption &&
                ReferenceEquals(cached.Font, font) && cached.Dpi == dpi) return cached.Width;
            int width = TextRenderer.MeasureText(caption, font, Size.Empty, CaptionFlags).Width;
            _captionMeasurement = (caption, font, dpi, width);
            return width;
        }
    }
    internal int RequiredCaptionWidth => NaturalCaptionWidth + S(5) + S(15) + S(6) + S(3);
    private int CaptionLeft(int width, int measured) => Math.Max(S(5), (width-S(15)-S(6)-measured)/2);
    private int CaptionAvailableWidth(int width, int measured) =>
        Math.Max(1, width-CaptionLeft(width,measured)-S(15)-S(6)-S(3));
    private int WrappedCaptionHeight(int available)
    {
        string text=Text; Font font=Font; int dpi=DeviceDpi;
        if(_wrappedCaption is {} cached && cached.Text==text && ReferenceEquals(cached.Font,font) &&
            cached.Dpi==dpi && cached.Available==available) return cached.Height;
        int height=TextRenderer.MeasureText(text,font,new Size(available,1000),
            CaptionFlags|TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl).Height;
        _wrappedCaption=(text,font,dpi,available,height);
        return height;
    }
    internal int CaptionHeightForWidth(int width)
    {
        int natural=NaturalCaptionWidth, available=CaptionAvailableWidth(width,natural);
        int textHeight=_wrapCaption && natural>available
            ? WrappedCaptionHeight(available)
            : Font.Height;
        return Math.Max(S(30),textHeight+S(8));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 3 || Height < 3) return;
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        var (top, bottom, border, text) = V269VisualTokens.CleanupButton(_options.Theme,_primary);
        Color H(string s) => V269AppTable.H(s);
        var bounds = new Rectangle(0,0,Width-1,Height-1);
        using var shape = ModernButton.RoundRect(bounds,S(8));
        using var fill = new LinearGradientBrush(bounds,H(top),H(bottom),LinearGradientMode.Vertical);
        using var outline = new Pen(H(border));
        g.FillPath(fill,shape);g.DrawPath(outline,shape);
        int icon = S(15);
        int measured = NaturalCaptionWidth;
        int left = CaptionLeft(Width,measured);
        if (_glyph == "play")
        {
            Color ink = !Enabled ? V269VisualTokens.ForTheme(_options.Theme).SecondaryText :
                _options.Theme == V269Theme.Dark ? H("#b998f2") : H(text);
            int y = (Height - icon) / 2;
            using var play = new Pen(ink, Math.Max(1f, S(1))) { LineJoin = LineJoin.Round };
            g.DrawPolygon(play, new Point[] { new(left + S(4), y + S(3)),
                new(left + icon - S(3), y + icon / 2), new(left + S(4), y + icon - S(3)) });
        }
        else V269CleanupGlyph.Draw(g,_glyph,new Rectangle(left,(Height-icon)/2,icon,icon),_options.Theme,
            !Enabled ? V269VisualTokens.ForTheme(_options.Theme).SecondaryText :
            _primary && _glyph=="search" && Text=="Analisar limpeza" && _options.Theme!=V269Theme.Dark ? H(text) : null);
        int x=left+icon+S(6), available=CaptionAvailableWidth(Width,measured);
        bool wrap=_wrapCaption&&measured>available;
        var textBounds=new Rectangle(x,0,available,Height);
        var textFlags=CaptionFlags|TextFormatFlags.PreserveGraphicsClipping|TextFormatFlags.PreserveGraphicsTranslateTransform;
        if(wrap)
        {
            textFlags|=TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl;
            int textHeight=WrappedCaptionHeight(available);
            textBounds.Y=Math.Max(0,(Height-textHeight)/2);
            textBounds.Height=Math.Max(1,Math.Min(textHeight,Height-textBounds.Y));
        }
        else textFlags|=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(g,Text,Font,textBounds,
            Enabled?H(text):V269VisualTokens.ForTheme(_options.Theme).SecondaryText,textFlags);
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(3,3,Math.Max(1,Width-6),Math.Max(1,Height-6)));
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing){_wrappedCaption=null;_font?.Dispose();_font=null;}
    }
}

internal sealed class V269CleanupSection : TableLayoutPanel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool IsPlanCard {get;set;}
    private bool _planActive;
    internal void SetPlanActive(bool active){if(_planActive==active)return;_planActive=active;Invalidate(true);}
    private V269AppearanceOptions _options = V269AppearanceOptions.Default;
    private (int Dpi, bool PlanCard)? _appearanceState;
    internal void ApplyOptions(V269AppearanceOptions options)
    {
        options=options.Normalize();
        var state=(DeviceDpi,IsPlanCard);
        if(_appearanceState==state && _options==options)return;
        _options=options;_appearanceState=state;Invalidate(true);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        if(Width<3||Height<3)return;
        var (top,bottom,border)= V269VisualTokens.ToolSection(_options.Theme);
        if(IsPlanCard)
            (top,bottom,border)=V269VisualTokens.ToolCard(_options.Theme,_planActive);
        var bounds=new Rectangle(0,0,Width-1,Height-1);
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using var path=ModernButton.RoundRect(bounds,V269AppTable.Scale(11,_options.InterfacePercent,DeviceDpi));
        using var fill=new LinearGradientBrush(bounds,V269AppTable.H(top),V269AppTable.H(bottom),LinearGradientMode.Vertical);
        using var line=new Pen(V269AppTable.H(border));
        e.Graphics.FillPath(fill,path);e.Graphics.DrawPath(line,path);
    }
}

internal sealed class V269CleanupDiskCard : Panel
{
    private readonly Label _name,_usage,_free;
    private readonly V269CleanupButton _command;
    private readonly double? _fraction;
    private readonly ulong? _usedBytes,_capacityBytes;
    private bool _selected;
    internal void SetSelected(bool selected){if(_selected==selected)return;_selected=selected;Invalidate(true);}
    private Font? _nameFont,_dataFont;
    private Font? _nameLabelFont,_usageLabelFont,_freeLabelFont;
    private V269AppearanceOptions _options=V269AppearanceOptions.Default;
    private int _appearanceDpi;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Button Command=>_command;
    internal V269CleanupDiskCard(string name,string usage,string free,double fraction)
        : this(name,usage,free,double.IsFinite(fraction)&&fraction>=0&&fraction<=1?fraction:null,null,null) { }
    internal V269CleanupDiskCard(string name,string usage,string free,ulong? usedBytes,ulong? capacityBytes)
        : this(name,usage,free,null,usedBytes,capacityBytes) { }
    private V269CleanupDiskCard(string name,string usage,string free,double? fraction,ulong? usedBytes,ulong? capacityBytes)
    {
        Name="V269CleanupDiskCard";AccessibleName=name;AccessibleDescription=usage+" · "+free;
        AccessibleRole=AccessibleRole.Grouping;TabStop=true;SetStyle(ControlStyles.Selectable,true);
        _fraction=fraction;_usedBytes=usedBytes;_capacityBytes=capacityBytes;
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|
            ControlStyles.SupportsTransparentBackColor,true);
        BackColor=Color.Transparent;
        _name=new Label{Text=name,BackColor=Color.Transparent,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
        _usage=new Label{Text=usage,BackColor=Color.Transparent,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleRight};
        _free=new Label{Text=free,BackColor=Color.Transparent,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
        _command=new V269CleanupButton("Otimizar","disk");
        foreach(var label in new[]{_name,_usage,_free})label.Click+=(_,_)=>OnClick(EventArgs.Empty);
        Controls.AddRange(new Control[]{_name,_usage,_free,_command});Size=new Size(600,69);
        ApplyOptions(_options);
    }
    private int S(int x)=>V269AppTable.Scale(x,_options.InterfacePercent,DeviceDpi);
    internal int HeightForWidth(int width)=>S(width<S(450)?86:69);
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left)Focus();base.OnMouseDown(e);}
    internal void ApplyOptions(V269AppearanceOptions options)
    {
        var normalized=options.Normalize();
        // ResizeRedraw e OnResize já tratam alterações de geometria.
        // Tema, escala de texto/interface ou DPI novos ainda atualizam tudo.
        if(_nameFont is not null && _appearanceDpi==DeviceDpi && Equals(_options,normalized))return;
        _options=normalized;_appearanceDpi=DeviceDpi;
        float factor=_options.TextPercent/100f;
        if(_nameFont is null||Math.Abs(_nameFont.Size-9*factor)>.01f)
        {
            var oldName=_nameFont;var oldData=_dataFont;
            var oldNameLabel=_nameLabelFont;var oldUsageLabel=_usageLabelFont;var oldFreeLabel=_freeLabelFont;
            _nameFont=new Font("Segoe UI",9*factor,FontStyle.Bold);_dataFont=new Font("Segoe UI",8.25f*factor);
            _nameLabelFont=new Font(_nameFont,_nameFont.Style);
            _usageLabelFont=new Font(_dataFont,_dataFont.Style);
            _freeLabelFont=new Font(_dataFont,_dataFont.Style);
            _name.Font=_nameLabelFont;_usage.Font=_usageLabelFont;_free.Font=_freeLabelFont;
            oldName?.Dispose();oldData?.Dispose();
            oldNameLabel?.Dispose();oldUsageLabel?.Dispose();oldFreeLabel?.Dispose();
        }
        var palette=V269AppDetailStyle.Palette(_options.Theme);
        _name.ForeColor=palette.Text;_usage.ForeColor=_free.ForeColor=palette.SecondaryText;
        _command.ApplyOptions(_options);Arrange();Invalidate(true);
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);if(_command is not null)Arrange();}
    private void Arrange()
    {
        int pad=S(11),left=pad+S(42),required=_command.NaturalCaptionWidth+S(32);
        int buttonWidth=Math.Min(Math.Max(S(92),required),Math.Max(1,Width/3));
        int right=Math.Max(left+1,Width-pad-buttonWidth-S(12)),span=Math.Max(1,right-left);
        bool compact=Width<S(450);int row=Math.Max(S(17),_name.Font.Height+1);
        _name.Bounds=new Rectangle(left,S(7),compact?span:Math.Max(1,span/2),row);
        _usage.Bounds=new Rectangle(compact?left:left+span/2,compact?S(7)+row:S(7),compact?span:Math.Max(1,span-span/2),row);
        _free.Bounds=new Rectangle(left,Math.Max(S(41),Height-S(23)),span,Math.Max(S(14),_free.Font.Height));
        _command.Bounds=new Rectangle(Math.Max(0,Width-pad-buttonWidth),Math.Max(0,(Height-S(30))/2),buttonWidth,S(30));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);if(Width<3||Height<3)return;
        var g=e.Graphics;
        var state=g.Save();
        try
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;Color H(string s)=>V269AppTable.H(s);
            var (top,bottom,border,track)= V269VisualTokens.DiskCard(_options.Theme);
            if(_selected)(top,bottom,border)= V269VisualTokens.DiskSelected(_options.Theme);
            var bounds=new Rectangle(0,0,Width-1,Height-1);
            using var path=ModernButton.RoundRect(bounds,S(9));using var bg=new LinearGradientBrush(bounds,H(top),H(bottom),LinearGradientMode.Vertical);
            using var line=new Pen(H(border));g.FillPath(bg,path);g.DrawPath(line,path);
            int icon=S(30);var iconBounds=new Rectangle(S(11),(Height-icon)/2,icon,icon);
            using var iconPath=ModernButton.RoundRect(iconBounds,S(8));using var iconFill=new SolidBrush(H(track));
            g.FillPath(iconFill,iconPath);g.DrawPath(line,iconPath);
            V269CleanupGlyph.Draw(g,"disk",new Rectangle(iconBounds.X+S(5),iconBounds.Y+S(5),S(20),S(20)),_options.Theme);
            int y=Math.Max(_usage.Bottom+S(4),_free.Top-S(11));
            var meter=new Rectangle(_name.Left,y,Math.Max(1,_free.Width),S(8));
            var frame=_fraction is double fraction ? GfMeterScale.Frame(GfMeterKind.Usage,fraction*100,_options.Theme) :
                GfUniversalMeter.Disk(_usedBytes,_capacityBytes,_options.Theme);
            GfDynamicProgressBar.PaintFrame(g,meter,frame,V269VisualTokens.ForTheme(_options.Theme).Border);
            if(Focused&&ShowFocusCues&&Width>8&&Height>8)ControlPaint.DrawFocusRectangle(g,new Rectangle(4,4,Width-8,Height-8));
        }
        finally { g.Restore(state); }
    }
    protected override void Dispose(bool disposing)
    {
        // As fontes de medição não são atribuídas aos rótulos; cada um recebe uma instância própria.
        // Desassocie as instâncias dos rótulos antes do descarte-base e libere todos os recursos depois.
        if(disposing&&!IsDisposed)
        {
            _name.Font=null;
            _usage.Font=null;
            _free.Font=null;
        }
        base.Dispose(disposing);
        if(disposing)
        {
            _nameFont?.Dispose();_dataFont?.Dispose();
            _nameLabelFont?.Dispose();_usageLabelFont?.Dispose();_freeLabelFont?.Dispose();
            _nameFont=_dataFont=_nameLabelFont=_usageLabelFont=_freeLabelFont=null;
        }
    }
}
