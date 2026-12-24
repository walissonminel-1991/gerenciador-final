using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using DrawingColor=System.Drawing.Color;
using DrawingRect=System.Drawing.Rectangle;

namespace GerenciadorAplicativos;

// Real WPF window: it only receives snapshots via the original relay.
// Its dispatcher tick controls desktop visibility and expiry, never hardware.
internal sealed class PortableMonitorWindow : Window
{
    private static readonly string[] Labels=["CPU","GPU","RAM","VRAM","CPU °C","GPU °C"];
    private static readonly string[] AccessNames=["Uso da CPU","Uso da GPU","Uso da RAM","Uso da VRAM","Temperatura da CPU","Temperatura da GPU"];
    private readonly TextBlock?[] values=new TextBlock?[6];
    private readonly ProgressBar?[] meters=new ProgressBar?[6];
    private readonly GfMeterSmoother[] smoother=Enumerable.Range(0,6).Select(_=>new GfMeterSmoother()).ToArray();
    private readonly GfThermalPresentation thermal=new();
    private readonly DispatcherTimer viewTimer;
    private readonly string preferencesPath;
    private GfResourceMonitorPreferences prefs;
    private GfResourceMonitorSnapshot? current;
    private TextBlock? title;
    private bool closed,cpuFault,gpuFault,preserveEnabled;
    internal event Action? PreferencesChanged;
    internal GfResourceMonitorPreferences Preferences=>prefs;

