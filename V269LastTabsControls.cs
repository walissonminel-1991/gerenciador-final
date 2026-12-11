using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GerenciadorAplicativos;

// Componentes de apresentação: nenhuma elegibilidade é calculada pelo desenho.
internal sealed class V269SystemUpdateRow : Panel
{
    private readonly Label _name, _info;
    internal Button? Command { get; }
    private V269AppearanceOptions _options;
    private Font? _nameFont, _infoFont;
    private sealed record RowMeasure(int Width,int Dpi,string Name,string Info,
        Font NameFont,Font InfoFont,int NameHeight,int InfoHeight);
    private RowMeasure? _rowMeasure;
    private readonly V269TextMeasurementCache _textMeasurements = new();
    private bool _fitting;

    internal V269SystemUpdateRow(string name,string info,string? command,V269AppearanceOptions options)
    {
        Name="V269SystemUpdateRow"; AccessibleName=name; AccessibleDescription=info;
        BackColor=Color.Transparent; Margin=Padding.Empty;
        SetStyle(ControlStyles.SupportsTransparentBackColor|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        _name=new Label{Text=name,UseMnemonic=false,BackColor=Color.Transparent,TextAlign=ContentAlignment.MiddleLeft};
        _info=new Label{Text=info,UseMnemonic=false,BackColor=Color.Transparent,TextAlign=ContentAlignment.TopLeft};
        _name.Click+=(_,_)=>OnClick(EventArgs.Empty);_info.Click+=(_,_)=>OnClick(EventArgs.Empty);
        Controls.Add(_name);Controls.Add(_info);
        if(command is not null)
        {
            Command=new V269CleanupButton(command,"download");Controls.Add(Command);
        }
        ApplyOptions(options);
    }
    private int S(int n)=>V269AppTable.Scale(n,_options.InterfacePercent,DeviceDpi);
    internal void ApplyOptions(V269AppearanceOptions options)
    {
        _options=options.Normalize();
        float size=9f*_options.TextPercent/100f;
        if(_nameFont is null||Math.Abs(_nameFont.Size-size)>.01f)
        {
            var a=_nameFont; var b=_infoFont;
            _nameFont=new Font("Segoe UI",size,FontStyle.Bold);
            _infoFont=new Font("Segoe UI",size);
            _name.Font=_nameFont;_info.Font=_infoFont;a?.Dispose();b?.Dispose();
        }
        var p=V269VisualTokens.ForTheme(_options.Theme);
        _name.ForeColor=p.Text;_info.ForeColor=p.SecondaryText;
        if(Command is V269CleanupButton button)button.ApplyOptions(_options);
        Fit();Invalidate();
    }
    internal void Fit()
    {
        if(_fitting||_name is null||_info is null||Width<1)return;
        _fitting=true;
        try
        {
            int pad=S(4),gap=S(7),bh=S(30);
            int bw=Command is null?0:Math.Min(Math.Max(1,Width/2),Math.Max(S(89),_textMeasurements.Measure(Command.Text,Command.Font,DeviceDpi).Width+S(26)));
            bool stacked=Command is not null&&Width<S(260);
            int w=Math.Max(1,Width-pad*2-(stacked||Command is null?0:bw+gap));
            // Height/Resize e a reconciliação do viewport podem chamar Fit
            // novamente com a mesma largura útil. Reutilizar só a medição:
            // Bounds ainda são reconciliados, inclusive se foram alterados.
            if(_rowMeasure is not {} measure || measure.Width!=w || measure.Dpi!=DeviceDpi ||
                measure.Name!=_name.Text || measure.Info!=_info.Text ||
                !ReferenceEquals(measure.NameFont,_name.Font) || !ReferenceEquals(measure.InfoFont,_info.Font))
            {
                const TextFormatFlags flags=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix;
                measure=new RowMeasure(w,DeviceDpi,_name.Text,_info.Text,_name.Font,_info.Font,
                    _textMeasurements.Measure(_name.Text,_name.Font,DeviceDpi,new Size(w,1000),flags).Height,
                    _textMeasurements.Measure(_info.Text,_info.Font,DeviceDpi,new Size(w,1000),flags).Height);
                _rowMeasure=measure;
            }
            int h1=measure.NameHeight,h2=measure.InfoHeight;
            var nameBounds=new Rectangle(pad,pad,w,h1);
            var infoBounds=new Rectangle(pad,pad+h1,w,h2);
            int height=Math.Max(S(42),h1+h2+pad*2);
            if(stacked)height+=bh+gap;
            if(_name.Bounds!=nameBounds)_name.Bounds=nameBounds;
            if(_info.Bounds!=infoBounds)_info.Bounds=infoBounds;
            if(Height!=height)Height=height;
            if(Command is not null)
            {
                var commandBounds=new Rectangle(Math.Max(0,Width-bw-pad),stacked?Height-bh-pad:(Height-bh)/2,bw,bh);
                if(Command.Bounds!=commandBounds)Command.Bounds=commandBounds;
            }
        }
        finally { _fitting=false; }
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);Fit();}
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen=new Pen(V269VisualTokens.ForTheme(_options.Theme).Border);
        e.Graphics.DrawLine(pen,0,Height-1,Math.Max(0,Width-1),Height-1);
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing){_rowMeasure=null;_nameFont?.Dispose();_infoFont?.Dispose();_nameFont=_infoFont=null;}
    }
}

internal sealed class V269StartupCard : Panel
{
    private readonly Label _title,_hint;
    private readonly string _glyph;
    private V269AppearanceOptions _options=V269AppearanceOptions.Default;
    private bool _selected;
    private Font? _titleFont,_hintFont;
    private (string Text,Font Font,int Dpi,int Width,int Height)? _titleMeasure,_hintMeasure;
    private (string Text,Font Font,int Dpi,int Width)? _commandMeasure;
    internal Button Command {get;}
    internal StartupItem? Item {get;}
    internal bool? GfEnabled {get;}
    internal V269StartupCard(string name,string hint,string glyph,string command,bool allowed,StartupItem? item,bool? gfEnabled)
    {
        Item=item;GfEnabled=gfEnabled;_glyph=glyph;
        Name=item is null?"GFStartupTrayCard":"StartupEntryCard";AccessibleName=name;AccessibleRole=AccessibleRole.Grouping;
        TabStop=true;SetStyle(ControlStyles.Selectable|ControlStyles.SupportsTransparentBackColor|
            ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        BackColor=Color.Transparent;
        _title=new Label{Text=name,UseMnemonic=false,BackColor=Color.Transparent,TextAlign=ContentAlignment.MiddleLeft};
        _hint=new Label{Text=hint,UseMnemonic=false,BackColor=Color.Transparent,TextAlign=ContentAlignment.MiddleLeft};
        _title.Click+=(_,_)=>OnClick(EventArgs.Empty);_hint.Click+=(_,_)=>OnClick(EventArgs.Empty);
        Command=new V269CleanupButton(command,allowed?"power":"lock",wrapCaption:true)
        {Enabled=allowed,AccessibleName=command+": "+name,Margin=Padding.Empty};
        Controls.Add(_title);Controls.Add(_hint);Controls.Add(Command);
        Size=new Size(240,114);ApplyOptions(_options);
    }
    private int S(int n)=>V269AppTable.Scale(n,_options.InterfacePercent,DeviceDpi);
    internal void ApplyOptions(V269AppearanceOptions options)
    {
        _options=options.Normalize();
        float size=9.75f*_options.TextPercent/100f;
        if(_titleFont is null||Math.Abs(_titleFont.Size-size)>.01f)
        {
            var a=_titleFont;var b=_hintFont;
            _titleFont=new Font("Segoe UI",size,FontStyle.Bold);_hintFont=new Font("Segoe UI",size*.87f);
            _title.Font=_titleFont;_hint.Font=_hintFont;a?.Dispose();b?.Dispose();
        }
        var p=V269VisualTokens.ForTheme(_options.Theme);
        _title.ForeColor=p.Text;_hint.ForeColor=p.SecondaryText;
        ((V269CleanupButton)Command).ApplyOptions(_options);Arrange();Invalidate(true);
    }
    internal void SetSelected(bool selected){if(_selected!=selected){_selected=selected;Invalidate(true);}}
    private int MeasureLabel(Label label,int available,
        ref (string Text,Font Font,int Dpi,int Width,int Height)? cache)
    {
        string text=label.Text;Font font=label.Font;int dpi=label.DeviceDpi;
        if(cache is {} saved&&saved.Text==text&&ReferenceEquals(saved.Font,font)&&
            saved.Dpi==dpi&&saved.Width==available)return saved.Height;
        int height=TextRenderer.MeasureText(text,font,new Size(available,1000),
            TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
        cache=(text,font,dpi,available,height);
        return height;
    }
    private int TitleHeight(int width)=>Math.Max(S(25),
        MeasureLabel(_title,Math.Max(1,width-S(12)*2-S(29)),ref _titleMeasure));
    private int HintHeight(int width)=>Math.Max(_hint.Font.Height,
        MeasureLabel(_hint,Math.Max(1,width-S(12)*2),ref _hintMeasure))+S(3);
    private int DesiredCommandWidth
    {
        get
        {
            string text=Command.Text;Font font=Command.Font;int dpi=Command.DeviceDpi;
            if(_commandMeasure is not {} cached||cached.Text!=text||
                !ReferenceEquals(cached.Font,font)||cached.Dpi!=dpi)
                _commandMeasure=(text,font,dpi,TextRenderer.MeasureText(text,font).Width);
            return Math.Max(((V269CleanupButton)Command).RequiredCaptionWidth,
                _commandMeasure.Value.Width+S(30));
        }
    }
    internal int RequiredSingleLineWidth=>2*S(12)+DesiredCommandWidth;
    private int CommandWidth(int width)=>Math.Min(Math.Max(1,width-2*S(12)),DesiredCommandWidth);
    internal int HeightForWidth(int width)=>Math.Max(S(114),2*S(12)+2*S(3)+TitleHeight(width)+HintHeight(width)+
        ((V269CleanupButton)Command).CaptionHeightForWidth(CommandWidth(width)));
    private void Arrange()
    {
        if(_title is null||_hint is null||Command is null)return;
        int pad=S(12),left=pad+S(29),h=TitleHeight(Width),bw=CommandWidth(Width);
        int bh=((V269CleanupButton)Command).CaptionHeightForWidth(bw);
        _title.Bounds=new Rectangle(left,pad,Math.Max(1,Width-left-pad),h);
        _hint.Bounds=new Rectangle(pad,pad+h+S(3),Math.Max(1,Width-pad*2),HintHeight(Width));
        Command.Bounds=new Rectangle(Math.Max(0,Width-pad-bw),Math.Max(pad,Height-pad-bh),bw,bh);
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);Arrange();}
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left)Focus();base.OnMouseDown(e);}
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);if(Width<3||Height<3)return;
        var (top,bottom,border)=V269VisualTokens.ToolCard(_options.Theme,_selected);
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        var rect=new Rectangle(0,0,Width-1,Height-1);
        using var path=ModernButton.RoundRect(rect,S(9));
        using var fill=new LinearGradientBrush(rect,V269AppTable.H(top),V269AppTable.H(bottom),LinearGradientMode.Vertical);
        using var line=new Pen(V269AppTable.H(border));
        g.FillPath(fill,path);g.DrawPath(line,path);
        V269CleanupGlyph.Draw(g,_glyph,new Rectangle(S(12),S(14),S(21),S(21)),_options.Theme);
        if(Focused&&ShowFocusCues&&Width>8&&Height>8)ControlPaint.DrawFocusRectangle(g,new Rectangle(4,4,Width-8,Height-8));
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing)
        {
            _titleMeasure=null;_hintMeasure=null;_commandMeasure=null;
            _titleFont?.Dispose();_hintFont?.Dispose();
            _titleFont=_hintFont=null;
        }
    }
}