    internal PortableMonitorWindow(string path)
    {
        preferencesPath=path;
        prefs=ReadPreferences(path);
        Title="Monitor GF"; ShowInTaskbar=false; ShowActivated=false;
        WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.Manual;
        UseLayoutRounding=true; SnapsToDevicePixels=true;
        Left=prefs.X??(int)SystemParameters.WorkArea.Left+12;
        Top=prefs.Y??(int)SystemParameters.WorkArea.Top+12;
        viewTimer=new DispatcherTimer(DispatcherPriority.Background,Dispatcher){ Interval=TimeSpan.FromMilliseconds(250) };
        viewTimer.Tick+=(_,_)=>Tick();
        Closed+=(_,_)=>{closed=true;viewTimer.Stop();if(!preserveEnabled)prefs=prefs with {Enabled=false};Save();};
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;Close();}};
        Build();
    }

    internal bool WantsSamples=>!closed&&IsVisible;
    internal void ClosePreservingEnabled(){preserveEnabled=true;Close();}
    internal bool Start()
    {
        prefs=prefs with {Enabled=true};
        _=new WindowInteropHelper(this).EnsureHandle();
        viewTimer.Start();
        Tick();
        return Save();
    }

    internal static GfResourceMonitorPreferences ReadPreferences(string path)
    {
        if(File.Exists(path))return GfResourceMonitorPreferencesStore.Load(path).Normalize();
        // Older WinForms placement was in physical pixels. Retain only non-geometric preferences.
        string previous=Path.Combine(Path.GetDirectoryName(path)!,"portable-monitor.json");
        return GfResourceMonitorPreferencesStore.Load(previous).Normalize() with {Enabled=false,X=null,Y=null};
    }

    internal bool ApplyFromSettings(GfResourceMonitorPreferences next,bool persist=true)
    {
        if(closed)return false;
        if(next with {X=prefs.X,Y=prefs.Y}==prefs)return true;
        Place(true);
        prefs=(next with {X=(int)Math.Round(Left),Y=(int)Math.Round(Top)}).Normalize();
        Build();
        bool saved=!persist||Save();
        Tick();
        PreferencesChanged?.Invoke();
        return saved;
    }
    void Change(GfResourceMonitorPreferences next)=>ApplyFromSettings(next);

    internal void SetSourceStatus(bool cpuFailed,bool gpuFailed)
    {
        if(cpuFault==cpuFailed&&gpuFault==gpuFailed)return;
        cpuFault=cpuFailed;gpuFault=gpuFailed;
        if(IsVisible)Render(false);
    }

    void Place(bool snap)
    {
        var primary=SystemParameters.WorkArea;
        var desktop=new Rect(SystemParameters.VirtualScreenLeft,SystemParameters.VirtualScreenTop,
            Math.Max(0,SystemParameters.VirtualScreenWidth),Math.Max(0,SystemParameters.VirtualScreenHeight));
        if(!desktop.Contains(new Rect(Left,Top,Width,Height)))
        {
            Left=Math.Clamp(Left,primary.Left,Math.Max(primary.Left,primary.Right-Width));
            Top=Math.Clamp(Top,primary.Top,Math.Max(primary.Top,primary.Bottom-Height));
        }
        // Snap only if situated on the primary work area; do not move a secondary-monitor window.
        if(snap&&prefs.SnapToEdges&&primary.Contains(new Rect(Left,Top,Width,Height)))
        {
            if(Left-primary.Left<12)Left=primary.Left;
            else if(primary.Right-Left-Width<12)Left=primary.Right-Width;
            if(Top-primary.Top<12)Top=primary.Top;
            else if(primary.Bottom-Top-Height<12)Top=primary.Bottom-Height;
        }
    }

    bool Save()=>SavePreferences(preferencesPath,prefs with {X=(int)Math.Round(Left),Y=(int)Math.Round(Top)});
    internal static bool SavePreferences(string path,GfResourceMonitorPreferences value)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            return GfResourceMonitorPreferencesStore.TrySave(path,value);
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException) {return false;}
    }

    static SolidColorBrush Ink(DrawingColor c)
    {
        var brush=new SolidColorBrush(Color.FromArgb(c.A,c.R,c.G,c.B));brush.Freeze();return brush;
    }

    static readonly Geometry[] Glyphs=[
        Geometry.Parse("M5,5 H15 V15 H5 Z M8,8 H12 V12 H8 Z M7,2 V5 M10,2 V5 M13,2 V5 M7,15 V18 M10,15 V18 M13,15 V18 M2,7 H5 M2,10 H5 M2,13 H5 M15,7 H18 M15,10 H18 M15,13 H18"),
        Geometry.Parse("M3,5 H17 V14 H3 Z M1,4 V16 M5,14 V17 H14 M6,8 A2,2 0 1 1 6,12 A2,2 0 1 1 6,8 M13,8 A2,2 0 1 1 13,12 A2,2 0 1 1 13,8"),
        Geometry.Parse("M2,6 H18 V13 H2 Z M5,8 H7 V11 H5 Z M9,8 H11 V11 H9 Z M13,8 H15 V11 H13 Z M4,13 V16 M8,13 V16 M12,13 V16 M16,13 V16"),
        Geometry.Parse("M5,5 H15 V15 H5 Z M8,8 H12 V12 H8 Z M2,8 H5 M2,12 H5 M15,8 H18 M15,12 H18 M8,2 V5 M12,2 V5 M8,15 V18 M12,15 V18"),
        Geometry.Parse("M8,5 A2,2 0 0 1 12,5 V11 A4,4 0 1 1 8,11 Z M10,7 V14"),
        Geometry.Parse("M3,16 H17 M5,14 V10 M10,14 V6 M15,14 V3")
    ];
    static System.Windows.Shapes.Path Glyph(int id,Brush ink,double size)=>new()
    {
        Data=Glyphs[id],Stroke=ink,StrokeThickness=1.35,Stretch=Stretch.Uniform,
        Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center,
        IsHitTestVisible=false
    };

    static ControlTemplate MeterTemplate()
    {
        var track=new FrameworkElementFactory(typeof(Border),"PART_Track");
        track.SetValue(Border.CornerRadiusProperty,new CornerRadius(4));
        track.SetValue(Border.ClipToBoundsProperty,true);
        track.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        var fill=new FrameworkElementFactory(typeof(Border),"PART_Indicator");
        fill.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left);
        fill.SetValue(Border.CornerRadiusProperty,new CornerRadius(4));
        fill.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.ForegroundProperty));
        track.AppendChild(fill);
        return new ControlTemplate(typeof(ProgressBar)){VisualTree=track};
    }

    internal static readonly ControlTemplate RoundedMeter=MeterTemplate();
    readonly DrawingColor?[] meterColor=new DrawingColor?[6];
    DrawingColor Accent()=>MeterAccent(prefs.MonitorTheme);
    internal static DrawingColor MeterAccent(V269Theme theme)=>theme switch
    {
        V269Theme.AzulGf=>DrawingColor.FromArgb(0x04,0x98,0xeb),
        V269Theme.Claro=>DrawingColor.FromArgb(0x25,0x69,0xa0),
        _=>DrawingColor.FromArgb(0x58,0xa8,0xd7)
    };
    // Keep semantic hues and the canonical meter frame. Only ink differs on the
    // lighter compact surface, including intermediate colors along the scale.
    static DrawingColor MeterLabelInk(GfMeterFrame frame,V269Theme theme,bool expanded,V269Palette palette)
    {
        var ink=GfMeterScale.InkColor(frame,theme);
        return theme==V269Theme.Claro && !expanded?GfMeterScale.Mix(ink,palette.Text,0.20):ink;
    }
    static DrawingColor BadgeFace(V269Theme theme)=>theme switch
    {
        V269Theme.AzulGf=>DrawingColor.FromArgb(0x08,0x63,0x99),
        V269Theme.Claro=>DrawingColor.FromArgb(0x25,0x69,0xa0),
        _=>DrawingColor.FromArgb(0x2d,0x53,0x69)
    };
    internal static Brush MeterFill(DrawingColor accent,DrawingColor level)
    {
        var brush=new LinearGradientBrush(
            Color.FromArgb(accent.A,accent.R,accent.G,accent.B),
            Color.FromArgb(level.A,level.R,level.G,level.B),0);
        brush.Freeze();
        return brush;
    }
    internal static void ApplyGfMeter(ProgressBar meter,GfMeterFrame frame,V269Theme theme)
    {
        // Share the same rounded track and native chromatic tokens as the Monitor.
        if(!ReferenceEquals(meter.Template,RoundedMeter))meter.Template=RoundedMeter;
        meter.Background=Ink(V269VisualTokens.ForTheme(theme).Border);
        // The canonical frame defines a uniform opaque fill; do not mix blue into an inverted red/yellow state.
        meter.Foreground=Ink(frame.Color);
    }
    static TextBlock Caption(string text,Brush ink,double size,bool bold=false)=>new()
    {
        Text=text,Foreground=ink,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis
    };
    static Border Badge(Brush accent)=>new()
    {
        Width=30,Height=25,CornerRadius=new CornerRadius(7),Background=accent,
        VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0),
        Child=new TextBlock{Text="GF",Foreground=Brushes.White,FontSize=13,FontWeight=FontWeights.Bold,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}
    };

    void Build()
    {
        var palette=V269VisualTokens.ForTheme(prefs.MonitorTheme);
        double scale=prefs.ScalePercent/100d;
        const double baseWidth=552,compactHeight=40,expandedHeight=192;
        double height=prefs.Expanded?expandedHeight:compactHeight;
        var area=SystemParameters.WorkArea;
        scale=Math.Min(scale,Math.Max(0.5,Math.Min(area.Width/baseWidth,area.Height/height)));
        Width=baseWidth*scale;Height=height*scale;
        Place(false);
        Topmost=prefs.AlwaysOnTop;Opacity=prefs.OpacityPercent/100d;
        Background=Ink(palette.Background);
        Array.Clear(values);Array.Clear(meters);Array.Clear(meterColor);
        var accent=Ink(Accent());var ink=Ink(palette.Text);var line=Ink(palette.Border);
        var root=new Border{Width=baseWidth,Height=height,Background=Background,BorderBrush=accent,
            BorderThickness=new Thickness(1.25),CornerRadius=new CornerRadius(11)};
        var dock=new DockPanel{Margin=new Thickness(8,4,8,4)};
        root.Child=dock;
        Content=new Viewbox{Child=root,Stretch=Stretch.Uniform};
        var menu=BuildMenu();
        ContextMenu=menu;
        var tools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        Button Tool(string glyph,string name,Action action)
        {
            var b=new Button{Content=glyph,FontSize=15,Width=26,Height=25,
                Margin=new Thickness(2,0,0,0),Background=Ink(palette.Card),Foreground=ink,
                BorderBrush=line,Padding=new Thickness(0)};
            AutomationProperties.SetName(b,name);b.Click+=(_,_)=>action();
            tools.Children.Add(b);return b;
        }
        var options=Tool("⋯","Opções do Monitor",()=>menu.IsOpen=true);
        menu.PlacementTarget=options;
        Tool(prefs.Expanded?"▾":"▴",prefs.Expanded?"Recolher Monitor":"Expandir Monitor",
            ()=>Change(prefs with {Expanded=!prefs.Expanded}));
        Tool("×","Fechar Monitor",Close);
        if(prefs.Expanded)
        {
            var header=new DockPanel{Height=35,Margin=new Thickness(0,0,0,4)};
            DockPanel.SetDock(header,Dock.Top);dock.Children.Add(header);
            DockPanel.SetDock(tools,Dock.Right);header.Children.Add(tools);
            var badge=Badge(Ink(BadgeFace(prefs.MonitorTheme)));badge.MouseLeftButtonDown+=Drag;
            DockPanel.SetDock(badge,Dock.Left);header.Children.Add(badge);
            title=Caption("Monitor GF",ink,16,true);
            title.MouseLeftButtonDown+=Drag;header.Children.Add(title);
            var panels=new Grid();
            panels.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(54,GridUnitType.Star)});
            panels.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(46,GridUnitType.Star)});
            var use=PanelFor("Uso dos recursos",[0,2,1,3],5,palette,accent);
            var temp=PanelFor("Temperaturas",[4,5],4,palette,accent);
            use.Margin=new Thickness(0,0,3,0);temp.Margin=new Thickness(3,0,0,0);
            Grid.SetColumn(temp,1);panels.Children.Add(use);panels.Children.Add(temp);dock.Children.Add(panels);
        }
        else
        {
            title=null;
            DockPanel.SetDock(tools,Dock.Right);dock.Children.Add(tools);
            var badge=Badge(Ink(BadgeFace(prefs.MonitorTheme)));badge.MouseLeftButtonDown+=Drag;
            DockPanel.SetDock(badge,Dock.Left);dock.Children.Add(badge);
            int[] quick=[0,1,2,4,5];
            var cells=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=quick.Length};
            dock.Children.Add(cells);
            foreach(int i in quick)
            {
                var row=new DockPanel{LastChildFill=true};
                var glyph=Glyph(i>=4?4:i,ink,14);
                glyph.Margin=new Thickness(3,0,5,0);
                DockPanel.SetDock(glyph,Dock.Left);row.Children.Add(glyph);
                var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                labels.Children.Add(Caption(i==4?"CPU °C":i==5?"GPU °C":Labels[i],Ink(palette.SecondaryText),9));
                values[i]=Caption("N/D",ink,12,true);
                AutomationProperties.SetName(values[i]!,AccessNames[i]);
                var reading=new DockPanel{LastChildFill=true};
                DockPanel.SetDock(values[i]!,Dock.Left);
                reading.Children.Add(values[i]!);
                meters[i]=new ProgressBar{Minimum=0,Maximum=100,Height=4,VerticalAlignment=VerticalAlignment.Center,
                    Margin=new Thickness(3,0,3,0),Background=line,Foreground=accent,Template=RoundedMeter,
                    Visibility=Visibility.Hidden,BorderThickness=new Thickness(0)};
                AutomationProperties.SetName(meters[i]!,AccessNames[i]);
                reading.Children.Add(meters[i]!);
                labels.Children.Add(reading);
                row.Children.Add(labels);
                cells.Children.Add(new Border{BorderBrush=line,BorderThickness=new Thickness(1,0,0,0),
                    Margin=new Thickness(0,3,0,3),Child=row});
            }
        }
        Render(false);
    }

    Border PanelFor(string heading,int[] ids,int glyphId,V269Palette palette,Brush accent)
    {
        var ink=Ink(palette.Text);var soft=Ink(palette.SecondaryText);var line=Ink(palette.Border);
        var panel=new DockPanel();
        var headingRow=new DockPanel{Height=28};
        var headingIcon=Glyph(glyphId,accent,15);headingIcon.Margin=new Thickness(0,0,7,0);
        DockPanel.SetDock(headingIcon,Dock.Left);headingRow.Children.Add(headingIcon);
        headingRow.Children.Add(Caption(heading,ink,13,true));
        var cap=new Border{BorderBrush=line,BorderThickness=new Thickness(0,0,0,1),Child=headingRow};
        DockPanel.SetDock(cap,Dock.Top);panel.Children.Add(cap);
        var rows=new System.Windows.Controls.Primitives.UniformGrid{Rows=ids.Length,Columns=1};
        panel.Children.Add(rows);
        foreach(var id in ids)
        {
            var row=new DockPanel();
            var glyph=Glyph(id==4?0:id==5?1:id,soft,14);
            glyph.Margin=new Thickness(0,0,6,0);
            DockPanel.SetDock(glyph,Dock.Left);row.Children.Add(glyph);
            var label=Caption(id==4?"CPU":id==5?"GPU":Labels[id],ink,11,true);
            label.Width=36;DockPanel.SetDock(label,Dock.Left);row.Children.Add(label);
            values[id]=Caption("N/D",ink,13,true);
            values[id]!.Width=49;values[id]!.TextAlignment=TextAlignment.Right;
            AutomationProperties.SetName(values[id]!,AccessNames[id]);
            DockPanel.SetDock(values[id]!,Dock.Right);row.Children.Add(values[id]!);
            meters[id]=new ProgressBar{Minimum=0,Maximum=100,Height=8,VerticalAlignment=VerticalAlignment.Center,
                Margin=new Thickness(3,0,5,0),Background=line,Foreground=accent,Template=RoundedMeter,
                BorderThickness=new Thickness(0)};
            AutomationProperties.SetName(meters[id]!,AccessNames[id]);row.Children.Add(meters[id]!);
            rows.Children.Add(new Border{BorderBrush=line,BorderThickness=new Thickness(0,0,0,id==ids[^1]?0:1),Child=row});
        }
        return new Border{Background=Ink(palette.Card),BorderBrush=line,BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(8),Padding=new Thickness(7,1,7,2),Child=panel};
    }

    ContextMenu BuildMenu()
    {
        var menu=new ContextMenu();
        void Add(ItemCollection group,string text,Action action,bool? check=null)
        {
            var m=new MenuItem{Header=text,IsCheckable=check.HasValue,IsChecked=check??false};
            m.Click+=(_,_)=>action();group.Add(m);
        }
        Add(menu.Items,"Sempre visível",()=>Change(prefs with {AlwaysOnTop=!prefs.AlwaysOnTop}),prefs.AlwaysOnTop);
        Add(menu.Items,"Fixar posição",()=>Change(prefs with {Fixed=!prefs.Fixed}),prefs.Fixed);
        Add(menu.Items,"Encaixar nas bordas",()=>Change(prefs with {SnapToEdges=!prefs.SnapToEdges}),prefs.SnapToEdges);
        void Options(string label,int[] choices,int selected,Action<int> action)
        {
            var group=new MenuItem{Header=label};menu.Items.Add(group);
            foreach(int n in choices)Add(group.Items,n+"%",()=>action(n),n==selected);
        }
        Options("Escala",[100,110,120,130,140,150],prefs.ScalePercent,n=>Change(prefs with {ScalePercent=n}));
        Options("Opacidade",[40,60,80,100],prefs.OpacityPercent,n=>Change(prefs with {OpacityPercent=n}));
        var themes=new MenuItem{Header="Tema do Monitor"};menu.Items.Add(themes);
        foreach(var theme in Enum.GetValues<V269Theme>())
            Add(themes.Items,theme.ToString(),()=>Change(prefs with {MonitorTheme=theme}),theme==prefs.MonitorTheme);
        return menu;
    }

    void Drag(object sender,MouseButtonEventArgs args)
    {
        if(closed||prefs.Fixed||args.LeftButton!=MouseButtonState.Pressed)return;
        try {DragMove();Place(true);Save();}
        catch(InvalidOperationException) { }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect {internal int Left,Top,Right,Bottom;}
    [DllImport("user32.dll",ExactSpelling=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);

    void Tick()
    {
        if(closed)return;
        if(ContextMenu?.IsOpen==true)return;
        // Overlap is ordinary Windows z-order, not a reason to hide or invalidate samples.
        // Topmost remains controlled by the user's explicit overlay preference.
        if(!IsVisible){Show();Render(false);}
        else
        {
            var now=DateTimeOffset.UtcNow;
            var fresh=Fresh(now);
            if(!ReferenceEquals(fresh,current)||thermal.Expire(now))
            {
                current=fresh;
                Render(false);
            }
        }
    }

    GfResourceMonitorSnapshot? Fresh(DateTimeOffset now) =>
        current is { } sample&&GfResourceMonitorAdapter.IsFresh(sample.CapturedAtUtc,now)
            ? GfMonitorMetricTimes.FreshAt(sample,now):null;

    internal void Receive(GfResourceMonitorSnapshot value)
    {
        if(closed)return;
        current=value;
        if(IsVisible)Render(true);
    }

    internal void ResetSnapshot()
    {
        current=null;
        foreach(var filter in smoother)filter.Reset();
        thermal.Reset();
        if(IsVisible)Render(false);
    }

    void Render(bool update)
    {
        var now=DateTimeOffset.UtcNow;var sample=Fresh(now);
        var theme=prefs.MonitorTheme;var palette=V269VisualTokens.ForTheme(theme);
        if(sample is null)thermal.Reset();
        else if(update)thermal.Update(sample,now);
        else thermal.Expire(now);
        if(title is not null)title.Text=sample?.GpuDisplayName is {Length:>0} n?"Monitor GF · "+n:"Monitor GF";
        double?[] raw=[sample?.CpuPercent,sample?.GpuPercent,sample?.RamPercent,sample?.VramPercent,sample?.CpuTemperature,sample?.GpuTemperature];
        for(int i=0;i<raw.Length;i++)
        {
            var kind=i<4?GfMeterKind.Usage:GfMeterKind.Temperature;
            bool failed=i is 0 or 2 or 4?cpuFault:gpuFault;
            double? reading=!failed&&GfMeterScale.Valid(raw[i],kind)?raw[i]:null;
            double? shown=reading;
            if(reading is null)smoother[i].Reset();
            else if(update&&sample is not null)
                shown=smoother[i].Update(reading,GfMonitorMetricTimes.At(sample,i)??sample.CapturedAtUtc,kind,i is 2 or 3?2:3,null);
            var frame=i==5&&sample is not null?thermal.Frame(sample,shown,theme,now):GfMeterScale.Frame(kind,shown,theme);
            string number=reading is double x?x.ToString("0")+(i<4?"%":"°C"):failed?"Falha":"N/D";
            string hint=AccessNames[i]+": "+number;
            if(i==5&&sample is not null&&reading.HasValue)hint+=thermal.Description(sample,now);
            if(values[i] is { } label)
            {
                label.Text=number;
                label.Foreground=Ink(reading.HasValue?MeterLabelInk(frame,theme,prefs.Expanded,palette):palette.SecondaryText);
                AutomationProperties.SetHelpText(label,hint);
            }
            if(meters[i] is { } meter)
            {
                meter.Visibility=frame.Fraction.HasValue?Visibility.Visible:Visibility.Hidden;
                meter.Value=(frame.Fraction??0)*100;
                if(frame.Fraction.HasValue && meterColor[i]!=frame.Color)
                {
                    meter.Foreground=MeterFill(Accent(),frame.Color);
                    meterColor[i]=frame.Color;
                }
                AutomationProperties.SetHelpText(meter,hint);
            }
        }
    }
}