// Usa Button real e mantém o nome e comportamento acessíveis existentes.
internal sealed class V269SystemSwitch : Button
{
    internal bool? State {get;private set;}
    private V269AppearanceOptions _options=V269AppearanceOptions.Default;
    internal V269SystemSwitch(string name,string caption)
    {
        Name=name;AccessibleName=caption;Text=caption;BackColor=Color.Transparent;FlatStyle=FlatStyle.Flat;
        FlatAppearance.BorderSize=0;SetStyle(ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor|
            ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        // ButtonBase é Opaque por padrão. Nosso OnPaint não cobre o fundo inteiro.
        SetStyle(ControlStyles.Opaque, false);
    }
    internal void ApplyOptions(V269AppearanceOptions options)
    {
        var next=options.Normalize();
        bool changed=_options.Theme!=next.Theme;
        _options=next;
        if(changed)Invalidate();
    }
    internal void SetState(bool? state)
    {
        bool changed=State!=state;
        State=state;
        string description=state is true?"Ativada":state is false?"Desativada":"Indisponível";
        if(AccessibleDescription!=description)AccessibleDescription=description;
        if(changed)Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if(Width<6||Height<6)return;
        var g=e.Graphics;
        var saved=g.Save();
        try
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var p=V269VisualTokens.ForTheme(_options.Theme);
            var rect=new Rectangle(1,1,Width-3,Height-3);
            using var shape=V269Shell.Rounded(rect,rect.Height/2);
            Color fill=State==true?p.Accent:p.Border;
            using var b=new SolidBrush(fill);using var line=new Pen(p.SecondaryText);
            g.FillPath(b,shape);g.DrawPath(line,shape);
            int n=Math.Max(1,Height-8),x=State==true?Width-n-4:4;
            using var knob=new SolidBrush(State is null? p.SecondaryText:Color.White);
            g.FillEllipse(knob,x,(Height-n)/2,n,n);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
        }
        finally { g.Restore(saved); }
    }
}

internal sealed class V269ModuleHeading : Label
{
    private readonly string _glyph;
    private readonly float _baseSize;
    private V269AppearanceOptions _options=V269AppearanceOptions.Default;
    private Font? _ownedFont;
    internal V269ModuleHeading(string text,string glyph,float size=11.5f)
    {
        Text=text;_glyph=glyph;_baseSize=size;UseMnemonic=false;Margin=Padding.Empty;
        BackColor=Color.Transparent;SetStyle(ControlStyles.SupportsTransparentBackColor|ControlStyles.OptimizedDoubleBuffer,true);
        ApplyOptions(_options);
    }
    internal void ApplyOptions(V269AppearanceOptions options)
    {
        _options=options.Normalize();
        float size=_baseSize*_options.TextPercent/100f;
        if(_ownedFont is null||Math.Abs(_ownedFont.Size-size)>.01f)
        {var old=_ownedFont;_ownedFont=new Font("Segoe UI",size,FontStyle.Bold);Font=_ownedFont;old?.Dispose();}
        ForeColor=V269AppDetailStyle.Palette(_options.Theme).Text;Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        int n=V269AppTable.Scale(20,_options.InterfacePercent,DeviceDpi),x=V269AppTable.Scale(27,_options.InterfacePercent,DeviceDpi);
        V269CleanupGlyph.Draw(e.Graphics,_glyph,new Rectangle(1,Math.Max(0,(Height-n)/2),n,n),_options.Theme);
        TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(x,0,Math.Max(1,Width-x),Height),ForeColor,
            TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.PreserveGraphicsClipping|TextFormatFlags.PreserveGraphicsTranslateTransform);
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing){_ownedFont?.Dispose();_ownedFont=null;}
    }
}
