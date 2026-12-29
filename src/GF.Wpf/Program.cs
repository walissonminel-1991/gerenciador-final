using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.Net.NetworkInformation;

namespace GerenciadorAplicativos;

public static class GfLayoutRegion
{
    public static readonly DependencyProperty RoleProperty=DependencyProperty.RegisterAttached("Role",typeof(string),
        typeof(GfLayoutRegion),new FrameworkPropertyMetadata(null));
    public static string? GetRole(DependencyObject node)=>(string?)node.GetValue(RoleProperty);
    public static void SetRole(DependencyObject node,string? role)=>node.SetValue(RoleProperty,role);
    public static readonly DependencyProperty PreparedSelectionProperty=DependencyProperty.RegisterAttached(
        "PreparedSelection",typeof(bool),typeof(GfLayoutRegion),new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.Inherits));
    public static bool GetPreparedSelection(DependencyObject node)=>(bool)node.GetValue(PreparedSelectionProperty);
    public static readonly DependencyProperty InventoryNameWidthProperty=DependencyProperty.RegisterAttached("InventoryNameWidth",typeof(double),typeof(GfLayoutRegion),new FrameworkPropertyMetadata(double.NaN));
    public static double GetInventoryNameWidth(DependencyObject node)=>(double)node.GetValue(InventoryNameWidthProperty);
    public static void SetInventoryNameWidth(DependencyObject node,double value)=>node.SetValue(InventoryNameWidthProperty,value);
    public static readonly DependencyProperty CompactInventoryProperty=DependencyProperty.RegisterAttached(
        "CompactInventory",typeof(bool),typeof(GfLayoutRegion),new FrameworkPropertyMetadata(false));
    public static bool GetCompactInventory(DependencyObject node)=>(bool)node.GetValue(CompactInventoryProperty);
    public static void SetCompactInventory(DependencyObject node,bool value)=>node.SetValue(CompactInventoryProperty,value);

    public static void SetPreparedSelection(DependencyObject node,bool value)=>node.SetValue(PreparedSelectionProperty,value);
}

public sealed class GfAppsColumnGeometry : System.ComponentModel.INotifyPropertyChanged
{
    readonly GridLength[] columns=new GridLength[6];
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    void Set(int i,GridLength value){if(columns[i]==value)return;columns[i]=value;PropertyChanged?.Invoke(this,new("C"+i));}
    public GridLength C0{get=>columns[0];set=>Set(0,value);}
    public GridLength C1{get=>columns[1];set=>Set(1,value);}
    public GridLength C2{get=>columns[2];set=>Set(2,value);}
    public GridLength C3{get=>columns[3];set=>Set(3,value);}
    public GridLength C4{get=>columns[4];set=>Set(4,value);}
    public GridLength C5{get=>columns[5];set=>Set(5,value);}
    public void Apply(double[] values){for(int i=0;i<6;i++)Set(i,new GridLength(values[i]));}
}
sealed partial class Product : Window
{
    static readonly string[] pages="Inicio Aplicativos Drivers Limpeza Reparo Sistema Inicializacao Configuracoes Configuracoes-Monitor".Split();
    // The same controls keep their bindings and policy; only the test edition's
    // geometry changes so hidden full-only sections do not leave empty panels.
    static void ConfigureTesterLayout(Canvas view,int page)
    {
        void Rect(FrameworkElement e,double x,double y,double w,double h)
        {Canvas.SetLeft(e,x);Canvas.SetTop(e,y);e.Width=w;e.Height=h;}
        void Move(string name,double x,double y,double w,double h)=>Rect((FrameworkElement)view.FindName(name),x,y,w,h);
        if(page==4)
        {
            foreach(var e in view.Children.OfType<FrameworkElement>().ToArray())
            {
                var x=Canvas.GetLeft(e);var y=Canvas.GetTop(e);
                if(e.Name=="GFConnectionQuality"){e.Visibility=Visibility.Collapsed;continue;}
                if(x<300||x>=1314||y<203||y>=533)continue;
                int slot=(int)((y-203)/110)*4+(int)((x-300)/256);
                var nx=300+342*(slot%3);var ny=203+169*(slot/3);
                if(e is Border)Rect(e,nx,ny,330,157);
                else if(e is Image)Rect(e,nx+12,ny+14,38,39);
                else if(e is TextBlock)Rect(e,nx+59,ny+16,247,49);
                else if(e is Button)Rect(e,nx+204,ny+100,112,41);
            }
            return;
        }
        foreach(var e in view.Children.OfType<FrameworkElement>())
            if(Canvas.GetLeft(e)>=991&&Canvas.GetTop(e)>=203)e.Visibility=Visibility.Collapsed;
        ((TextBlock)view.FindName("V269PageSubtitle")).Text="Ajuste suas preferências e gere diagnósticos locais.";
        string[] checks=["V269Administrator","V269StartWindows","V269Notifications","V269MinimizeTray"];
        for(int row=0;row<4;row++)
        {
            int y=267+111*row;
            Move("V269SettingTitle"+row,355,y,510,23);Move("V269SettingDescription"+row,355,y+24,505,43);
            Move(checks[row],885,y+12,65,36);
            Move("GFSettingsGeneralRule"+(row+1),314,y+87,640,1);
        }
        for(int row=5;row<=6;row++)((FrameworkElement)view.FindName("GFSettingsGeneralRule"+row)).Visibility=Visibility.Collapsed;
        Move("GFSettingsGeneralRule4",314,773,640,1);
        var panel=new Border{Name="GFTesterDiagnosticPanel",CornerRadius=new CornerRadius(13),BorderThickness=new Thickness(1)};
        panel.SetResourceReference(Border.BorderBrushProperty,"GF565C62");
        panel.SetResourceReference(Border.BackgroundProperty,"GFSurface-1359-572-65-303438-282C30");
        Rect(panel,991,203,668,681);view.Children.Insert(0,panel);
        void Label(string id,string content,int x,int y,int w,int h,int font,bool bold=false)
        {
            var t=new TextBlock{Name=id,Text=content,FontSize=font,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap};
            t.SetResourceReference(TextBlock.ForegroundProperty,bold?"GFF1F6FC":"GFB9C6D2");
            Rect(t,x,y,w,h);view.Children.Add(t);
        }
        void Rule(string id,int y)
        {
            var border=new Border{Name=id,Opacity=.65,IsHitTestVisible=false};border.SetResourceReference(Border.BackgroundProperty,"GF565C62");
            Rect(border,1005,y,640,1);view.Children.Add(border);
        }
        Label("GFTesterDiagnosticHeading","Diagnóstico e registro",1045,217,595,31,22,true);Rule("GFTesterDiagnosticRule0",253);
        Move("V269SettingTitle4",1045,270,390,23);
        Move("V269SettingDescription4",1045,294,410,43);
        Move("V269Collect",1470,270,65,36);Move("V269PrivacyInfo",1540,268,100,41);
        Rule("GFTesterDiagnosticRule1",356);
        Move("V269SettingTitle5",1045,373,595,23);
        Move("V269SettingDescription5",1045,397,595,43);
        Move("V269GenerateDiagnostic",1045,455,595,48);
        Move("V269History",1045,516,595,41);
        Rule("GFTesterDiagnosticRule2",580);
        Label("GFTesterDiagnosticHelpTitle","Como enviar o resultado",1045,600,595,26,17,true);
        Label("GFTesterDiagnosticHelp1","1. Gere o relatório. O arquivo TXT será salvo em Documentos, com o código da exportação no nome.",1045,637,595,58,15);
        Label("GFTesterDiagnosticHelp2","2. Revise as informações e compartilhe o arquivo somente se desejar. Nenhum envio é automático.",1045,706,595,62,15);
        Label("GFTesterDiagnosticHelp3","3. Informe sua experiência e sugestões no questionário de testes.",1045,781,595,53,15);
    }
    static void AlignMonitorLabels(Canvas view)
    {
        // The imported WinForms bounds are whole rows, but a WPF TextBlock paints at the top.
        // Center the text without moving hit targets or changing the authored row bounds.
        (string Label,string Control)[] pairs=[
            ("V269MonitorLabel0","V269MonitorEnabled"),
            ("V269MonitorLabel1","V269MonitorFixed"),
            ("V269MonitorLabel2","V269MonitorOverlay"),
            ("V269MonitorLabel3","V269MonitorStartup"),
            ("V269MonitorLabel6","V269MonitorTheme")
        ];
        foreach(var (labelId,controlId) in pairs)
        {
            if(view.FindName(labelId) is not TextBlock label ||
                view.FindName(controlId) is not FrameworkElement control)continue;
            double rowTop=Canvas.GetTop(label), rowHeight=label.Height;
            double center=Canvas.GetTop(control)+control.Height/2;
            if(!double.IsFinite(rowTop+rowHeight+center+label.Width) ||
                rowHeight<=0 || label.Width<=0 || center<=rowTop || center>=rowTop+rowHeight)continue;
            var padding=label.Padding;
            double naturalHeight;
            label.Height=double.NaN;
            try
            {
                label.Measure(new Size(label.Width,double.PositiveInfinity));
                naturalHeight=label.DesiredSize.Height;
            }
            finally{label.Height=rowHeight;}
            if(!double.IsFinite(naturalHeight) || naturalHeight<=0 || naturalHeight>=rowHeight)continue;
            double offset=center-rowTop-(naturalHeight+padding.Top-padding.Bottom)/2;
            if(offset<=0 || offset>rowHeight-naturalHeight)continue;
            label.Padding=new Thickness(padding.Left,padding.Top+offset,padding.Right,padding.Bottom);
        }
    }
    static void ClipArtwork(Image art)
    {
        string id=art.Name;
        art.IsHitTestVisible=false;
        if(art.Tag is "OriginalHardwareCrop" && art.Source is System.Windows.Media.Imaging.BitmapSource bitmap)
        {
            var bounds=id switch {
                "Hardware0" or "Hardware1"=>new Rect(0,0,132,130),
                "Hardware4"=>new Rect(0,0,126,89),
                _=>new Rect(0,0,142,142)
            };
            art.Clip=new RectangleGeometry(bounds,12,12)
            {
                Transform=new ScaleTransform(art.Width/bitmap.PixelWidth,art.Height/bitmap.PixelHeight)
            };
        }
        if(id=="Brand"||id.StartsWith("CardIcon")||id.StartsWith("Heading"))
            art.Clip=new RectangleGeometry(new Rect(0,0,art.Width,art.Height),id=="Brand"?13:8,id=="Brand"?13:8);
    }
    // Keep the authored coordinates as the only source for restoring the wide layout.
    sealed class Reflow
    {
        readonly Dictionary<FrameworkElement,Rect> originals=new();
        readonly Dictionary<FrameworkElement,Visibility> hidden=new();
        readonly Dictionary<FrameworkElement,Point> entries=new();
        readonly Canvas body=new(){Width=680};
        readonly ScrollViewer scroll;
        readonly int page;
        readonly Canvas view;
        public Reflow(Canvas view,int index)
        {
            this.view=view;
            page=index;
            scroll=new SceneGuardScrollViewer{Content=body,Width=704,Height=681,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            AutomationProperties.SetAutomationId(scroll,"PageScroll"+index);
            Canvas.SetLeft(scroll,300);Canvas.SetTop(scroll,203);
        }
        static void Place(FrameworkElement e,double x,double y,double w,double h)
        {
            Canvas.SetLeft(e,x);Canvas.SetTop(e,y);e.Width=w;e.Height=h;
        }
        public IEnumerable<FrameworkElement> Controls=>view.Children.OfType<FrameworkElement>().Concat(body.Children.OfType<FrameworkElement>());
        readonly Dictionary<FrameworkElement,Transform> transforms=new();
        readonly Dictionary<TextBlock,string> compactHeaders=new();
        public void Arrange(bool compact,double height)
        {
            if(!compact)
            {
                if(!view.Children.Contains(scroll))return;
                view.Children.Remove(scroll);
                foreach(var (element,r) in originals)
                {
                    if(body.Children.Contains(element)){body.Children.Remove(element);view.Children.Add(element);}
                    if(transforms.Remove(element,out var previous))element.RenderTransform=previous;
                    Place(element,r.X,r.Y,r.Width,r.Height);
                    if(hidden.Remove(element,out var visibility))element.Visibility=visibility;
                }
                foreach(var (header,caption) in compactHeaders)header.Text=caption;
                compactHeaders.Clear();
                if(page==1&&view.Name!="GFAppsV269"&&view.FindName("LocalInventory") is ListBox appList)
                {
                    GfLayoutRegion.SetCompactInventory(appList,false);
                    appList.ItemTemplate=(DataTemplate)appList.FindResource("ApplicationRow");
                    appList.ItemContainerStyle=(Style)appList.FindResource("GFNativeAppsRowStyle");
                }
                if(page==2&&view.FindName("GFNativeDriversDetails") is Border&&view.FindName("LocalInventory") is ListBox driverList)
                {
                    GfLayoutRegion.SetCompactInventory(driverList,false);
                    driverList.ItemTemplate=(DataTemplate)driverList.FindResource(GfLayoutRegion.GetPreparedSelection(driverList)?"GFDriversVisualRow":"InventoryRow");
                    driverList.ItemContainerStyle=(Style)driverList.FindResource("GFNativeAppsRowStyle");
                }
                foreach(var (item,point) in entries)
                {
                    Canvas.SetLeft(item,point.X);Canvas.SetTop(item,point.Y);
                }
                if(entries.Count>0 && entries.First().Key.Parent is Canvas content)
                {
                    content.Width=992;content.Height=Math.Max(0,((entries.Count/5+2)/3)*169-12);
                }
                entries.Clear();originals.Clear();body.Height=0;
                view.Width=1690;view.Height=911;
                return;
            }
            view.Width=1034;view.Height=height;
            scroll.Height=height-230;
            bool apps=view.Name=="GFAppsV269";
            var detailSurface=view.Children.OfType<Border>().FirstOrDefault(e=>page==1&&!apps?e.Name=="GFNativeAppsDetails":page==2&&e.Name=="GFNativeDriversDetails"||GfLayoutRegion.GetRole(e)=="Details"&&(apps?e.Name=="GFAppsDetails":Canvas.GetLeft(e)==1276.25));
            var appsTable=apps?view.Children.OfType<Border>().FirstOrDefault(e=>e.Name=="GFAppsTable"):null;
            if(apps)Canvas.SetLeft(scroll,326);
            bool nativeApps=page==1&&!apps||page==2&&detailSurface?.Name=="GFNativeDriversDetails";bool revisedInventory=!nativeApps&&page is 1 or 2 && detailSurface!=null;
            double primaryOrigin=appsTable==null?(revisedInventory?339.25:300):Canvas.GetLeft(appsTable),
                detailOrigin=detailSurface==null?1326:Canvas.GetLeft(detailSurface);
            double primaryWidth=appsTable?.Width??(revisedInventory?909.75:1014);
            if(view.FindName("V269HomeCopyright") is FrameworkElement copyright)
                Canvas.SetTop(copyright,height-64);
            if(!view.Children.Contains(scroll))view.Children.Add(scroll);
            foreach(var e in view.Children.OfType<FrameworkElement>().ToArray())
            {
                if(e==scroll||originals.ContainsKey(e))continue;
                double x=Canvas.GetLeft(e),y=Canvas.GetTop(e),w=e.Width,h=e.Height;
                if(!double.IsFinite(x+y+w+h))continue;
                var role=GfLayoutRegion.GetRole(e);
                if(apps&&role=="Sidebar"&&e.Name!="V269HomeCopyright")continue;
                originals[e]=new Rect(x,e.Name=="V269HomeCopyright"?847:y,w,h);
                if(role is "ShellSidebar" or "ShellMain" or "ShellOuter"){e.Height=h+height-911;if(role is "ShellMain" or "ShellOuter")e.Width=w-656;continue;}
                if(apps&&e.Name=="GFAppsSplitter"){hidden[e]=e.Visibility;e.Visibility=Visibility.Collapsed;continue;}
                if(role is "Header" or "Sidebar" or "Heading" || role==null&&(y<203 || x<300))
                {
                    if(x>=1576||apps&&e.Name is "V269HomeMinimize" or "V269HomeClose" or "GFAppsMaxRestore")Canvas.SetLeft(e,x-656);
                    else if(w>1000)e.Width=Math.Max(1,w-656);
                    continue;
                }
                view.Children.Remove(e);body.Children.Add(e);
                double left=x-primaryOrigin,top=y-203,scale=1;
                if(page==0)
                {
                    if(y<660)
                    {
                        bool right=x>=985, lower=y>=432;
                        left=x-(right?985:303);
                        top=y-(lower?432:204)+(lower?456:0)+(right?228:0);
                    }
                    else
                    {
                        top=y-660+912;left=x-303;
                        if(e is Border){w=672;h=306;}
                        else if(e.Name=="HomeRule4Header"){w=644;}
                        else if(e.Name=="HomeRule4Split"){e.Visibility=Visibility.Collapsed;hidden[e]=Visibility.Visible;}
                        else if(e.Name.StartsWith("HomeRule4Row"))
                        {
                            int j=int.Parse(e.Name.Substring("HomeRule4Row".Length));
                            left=208;w=450;if(j>=4)top+=120;
                        }
                        else if(e.Name.StartsWith("Metric4_")||e.Name.StartsWith("HomeLabel4_"))
                        {
                            int j=int.Parse(e.Name.Substring(e.Name.LastIndexOf('_')+1));
                            bool value=e.Name.StartsWith("Metric");
                            if(j>=4)top+=120;
                            left=value?398:208;w=value?260:190;
                        }
                        else if(w>672)w=600;
                    }
                }
                else if(page==7)
                {
                    if(x>=991){left=x-991;top=y-203+693;}
                    else {left=x-300;top=y-203;}
                    if(GfTesterProfile.Enabled&&x>=991&&e.Visibility==Visibility.Collapsed){top=0;h=0;}
                }
                else if(page==4&&e.Name=="GFConnectionQuality")
                {
                    left=0;top=552;w=672;h=351;
                }
                else if(page==4&&x>=300&&x<1314&&y>=203&&y<(GfTesterProfile.Enabled?884:533))
                {
                    int pitchX=GfTesterProfile.Enabled?342:256,pitchY=GfTesterProfile.Enabled?169:110,cols=GfTesterProfile.Enabled?3:4;
                    int index=(int)((y-203)/pitchY)*cols+(int)((x-300)/pitchX);
                    double cx=(index%3)*226,cy=(index/3)*138;
                    if(e is Border){left=cx;top=cy;w=216;h=128;}
                    else if(e is Image){left=cx+10;top=cy+11;}
                    else if(e is Button){left=cx+94;top=cy+80;}
                    else if(e is TextBlock){left=cx+56;top=cy+9;w=150;h=70;}
                }
                else if(role is "Details" or "DetailsHeading" or "InventoryField" || role==null&&x>=(nativeApps?detailOrigin:1326))
                {
                    var offset=page switch{1=>500,2=>nativeApps?500:486,3=>944,4=>(GfTesterProfile.Enabled?552:917),5=>862,6=>693,_=>693};
                    left=x-detailOrigin;top=y-203+(apps?Math.Max(514,((appsTable==null?878.5:Canvas.GetTop(appsTable)+appsTable.Height)-203)*672/primaryWidth+14):revisedInventory?514:offset);
                    if(nativeApps)
                    {
                        if(e.Name is "GFNativeAppsDetails" or "GFNativeDriversDetails")w=672;
                        else if(e is Border || e is TextBlock)w=Math.Max(1,672-left-14);
                    }
                    else if(page==3&&e.Name=="CleanupDetailIcon"){}
                    else if(page==3&&(e.Name=="CleanupSafetyCard"||e.Name.StartsWith("CleanupDetailRule")))w=Math.Max(1,672-left-14);
                    else if(page==5&&e.Name.StartsWith("SystemDetailRule"))w=Math.Max(1,672-left-14);
                    else if(e is Border)w=672;
                    else if(e is TextBlock && w>=280)w+=339;
                }
                else if(page==3&&y<499)
                {
                    int pitch=page==3?148:169;
                    int col=(int)((x-300)/342),row=(int)((y-203)/pitch);
                    int index=row*3+col;
                    left=x-300-col*342+index%2*342;
                    top=y-203-row*pitch+index/2*pitch;
                }
                else if(page==3&&y>=499)
                {
                    // 720p disk section: keep real text, meters, and button hit targets
                    // at native size. Reflow estimates into five rows, never scale them.
                    left=x-300;top=444+y-499;
                    if(e is Border&&x==300&&y==499){left=6;top=444;w=672;h=486;}
                    else if(e.Name=="CleanupDiskSectionIcon"){left=18;top=454;}
                    else if(e.Name=="V269DiskHeading"){left=52;top=455;w=602;}
                    else if(e.Name=="Itemgfn0060"){left=18;top=489;w=190;h=40;}
                    else if(e.Name=="Itemgfn0061"){left=220;top=489;w=203;h=40;}
                    else if(e.Name=="Itemgfn0062"){left=435;top=489;w=160;h=40;}
                    else if(e.Name=="CleanupSectionRule"){left=18;top=536;w=642;}
                    else if(e.Name=="Itemgfn0064"){left=18;top=544;w=642;}
                    else if(e.Name.StartsWith("CleanupEstimateRule"))
                    {
                        var parts=e.Name.Substring("CleanupEstimateRule".Length).Split('_');
                        int col=int.Parse(parts[0]),row=int.Parse(parts[1]);
                        left=18;top=570+(row*2+col)*27+25;w=642;
                    }
                    else if(e.Name.StartsWith("Itemgfn")&&int.TryParse(e.Name.Substring(7),out int field)&&field is >=66 and <=75)
                    {
                        int row=(field-66)/2;bool value=(field-66)%2==1;
                        left=value?326:18;top=570+row*27;w=value?334:298;h=23;
                    }
                    else if(e.Name=="CleanupLocalVolumesTitle"){left=18;top=710;w=290;}
                    else if(e.Name=="Itemgfn0076"){left=326;top=710;w=334;h=23;}
                    else if(AutomationProperties.GetAutomationId(e)=="DiskUsage"){left=18;top=736;w=642;h=180;}
                }
                else if(page==6 && e is ScrollViewer startup)
                {
                    w=678;
                    if(startup.Content is Canvas content)
                    {
                        int i=0;
                        foreach(FrameworkElement item in content.Children)
                        {
                            entries[item]=new Point(Canvas.GetLeft(item),Canvas.GetTop(item));
                            int slot=i++/5;
                            Canvas.SetLeft(item,Canvas.GetLeft(item)-slot%3*336+slot%2*336);
                            Canvas.SetTop(item,Canvas.GetTop(item)-slot/3*169+slot/2*169);
                        }
                        content.Width=656;content.Height=Math.Max(0,((i/5+1)/2)*169-12);
                    }
                }
                else if(page==1&&!apps)
                {
                    // 720p: readable rows with all six values grouped in four columns.
                    // Preserve the full-width projection and scroll to the detail panel.
                    left=x-300;top=y-203;
                    if(e.Name=="V269AppsVerify"){left=6;top=1;w=142;h=44;}
                    else if(e.Name=="V269AppsSearch"){left=158;top=1;w=334;h=44;}
                    else if(e.Name=="V269AppSort"){left=502;top=1;w=170;h=44;}
                    else if(e is Border&&x==300&&y==259){left=6;top=56;w=672;h=430;}
                    else if(e.Name=="LocalInventory"&&e is ListBox lb)
                    {
                        left=8;top=102;w=668;h=380;
                        GfLayoutRegion.SetCompactInventory(lb,true);
                        lb.ItemTemplate=(DataTemplate)lb.FindResource("GFCompactApplicationRow");
                        lb.ItemContainerStyle=(Style)lb.FindResource("GFCompactAppsRowStyle");
                    }
                    else if(y==271&&e is TextBlock header)
                    {
                        top=68;h=29;
                        compactHeaders[header]=header.Text;
                        if(x==315){left=17;w=250;header.Text="Aplicativo / Editor";}
                        else if(x==589){left=266;w=135;header.Text="Versão / Data";}
                        else if(x==714||x==899){hidden[e]=e.Visibility;e.Visibility=Visibility.Collapsed;}
                        else if(x==1036){left=397;w=128;}
                        else if(x==1184){left=532;w=112;}
                    }
                    else if(e is ProgressBar){left=8;w=668;}
                }
                else if(page==2&&nativeApps)
                {
                    // Driver inventory: keep text and hit targets at the normal authored
                    // size. Group current/available versions vertically, with detail below.
                    left=x-300;top=y-203;
                    if(e.Name=="Itemgfn0035"){left=6;top=1;w=142;h=44;}
                    else if(e.Name=="Itemgfn0037"){left=158;top=1;w=334;h=44;}
                    else if(e.Name=="V269DriversSort"){left=502;top=1;w=170;h=44;}
                    else if(e is Border&&x==300&&y==259){left=6;top=56;w=672;h=430;}
                    else if(e.Name=="LocalInventory"&&e is ListBox lb)
                    {
                        left=8;top=102;w=668;h=380;
                        GfLayoutRegion.SetCompactInventory(lb,true);
                        lb.ItemTemplate=(DataTemplate)lb.FindResource("GFCompactDriverRow");
                        lb.ItemContainerStyle=(Style)lb.FindResource("GFCompactAppsRowStyle");
                    }
                    else if(y==271&&e is TextBlock header)
                    {
                        top=68;h=29;compactHeaders[header]=header.Text;
                        if(x==315){left=17;w=325;}
                        else if(x==739){left=352;w=190;header.Text="Atual / disponível";}
                        else if(x==989){hidden[e]=e.Visibility;e.Visibility=Visibility.Collapsed;}
                        else if(x==1184){left=543;w=112;}
                    }
                    else if(e is ProgressBar){left=8;w=668;}
                }
                else if(page==5)
                {
                    // A compact system page must reflow, not shrink fonts and hit targets.
                    // 720p uses the same authored controls and a vertical scroll view.
                    left=x-300;top=y-203;
                    if(y<345)
                    {
                        if(e is Border && x==300){left=6;top=0;w=672;h=144;}
                        else if(e.Name=="Itemgfn0038"){left=50;top=17;w=300;}
                        else if(e.Name=="Itemgfn0039"){left=348;top=12;w=198;h=40;}
                        else if(e.Name=="V269WindowsUpdateHistory"){left=552;top=12;w=112;h=40;}
                        else if(e.Name=="Itemgfn0041"){left=15;top=77;w=642;h=50;}
                        else if(e.Name=="GFUpdateOfferList"){left=15;top=74;w=642;h=65;}
                        else if(y==268 && e is Border){left=14;top=65;w=644;}
                    }
                    else if(y<635)
                    {
                        if(e is Border && x==300){left=6;top=156;w=672;h=380;}
                        else if(e.Name=="Itemgfn0046"){left=50;top=169;w=610;}
                        else if(y==357&&e is System.Windows.Shapes.Path){left=16;top=168;}
                        else if(y==390&&e is Border){left=14;top=201;w=644;}
                        else if(y>=400&&y<=550)
                        {
                            int card=x<646?0:x<980?1:2;
                            double oldX=312+334*card;
                            double cardX=14+(card%2)*326, cardY=208+(card/2)*162;
                            left=cardX+x-oldX;top=cardY+y-400;
                            if(e is Border && y==400){left=cardX;top=cardY;w=314;h=150;}
                            else if(w>250)w=Math.Min(w,314-(x-oldX)-12);
                        }
                        else if(e.Name=="Itemgfn0064"){left=348;top=387;w=120;h=27;}
                        else if(e.Name=="V269Hibernation"){left=475;top=387;w=51;h=26;}
                        else if(e.Name=="Itemgfn0066"){left=348;top=423;w=310;h=32;}
                        else if(e.Name=="Itemgfn0067"){left=348;top=462;w=310;h=42;}
                    }
                    else
                    {
                        if(e is Border&&x==300){left=6;top=548;w=672;h=300;}
                        else if(e.Name=="Itemgfn0069"){left=50;top=559;w=610;}
                        else if(y==644&&e is System.Windows.Shapes.Path){left=16;top=557;}
                        else if(y==676&&e is Border){left=14;top=589;w=644;}
                        else if(e.Name=="V269RamUsageCaption"){left=16;top=602;w=320;h=30;}
                        else if(e.Name=="RamUsage"){left=336;top=602;w=326;h=30;}
                        else if(e.Name=="RamGauge"){left=16;top=634;w=644;h=14;}
                        else if(AutomationProperties.GetAutomationId(e)=="MemoryHistory")
                        {
                            left=16;top=650;
                            transforms[e]=e.RenderTransform;
                            e.RenderTransform=new ScaleTransform(644d/949d,1);
                        }
                        else if(e.Name=="RamFree"){left=16;top=752;w=325;h=25;}
                        else if(e.Name=="RamCache"){left=344;top=752;w=316;h=25;}
                        else if(e.Name=="GFRamRelieve"){left=16;top=787;w=252;h=38;}
                        else if(e.Name=="GFRamAuto"){left=282;top=787;w=378;h=38;}
                    }
                }
                else
                {
                    scale=672d/primaryWidth;
                    left*=scale;
                    top=page==3?444+(y-499)*scale:top*scale;
                }
                if(scale!=1){transforms[e]=e.RenderTransform;e.RenderTransform=new ScaleTransform(scale,scale);}
                Place(e,left,top,w,h);
                body.Height=Math.Max(double.IsNaN(body.Height)?0:body.Height,top+h*scale+6);
            }
        }
    }
    readonly Reflow[] layouts=new Reflow[9];
    readonly Button[] appsNav=new Button[8];
    readonly FrameworkElement[] appsIcons=new FrameworkElement[8];
    PageHost? sharedMenuHost;
    Canvas? legacyChrome;
    Canvas? sharedFrame;
    Decorator? appsPaintHost;
    readonly Dictionary<Border,ImageBrush> appsPaint=new();
    int appsPaintTheme=-1;
    bool appsPaintActive;

    string? appsShellKey;
    Border? bodyOutline;
    Canvas? retainedLegacyGroup;
    Brush? retainedNormalShell,retainedAppsShell;
    readonly bool retainedHandoff=Environment.GetCommandLineArgs().Contains("--gf-prova-shell-retido");
    void UpdateRetainedShellBrushes()
    {
        if(retainedLegacyGroup==null)return;
        var resources=Application.Current.Resources;
        retainedNormalShell=resources["GF151719"] as Brush;
        retainedAppsShell=appsShellKey==null?retainedNormalShell:resources[appsShellKey] as Brush;
        ApplyRetainedShellBrush(current==1);
    }
    void ApplyRetainedShellBrush(bool apps)
    {
        if(sharedFrame==null)return;
        var wanted=apps?retainedAppsShell:retainedNormalShell;
        if(wanted!=null&&!ReferenceEquals(sharedFrame.Background,wanted))sharedFrame.Background=wanted;
    }
    bool AppsVectors=>AppsPrototype&&views[1].FindName("GFAppsOuterFrame") is Border;
    bool AppsPrototype=>views[1]?.Name=="GFAppsV269";
    Button NavigationButton(int page)=>resident is {SharedShell:true,RetainedShellMenu:false}?nav[Math.Min(page,7)]:current==1&&resident?.AppsNativeNav is {} nativeApps?nativeApps[Math.Min(page,7)]:current==6&&startupVisualActive?startupVisualNav[Math.Min(page,7)]:current==2&&driversVisualActive?driversVisualNav[Math.Min(page,7)]:current==3&&cleanupVisualActive?cleanupVisualNav[Math.Min(page,7)]:current==4&&repairVisualActive?repairVisualNav[Math.Min(page,7)]:current==5&&systemVisualActive?systemVisualNav[Math.Min(page,7)]:resident?.Extras.TryGetValue(current,out var extraNav)==true?extraNav.Nav[Math.Min(page,7)]:current==7&&settingsVisualActive?settingsVisualNav[Math.Min(page,7)]:current==7&&resident?.SettingsNav is {} localSettings?localSettings[Math.Min(page,7)]:AppsPrototype&&current==1?appsNav[Math.Min(page,7)]:nav[Math.Min(page,7)];
    // Keep WPF drawings resident. Only the selected page exposes focus and automation children.
    sealed class PageHost : Decorator
    {
        sealed class PagePeer(PageHost host) : FrameworkElementAutomationPeer(host)
        {
            protected override List<AutomationPeer>? GetChildrenCore()=>host.Selected?base.GetChildrenCore():null;
            protected override bool IsOffscreenCore()=>!host.Selected||base.IsOffscreenCore();
            protected override bool IsControlElementCore()=>false;
            protected override bool IsContentElementCore()=>false;
        }
        protected override AutomationPeer OnCreateAutomationPeer()=>new PagePeer(this);
        bool Selected {get;set;}
        bool pendingPeerUpdate;
        void RefreshPeer()
        {
            pendingPeerUpdate=false;
            UIElementAutomationPeer.FromElement(this)?.InvalidatePeer();
        }
        public void SelectPage(bool selected)
        {
            // An empty clip prunes hit testing at the layer without coercing every child.
            Selected=selected;
            Clip=selected?null:Geometry.Empty;
            var mode=selected?KeyboardNavigationMode.Continue:KeyboardNavigationMode.None;
            KeyboardNavigation.SetTabNavigation(this,mode);
            KeyboardNavigation.SetControlTabNavigation(this,mode);
            KeyboardNavigation.SetDirectionalNavigation(this,mode);
            // Keep selection synchronous. Merge redundant tree notifications on rapid switches.
            if(!pendingPeerUpdate && UIElementAutomationPeer.FromElement(this)!=null)
            {
                pendingPeerUpdate=true;
                Dispatcher.InvokeAsync(RefreshPeer,System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }
    }
    readonly PageHost[] hosts=new PageHost[9];
    readonly Canvas[] views=new Canvas[9];
    readonly Button[] nav=new Button[8];
    readonly Image[] icons=new Image[8];
    readonly ImageSource[] normal=new ImageSource[8],active=new ImageSource[8];
    readonly Border rail=new(){Width=4,Height=46,CornerRadius=new CornerRadius(2),Background=new SolidColorBrush(Color.FromRgb(200,208,215)),IsHitTestVisible=false};
    readonly string[] state=Enumerable.Repeat("Somente leitura",9).ToArray();
    readonly TextBlock status=new(){Foreground=Brushes.White,Margin=new Thickness(10,3,10,3),TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis};
    readonly List<Func<Task>> reads=new();
    readonly LiveHardwareMonitor hardwareEngine=new();
    readonly SharedHardwareCapture hardware;
    readonly CancellationTokenSource hardwareStop=new();
    Func<Task>? readHomeInventory;
    bool loggedFirstHardware,loggedCpuReady,cpuReadFault;
    // This is a read-only seam for the separate Monitor; not a second sampler.
    internal LiveHardwareSample? LatestHardware=>hardware.Latest;
    readonly List<string> events=new();
    readonly bool trace=Environment.GetCommandLineArgs().Contains("--tempos");
    readonly record struct ResidentTrace(long At,int From,int To,bool Animate,long Started,long Submit,long Receipt,long Returned,long End)
    {
        public string Format()=>$"{At} resident-switch {From}>{To} {Animate} {Started} {Submit} {Receipt} {Returned} {End}";
    }
    readonly List<ResidentTrace>? residentTraces=Environment.GetCommandLineArgs().Contains("--tempos")?new(4096):null;
    IEnumerable<string> MergedTrace()
    {
        int i=0;
        foreach(var entry in events)
        {
            long qpc=long.Parse(entry.AsSpan(0,entry.IndexOf(' ')),System.Globalization.CultureInfo.InvariantCulture);
            while(residentTraces!=null&&i<residentTraces.Count&&residentTraces[i].At<qpc)yield return residentTraces[i++].Format();
            yield return entry;
        }
        while(residentTraces!=null&&i<residentTraces.Count)yield return residentTraces[i++].Format();
    }
    int current=-1;
    bool animate;
    readonly FrameworkElement appsTransitionIcon;
    readonly System.Windows.Media.Animation.DoubleAnimation fade=new(.88,1,TimeSpan.FromMilliseconds(110))
        {FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop};
    readonly bool handoffDispatcherClock=Environment.GetCommandLineArgs().Contains("--gf-prova-relogio-ui");
    System.Windows.Threading.DispatcherTimer? handoffTimer;
    UIElement? handoffAnimated;
    double handoffBaseOpacity;
    long handoffStart;
    void StopHandoffClock()
    {
        handoffTimer?.Stop();
        if(handoffAnimated is UIElement target)
        {
            handoffAnimated=null;
            target.SetCurrentValue(OpacityProperty,handoffBaseOpacity);
        }
    }
    void StartHandoffClock(UIElement target)
    {
        if(target.HasAnimatedProperties)target.BeginAnimation(OpacityProperty,null);
        handoffAnimated=target;
        handoffBaseOpacity=target.Opacity;
        handoffStart=Stopwatch.GetTimestamp();
        target.SetCurrentValue(OpacityProperty,handoffBaseOpacity*.88);
        if(handoffTimer==null)
        {
            handoffTimer=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background,Dispatcher)
                {Interval=TimeSpan.FromMilliseconds(16)};
            handoffTimer.Tick+=(_,_)=>{
                if(handoffAnimated is not UIElement live){handoffTimer.Stop();return;}
                double t=Stopwatch.GetElapsedTime(handoffStart).TotalMilliseconds/110;
                if(t>=1){StopHandoffClock();return;}
                live.SetCurrentValue(OpacityProperty,handoffBaseOpacity*(.88+.12*Math.Clamp(t,0,1)));
            };
        }
        handoffTimer.Start();
    }
    long input;
    string kind="button";

    
    static object Load(string page)=>Application.LoadComponent(new Uri("/GerenciadorFinal;component/"+page+".xaml",UriKind.Relative));
    void Log(string text)
    {
        if(trace)events.Add(Stopwatch.GetTimestamp()+" "+text);
    }
    Product():this(false){}
    Product(bool startInTray)
    {
        // Cache details are additional telemetry: keep them outside the initial inventory
        // critical path and use the existing shared background capture, never navigation.
        hardware=new(()=>GfMonitorSessionLease.Capture(()=>{
            var sample=hardwareEngine.Capture();
            try
            {
                return Volatile.Read(ref memoryDetailsReady)&&sample.Memory!=null?
                    sample with {MemoryDetails=WindowsMemoryDetailsReader.Capture()}:sample;
            }
            catch(Exception ex) when(ex is not OutOfMemoryException){return sample;}
        },hardwareStop.Token));
        Title=GfTesterProfile.Enabled?"Gerenciador Final • Testadores":"Gerenciador Final • WPF • Candidata";
        Background=new SolidColorBrush(Color.FromRgb(21,23,25));
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        if(compactShell)
        {
            // The GF-authored caption (minimize/close) is the sole visible chrome.
            // A slender native hit-test edge retains Windows resizing and dragging,
            // without a second title bar or system caption buttons.
            WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.CanResize;
            System.Windows.Shell.WindowChrome.SetWindowChrome(this,new System.Windows.Shell.WindowChrome
            {
                CaptionHeight=10,ResizeBorderThickness=new Thickness(4),GlassFrameThickness=new Thickness(0),
                CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false
            });
        }
        Width=Math.Min(1530,SystemParameters.WorkArea.Width*.88);
        Height=Math.Min(compactShell?880:980,SystemParameters.WorkArea.Height*.96);
        if(compactShell)
        {
            // Guard the normal window against the accidental narrow-layout breakpoint on larger screens.
            double availableW=SystemParameters.WorkArea.Width,availableH=SystemParameters.WorkArea.Height;
            MinWidth=Math.Min(1290,availableW*.88);MinHeight=Math.Min(620,availableH*.85);
            if(Width>=1290)Height=Math.Clamp(Width*(911-HeaderCut)/1690,MinHeight,availableH*.96);
        }
        var panel=new DockPanel{UseLayoutRounding=true};
        Content=panel;
        DockPanel.SetDock(status,Dock.Bottom);
        AutomationProperties.SetAutomationId(status,"GFStatus");
        if(!compactShell)panel.Children.Add(status);
        // Round the viewport origin at monitor DPI, not the authored coordinates inside it.
        var grid=new Grid{Width=1690,Height=911,UseLayoutRounding=false};
        preparedAppsRoot=grid;
        var surface=NewShellViewport(grid);
        var host=new Decorator{Child=surface};
        appsPaintHost=host;
        panel.Children.Add(host);
        var frame=(Canvas)Load("SharedFrame");
        sharedFrame=frame;
        appsShellKey=Application.Current.Resources.Contains("GFAppsShellSurface")?"GFAppsShellSurface":Application.Current.Resources.Contains("AppsShellCustom")?"AppsShellCustom":null;
        legacyChrome=frame.FindName("LegacyChrome") as Canvas;
        var chrome=frame.Children.OfType<FrameworkElement>().Where(e=>e!=legacyChrome).Concat(legacyChrome?.Children.OfType<FrameworkElement>()??Enumerable.Empty<FrameworkElement>()).Select(e=>
            (Node:e,X:Canvas.GetLeft(e),Y:Canvas.GetTop(e),e.Width,e.Height)).ToArray();
        var resizeTimer=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(70)};
        double lastHostWidth=-1,lastHostHeight=-1;
        void ReflowHost()
        {
            if(host.ActualWidth<=0||host.ActualHeight<=0)return;
            if(Math.Abs(lastHostWidth-host.ActualWidth)<.5&&Math.Abs(lastHostHeight-host.ActualHeight)<.5)return;
            lastHostWidth=host.ActualWidth;lastHostHeight=host.ActualHeight;
            RestoreResidentScenes("resize");if(settingsVisualActive){RestoreSettingsVisual();if(current==7)SetLocalChrome(false);}if(systemVisualActive){RestoreSystemVisual();if(current==5)SetLocalChrome(false);}if(repairVisualActive){RestoreRepairVisual();if(current==4)SetLocalChrome(false);}if(cleanupVisualActive){RestoreCleanupVisual();if(current==3)SetLocalChrome(false);}if(driversVisualActive){RestoreDriversVisual();if(current==2)SetLocalChrome(false);}if(startupVisualActive){RestoreStartupVisual();if(current==6)SetLocalChrome(false);}if(homeVisualActive)RestoreHomeVisual();
            double w=host.ActualWidth,h=host.ActualHeight;
            if(w<=0||h<=0)return;
            bool compact=w<1290 || w/h<1.45;
            double width=compact?1034:1690;
            double height=compact?Math.Clamp(Math.Floor(width*h/w)+(compactShell?HeaderCut:0),compactShell?830:730,compactShell?1600:1500):911;
            RestoreSidebarGeometry();
            var focused=Keyboard.FocusedElement;
            grid.Width=width;grid.Height=height;UpdateViewportSize(grid);
            foreach(var c in chrome)
            {
                if(c.Width>1000)c.Node.Width=c.Width+width-1690;
                if(c.Height>700)c.Node.Height=c.Height+height-911;
            }
            Canvas.SetTop(nav[7],height-133);
            Canvas.SetTop(icons[7],height-126);
            if(AppsPrototype){Canvas.SetTop(appsNav[7],height-146.25);Canvas.SetTop(appsIcons[7],height-133.75);if(views[1].FindName("GFAppsNavDivider") is Border divider)Canvas.SetTop(divider,height-158.5);}
            if(current>=7)((TranslateTransform)rail.RenderTransform).Y=height-124;
            foreach(var flow in layouts)flow.Arrange(compact,height);
            if(compactShell)ApplyCompactShell();
            if(actionPane?.Visibility==Visibility.Visible)ArrangeContextPane();
            RefreshAppsPaint();RefreshSettingsVisual();RefreshSystemVisual();RefreshRepairVisual();RefreshCleanupVisual();RefreshDriversVisual();RefreshStartupVisual();RefreshHomeVisual();
            if(focused is UIElement item && item.IsDescendantOf(grid)&&!item.IsKeyboardFocused)item.Focus();
        }
        resizeTimer.Tick+=(_,_)=>{resizeTimer.Stop();ReflowHost();};
        host.SizeChanged+=(_,_)=>{
            if(lastHostWidth<0){ReflowHost();return;}
            // Never expose stale resident HWND geometry while the shell is being resized.
            if(resident is not null)RestoreResidentScenes("resize-start");
            resizeTimer.Stop();resizeTimer.Start();
        };
        Closing+=(_,_)=>resizeTimer.Stop();
        frame.IsHitTestVisible=false;
        if(frame.FindName("Brand") is Image brand)
        {
            ClipArtwork(brand);
            brandMark=brand;
            brandDark=brand.Source;
            if(compactShell)
            {
                brandDark=CreateBrandMark(1);brandBlue=CreateBrandMark(0);brandLight=CreateBrandMark(2);brand.Source=brandDark;
            }
            else if(AppsPrototype&&IsCanonicalBrand(brand.Source))
            {
                brandBlue=CreateBrandMark(0);
                brandLight=CreateBrandMark(2);
            }
        }
        if(frame.FindName("GfBodyFrame") is Border outline)
        {
            bodyOutline=outline;outline.SnapsToDevicePixels=true;
            RenderOptions.SetEdgeMode(outline,EdgeMode.Aliased);
        }
        // Build the normal chrome group once, not while handling tab input.
        // Existing children keep their coordinates, resources and authoritative size handlers.
        if(retainedHandoff&&bodyOutline!=null&&legacyChrome!=null)
        {
            frame.Children.Remove(bodyOutline);frame.Children.Remove(legacyChrome);
            retainedLegacyGroup=new Canvas{IsHitTestVisible=false};
            retainedLegacyGroup.Children.Add(bodyOutline);retainedLegacyGroup.Children.Add(legacyChrome);
            frame.Children.Insert(0,retainedLegacyGroup);
        }
        grid.Children.Add(frame);
        var menu=new Canvas();
        for(int i=0;i<pages.Length;i++)
        {
            var view=views[i]=(Canvas)Load(pages[i]);
            if(GfTesterProfile.Enabled&&(i==4||i==7))ConfigureTesterLayout(view,i);
            layouts[i]=new Reflow(view,i);
            var layer=hosts[i]=new PageHost{Child=view};
            layer.SelectPage(false);
            grid.Children.Add(layer);
            foreach(var element in view.Children.OfType<FrameworkElement>().ToArray())
            {
                string id=element.Name;
                if(id.Length>0)AutomationProperties.SetAutomationId(element,id);
                if(element is Button command && (id.StartsWith("V269RepairCommand")||id.StartsWith("V269CleanupCommand")))
                {
                    AutomationProperties.SetName(command,command.Content?.ToString()??"");
                    command.ContentTemplate=(DataTemplate)FindResource(i==3?(id=="V269CleanupCommand4"?"CleanupOpenCaption":"CleanupCommandCaption"):"CardCommandCaption");
                }
                if(i==3&&element is Button toolbar&&id is "Itemgfn0060" or "Itemgfn0061" or "Itemgfn0062")
                    toolbar.ContentTemplate=(DataTemplate)FindResource(id=="Itemgfn0060"?"CleanupSearchCaption":id=="Itemgfn0061"?"CleanupShieldCaption":"CleanupRefreshCaption");
                if(element is TextBlock label)
                {
                    bool repairTitle=i==4&&Canvas.GetLeft(label)>=300&&Canvas.GetLeft(label)<1314&&Canvas.GetTop(label)>=203&&Canvas.GetTop(label)<(GfTesterProfile.Enabled?884:533);
                    label.TextTrimming=repairTitle?TextTrimming.None:TextTrimming.CharacterEllipsis;
                    if(repairTitle)label.TextWrapping=TextWrapping.Wrap;
                }
                if(element is Image art)ClipArtwork(art);
                if(id.StartsWith("V269Nav")||id.StartsWith("Navigation"))
                {
                    bool local=i==1&&AppsPrototype||i==7&&settingsVisualRequested||i==5&&systemVisualRequested||i==4&&repairVisualRequested||i==3&&cleanupVisualRequested||i==2&&driversVisualRequested||i==6&&startupVisualRequested;
                    if(!local)
                    {
                        view.Children.Remove(element);
                        if(i!=0)
                        {
                            if(residentRequested&&i<8)
                            {
                                var authoredMenu=authoredResidentMenus[i]??=new Canvas();
                                authoredMenu.Children.Add(element);
                            }
                            continue;
                        }
                        menu.Children.Add(element);
                    }
                    else if(id.StartsWith("Navigation")){int k=int.Parse(id["Navigation".Length..]);if(i==7)settingsVisualIcons[k]=(Image)element;else if(i==5)systemVisualIcons[k]=(Image)element;else if(i==4)repairVisualIcons[k]=(Image)element;else if(i==3)cleanupVisualIcons[k]=(Image)element;else if(i==2)driversVisualIcons[k]=(Image)element;else if(i==6)startupVisualIcons[k]=(Image)element;else appsIcons[k]=element;}
                    if(element is Button button)
                    {
                        int target=Array.IndexOf(pages,id[7..]);
                        if(local){if(i==7)settingsVisualNav[target]=button;else if(i==5)systemVisualNav[target]=button;else if(i==4)repairVisualNav[target]=button;else if(i==3)cleanupVisualNav[target]=button;else if(i==2)driversVisualNav[target]=button;else if(i==6)startupVisualNav[target]=button;else appsNav[target]=button;}else nav[target]=button;
                        button.ClickMode=ClickMode.Press;
                        button.PreviewMouseLeftButtonDown+=(_,e)=>{
                            if(!e.Handled && button.IsEnabled && SceneAccess.Allowed(button))Switch(target);
                        };
                        // Click preserves keyboard and UI Automation. Re-entry is a no-op.
                        button.Click+=(_,_)=>{if(SceneAccess.Allowed(button))Switch(target);};
                        button.ToolTip=$"{button.Content} (Ctrl+{target+1})";
                    }
                }
                else if(element is Button or CheckBox or ComboBox or Slider)
                {
                    element.IsEnabled=false;
                    element.ToolTip="Indisponível nesta candidata";
                    ToolTipService.SetShowOnDisabled(element,true);
                    AutomationProperties.SetHelpText(element,"Indisponível");
                }
            }
            Bind(i,"V269HomeClose",Close);
            Bind(i,"V269HomeMinimize",MinimizeMainWindow);
            if(i==1&&AppsVectors){
                var maximize=Get<Button>(1,"GFAppsMaxRestore");
                void Update(){maximize.Content=WindowState==WindowState.Maximized?"❐":"□";AutomationProperties.SetName(maximize,WindowState==WindowState.Maximized?"Restaurar janela":"Maximizar janela");}
                Bind(i,"GFAppsMaxRestore",()=>{WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;Update();},"Maximizar ou restaurar a janela real");
                StateChanged+=(_,_)=>Update();Update();
                AutomationProperties.SetName(Get<Button>(1,"V269HomeMinimize"),"Minimizar janela");
                AutomationProperties.SetName(Get<Button>(1,"V269HomeClose"),"Fechar janela");
            }
        }
        appsTransitionIcon=Get<FrameworkElement>(1,"Heading1");
        sharedMenuHost=new PageHost{Child=menu};sharedMenuHost.SelectPage(true);grid.Children.Add(sharedMenuHost);
        for(int i=0;i<8;i++)
        {
            icons[i]=menu.Children.OfType<Image>().Single(x=>x.Name=="Navigation"+i);
            GfNativeData.RoundNavigation(icons[i]);
            normal[i]=icons[i].Source;
            var uri=new Uri($"pack://application:,,,/SelectedNavigation{i}.png");
            active[i]=Application.GetResourceStream(uri) is { } resource?LoadIcon(resource.Stream):normal[i];
            if(AppsPrototype&&appsIcons[i] is Image localImage){GfNativeData.RoundNavigation(localImage);localImage.Source=i==1?active[i]:normal[i];}
        }
        rail.RenderTransform=new TranslateTransform();
        menu.Children.Add(rail);
        for(int i=0;i<8;i++)Highlight(i,false);
        PreviewMouseDown+=(_,_)=>{residentKeyboardSuspended=false;input=Stopwatch.GetTimestamp();kind="mouse";};
        PreviewKeyDown+=(_,e)=>HandleProductKey(e);
        Inventory(1,false);
        if(AppsPrototype)SetupAppsSplitter();
        Inventory(2,true);
        Startup();
        Diagnostics();
        if(GfTesterProfile.MonitorAllowed)
        {
            SetupPortableMonitorSettings();
            SetupMonitorLaunchListener();
        }
        SetupProductActions(panel,grid);
        Maintenance();
        Switch(0);
        SetupContextPanels();
        SetupConnectionQuality();
        foreach(var (page,key) in new[]{(3,"Itemgfn0102"),(4,"Itemgfn0091"),(5,"Itemgfn0094")})
        {
            var value=Get<TextBlock>(page,key);
            Canvas.SetLeft(value,1434);value.Width=208;value.Height=42;if(page==3)value.TextAlignment=TextAlignment.Right;
        }
        SetupMemoryGraph();
        BindMemoryActions();
        SetupCompactShell(grid);
        SetupTheme();
        SetupGeneralSettings();
        SetupTray(startInTray);
        SetupSettingsVisual();SetupSystemVisual();SetupRepairVisual();SetupCleanupVisual();SetupDriversVisual();SetupStartupVisual();SetupHomeVisual();
        UpdateRetainedShellBrushes();
        if(AppsPrototype&&views[1].FindName("GFAppsDetails") is Border detail)
            detail.SizeChanged+=(_,_)=>RefreshAppsPaint();
        DpiChanged+=(_,_)=>Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(RefreshAppsPaint));
        ContentRendered+=StartInitialReads;
        Closing+=(_,e)=>{if(exportingDiagnostic){e.Cancel=true;State(7,"Aguarde a conclusão do diagnóstico local.");}};
        WireOwnedDiagnostic();
        WireRealScenesPilot();
        WireResidentScenes();
        WireResidentProductTest();
        Closed+=(_,_)=>{
            adminHandoff.MarkClosed();
            StopHandoffClock();
            hardwareStop.Cancel();
            hardwareEngine.Dispose();
            reliability.Dispose();
            ClosePortableMonitor();
            if(trace)try{File.WriteAllLines(Path.Combine(Path.GetTempPath(),$"GF-{Environment.ProcessId}.log"),MergedTrace());}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        };
    }
    void HandleProductKey(KeyEventArgs e)
    {
        if(e.Handled)return;
            input=Stopwatch.GetTimestamp();kind="key";
            if(e.Key==Key.M&&Keyboard.Modifiers==ModifierKeys.Control)
            {
                e.Handled=true;
                if(!e.IsRepeat&&GfTesterProfile.MonitorAllowed)TogglePortableMonitor();
                return;
            }
            if(e.Key==Key.F8){e.Handled=true;animate=!animate;ResidentAnimationChanged();appsInventoryPulseOwned?.Invoke();ShowState();Log("animation "+animate);return;}
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key>=Key.D1&&e.Key<=Key.D8)
            {
                e.Handled=true;
                Switch(e.Key-Key.D1);
                NavigationButton(current).Focus();
            }
    }
    bool ownedRouteInventoryReady;
    readonly bool parkInactiveAppsPulse=Environment.GetCommandLineArgs().Contains("--gf-prova-suspender-pulso-oculto")||V269AdminSessionLauncher.PresentationEnabled("--gf-cenas-interativo");
    Action? appsInventoryPulseOwned;

    // Experimental: the original WPF trees remain the authority, with a reversible HWND pair
    // only at exact authored geometry. No application data or controls are cloned.
    readonly record struct ResidentBounds(double RootWidth,double RootHeight,double DetailWidth,double DpiX,double DpiY,int Left,int Top,int Width,int Height,bool FullHost);
    sealed class ResidentExtra(int page,int index,Grid scene,Canvas? menu,Button[] nav)
    {
        public readonly int Page=page,Index=index;
        public readonly Grid Scene=scene;
        public readonly Canvas? Menu=menu;
        public readonly Button[] Nav=nav;
        public Viewbox? View;
        public ScenePilotGate? Gate;
        public System.Windows.Interop.HwndSource? Source;
        public long OrderReceipt;
    }
    readonly record struct SceneRegion(int Left,int Top,int Width,int Height,int OffsetX,int OffsetY);
    sealed class ResidentPair(Viewbox viewport,Grid appsScene,UIElement? decoration,int appsIndex,int decorationIndex,ResidentBounds bounds)
    {
        public readonly Viewbox Viewport=viewport;
        public readonly Grid AppsScene=appsScene;
        public readonly UIElement? Decoration=decoration;
        public readonly ResidentBounds Bounds=bounds;
        public bool SharedShell,RetainedShellMenu;
        public readonly PageHost?[] ShellMenuHosts=new PageHost?[8];
        public readonly SceneAccess?[] ShellMenuAccess=new SceneAccess?[8];
        public SceneRegion Region=new(bounds.Left,bounds.Top,bounds.Width,bounds.Height,0,0);
        public Grid? ShellGrid;
        public Canvas? ShellHeader;
        public readonly List<(DependencyProperty Property,object Prior)> ShellViewportValues=new();
        public int ShellMenuIndex=-1;
        public readonly List<(FrameworkElement Node,int Index)> MovedHeader=new();
        public readonly List<(FrameworkElement Node,Visibility Prior)> HiddenHeader=new();

        public readonly int AppsIndex=appsIndex,DecorationIndex=decorationIndex;
        public Viewbox? HomeView,AppsView;
        public ScenePilotGate? HomeGate,AppsGate;
        public System.Windows.Interop.HwndSource? Home,Apps;
        public object? PriorTextMode;
        public long ReadyAfter,HomeOrderReceipt,AppsOrderReceipt,SettingsOrderReceipt;
        public Grid? SettingsScene;
        public Viewbox? SettingsView;
        public Canvas? AppsMenu,SettingsMenu;
        public Button[]? AppsNativeNav;
        public Button[]? SettingsNav;
        public ScenePilotGate? SettingsGate;
        public System.Windows.Interop.HwndSource? Settings;
        public int SettingsIndex=-1;
        public readonly Dictionary<int,ResidentExtra> Extras=new();
        public IEnumerable<int> Pages=>new[]{0,1,7}.Where(Contains).Concat(Extras.Keys.Where(Contains));
        public bool Contains(int page)=>page is 0 or 1 || page==7&&Settings!=null || Extras.TryGetValue(page,out var slot)&&slot.Source!=null;
        public System.Windows.Interop.HwndSource Source(int page)=>page switch{0=>Home!,1=>Apps!,7=>Settings!,_=>Extras[page].Source!};
        public ScenePilotGate Gate(int page)=>page switch{0=>HomeGate!,1=>AppsGate!,7=>SettingsGate!,_=>Extras[page].Gate!};
        public long Receipt(int page)=>page switch{0=>HomeOrderReceipt,1=>AppsOrderReceipt,7=>SettingsOrderReceipt,_=>Extras[page].OrderReceipt};
        public void ResetReceipt(int page){switch(page){case 0:HomeOrderReceipt=0;break;case 1:AppsOrderReceipt=0;break;case 7:SettingsOrderReceipt=0;break;default:Extras[page].OrderReceipt=0;break;}}
    }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct ResidentWindowPos { public IntPtr hwnd,after;public int x,y,cx,cy;public uint flags; }
    static void WatchResidentOrder(System.Windows.Interop.HwndSource source,Action<long> received)
    {
        source.AddHook((IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled)=>{
            // WM_WINDOWPOSCHANGED is a notification delivered by the window manager,
            // not a self-reported timestamp after calling SetWindowPos. Do not consume the WPF message.
            if(msg==0x0047&&lParam!=IntPtr.Zero)
            {
                // WINDOWPOS: two HWND pointers, four int coordinates, then UINT flags.
                if(System.Runtime.InteropServices.Marshal.ReadIntPtr(lParam)==hwnd
                    &&(System.Runtime.InteropServices.Marshal.ReadInt32(lParam,2*IntPtr.Size+16)&0x0004)==0)received(Stopwatch.GetTimestamp());
            }
            return IntPtr.Zero;
        });
    }
    ResidentPair? resident;
    bool residentChanging,residentFault,residentKeyboardSuspended;
    long residentRetryAfter;
    ComboBox? residentAppSortControl,residentDriverSortControl,residentThemeControl;
    Border? residentDetailSurface;
    System.Windows.Interop.WindowInteropHelper? residentOwner;
    readonly string?[] retainedStatusSource=new string?[9];
    readonly string?[] retainedStatusOff=new string?[9],retainedStatusOn=new string?[9];
    void EnsureStatus(int page)
    {
        var value=state[page];
        if(retainedStatusOff[page]!=null&&string.Equals(retainedStatusSource[page],value,StringComparison.Ordinal))return;
        retainedStatusSource[page]=value;
        value=PortableOperationStatus.FooterSummary(value);
        string profile=GfTesterProfile.Enabled?"Testadores":"Candidata";
        string monitor=GfTesterProfile.MonitorAllowed?"Ctrl+M Monitor  •  ":"";
        retainedStatusOff[page]=$"{profile}  •  Ctrl+1–8  •  {monitor}F8 animações desligadas  •  {value}";
        retainedStatusOn[page]=$"{profile}  •  Ctrl+1–8  •  {monitor}F8 animações ligadas  •  {value}";
    }
    readonly bool residentRequested=V269AdminSessionLauncher.PresentationEnabled("--gf-cenas-interativo");
    // Keep the actual authored navigation elements detached at first load. Their controls
    // are retained rather than reparsing every page XAML on every resident-scene rebuild.
    readonly Canvas?[] authoredResidentMenus=new Canvas?[9];
    readonly Button[]?[] authoredResidentButtons=new Button[]?[9];
    readonly bool residentAdaptive=V269AdminSessionLauncher.PresentationEnabled("--gf-cenas-interativo-adaptativo");
    readonly bool residentSharedShell=V269AdminSessionLauncher.PresentationEnabled("--gf-cenas-shell-permanente");
    readonly bool residentShellMenuRetained=V269AdminSessionLauncher.PresentationEnabled("--gf-cenas-shell-menu-retido");
    readonly bool residentSettings=V269AdminSessionLauncher.PresentationEnabled("--gf-cenas-configuracoes");
    readonly bool residentSystem=V269AdminSessionLauncher.PresentationEnabled("--gf-cenas-sistema");
    readonly bool residentRepair=V269AdminSessionLauncher.PresentationEnabled("--gf-cenas-reparo");
    readonly bool residentCleanup=V269AdminSessionLauncher.PresentationEnabled("--gf-cenas-limpeza");
    readonly bool residentDrivers=V269AdminSessionLauncher.PresentationEnabled("--gf-cenas-drivers");
    readonly bool residentStartup=V269AdminSessionLauncher.PresentationEnabled("--gf-cenas-inicializacao");
    ResidentBounds? ReadResidentBounds()
    {
        if(appsPaintHost==null||!IsLoaded)return null;
        var dpi=VisualTreeHelper.GetDpi(this);
        double w=appsPaintHost.ActualWidth,h=appsPaintHost.ActualHeight;
        double rw=preparedAppsRoot.Width,rh=preparedAppsRoot.Height;
        if(w<=0||h<=0||rw<=0||rh<=0||!double.IsFinite(w+h+rw+rh)||dpi.DpiScaleX<=0||dpi.DpiScaleY<=0)return null;
        bool reference=!compactShell&&preparedApps!=null&&preparedAppsTheme==theme
            &&Math.Abs(dpi.DpiScaleX-1.25)<.00001&&Math.Abs(dpi.DpiScaleY-1.25)<.00001
            &&Math.Abs(w*dpi.DpiScaleX-1690)<.02&&h*dpi.DpiScaleY>=911&&rw==1690&&rh==911;
        if(!reference&&!residentAdaptive)return null;
        double scale=Math.Min(w/rw,h/VisibleRootHeight(rh)),cw=rw*scale,ch=VisibleRootHeight(rh)*scale;
        // The authored dither is anchored at device-pixel origin. Preserve the proven exact-reference rounding expression.
        var origin=appsPaintHost.TranslatePoint(reference?new Point(0,(h-911/dpi.DpiScaleY)/2):new Point(0,0),this);
        int x=(int)Math.Round(origin.X*dpi.DpiScaleX),y=(int)Math.Round(origin.Y*dpi.DpiScaleY);
        int pw=reference?1690:(int)Math.Round(w*dpi.DpiScaleX),ph=reference?911:(int)Math.Round(h*dpi.DpiScaleY);
        if(x<0||y<0||pw<500||ph<400||pw>4096||ph>4096)return null;
        return new ResidentBounds(rw,rh,(residentDetailSurface??=Get<Border>(1,AppsPrototype?"GFAppsDetails":"GFNativeAppsDetails")).Width,dpi.DpiScaleX,dpi.DpiScaleY,x,y,pw,ph,!reference);
    }
    bool ResidentGeometry()
    {
        var bounds=ReadResidentBounds();
        return bounds.HasValue&&(resident==null||resident.Bounds==bounds.Value);
    }
    UIElement ResidentFade(int p)=>p==1?appsTransitionIcon:views[p];
    void PrepareResidentFade(int p)
    {
        var element=ResidentFade(p);
        if(element.HasAnimatedProperties)element.BeginAnimation(OpacityProperty,null);
        double wanted=animate?.88:1;
        if(element.Opacity!=wanted)element.Opacity=wanted;
    }
    bool ResidentCanPrepare()=>residentRequested&&!residentFault&&!residentChanging&&!residentKeyboardSuspended&&resident==null&&ownedRouteInventoryReady
        &&current==0&&WindowState!=WindowState.Minimized&&!maintaining&&runningPage<0&&!recent.ContainsKey(0)&&!recent.ContainsKey(1)&&(!residentSettings||!recent.ContainsKey(7))&&(!residentSystem||!recent.ContainsKey(5))&&(!residentRepair||!recent.ContainsKey(4))&&(!residentCleanup||!recent.ContainsKey(3))&&(!residentDrivers||!recent.ContainsKey(2))&&(!residentStartup||!recent.ContainsKey(6))
        &&actionPane?.Visibility!=Visibility.Visible&&ResidentGeometry()&&Stopwatch.GetTimestamp()>=residentRetryAfter;
    void WireResidentScenes()
    {
        if(!residentRequested)return;
        if(Environment.GetCommandLineArgs().Contains("--gf-cenas-reais-ensaio"))throw new InvalidOperationException("Exclusive resident route");
        var timer=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.ApplicationIdle,Dispatcher)
            {Interval=TimeSpan.FromMilliseconds(300)};
        timer.Tick+=(_,_)=>{if(ResidentCanPrepare())PrepareResidentScenes();};
        ContentRendered+=(_,_)=>timer.Start();
        // The resize handler restores before changing authored geometry. Native DPI teardown must also be synchronous.
        DpiChanged+=(_,_)=>RestoreResidentScenes("dpi");
        StateChanged+=(_,_)=>RestoreResidentScenes("window-state");
        Closing+=(_,_)=>{timer.Stop();RestoreResidentScenes("closing");};
    }
    static int[] ResidentDirectedTour(int[] pages)
    {
        var routes=pages.ToDictionary(x=>x,x=>new Queue<int>(pages.Where(y=>y!=x)));
        var stack=new Stack<int>();var order=new List<int>();stack.Push(pages[0]);
        while(stack.Count>0){var x=stack.Peek();if(routes[x].Count>0)stack.Push(routes[x].Dequeue());else order.Add(stack.Pop());}
        order.Reverse();return order.Skip(1).ToArray();
    }
    readonly record struct ResidentProductSample(int from,int to,bool animation,long requestQpc,long receiptQpc,long endQpc,int gc0,int gc1,int gc2,long allocatedBytes,long footerBytes,bool sidebarCollapsed=false);
    void WireResidentProductTest()
    {
        var args=Environment.GetCommandLineArgs();
        int at=Array.IndexOf(args,"--gf-cenas-interativo-ensaio");
        if(at<0)return;
        if(!residentRequested||!trace||at+1>=args.Length)throw new InvalidOperationException("Resident product test arguments");
        string lab=Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GF-WPF","Lab","Benchmarks"));
        string folder=Path.GetFullPath(args[at+1]);
        if(!folder.StartsWith(lab+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)
            ||!Path.GetFileName(folder).StartsWith("cenas-gf-interativo-",StringComparison.Ordinal)||!Directory.Exists(folder)
            ||(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Resident product test path");
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.Manual;
        MinWidth=0;MinHeight=0; // Explicit test geometry simulates smaller monitors; ordinary product still uses work-area guards.
        ShowActivated=false;ShowInTaskbar=false;Left=-5000;Top=-5000;bool initialSize=args.Contains("--gf-cenas-ensaio-padrao");if(!initialSize){Width=1352;Height=790;}
        bool wide=args.Contains("--gf-cenas-ensaio-wide"),compact=args.Contains("--gf-cenas-ensaio-compact");
        bool hd720=args.Contains("--gf-cenas-ensaio-720p"),hd720125=args.Contains("--gf-cenas-ensaio-720p125");
        bool hd1080=args.Contains("--gf-cenas-ensaio-1080p"),qhd=args.Contains("--gf-cenas-ensaio-qhd"),uhd=args.Contains("--gf-cenas-ensaio-4k");
        if(new[]{wide,compact,initialSize,hd720,hd720125,hd1080,qhd,uhd}.Count(x=>x)>1)throw new InvalidOperationException("Exclusive geometry");
        if(wide){Width=1450;Height=780;}else if(compact){Width=1000;Height=800;}else if(hd720){Width=1126.4;Height=652.8;}else if(hd720125){Width=901.12;Height=522.24;}
        else if(hd1080||qhd||uhd)
        {
            int px=uhd?3840:qhd?2560:1920,py=uhd?2160:qhd?1440:1080;
            int exactW=(int)Math.Round(px*.98),exactH=(int)Math.Round(py*.94);
            SourceInitialized+=(_,_)=>{
                var dpi=VisualTreeHelper.GetDpi(this);
                Width=exactW/dpi.DpiScaleX;Height=exactH/dpi.DpiScaleY;
                var source=(System.Windows.Interop.HwndSource)PresentationSource.FromVisual(this)!;
                // WM_GETMINMAXINFO applies only to this diagnostic window. Permit the
                // requested offscreen dimensions, not a change to any display or system policy.
                source.AddHook((IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled)=>{
                    if(msg==0x0024&&lp!=IntPtr.Zero)
                    {
                                                var mw=System.Runtime.InteropServices.Marshal.ReadInt32(lp,32);
                        var mh=System.Runtime.InteropServices.Marshal.ReadInt32(lp,36);
                        if(mw<exactW)System.Runtime.InteropServices.Marshal.WriteInt32(lp,32,exactW);
                        if(mh<exactH)System.Runtime.InteropServices.Marshal.WriteInt32(lp,36,exactH);
                    }
                    return IntPtr.Zero;
                });
            };
            Loaded+=(_,_)=>{
                var handle=new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if(!RealSceneNative.Own(handle)||!RealSceneNative.SetWindowPos(handle,IntPtr.Zero,-10000,-10000,exactW,exactH,0x14))
                    throw new InvalidOperationException("Offscreen geometry setup failed");
            };
        }
        bool settingsTest=args.Contains("--gf-cenas-ensaio-configuracoes"),systemTest=args.Contains("--gf-cenas-ensaio-sistema"),repairTest=args.Contains("--gf-cenas-ensaio-reparo"),cleanupTest=args.Contains("--gf-cenas-ensaio-limpeza"),driversTest=args.Contains("--gf-cenas-ensaio-drivers"),startupTest=args.Contains("--gf-cenas-ensaio-inicializacao");
        if(settingsTest&&!residentSettings||systemTest&&(!residentSettings||!residentSystem)||repairTest&&(!residentSettings||!residentSystem||!residentRepair)||cleanupTest&&(!residentSettings||!residentSystem||!residentRepair||!residentCleanup)||driversTest&&(!residentSettings||!residentSystem||!residentRepair||!residentCleanup||!residentDrivers)||startupTest&&(!residentSettings||!residentSystem||!residentRepair||!residentCleanup||!residentDrivers||!residentStartup))throw new InvalidOperationException("Requested test requires all corresponding scenes");
        int[] tour=ResidentDirectedTour(startupTest?new[]{0,1,7,5,4,3,2,6}:driversTest?new[]{0,1,7,5,4,3,2}:cleanupTest?new[]{0,1,7,5,4,3}:repairTest?new[]{0,1,7,5,4}:systemTest?new[]{0,1,7,5}:settingsTest?new[]{0,1,7}:new[]{0,1});
        int repetitions=startupTest?896:driversTest?672:cleanupTest?480:repairTest?320:systemTest?192:settingsTest?96:wide||compact?64:128;
        bool shellTest=compactShell&&startupTest;
        if(shellTest)repetitions=args.Contains("--gf-cenas-ensaio-uma-volta-shell")?224:448;
        var timer=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background,Dispatcher)
            {Interval=TimeSpan.FromMilliseconds(120)};
        var deadline=Stopwatch.StartNew();
        ContentRendered+=(_,_)=>timer.Start();
        Closed+=(_,_)=>timer.Stop();
        timer.Tick+=async (_,_)=>{
            if((resident==null||Stopwatch.GetTimestamp()<resident.ReadyAfter)&&deadline.ElapsedMilliseconds<35000&&!residentFault)return;
            timer.Stop();
            var results=new List<ResidentProductSample>(repetitions);string status="GUARD";string? reason=null;int itemCount=0,driverCount=0,startupCount=0,nativeWidth=0,nativeHeight=0;double dpiX=0,dpiY=0;long managedAtReady=0,managedAtEnd=0;
            try
            {
                var r=resident??throw new InvalidOperationException("Resident product route did not prepare");
                nativeWidth=r.Region.Width;nativeHeight=r.Region.Height;dpiX=r.Bounds.DpiX;dpiY=r.Bounds.DpiY;managedAtReady=GC.GetTotalMemory(false);
                if((hd1080||qhd||uhd)&&r.Bounds.Width<(uhd?3600:qhd?2400:1800))throw new InvalidOperationException($"Requested high-resolution geometry was clamped: {nativeWidth}x{nativeHeight}");
                if(!ownedRouteInventoryReady||IsActive||Left> -2000||Top> -2000||current!=0)
                    throw new InvalidOperationException("Inventory or offscreen test guard");
                var list=Get<ListBox>(1,"LocalInventory");itemCount=list.Items.Count;
                if(itemCount<1)throw new InvalidOperationException("Inventory empty");
                int selected=list.SelectedIndex;var items=list.ItemsSource;
                var driverList=driversTest||startupTest?Get<ListBox>(2,"LocalInventory"):null;driverCount=driverList?.Items.Count??0;var driverItems=driverList?.ItemsSource;int driverSelected=driverList?.SelectedIndex??-1;
                if((driversTest||startupTest)&&driverCount<1)throw new InvalidOperationException("Actual driver inventory unavailable");
                var startupScroll=startupTest?layouts[6].Controls.OfType<ScrollViewer>().Single(x=>AutomationProperties.GetAutomationId(x)=="StartupScroll"):null;
                var startupCanvas=startupScroll?.Content as Canvas;startupCount=startupCanvas?.Children.OfType<Button>().Count()??0;var startupSelection=startupCanvas?.Tag;
                if(startupTest&&startupCount<1)throw new InvalidOperationException("Actual startup inventory unavailable");
                animate=false;ResidentAnimationChanged();await Task.Delay(350);
                for(int i=0;i<repetitions;i++)
                {
                    if(shellTest&&i==repetitions/2){
                        if(current!=0||logoToggle==null)throw new InvalidOperationException("Shell toggle guard");
                        int beforeWidth=r.Region.Width;logoToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,logoToggle));
                        r=resident??throw new InvalidOperationException("Collapsed resident scene did not prepare");
                        if(!sidebarCollapsed||r.Region.Width<=beforeWidth)throw new InvalidOperationException("Collapsed native region failed to reclaim width");
                        animate=false;ResidentAnimationChanged();await Task.Delay(350);
                    }
                    if(shellTest?(i==repetitions/4||i==3*repetitions/4):i==repetitions/2){animate=true;ResidentAnimationChanged();await Task.Delay(350);}
                    if(IsActive||!IsLoaded||!ReferenceEquals(r,resident))throw new InvalidOperationException($"Resident route or foreground guard active={IsActive} loaded={IsLoaded} same={ReferenceEquals(r,resident)}");
                    int from=current,dest=tour[i%tour.Length];
                    var button=NavigationButton(dest);
                    int gc0=GC.CollectionCount(0),gc1=GC.CollectionCount(1),gc2=GC.CollectionCount(2);
                    long allocated=GC.GetAllocatedBytesForCurrentThread();
                    long start=Stopwatch.GetTimestamp();
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
                    long end=Stopwatch.GetTimestamp();
                    allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;
                    int dg0=GC.CollectionCount(0)-gc0,dg1=GC.CollectionCount(1)-gc1,dg2=GC.CollectionCount(2)-gc2;
                    long receipt=r.Receipt(dest);
                    if(current!=dest||!ReferenceEquals(r,resident)||receipt<start||receipt>end)
                        throw new InvalidOperationException("Navigation/native receipt guard");
                    results.Add(new(from,dest,animate,start,receipt,end,dg0,dg1,dg2,allocated,footerVisibilityBytes,sidebarCollapsed));
                    await Task.Delay(135+i%5*9);
                }
                if(shellTest){
                    logoToggle!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,logoToggle));
                    if(sidebarCollapsed||resident==null||current!=0)throw new InvalidOperationException("Expanded native scene restoration failed");
                }
                if(list.Items.Count!=itemCount||list.SelectedIndex!=selected||!ReferenceEquals(items,list.ItemsSource))
                    throw new InvalidOperationException("Inventory changed during navigation");
                if(driverList!=null&&(driverList.Items.Count!=driverCount||driverList.SelectedIndex!=driverSelected||!ReferenceEquals(driverItems,driverList.ItemsSource)))throw new InvalidOperationException("Driver inventory changed during navigation");
                if(startupCanvas!=null&&(startupCanvas.Children.OfType<Button>().Count()!=startupCount||!ReferenceEquals(startupCanvas.Tag,startupSelection)||!ReferenceEquals(startupScroll!.Content,startupCanvas)))throw new InvalidOperationException("Startup inventory changed during navigation");
                managedAtEnd=GC.GetTotalMemory(false);status="COMPLETE_NATIVE_ORDER_RECEIPTS";
            }
            catch(Exception ex){reason=ex.Message;}
            finally
            {
                using(var stream=new FileStream(Path.Combine(folder,"GF-INTERATIVO-RECIBOS.json"),FileMode.CreateNew,FileAccess.Write,FileShare.Read))
                    System.Text.Json.JsonSerializer.Serialize(stream,new{status,reason,itemCount,driverCount,startupCount,theme,geometry=initialSize?"default":wide?"wide":compact?"compact":hd720?"hd720":hd720125?"hd720125":hd1080?"hd1080":qhd?"qhd":uhd?"4k":"reference",width=Width,height=Height,nativeWidth,nativeHeight,dpiX,dpiY,managedAtReady,managedAtEnd,frequency=Stopwatch.Frequency,scope="Real product; native WM_WINDOWPOSCHANGED order receipt, not DWM receipt or physical presentation",results});
                if(IsLoaded)Close();
            }
        };
    }
    Canvas BuildResidentMenu(int page,out Button[] buttons)
    {
        // For locally authored navigation that was not detached by the original loader,
        // preserve the former fallback. All ordinary pages use their original controls.
        var retained=authoredResidentMenus[page];
        var authored=retained??(Canvas)Load(pages[page]);
        var menu=retained??new Canvas();
        if(menu.Parent!=null)throw new InvalidOperationException("Resident navigation still attached");
        bool initialize=authoredResidentButtons[page]==null||retained==null;
        buttons=retained!=null&&authoredResidentButtons[page]!=null?authoredResidentButtons[page]!:new Button[8];
        for(int i=0;i<8;i++)
        {
            int target=i;
            var button=initialize?authored.Children.OfType<Button>().Single(x=>x.Name=="V269Nav"+pages[i]):buttons[i];
            var image=authored.Children.OfType<Image>().Single(x=>x.Name=="Navigation"+i);
            if(retained==null){authored.Children.Remove(button);authored.Children.Remove(image);}
            var b=nav[i];var icon=icons[i];
            button.Width=b.Width;button.Height=b.Height;button.Background=b.Background;
            button.BorderBrush=b.BorderBrush;button.Foreground=b.Foreground;button.FontWeight=b.FontWeight;
            button.FontSize=b.FontSize;button.Padding=b.Padding;button.ClickMode=ClickMode.Press;
            button.IsEnabled=b.IsEnabled;button.ToolTip=b.ToolTip;button.Content=b.Content;AutomationProperties.SetName(button,AutomationProperties.GetName(b));
            Canvas.SetLeft(button,Canvas.GetLeft(b));Canvas.SetTop(button,Canvas.GetTop(b));
            AutomationProperties.SetAutomationId(button,button.Name);
            if(initialize)
            {
                button.PreviewMouseLeftButtonDown+=(_,e)=>{if(!e.Handled&&button.IsEnabled&&SceneAccess.Allowed(button))Switch(target);};
                button.Click+=(_,_)=>{if(SceneAccess.Allowed(button))Switch(target);};
            }
            image.Source=icon.Source;image.Width=icon.Width;image.Height=icon.Height;
            image.Clip=icon.Clip?.CloneCurrentValue();image.IsHitTestVisible=icon.IsHitTestVisible;
            Canvas.SetLeft(image,Canvas.GetLeft(icon));Canvas.SetTop(image,Canvas.GetTop(icon));
            if(retained==null){menu.Children.Add(button);menu.Children.Add(image);}
            buttons[i]=button;
        }
        // Marker is explicitly owned by this retained menu; replace only its previous marker.
        if(!initialize&&menu.Children.OfType<Border>().SingleOrDefault() is {} oldMarker)menu.Children.Remove(oldMarker);
        var marker=new Border{Width=rail.Width,Height=rail.Height,CornerRadius=rail.CornerRadius,Background=rail.Background,
            IsHitTestVisible=false,RenderTransform=rail.RenderTransform.CloneCurrentValue()};
        menu.Children.Add(marker);
        if(retained!=null)authoredResidentButtons[page]=buttons;
        return menu;
    }
    Canvas CloneResidentChrome()
    {
        var chrome=sharedFrame??throw new InvalidOperationException("Missing chrome");
        var clone=(Canvas)Load("SharedFrame");
        clone.Background=chrome.Background;clone.IsHitTestVisible=false;clone.Width=chrome.Width;clone.Height=chrome.Height;
        CopyResidentVisuals(chrome,clone);return clone;
    }
    static void CopyResidentVisuals(Panel source,Panel target)
    {
        if(source.Children.Count!=target.Children.Count)throw new InvalidOperationException("Chrome structure");
        for(int j=0;j<source.Children.Count;j++)
        {
            var s=(FrameworkElement)source.Children[j];var d=(FrameworkElement)target.Children[j];
            if(s.GetType()!=d.GetType())throw new InvalidOperationException("Chrome type");
            d.Width=s.Width;d.Height=s.Height;d.Opacity=s.Opacity;d.Clip=s.Clip?.CloneCurrentValue();
            d.SnapsToDevicePixels=s.SnapsToDevicePixels;RenderOptions.SetEdgeMode(d,RenderOptions.GetEdgeMode(s));
            Canvas.SetLeft(d,Canvas.GetLeft(s));Canvas.SetTop(d,Canvas.GetTop(s));
            if(s is Image si&&d is Image di)di.Source=si.Source;
            if(s is Border sb&&d is Border db){db.Background=sb.Background;db.BorderBrush=sb.BorderBrush;}
            if(s is Panel sp&&d is Panel dp)CopyResidentVisuals(sp,dp);
        }
    }
    bool TryPlanSharedShell(ResidentPair r,Grid original)
    {
        // Only the native adaptive authoring, never an imported page with its own
        // chrome. All eight pages must keep a single original accessible nav.
        if(!residentSharedShell||AppsPrototype||!r.Bounds.FullHost||sharedMenuHost==null
            ||!residentSettings||!residentSystem||!residentRepair||!residentCleanup||!residentDrivers||!residentStartup
            ||settingsVisualActive||systemVisualActive||repairVisualActive||cleanupVisualActive||driversVisualActive||startupVisualActive||homeVisualActive
            ||Background is not SolidColorBrush {Opacity:1,Color.A:255})return false;
        var b=r.Bounds;var index=original.Children.IndexOf(sharedMenuHost);
        if(index<0)return false;
        string[] keys=compactShell?["V269BrandTitle","V269BrandSubtitle","V269HomeCopyright"]:["V269BrandTitle","V269BrandSubtitle","V269HomeMinimize","V269HomeClose","V269HomeCopyright"];
        for(int p=0;p<8;p++)foreach(string key in keys)
            if(views[p].FindName(key) is not FrameworkElement e||!views[p].Children.Contains(e))return false;
        double scale=Math.Min(b.Width/(b.RootWidth*b.DpiX),b.Height/(VisibleRootHeight(b.RootHeight)*b.DpiY));
        double padX=(b.Width-b.RootWidth*scale*b.DpiX)/2,padY=(b.Height-VisibleRootHeight(b.RootHeight)*scale*b.DpiY)/2;
        int left=Math.Max(0,(int)Math.Floor(padX+(compactShell&&sidebarCollapsed?100:280)*scale*b.DpiX)-1);
        int top=Math.Max(0,(int)Math.Floor(padY+(compactShell?0:100)*scale*b.DpiY)-1);
        int right=Math.Max(0,(int)Math.Floor(padX)-1),bottom=Math.Max(0,(int)Math.Floor(padY)-1);
        int width=b.Width-left-right,height=b.Height-top-bottom;
        if(width<500||height<400)return false;
        r.SharedShell=true;r.RetainedShellMenu=residentShellMenuRetained;r.ShellMenuIndex=index;
        r.Region=new(b.Left+left,b.Top+top,width,height,left,top);
        return true;
    }
    void AttachSharedShell(ResidentPair r,Grid original)
    {
        var b=r.Bounds;
        var shell=new Grid{Width=b.RootWidth,Height=b.RootHeight,UseLayoutRounding=false};
        r.ShellGrid=shell;
        shell.Children.Add(CloneResidentChrome());
        var header=new Canvas{Width=b.RootWidth,Height=b.RootHeight};r.ShellHeader=header;
        shell.Children.Add(header);
        string[] keys=compactShell?["V269BrandTitle","V269BrandSubtitle","V269HomeCopyright"]:["V269BrandTitle","V269BrandSubtitle","V269HomeMinimize","V269HomeClose","V269HomeCopyright"];
        foreach(string key in keys)
        {
            var e=(FrameworkElement)views[0].FindName(key);
            r.MovedHeader.Add((e,views[0].Children.IndexOf(e)));
        }
        foreach(var item in r.MovedHeader){views[0].Children.Remove(item.Node);header.Children.Add(item.Node);}
        for(int p=1;p<8;p++)foreach(string key in keys)
        {
            var e=(FrameworkElement)views[p].FindName(key);
            r.HiddenHeader.Add((e,e.Visibility));e.Visibility=Visibility.Collapsed;
        }
        original.Children.Remove(sharedMenuHost!);shell.Children.Add(sharedMenuHost!);sharedMenuHost!.SelectPage(true);
        if(sharedMenuHost.Child is {} menuRoot)SceneAccess.SetGate(menuRoot,null);
        if(r.RetainedShellMenu)
        {
            // Eight already-authored menu states share the ONE parent compositor.
            // The selected state swaps through the existing PageHost clips and
            // SceneAccess gates, avoiding per-click text/font/brush reconstruction.
            r.ShellMenuHosts[0]=sharedMenuHost;
            for(int page=0;page<8;page++)
            {
                if(page!=0)
                {
                    Canvas? menu=page==1?r.AppsMenu:page==7?r.SettingsMenu:r.Extras[page].Menu;
                    if(menu==null||menu.Parent!=null)throw new InvalidOperationException("Retained shell menu missing or attached");
                    var host=new PageHost{Child=menu};host.SelectPage(false);shell.Children.Add(host);r.ShellMenuHosts[page]=host;
                }
                var state=new SceneAccess{Active=page==0};r.ShellMenuAccess[page]=state;
                SceneAccess.SetGate(r.ShellMenuHosts[page]!.Child!,state);
            }
        }
        shell.PreviewKeyDown+=(_,e)=>{
            if(e.Handled||e.Key!=Key.Tab||!ReferenceEquals(r,resident))return;
            e.Handled=true;residentKeyboardSuspended=true;
            var focused=Keyboard.FocusedElement as UIElement;
            var direction=(Keyboard.Modifiers&ModifierKeys.Shift)!=0?FocusNavigationDirection.Previous:FocusNavigationDirection.Next;
            RestoreResidentScenes("shell-tab-traversal");
            if(IsActive&&focused!=null)Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(()=>focused.MoveFocus(new TraversalRequest(direction))));
        };
        // Preserve the parent alignment and native-size layout; do not inherit
        // the DockPanel rounding policy inside the authored Viewbox.
        var rounding=FrameworkElement.UseLayoutRoundingProperty;
        r.ShellViewportValues.Add((rounding,r.Viewport.ReadLocalValue(rounding)));
        r.Viewport.SetValue(rounding,false);
        if(compactShell&&logoOverlay!=null){original.Children.Remove(logoOverlay);shell.Children.Add(logoOverlay);}
        r.Viewport.Child=WrapShell(shell);
    }
    static UIElement ResidentRegionContent(Viewbox view,ResidentPair r)
    {
        if(!r.SharedShell)return view;
        var b=r.Bounds;var c=r.Region;
        // Keep the authored Viewbox scale exactly as the full native target had it.
        view.Width=b.Width/b.DpiX;view.Height=b.Height/b.DpiY;
        var clip=new Canvas{Width=c.Width/b.DpiX,Height=c.Height/b.DpiY,ClipToBounds=true};
        Canvas.SetLeft(view,-c.OffsetX/b.DpiX);Canvas.SetTop(view,-c.OffsetY/b.DpiY);clip.Children.Add(view);
        return clip;
    }
    void PrepareResidentScenes(int initialFront=0)
    {
        if(!ResidentCanPrepare())return;
        var original=preparedAppsRoot;
        var viewport=original.Parent as Viewbox??(compactShell?(original.Parent as Canvas)?.Parent as Viewbox:null);
        if(viewport==null)return;
        var owner=new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if(!RealSceneNative.Own(owner))return;
        var geometry=ReadResidentBounds();
        if(geometry is not {} bounds)return;
        var decoration=preparedApps;
        var scene=new Grid{Width=bounds.RootWidth,Height=bounds.RootHeight,UseLayoutRounding=false};
        var r=new ResidentPair(viewport,scene,decoration,original.Children.IndexOf(hosts[1]),decoration==null?-1:original.Children.IndexOf(decoration),bounds);
        if(r.AppsIndex<0||(decoration!=null&&r.DecorationIndex<0))return;
        TryPlanSharedShell(r,original);
        bool hadAnimation=animate;
        var focus=Keyboard.FocusedElement as UIElement;
        var restoreFocus=IsActive&&focus!=null&&focus.IsDescendantOf(original);
        residentChanging=true;resident=r;
        try
        {
            animate=false;Switch(1);
            if(!AppsPrototype&&(!r.SharedShell||r.RetainedShellMenu)){r.AppsMenu=BuildResidentMenu(1,out var appNav);r.AppsNativeNav=appNav;}
            var chrome=sharedFrame??throw new InvalidOperationException("Missing chrome");
            var clone=(Canvas)Load("SharedFrame");
            clone.Background=chrome.Background;clone.IsHitTestVisible=false;clone.Width=chrome.Width;clone.Height=chrome.Height;
            if(clone.Children.Count!=chrome.Children.Count)throw new InvalidOperationException("Chrome structure");
            for(int j=0;j<chrome.Children.Count;j++)
            {
                var s=(FrameworkElement)chrome.Children[j];var d=(FrameworkElement)clone.Children[j];
                if(s.GetType()!=d.GetType())throw new InvalidOperationException("Chrome type");
                d.Width=s.Width;d.Height=s.Height;d.Opacity=s.Opacity;d.Clip=s.Clip?.CloneCurrentValue();
                d.SnapsToDevicePixels=s.SnapsToDevicePixels;RenderOptions.SetEdgeMode(d,RenderOptions.GetEdgeMode(s));
                Canvas.SetLeft(d,Canvas.GetLeft(s));Canvas.SetTop(d,Canvas.GetTop(s));
                if(s is Image si&&d is Image di)di.Source=si.Source;
                if(s is Border sb&&d is Border db){db.Background=sb.Background;db.BorderBrush=sb.BorderBrush;}
            }
            r.PriorTextMode=views[1].ReadLocalValue(TextOptions.TextRenderingModeProperty);
            if(theme==1&&preparedAppsTheme==theme){TextOptions.SetTextRenderingMode(scene,TextRenderingMode.Grayscale);TextOptions.SetTextRenderingMode(views[1],TextRenderingMode.Grayscale);}
            // Capture the real normal Settings chrome and selected shared nav before Home is restored.
            if(residentSettings)
            {
                Switch(7);
                r.SettingsIndex=original.Children.IndexOf(hosts[7]);
                if(r.SettingsIndex<0)throw new InvalidOperationException("Missing Settings host");
                r.SettingsScene=new Grid{Width=bounds.RootWidth,Height=bounds.RootHeight,UseLayoutRounding=false};
                r.SettingsScene.Children.Add(CloneResidentChrome());
                if(r.SharedShell&&!r.RetainedShellMenu)r.SettingsNav=nav;else if(settingsVisualActive)r.SettingsNav=settingsVisualNav;else{r.SettingsMenu=BuildResidentMenu(7,out var settingsNav);r.SettingsNav=settingsNav;}
            }
            if(residentSystem)
            {
                Switch(5);
                int index=original.Children.IndexOf(hosts[5]);if(index<0)throw new InvalidOperationException("Missing System host");
                var scene5=new Grid{Width=bounds.RootWidth,Height=bounds.RootHeight,UseLayoutRounding=false};
                scene5.Children.Add(CloneResidentChrome());
                Canvas? menu5=null;Button[] nav5=r.SharedShell&&!r.RetainedShellMenu?nav:systemVisualNav;if((!r.SharedShell||r.RetainedShellMenu)&&!systemVisualActive)menu5=BuildResidentMenu(5,out nav5);
                r.Extras.Add(5,new ResidentExtra(5,index,scene5,menu5,nav5));
            }
            if(residentRepair)
            {
                Switch(4);
                int index=original.Children.IndexOf(hosts[4]);if(index<0)throw new InvalidOperationException("Missing Repair host");
                var scene4=new Grid{Width=bounds.RootWidth,Height=bounds.RootHeight,UseLayoutRounding=false};
                scene4.Children.Add(CloneResidentChrome());
                Canvas? menu4=null;Button[] nav4=r.SharedShell&&!r.RetainedShellMenu?nav:repairVisualNav;if((!r.SharedShell||r.RetainedShellMenu)&&!repairVisualActive)menu4=BuildResidentMenu(4,out nav4);
                r.Extras.Add(4,new ResidentExtra(4,index,scene4,menu4,nav4));
            }
            if(residentCleanup)
            {
                Switch(3);
                int index=original.Children.IndexOf(hosts[3]);if(index<0)throw new InvalidOperationException("Missing Cleanup host");
                var scene3=new Grid{Width=bounds.RootWidth,Height=bounds.RootHeight,UseLayoutRounding=false};
                scene3.Children.Add(CloneResidentChrome());
                Canvas? menu3=null;Button[] nav3=r.SharedShell&&!r.RetainedShellMenu?nav:cleanupVisualNav;if((!r.SharedShell||r.RetainedShellMenu)&&!cleanupVisualActive)menu3=BuildResidentMenu(3,out nav3);
                r.Extras.Add(3,new ResidentExtra(3,index,scene3,menu3,nav3));
            }
            if(residentDrivers)
            {
                Switch(2);
                int index=original.Children.IndexOf(hosts[2]);if(index<0)throw new InvalidOperationException("Missing Drivers host");
                var scene2=new Grid{Width=bounds.RootWidth,Height=bounds.RootHeight,UseLayoutRounding=false};
                scene2.Children.Add(CloneResidentChrome());
                Canvas? menu2=null;Button[] nav2=r.SharedShell&&!r.RetainedShellMenu?nav:driversVisualNav;if((!r.SharedShell||r.RetainedShellMenu)&&!driversVisualActive)menu2=BuildResidentMenu(2,out nav2);
                r.Extras.Add(2,new ResidentExtra(2,index,scene2,menu2,nav2));
            }
            if(residentStartup)
            {
                Switch(6);
                int index=original.Children.IndexOf(hosts[6]);if(index<0)throw new InvalidOperationException("Missing Startup host");
                var scene6=new Grid{Width=bounds.RootWidth,Height=bounds.RootHeight,UseLayoutRounding=false};
                scene6.Children.Add(CloneResidentChrome());
                Canvas? menu6=null;Button[] nav6=r.SharedShell&&!r.RetainedShellMenu?nav:startupVisualNav;if((!r.SharedShell||r.RetainedShellMenu)&&!startupVisualActive)menu6=BuildResidentMenu(6,out nav6);
                r.Extras.Add(6,new ResidentExtra(6,index,scene6,menu6,nav6));
            }
            // Home chrome is restored using the normal product route before splitting the trees.
            Switch(0);
            foreach(var slot in r.Extras.Values)
            {
                original.Children.Remove(hosts[slot.Page]);slot.Scene.Children.Add(hosts[slot.Page]);if(slot.Menu!=null&&!r.SharedShell)slot.Scene.Children.Add(slot.Menu);
                hosts[slot.Page].SelectPage(true);
            }
            if(r.SettingsScene!=null)
            {
                original.Children.Remove(hosts[7]);r.SettingsScene.Children.Add(hosts[7]);if(r.SettingsMenu!=null&&!r.SharedShell)r.SettingsScene.Children.Add(r.SettingsMenu);
                hosts[7].SelectPage(true);
            }
            original.Children.Remove(hosts[1]);if(decoration!=null)original.Children.Remove(decoration);
            scene.Children.Add(clone);if(decoration!=null)scene.Children.Add(decoration);scene.Children.Add(hosts[1]);if(r.AppsMenu!=null&&!r.SharedShell)scene.Children.Add(r.AppsMenu);
            hosts[1].SelectPage(true);if(decoration!=null)Panel.SetZIndex(decoration,0);
            DetachViewport(viewport);
            if(r.SharedShell)AttachSharedShell(r,original);
            r.HomeView=NewShellViewport(original);
            r.AppsView=NewShellViewport(scene);
            r.HomeGate=new ScenePilotGate(ResidentRegionContent(r.HomeView,r));r.AppsGate=new ScenePilotGate(ResidentRegionContent(r.AppsView,r));if(bounds.FullHost){r.HomeGate.Backdrop=Background;r.AppsGate.Backdrop=Background;}
            if(r.SettingsScene!=null)
            {
                r.SettingsView=NewShellViewport(r.SettingsScene);
                r.SettingsGate=new ScenePilotGate(ResidentRegionContent(r.SettingsView,r));if(bounds.FullHost)r.SettingsGate.Backdrop=Background;
                SceneAccess.SetGate(views[7],r.SettingsGate.State);if(r.SettingsMenu!=null&&!r.SharedShell)SceneAccess.SetGate(r.SettingsMenu,r.SettingsGate.State);
                if(!ReferenceEquals(SceneAccess.GetGate(Get<ComboBox>(7,"V269ThemeChoice")),r.SettingsGate.State))throw new InvalidOperationException("Settings gate inheritance");
            }
            foreach(var slot in r.Extras.Values)
            {
                slot.View=NewShellViewport(slot.Scene);slot.Gate=new ScenePilotGate(ResidentRegionContent(slot.View,r));
                if(bounds.FullHost)slot.Gate.Backdrop=Background;
                SceneAccess.SetGate(views[slot.Page],slot.Gate.State);if(slot.Menu!=null&&!r.SharedShell)SceneAccess.SetGate(slot.Menu,slot.Gate.State);
                if(!ReferenceEquals(SceneAccess.GetGate(r.SharedShell?views[slot.Page]:slot.Nav[0]),slot.Gate.State))throw new InvalidOperationException("Additional scene guard inheritance");
            }
            SceneAccess.SetGate(views[0],r.HomeGate.State);SceneAccess.SetGate(views[1],r.AppsGate.State);if(r.AppsMenu!=null&&!r.SharedShell)SceneAccess.SetGate(r.AppsMenu,r.AppsGate.State);
            if(!r.SharedShell&&sharedMenuHost?.Child is {} menuRoot)SceneAccess.SetGate(menuRoot,r.HomeGate.State);
            if(!ReferenceEquals(SceneAccess.GetGate(Get<TextBox>(1,"V269AppsSearch")),r.AppsGate.State))
                throw new InvalidOperationException("Scene guard inheritance");
            System.Windows.Interop.HwndSourceParameters Child()=>new("GF resident native scene"){
                ParentWindow=owner,WindowStyle=0x44000000,PositionX=r.Region.Left,PositionY=r.Region.Top,Width=r.Region.Width,Height=r.Region.Height};
            r.Home=new System.Windows.Interop.HwndSource(Child());r.Apps=new System.Windows.Interop.HwndSource(Child());
            r.Home.RootVisual=r.HomeGate;r.Apps.RootVisual=r.AppsGate;WatchResidentOrder(r.Home,v=>r.HomeOrderReceipt=v);WatchResidentOrder(r.Apps,v=>r.AppsOrderReceipt=v);
            if(r.SettingsGate!=null)
            {
                r.Settings=new System.Windows.Interop.HwndSource(Child());r.Settings.RootVisual=r.SettingsGate;
                WatchResidentOrder(r.Settings,v=>r.SettingsOrderReceipt=v);
                if(!RealSceneNative.Own(r.Settings.Handle)||RealSceneNative.GetParent(r.Settings.Handle)!=owner)throw new InvalidOperationException("Settings scene ownership");
            }
            foreach(var slot in r.Extras.Values)
            {
                slot.Source=new System.Windows.Interop.HwndSource(Child());slot.Source.RootVisual=slot.Gate;
                WatchResidentOrder(slot.Source,v=>slot.OrderReceipt=v);
                if(!RealSceneNative.Own(slot.Source.Handle)||RealSceneNative.GetParent(slot.Source.Handle)!=owner)throw new InvalidOperationException("Additional scene ownership");
            }
            foreach(var gate in new[]{r.HomeGate,r.AppsGate,r.SettingsGate}.OfType<ScenePilotGate>().Concat(r.Extras.Values.Select(x=>x.Gate!)))
            {
                gate.PreviewMouseDown+=(_,_)=>{residentKeyboardSuspended=false;input=Stopwatch.GetTimestamp();kind="mouse";};
                                gate.PreviewKeyDown+=(_,e)=>{
                    if(!SceneAccess.Allowed(gate)||e.Handled)return;
                    // A Tab traverse can leave this HWND for the original footer. Keep the
                    // normal WPF keyboard traversal authority rather than trapping focus.
                    if(e.Key==Key.Tab)
                    {
                        e.Handled=true;residentKeyboardSuspended=true;
                        var focused=Keyboard.FocusedElement as UIElement;
                        var direction=(Keyboard.Modifiers&ModifierKeys.Shift)!=0?FocusNavigationDirection.Previous:FocusNavigationDirection.Next;
                        RestoreResidentScenes("tab-traversal");
                        if(IsActive&&focused!=null)
                            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(()=>focused.MoveFocus(new TraversalRequest(direction))));
                        return;
                    }
                    HandleProductKey(e);
                };
            }
            if(!RealSceneNative.Own(r.Home.Handle)||!RealSceneNative.Own(r.Apps.Handle)
                ||RealSceneNative.GetParent(r.Home.Handle)!=owner||RealSceneNative.GetParent(r.Apps.Handle)!=owner)
                throw new InvalidOperationException("Scene ownership");
            r.HomeGate.Select(true);r.AppsGate.Select(false);
            RealSceneNative.EnableWindow(r.Apps.Handle,false);
            animate=hadAnimation;PrepareResidentFade(1);
            if(r.Settings!=null){r.SettingsGate!.Select(false);RealSceneNative.EnableWindow(r.Settings.Handle,false);PrepareResidentFade(7);RealSceneNative.ShowWindow(r.Settings.Handle,4);}
            foreach(var slot in r.Extras.Values){slot.Gate!.Select(false);RealSceneNative.EnableWindow(slot.Source!.Handle,false);PrepareResidentFade(slot.Page);RealSceneNative.ShowWindow(slot.Source.Handle,4);}
            RealSceneNative.ShowWindow(r.Apps.Handle,4);RealSceneNative.ShowWindow(r.Home.Handle,4);
            if(!RealSceneNative.SetWindowPos(r.Home.Handle,IntPtr.Zero,0,0,0,0,0x13))throw new InvalidOperationException("Home order");
            if(initialFront!=0&&r.Contains(initialFront))
            {
                r.HomeGate.Select(false);r.Gate(initialFront).Select(true);
                if(r.RetainedShellMenu){r.ShellMenuAccess[0]!.Active=false;r.ShellMenuHosts[0]!.SelectPage(false);r.ShellMenuAccess[initialFront]!.Active=true;r.ShellMenuHosts[initialFront]!.SelectPage(true);}
                else if(r.SharedShell){Highlight(0,false);Highlight(initialFront,true);}
                RealSceneNative.EnableWindow(r.Home.Handle,false);RealSceneNative.EnableWindow(r.Source(initialFront).Handle,true);
                if(!RealSceneNative.SetWindowPos(r.Source(initialFront).Handle,IntPtr.Zero,0,0,0,0,0x13))throw new InvalidOperationException("Initial active scene order");
                current=initialFront;PrepareResidentFade(0);ResidentFade(initialFront).BeginAnimation(OpacityProperty,null);ResidentFade(initialFront).Opacity=1;
            }
            if(restoreFocus&&focus!=null)focus.Focus();
            residentAppSortControl??=Get<ComboBox>(1,"V269AppSort");
            if(residentDrivers)residentDriverSortControl??=Get<ComboBox>(2,"V269DriversSort");
            if(r.Settings!=null)residentThemeControl??=Get<ComboBox>(7,"V269ThemeChoice");
            residentOwner??=new System.Windows.Interop.WindowInteropHelper(this);
            for(int page=0;page<state.Length;page++)EnsureStatus(page);
            r.ReadyAfter=Stopwatch.GetTimestamp()+Stopwatch.Frequency/4;
            ShowState();Log("resident-ready");
        }
        catch(Exception ex)
        {
            residentFault=true;Log("resident-prepare-fallback "+ex.ToString());
            animate=false;if(current!=0)Switch(0);animate=hadAnimation;residentChanging=false;RestoreResidentScenes("prepare-fault");
        }
        finally{animate=hadAnimation;residentChanging=false;}
    }
    bool SwitchResident(int dest)
    {
        if(!GfTesterProfile.PageAllowed(dest))return false;
        var r=resident;
        if(r==null||residentChanging)return false;
        if(!r.Contains(dest)||!r.Contains(current)||!ResidentGeometry()||Stopwatch.GetTimestamp()<r.ReadyAfter
            ||maintaining||recent.ContainsKey(dest)||runningPage==dest||actionPane?.Visibility==Visibility.Visible||Mouse.Captured!=null||(residentAppSortControl??=Get<ComboBox>(1,"V269AppSort")).IsDropDownOpen||(residentDrivers&&(residentDriverSortControl??=Get<ComboBox>(2,"V269DriversSort")).IsDropDownOpen)||(r.Settings!=null&&(residentThemeControl??=Get<ComboBox>(7,"V269ThemeChoice")).IsDropDownOpen))
        {RestoreResidentScenes("unsupported-navigation");return false;}
        var from=current;
        bool transfer=IsActive&&(r.Gate(from).IsKeyboardFocusWithin||(r.RetainedShellMenu&&r.ShellMenuHosts[from]!.IsKeyboardFocusWithin));
        long t=Stopwatch.GetTimestamp();
        long diagnosticAllocated=GC.GetAllocatedBytesForCurrentThread();
        var front=r.Source(dest);var back=r.Source(from);
        var frontGate=r.Gate(dest);var backGate=r.Gate(from);
        try
        {
            // Block stale providers/input synchronously via the stable gate before order submission.
            // Keyboard tree invalidation and the HWND enable notifications are not needed for the
            // submission itself and run immediately after native acceptance, in this same dispatch.
            backGate.MarkSelected(false);
            if(r.RetainedShellMenu)r.ShellMenuAccess[from]!.Active=false;
            r.ResetReceipt(dest); long submitStart=Stopwatch.GetTimestamp();
            if(!RealSceneNative.SetWindowPos(front.Handle,IntPtr.Zero,0,0,0,0,0x13))throw new InvalidOperationException("Scene order");
            long nativeReturn=Stopwatch.GetTimestamp();
            long nativeReceipt=r.Receipt(dest);
            current=dest;frontGate.MarkSelected(true);
            if(r.RetainedShellMenu)
            {
                r.ShellMenuAccess[dest]!.Active=true;
                r.ShellMenuHosts[from]!.SelectPage(false);r.ShellMenuHosts[dest]!.SelectPage(true);
            }
            else if(r.SharedShell){Highlight(Math.Min(from,7),false);Highlight(Math.Min(dest,7),true);}
            RealSceneNative.EnableWindow(front.Handle,true);RealSceneNative.EnableWindow(back.Handle,false);
            backGate.PublishSelection();frontGate.PublishSelection();
            if(RealSceneNative.GetTopWindow((residentOwner??=new System.Windows.Interop.WindowInteropHelper(this)).Handle)!=front.Handle
                ||RealSceneNative.IsWindowEnabled(back.Handle))throw new InvalidOperationException("Scene input order");
            if(parkInactiveAppsPulse&&(from==1||dest==1))appsInventoryPulseOwned?.Invoke();
            ProductActionsPage(dest);
            // A result/action can synchronously restore the normal WPF tree.
            if(!ReferenceEquals(r,resident)){PortableDiagnosticSession.Navigation(dest,t,diagnosticAllocated);return true;}
            var entering=ResidentFade(dest);
            if(animate){entering.Opacity=1;entering.BeginAnimation(OpacityProperty,fade);}
            PrepareResidentFade(from);
            if(transfer)NavigationButton(dest).Focus();
            ShowState();
            PortableDiagnosticSession.Navigation(dest,t,diagnosticAllocated);
            if(residentTraces!=null){long done=Stopwatch.GetTimestamp();residentTraces.Add(new(done,from,dest,animate,t,submitStart,nativeReceipt,nativeReturn,done));}
            return true;
        }
        catch(Exception ex){residentFault=true;Log("resident-switch-fallback "+ex.Message);RestoreResidentScenes("order-fault");return false;}
    }
    void RestoreResidentScenes(string reason)
    {
        var r=resident;
        if(r==null||residentChanging)return;
        residentChanging=true;resident=null;
        int selectedPage=current;
        bool oldAnimation=animate;
        var focus=Keyboard.FocusedElement as UIElement;
        bool restoreFocus=IsActive&&focus!=null&&((r.ShellGrid?.IsKeyboardFocusWithin??false)||(r.HomeGate?.IsKeyboardFocusWithin??false)||(r.AppsGate?.IsKeyboardFocusWithin??false)||(r.SettingsGate?.IsKeyboardFocusWithin??false)||r.Extras.Values.Any(x=>x.Gate?.IsKeyboardFocusWithin==true));
        try
        {
            animate=false;
            r.HomeGate?.Select(false);r.AppsGate?.Select(false);r.SettingsGate?.Select(false);
            foreach(var slot in r.Extras.Values)
            {
                slot.Gate?.Select(false);if(slot.Source!=null){slot.Source.RootVisual=null;slot.Source.Dispose();}
                if(slot.View!=null)DetachViewport(slot.View);
                slot.Scene.Children.Remove(hosts[slot.Page]);SceneAccess.SetGate(views[slot.Page],null);
                if(slot.Menu!=null){SceneAccess.SetGate(slot.Menu,null);slot.Scene.Children.Remove(slot.Menu);}
            }
            if(r.Settings!=null){r.Settings.RootVisual=null;r.Settings.Dispose();}
            if(r.SettingsView!=null)DetachViewport(r.SettingsView);
            if(r.SettingsScene!=null)r.SettingsScene.Children.Remove(hosts[7]);
            if(r.SettingsMenu!=null){SceneAccess.SetGate(r.SettingsMenu,null);r.SettingsScene?.Children.Remove(r.SettingsMenu);}
            SceneAccess.SetGate(views[7],null);
            if(r.Home!=null){r.Home.RootVisual=null;r.Home.Dispose();}
            if(r.Apps!=null){r.Apps.RootVisual=null;r.Apps.Dispose();}
            if(r.HomeView!=null)DetachViewport(r.HomeView);
            if(r.AppsView!=null)DetachViewport(r.AppsView);
            SceneAccess.SetGate(views[0],null);SceneAccess.SetGate(views[1],null);
            if(r.AppsMenu!=null){SceneAccess.SetGate(r.AppsMenu,null);r.AppsScene.Children.Remove(r.AppsMenu);}
            if(sharedMenuHost?.Child is {} menuRoot)SceneAccess.SetGate(menuRoot,null);
            if(r.PriorTextMode!=null)
            {
                if(r.PriorTextMode==DependencyProperty.UnsetValue)views[1].ClearValue(TextOptions.TextRenderingModeProperty);
                else views[1].SetValue(TextOptions.TextRenderingModeProperty,r.PriorTextMode);
            }
            var original=preparedAppsRoot;
            if(r.SharedShell)
            {
                // Reset actual shell selection before restoring normal routing.
                Highlight(Math.Min(selectedPage,7),false);Highlight(0,true);
                if(r.ShellGrid!=null)
                {
                    if(r.RetainedShellMenu)
                    {
                        for(int page=0;page<8;page++)
                        {
                            var host=r.ShellMenuHosts[page];if(host==null)continue;
                            if(host.Child!=null)SceneAccess.SetGate(host.Child,null);
                            if(page!=0){host.Child=null;r.ShellGrid.Children.Remove(host);}
                        }
                        sharedMenuHost!.SelectPage(true);
                    }
                    if(r.ShellGrid.Children.Contains(sharedMenuHost!))r.ShellGrid.Children.Remove(sharedMenuHost!);
                    if(r.ShellHeader!=null)foreach(var item in r.MovedHeader.OrderBy(x=>x.Index))
                    {
                        r.ShellHeader.Children.Remove(item.Node);
                        if(!views[0].Children.Contains(item.Node))views[0].Children.Insert(item.Index,item.Node);
                    }
                    foreach(var item in r.HiddenHeader)item.Node.Visibility=item.Prior;
                    foreach(var item in r.ShellViewportValues)
                    {
                        if(item.Prior==DependencyProperty.UnsetValue)r.Viewport.ClearValue(item.Property);
                        else r.Viewport.SetValue(item.Property,item.Prior);
                    }
                }
            }
            r.AppsScene.Children.Remove(hosts[1]);if(r.Decoration!=null)r.AppsScene.Children.Remove(r.Decoration);
            // Original child indices were recorded before either node moved.
            foreach(var item in new[]{(Node:r.Decoration,Index:r.DecorationIndex),(Node:(UIElement?)hosts[1],Index:r.AppsIndex),(Node:r.SettingsIndex<0?null:(UIElement?)hosts[7],Index:r.SettingsIndex),(Node:r.SharedShell?(UIElement?)sharedMenuHost:null,Index:r.ShellMenuIndex)}.Concat(r.Extras.Values.Select(slot=>(Node:(UIElement?)hosts[slot.Page],Index:slot.Index))).OrderBy(x=>x.Index))
                if(item.Node!=null&&!original.Children.Contains(item.Node))original.Children.Insert(item.Index,item.Node);
            if(compactShell&&logoOverlay!=null&&r.ShellGrid!=null){r.ShellGrid.Children.Remove(logoOverlay);if(!original.Children.Contains(logoOverlay))original.Children.Add(logoOverlay);}
            if(!ReferenceEquals(r.Viewport.Child,original)){DetachViewport(r.Viewport);r.Viewport.Child=WrapShell(original);}
            ResidentFade(0).BeginAnimation(OpacityProperty,null);ResidentFade(0).Opacity=1;
            ResidentFade(1).BeginAnimation(OpacityProperty,null);ResidentFade(1).Opacity=1;
            // The shared shell is Home while split. Restore the authored state through normal Switch.
            current=0;hosts[0].SelectPage(true);hosts[1].SelectPage(false);if(r.SettingsIndex>=0){hosts[7].SelectPage(false);ResidentFade(7).BeginAnimation(OpacityProperty,null);ResidentFade(7).Opacity=1;}
            foreach(var slot in r.Extras.Values){hosts[slot.Page].SelectPage(false);ResidentFade(slot.Page).BeginAnimation(OpacityProperty,null);ResidentFade(slot.Page).Opacity=1;}
            if(r.Decoration!=null)Panel.SetZIndex(r.Decoration,-1);sharedMenuHost?.SelectPage(true);
            if(selectedPage!=0)Switch(selectedPage);
            else{ShowState();Highlight(0,true);}
            if(restoreFocus&&focus!=null&&focus.IsVisible&&focus.IsEnabled)focus.Focus();
            else if(restoreFocus)NavigationButton(current).Focus();
            residentRetryAfter=Stopwatch.GetTimestamp()+Stopwatch.Frequency;
            Log("resident-restored "+reason);
        }
        finally{animate=oldAnimation;residentChanging=false;if(current>=0)ShowState();}
    }
    void ResidentAnimationChanged()
    {
        if(resident is not {} r)return;
        foreach(int p in r.Pages)if(p!=current)PrepareResidentFade(p);
        r.ReadyAfter=Stopwatch.GetTimestamp()+Stopwatch.Frequency/4;
    }

    void WireRealScenesPilot()
    {
        var args=Environment.GetCommandLineArgs();
        int at=Array.IndexOf(args,"--gf-cenas-reais-ensaio");
        if(at<0)return;
        if(at+1>=args.Length||!trace)throw new InvalidOperationException("diagnostic arguments");
        string lab=Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GF-WPF","Lab","Benchmarks"));
        string folder=Path.GetFullPath(args[at+1]);
        if(!folder.StartsWith(lab+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)
           ||!Path.GetFileName(folder).StartsWith("cenas-gf-",StringComparison.Ordinal)||!Directory.Exists(folder)
           ||(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("diagnostic path");
        ShowActivated=false;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        Left=340.8;Top=136;Width=1352;Height=790;WindowStartupLocation=WindowStartupLocation.Manual;
        var pending=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromMilliseconds(120)};
        var deadline=Stopwatch.StartNew();
        ContentRendered+=(_,_)=>pending.Start();
        Closed+=(_,_)=>pending.Stop();
        pending.Tick+=async (_,_)=>{
          if(!ownedRouteInventoryReady && deadline.ElapsedMilliseconds<30000)return;
          pending.Stop();
          var output=Path.Combine(folder,"GF-REAL-SCENES.json");
          var results=new List<object>();
          string status="GUARD";string? reason=null;
          System.Windows.Interop.HwndSource? a=null,b=null;
          IntPtr sceneOracle=IntPtr.Zero; bool measureContents=args.Contains("--gf-cenas-real-oracle"); bool rootGate=args.Contains("--gf-cenas-gate-raiz");
          var owner=new System.Windows.Interop.WindowInteropHelper(this).Handle;
          try{
            if(!ownedRouteInventoryReady||!AppsPrototype||appsPaintHost==null||preparedApps==null)
                throw new InvalidOperationException("Native inventory/geometry not ready");
            var dpi=VisualTreeHelper.GetDpi(this);
            if(Math.Abs(dpi.DpiScaleX-1.25)>.00001||Math.Abs(dpi.DpiScaleY-1.25)>.00001||
              Math.Abs(appsPaintHost.ActualWidth*dpi.DpiScaleX-1690)>.02)throw new InvalidOperationException("DPI/viewport guard");
            var list=Get<ListBox>(1,"LocalInventory");
            if(list.Items.Count<1)throw new InvalidOperationException("Inventory missing");
            animate=false;Switch(1);
            var chrome=sharedFrame??throw new InvalidOperationException("Chrome not ready");
            var clone=(Canvas)Load("SharedFrame");
            clone.Background=chrome.Background;clone.IsHitTestVisible=false;
            if(clone.Children.Count!=chrome.Children.Count)throw new InvalidOperationException("Chrome structure");
            for(int j=0;j<chrome.Children.Count;j++){
              var s=(FrameworkElement)chrome.Children[j];var d=(FrameworkElement)clone.Children[j];
              if(s.GetType()!=d.GetType())throw new InvalidOperationException("Chrome node");
              d.Width=s.Width;d.Height=s.Height;d.Opacity=s.Opacity;d.Clip=s.Clip?.CloneCurrentValue();
              d.SnapsToDevicePixels=s.SnapsToDevicePixels;RenderOptions.SetEdgeMode(d,RenderOptions.GetEdgeMode(s));
              Canvas.SetLeft(d,Canvas.GetLeft(s));Canvas.SetTop(d,Canvas.GetTop(s));
              if(s is Image si&&d is Image di)di.Source=si.Source;
              if(s is Border sb&&d is Border db){db.Background=sb.Background;db.BorderBrush=sb.BorderBrush;}
            }
            var original=preparedAppsRoot;
            var apps=hosts[1];var decor=preparedApps;
            var viewport=original.Parent as Viewbox??throw new InvalidOperationException("Viewport relationship");
            var scene=new Grid{Width=1690,Height=911,UseLayoutRounding=false};
            // The Dark theme retained-scene proof reached 90% exact RGB with its text rendered in grayscale.
            if(theme==1&&args.Contains("--gf-cenas-rgb-grayscale"))
            {
                TextOptions.SetTextRenderingMode(scene,TextRenderingMode.Grayscale);
                TextOptions.SetTextRenderingMode(views[1],TextRenderingMode.Grayscale);
            }
            original.Children.Remove(apps);original.Children.Remove(decor);
            scene.Children.Add(clone);scene.Children.Add(decor);scene.Children.Add(apps);
            Switch(0);
            apps.SelectPage(true);Panel.SetZIndex(decor,0);
            var viewportOrigin=appsPaintHost.TranslatePoint(new Point(0,(appsPaintHost.ActualHeight-911/dpi.DpiScaleY)/2),this);
            int left=(int)Math.Round(viewportOrigin.X*dpi.DpiScaleX),top=(int)Math.Round(viewportOrigin.Y*dpi.DpiScaleY);
            if(left<0||top<0||owner==IntPtr.Zero||!RealSceneNative.Own(owner))throw new InvalidOperationException("Owner guard");
            viewport.Child=null;
            var vA=NewShellViewport(original);
            var vB=NewShellViewport(scene);
            System.Windows.Interop.HwndSourceParameters Child()=>new("GF actual native scene pilot"){
              ParentWindow=owner,WindowStyle=0x44000000,PositionX=left,PositionY=top,Width=1690,Height=911};
            a=new System.Windows.Interop.HwndSource(Child());b=new System.Windows.Interop.HwndSource(Child());
            var gateA=new ScenePilotGate(rootGate?vA:null);var gateB=new ScenePilotGate(rootGate?vB:null);
            if(rootGate)
            {
                // HwndSource/Decorator boundaries do not guarantee inheriting attached state.
                // Bind the same stable state directly at the roots of the authored scene and shared navigation.
                SceneAccess.SetGate(views[0],gateA.State);
                SceneAccess.SetGate(views[1],gateB.State);
                if(sharedMenuHost?.Child is {} menuRoot)SceneAccess.SetGate(menuRoot,gateA.State);
                if(!ReferenceEquals(SceneAccess.GetGate(Get<TextBox>(1,"V269AppsSearch")),gateB.State))
                    throw new InvalidOperationException("Apps state inheritance");
            }
            a.RootVisual=rootGate?gateA:vA;b.RootVisual=rootGate?gateB:vB;
            if(!RealSceneNative.Own(a.Handle)||!RealSceneNative.Own(b.Handle)||RealSceneNative.GetParent(a.Handle)!=owner||RealSceneNative.GetParent(b.Handle)!=owner)
                throw new InvalidOperationException("Incorrect scene owner");
            RealSceneNative.ShowWindow(b.Handle,4);RealSceneNative.ShowWindow(a.Handle,4);
            (long beforeOrder,long afterOrder,long afterInputGate) Select(bool showApps)
            {
                var front=showApps?b:a;var back=showApps?a:b;
                if(rootGate)(showApps?gateA:gateB).Select(false);else (showApps?original:scene).IsHitTestVisible=false;RealSceneNative.EnableWindow(back.Handle,false);
                long t0=Stopwatch.GetTimestamp(); if(!RealSceneNative.SetWindowPos(front.Handle,IntPtr.Zero,0,0,0,0,0x13))throw new InvalidOperationException("Native ordering");long t1=Stopwatch.GetTimestamp();
                if(rootGate)(showApps?gateB:gateA).Select(true);else (showApps?scene:original).IsHitTestVisible=true;RealSceneNative.EnableWindow(front.Handle,true);
                long t2=Stopwatch.GetTimestamp();current=showApps?1:0;ProductActionsPage(current);ShowState();
                if(RealSceneNative.GetTopWindow(owner)!=front.Handle||RealSceneNative.IsWindowEnabled(back.Handle))throw new InvalidOperationException("Ordering gate");
                if(rootGate&&(SceneAccess.Allowed(Get<TextBox>(1,"V269AppsSearch"))!=showApps || SceneAccess.Allowed(nav[0])==showApps))throw new InvalidOperationException("Native scene accessibility state");
                return(t0,t1,t2);
            }
            Select(false);
            await Task.Delay(600);
            var recordCount=list.Items.Count;
            uint[] Points(Visual visual)
            {
                var map=new System.Windows.Media.Imaging.RenderTargetBitmap(1690,911,96,96,PixelFormats.Pbgra32);
                map.Render(visual);
                uint Read(int x,int y){var px=new byte[4];map.CopyPixels(new Int32Rect(x,y,1,1),px,4,0);return BitConverter.ToUInt32(px,0);}
                return new[]{Read(235,215),Read(990,260)};
            }
            Dictionary<string,uint[]>? signatures=null;
            if(measureContents)
            {
                string dll=Path.Combine(AppContext.BaseDirectory,"OwnedFrameOracle.dll");
                const string hash="5A4DF8105DDA088B881199777649FD7839FEAEDE52B97482EDAAF2A739B2C180";
                using(var stream=File.OpenRead(dll))
                  if(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream))!=hash)throw new InvalidOperationException("Oracle identity");
                signatures=new(){["home"]=Points(original),["app"]=Points(scene)};
                if(signatures["home"][0]==signatures["app"][0]||signatures["home"][1]==signatures["app"][1])throw new InvalidOperationException("Distinct content signatures");
                int hr=RealSceneNative.start_owned_oracle(owner,left+235,top+215,left+990,top+260,out sceneOracle);
                if(hr<0||sceneOracle==IntPtr.Zero)System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
                await Task.Delay(500);
            }
            bool testAnimation=args.Contains("--gf-cenas-piloto-animacao");
            int total=testAnimation?32:16;
            for(int j=0;j<total;j++){
                if(!IsLoaded||RealSceneNative.GetForegroundWindow()==owner)throw new InvalidOperationException("Pilot activated or closed");
                bool next=j%2==0,anim=j>=16;
                UIElement entering=next?appsTransitionIcon:views[0];
                UIElement leaving=next?views[0]:appsTransitionIcon;
                if(anim)
                {
                    // The first partial-opacity frame is pre-prepared while the target is hidden.
                    entering.BeginAnimation(OpacityProperty,null);
                    entering.Opacity=.88;
                    await Task.Delay(120);
                }
                var t=Stopwatch.GetTimestamp();
                var marks=Select(next);
                if(anim)
                {
                    // After native selection, resume the same authored 110 ms WPF fade.
                    entering.Opacity=1;
                    entering.BeginAnimation(OpacityProperty,fade);
                    leaving.BeginAnimation(OpacityProperty,null);
                    leaving.Opacity=1;
                }
                var end=Stopwatch.GetTimestamp();
                results.Add(new {from=next?"home":"app",to=next?"app":"home",animation=anim,requestQpc=t,endQpc=end,
                                 beforeOrderQpc=marks.beforeOrder,afterOrderQpc=marks.afterOrder,afterInputGateQpc=marks.afterInputGate});
                await Task.Delay(220+j%5*11);
            }
            if(list.Items.Count!=recordCount||!ReferenceEquals(Get<ListBox>(1,"LocalInventory"),list))throw new InvalidOperationException("Inventory changed");
            if(sceneOracle!=IntPtr.Zero)
            {
                var samples=new RealSceneNative.Sample[600];
                int hr=RealSceneNative.copy_owned_oracle(sceneOracle,samples,samples.Length,out int count,out int faults,out int capped);
                if(hr<0)System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(hr);
                File.WriteAllText(Path.Combine(folder,"GF-QUADROS-REAIS.json"),System.Text.Json.JsonSerializer.Serialize(new {
                    qpcHz=Stopwatch.Frequency,changes=results,signatures,frames=samples.Take(count).Select(x=>new {qpc100ns=x.tick,bgra=new uint[]{x.a,x.b}}).ToArray(),
                    faults,capped=capped!=0}));
            }
            status=testAnimation?"PILOT_NATIVE_REAL_OFF_ON_COMPLETE":"PILOT_NATIVE_REAL_OFF_COMPLETE";Log("real-scene-count "+recordCount);
            File.WriteAllText(Path.Combine(folder,"GEOMETRIA.json"),System.Text.Json.JsonSerializer.Serialize(new {left,top,width=1690,height=911,items=recordCount,owner=owner.ToInt64(),theme}));
          }
          catch(Exception ex){reason=ex.Message;}
          finally{if(sceneOracle!=IntPtr.Zero)RealSceneNative.stop_owned_oracle(sceneOracle);if(a!=null){a.RootVisual=null;a.Dispose();}if(b!=null){b.RootVisual=null;b.Dispose();}}
          using(var fs=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.Read))
            System.Text.Json.JsonSerializer.Serialize(fs,new {status,reason,frequency=Stopwatch.Frequency,scope="Real product inventory; OFF native scene order only; no presentation/commit proof; test copy",results});
          if(IsLoaded)Close();
        };
    }
    sealed class ScenePilotGate : Decorator
    {
        bool chosen; readonly SceneAccess state=new(); public SceneAccess State=>state;
        public Brush? Backdrop{get;set;}
        protected override void OnRender(DrawingContext dc){base.OnRender(dc);if(Backdrop!=null)dc.DrawRectangle(Backdrop,null,new Rect(RenderSize));}
        public ScenePilotGate(UIElement? content)
        {
            Child=content;SceneAccess.SetGate(this,state);
            AddHandler(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler((_,e)=>{if(!chosen)e.Handled=true;}),true);
            AddHandler(Keyboard.PreviewKeyDownEvent,new KeyEventHandler((_,e)=>{if(!chosen)e.Handled=true;}),true);
        }
        public void MarkSelected(bool value){chosen=value;state.Active=value;}
        public void PublishSelection()
        {
            KeyboardNavigation.SetTabNavigation(this,chosen?KeyboardNavigationMode.Continue:KeyboardNavigationMode.None);
            if(UIElementAutomationPeer.FromElement(this) is {} peer)peer.ResetChildrenCache();
        }
        public void Select(bool value)
        {
            if(chosen==value)return;
            MarkSelected(value);PublishSelection();
        }
        protected override AutomationPeer OnCreateAutomationPeer()=>new GatePeer(this);
        sealed class GatePeer(ScenePilotGate owner):FrameworkElementAutomationPeer(owner)
        {
            protected override List<AutomationPeer>? GetChildrenCore()=>owner.chosen?base.GetChildrenCore():null;
            protected override bool IsOffscreenCore()=>!owner.chosen||base.IsOffscreenCore();
        }
    }
    static class RealSceneNative
    {
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        internal struct Sample{public long tick;public uint a,b;}
        [System.Runtime.InteropServices.DllImport("OwnedFrameOracle.dll")]internal static extern int start_owned_oracle(IntPtr w,int ax,int ay,int bx,int by,out IntPtr handle);
        [System.Runtime.InteropServices.DllImport("OwnedFrameOracle.dll")]internal static extern int copy_owned_oracle(IntPtr h,[System.Runtime.InteropServices.Out] Sample[] dst,int capacity,out int count,out int faults,out int capped);
        [System.Runtime.InteropServices.DllImport("OwnedFrameOracle.dll")]internal static extern int stop_owned_oracle(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr h,int cmd);
        [System.Runtime.InteropServices.DllImport("user32.dll")] internal static extern bool EnableWindow(IntPtr h,bool enabled);
        [System.Runtime.InteropServices.DllImport("user32.dll")] internal static extern bool IsWindowEnabled(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] internal static extern IntPtr GetParent(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] internal static extern IntPtr GetTopWindow(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h,IntPtr z,int x,int y,int w,int height,uint flags);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
        internal static bool Own(IntPtr h)=>h!=IntPtr.Zero&&GetWindowThreadProcessId(h,out uint pid)!=0&&pid==Environment.ProcessId;
    }

    void WireOwnedDiagnostic()
    {
        string[] args=Environment.GetCommandLineArgs();
        int at=Array.IndexOf(args,"--gf-ensaio-rotas-interno");
        if(at<0) return;
        if(!trace || at+2>=args.Length || !int.TryParse(args[at+2],out int repetitions) || repetitions is <1 or >12)
            throw new InvalidOperationException("Invalid bounded diagnostic arguments.");
        string lab=Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GF-WPF","Lab","Benchmarks"));
        string folder=Path.GetFullPath(args[at+1]);
        if(!folder.StartsWith(lab+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||
           !Path.GetFileName(folder).StartsWith("ensaio-interno-",StringComparison.Ordinal)||!Directory.Exists(folder)||
           (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)
            throw new InvalidOperationException("Diagnostic output must be a dedicated local folder.");
        string arm=Path.Combine(folder,$"wpf-armed-{Environment.ProcessId}.json");
        string results=Path.Combine(folder,"owned-routes.tsv");
        ShowActivated=false;
        WindowStartupLocation=WindowStartupLocation.Manual;
        Left=340.8; Top=136; Width=1366.4; Height=832;
        var steps=new List<string>(repetitions*4+2){"phase\tanimation\tfrom\tto\tinputQpc\tendQpc\tfrequency"};
        var poll=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromMilliseconds(70)};
        var pacing=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input,Dispatcher){Interval=TimeSpan.FromMilliseconds(180)};
        var expiry=Stopwatch.StartNew();
        var body=Stopwatch.StartNew();
        int step=0;bool prepared=false,dry=args.Contains("--gf-ensaio-seco"),closed=false;
        void Finish(string state)
        {
            if(closed)return;
            closed=true;
            pacing.Stop();poll.Stop();
            using(var stream=new FileStream(results,FileMode.CreateNew,FileAccess.Write,FileShare.Read))
            using(var writer=new StreamWriter(stream))
            {
                foreach(string row in steps)writer.WriteLine(row);
                writer.WriteLine("# "+state);
            }
            Close();
        }
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;Finish("ESC");}};
        Closed+=(_,_)=>{pacing.Stop();poll.Stop();};
        pacing.Tick+=(_,_)=>{
            if(body.ElapsedMilliseconds>30000){Finish("ROUTE_TIMEOUT");return;}
            try
            {
                var nextPlan=PlanOwnedRoutes(repetitions,step);
                if(nextPlan.Done){Finish("COMPLETE");return;}
                if(current!=nextPlan.Source)throw new InvalidOperationException("Unexpected source tab.");
                animate=nextPlan.Animate;
                int before=current;
                input=Stopwatch.GetTimestamp();kind="owned-route";
                Switch(nextPlan.Destination);
                long end=Stopwatch.GetTimestamp();
                if(current!=nextPlan.Destination)throw new InvalidOperationException("Unconfirmed destination.");
                steps.Add($"route\t{animate}\t{before}\t{current}\t{input}\t{end}\t{Stopwatch.Frequency}");
                step++;
            }
            catch(Exception ex){Finish("ROUTE_GUARD "+ex.GetType().Name);}
        };
        poll.Tick+=(_,_)=>{
            if(expiry.ElapsedMilliseconds>45000){Finish("ARM_TIMEOUT");return;}
            if(!ownedRouteInventoryReady)return;
            if(!dry)
            {
                if(!File.Exists(arm))return;
                try
                {
                    using var j=System.Text.Json.JsonDocument.Parse(File.ReadAllText(arm));
                    var x=j.RootElement;
                    if(x.GetProperty("pid").GetInt32()!=Environment.ProcessId||
                       x.GetProperty("frequency").GetInt64()!=Stopwatch.Frequency||
                       x.GetProperty("seconds").GetInt32()!=60||
                       Stopwatch.GetElapsedTime(x.GetProperty("armed").GetInt64()).TotalSeconds is <0 or >20)
                    {Finish("INVALID_ARM");return;}
                }
                catch(Exception ex) when(ex is IOException or System.Text.Json.JsonException){return;}
            }
            if(prepared)return;
            prepared=true;
            poll.Stop();
            var dpi=VisualTreeHelper.GetDpi(this);
            if(!AppsPrototype || preparedApps==null || Math.Abs(dpi.DpiScaleX-1.25)>.00001 ||
               Math.Abs(dpi.DpiScaleY-1.25)>.00001 || appsPaintHost==null ||
               Math.Abs(appsPaintHost.ActualWidth*dpi.DpiScaleX-1690)>.02)
            {Finish($"VISUAL_GUARD {dpi.DpiScaleX} {appsPaintHost?.ActualWidth} {preparedApps!=null}");return;}
            animate=false;Switch(0);
            body.Restart();pacing.Start();
        };
        ContentRendered+=(_,_)=>poll.Start();
    }

    static (bool Done,int Source,int Destination,bool Animate) PlanOwnedRoutes(int repetitions,int step)
    {
        if(repetitions is <1 or >12 || step<0)throw new ArgumentOutOfRangeException();
        int sweep=repetitions*2;
        if(step>=2*sweep)return (true,0,0,false);
        bool on=step>=sweep;
        return step%2==0?(false,0,1,on):(false,1,0,on);
    }


    async void StartInitialReads(object? sender,EventArgs e)
    {
        ContentRendered-=StartInitialReads;
        LocalPerformanceMetrics.CompleteStartup();
        using var inventoryMeasurement=LocalPerformanceMetrics.Measure(PerformanceStage.InitialInventoryLoad);
        var stop=hardwareStop.Token;
        if(stop.IsCancellationRequested)return;
        Log("loading "+Stopwatch.Frequency);
        await ReadLiveHardware(stop);
        if(stop.IsCancellationRequested)return;
        var home=readHomeInventory?.Invoke()??Task.CompletedTask;
        _=PollLiveHardware(stop);
        // Give Início the first turn; other inventory begins only at background priority.
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        if(stop.IsCancellationRequested)return;
        await Task.WhenAll(reads.Select(read=>read()).Append(home));
        if(!stop.IsCancellationRequested){Log("settled");Volatile.Write(ref ownedRouteInventoryReady,true);Volatile.Write(ref memoryDetailsReady,true);}
    }
    async Task PollLiveHardware(CancellationToken stop)
    {
        try
        {
            while(!stop.IsCancellationRequested)
            {
                var visible=WindowState!=WindowState.Minimized&&(current==0||current==5);
                await Task.Delay(hardwareEngine.RecommendedIntervalMs(visible||WantsPortableMonitor(),false),stop);
                if(exportingDiagnostic||DiagnosticReadInFlight)continue;
                await ReadLiveHardware(stop);
                if((WindowState!=WindowState.Minimized&&current==0)||WantsPortableMonitor())
                    _=RefreshPortfolioGpu(stop);
            }
        }
        catch(OperationCanceledException) when(stop.IsCancellationRequested){}
    }
    async Task ReadLiveHardware(CancellationToken stop)
    {
        LiveHardwareSample? sample;
        try{sample=await hardware.CaptureAsync(stop);}
        catch(Exception ex)
        {
            // A read completion must not pre-empt input or an already pending frame.
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            if(stop.IsCancellationRequested)return;
            Log("home-live-error "+ex.GetType().Name);
            PortableDiagnosticSession.Failure("HARDWARE.CONSULTA_FALHA",ex);
            cpuReadFault=true;
            SetLiveHardware(null);
            EvaluateMemoryPressure(null);
            return;
        }
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        if(stop.IsCancellationRequested||sample is null)return;
        cpuReadFault=false;
        SetLiveHardware(sample);
        EvaluateMemoryPressure(sample.Memory);
        PublishPortableMonitor();
        SampleDiagnostic();
        bool cpuReady=sample.CpuUsagePercent.Availability==MonitorAvailability.Available;
        if(!loggedFirstHardware||(cpuReady&&!loggedCpuReady))
        {
            Log("home-live "+sample.CpuUsagePercent.Availability);
            loggedFirstHardware=true;
            loggedCpuReady|=cpuReady;
        }
    }
    // The catalogue is shared data; WPF consumes the selected asset in its
    // already authored slot. No page construction, geometry or theme is changed.
    readonly Dictionary<int,(Image Node,ImageSource Original,Geometry? Clip,Stretch Stretch)> homeArtworkSlots=new();
    readonly Dictionary<int,(string Text,StudioHardwareFamilyCatalog.Identity? Identity)> homeArtworkSelection=new();
    readonly Dictionary<string,ImageSource> sharedHomeArtwork=new(StringComparer.Ordinal);
    ImageSource? LoadSharedHardwareArt(string key)
    {
        if(sharedHomeArtwork.TryGetValue(key,out var cached))return cached;
        try
        {
            // All three approved theme variants of these 42 assets are byte identical.
            var uri=new Uri($"pack://application:,,,/GerenciadorFinal;component/GFOfficial-0-{key}-normal-256.png");
            using var stream=Application.GetResourceStream(uri)?.Stream;
            if(stream is null)return null;
            var bitmap=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            bitmap.Freeze();return sharedHomeArtwork[key]=bitmap;
        }
        catch(Exception ex) when(ex is IOException or ArgumentException or NotSupportedException)
        {return null;}
    }
    void ProjectSharedHomeArtwork(int index,HomeField value)
    {
        string text=value.Text.EndsWith(" *",StringComparison.Ordinal)?value.Text[..^2]:value.Text;
        if(homeArtworkSelection.TryGetValue(index,out var selected)&&selected==(text,value.ArtworkIdentity))return;
        if(!homeArtworkSlots.TryGetValue(index,out var authored))
        {
            var node=Get<Image>(0,"Hardware"+index);
            authored=(node,node.Source,node.Clip,node.Stretch);
            homeArtworkSlots[index]=authored;
        }
        ImageSource? source=null;string tooltip;
        if(index<2)
        {
            var identity=value.ArtworkIdentity??StudioHardwareFamilyCatalog.Resolve(index,text);
            string? key=GfHardwareArtCatalog.FamilyKey(index,identity);
            if(key is not null)source=LoadSharedHardwareArt(key);
            tooltip=source is null?"Ilustração genérica de hardware":"Arte da família "+identity.Vendor+" "+identity.Family;
            if(source is null)source=HomeIdentityArtwork.Neutral(index);
        }
        else if(index<4)
        {
            var type=StudioHardwareFamilyCatalog.Memory(text);
            source=StudioMemoryArtwork.For(type,index==3);
            tooltip=source is null?"Ilustração de hardware":"Ilustração representativa "+type;
        }
        else
        {
            source=LoadSharedHardwareArt(GfHardwareArtCatalog.WindowsKey(text));
            tooltip=string.IsNullOrWhiteSpace(text)?"Windows":text;
        }
        authored.Node.Source=source??authored.Original;
        authored.Node.Clip=source is null?authored.Clip:null;
        authored.Node.Stretch=source is null?authored.Stretch:Stretch.Uniform;
        authored.Node.ToolTip=tooltip;
        homeArtworkSelection[index]=(text,value.ArtworkIdentity);
    }
    readonly HomeFieldRetention homeRetention=new();
    void SetHome(string id,HomeField value)
    {
        if(HomeField.All.TryGetValue(id,out var source)&&source is HomeSource.Gpu or HomeSource.NativeCounters)
        {
            bool identity=id=="Model1"||id is "Metric1_0" or "Metric1_1" or "Metric1_2" or "Metric1_3" or "Metric1_4";
            value=homeRetention.Resolve(id,value,Environment.TickCount64,identity?90000:30000);
        }
        var label=Get<TextBlock>(0,id);
        if(label.Text!=value.Text){label.Text=value.Text;}
        if(!Equals(label.ToolTip,value.Detail))label.ToolTip=value.Detail;
        if(AutomationProperties.GetHelpText(label)!=value.Detail)
            AutomationProperties.SetHelpText(label,value.Detail);
        if(id=="Model0")ProjectSharedHomeArtwork(0,value);
        else if(id=="Model1")ProjectSharedHomeArtwork(1,value);
        else if(id=="Metric2_1"){ProjectSharedHomeArtwork(2,value);ProjectSharedHomeArtwork(3,value);}
        else if(id=="Metric4_0")ProjectSharedHomeArtwork(4,value);
    }
    readonly Queue<double> memorySamples=new();
    readonly System.Windows.Shapes.Polyline memoryTrace=new(){StrokeThickness=2};
    void SetupMemoryGraph()
    {
        var plot=new Canvas{Width=949,Height=92,ClipToBounds=true};
        plot.SetResourceReference(Panel.BackgroundProperty,"GF202327");
        Canvas.SetLeft(plot,316);Canvas.SetTop(plot,737);
        AutomationProperties.SetName(plot,"Histórico de uso da memória física");
        AutomationProperties.SetAutomationId(plot,"MemoryHistory");
        foreach(var level in new[]{23,46,69})
        {
            var gridLine=new System.Windows.Shapes.Line{X1=0,X2=949,Y1=level,Y2=level,Opacity=.4};
            gridLine.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"GF59626A");
            plot.Children.Add(gridLine);
        }
        memoryTrace.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"StudioAccent");
        plot.Children.Add(memoryTrace);views[5].Children.Add(plot);
        Get<ProgressBar>(5,"RamGauge").SetResourceReference(Control.ForegroundProperty,"StudioAccent");
    }
    void RefreshMemoryTrace()
    {
        var points=new PointCollection(memorySamples.Count);
        int index=60-memorySamples.Count;
        foreach(var value in memorySamples)points.Add(new Point(index++*948d/59,91-value*.9));
        points.Freeze();
        memoryTrace.Points=points;
        AutomationProperties.SetHelpText(memoryTrace,memorySamples.Count==0?"Sem leitura válida":$"{points.Count} amostras, última {memorySamples.Last():0}%");
    }
    void SetLiveHardware(LiveHardwareSample? sample)
    {
        static string Gib(ulong bytes)=>$"{bytes/1073741824d:F1} GiB";
        void Set(int page,string id,string value)
        {
            if(Get<TextBlock>(page,id).Text!=value)Text(page,id,value);
        }
        var absent=cpuReadFault?HomeField.Failed:HomeField.Absent;
        void Physical(string id,MonitorReading<double>? reading,string unit)
        {
            if(reading is {Availability:MonitorAvailability.Available,Value:double v}&&double.IsFinite(v))SetHome(id,new HomeField($"{v:0.#}{unit}",reading.Source));
            else SetHome(id,new HomeField("N/D",reading?.Source??absent.Detail));
        }
        Physical("Metric0_5",sample?.Sensors.CpuTemperatureC," °C");
        Physical("Metric0_7",sample?.Sensors.CpuPowerWatts," W");
        Physical("Metric0_8",sample?.Sensors.CpuFanRpm," RPM");
        Physical("Metric3_5",sample?.Sensors.ChipsetTemperatureC," °C");
        Physical("Metric3_6",sample?.Sensors.VrmTemperatureC," °C");
        var cpu=sample?.CpuUsagePercent;
        SetHome("Metric0_6",cpu?.Availability==MonitorAvailability.Available&&cpu.Value is double percent&&double.IsFinite(percent)
            ?HomeField.Value($"{percent:0.#}%"):cpu?.Availability==MonitorAvailability.WarmingUp?HomeField.Pending:absent);
        SetHome("Metric4_3",sample?.SystemUptime.Value is TimeSpan up?
            HomeField.Value($"{up.Days}d {up.Hours:00}h {up.Minutes:00}min"):absent);
        if(sample?.Memory is {TotalBytes:>0} ram&&ram.AvailableBytes<=ram.TotalBytes)
        {
            SetHome("Metric2_0",HomeField.MemoryCapacity(ram.TotalBytes,Volatile.Read(ref diagnosticPlatform)));
            SetHome("Metric2_5",HomeField.Value(Gib(ram.UsedBytes)));
            SetHome("Metric2_6",HomeField.Value(Gib(ram.AvailableBytes)));
            Set(5,"RamUsage",$"{Gib(ram.UsedBytes)} / {Gib(ram.TotalBytes)} ({ram.UsedPercent:0}%)");
            Set(5,"RamFree","Disponível: "+Gib(ram.AvailableBytes));
            Set(5,"RamCache","Cache: "+(sample.MemoryDetails is {} details?Gib(details.CacheBytes):"N/D"));
            var gauge=Get<ProgressBar>(5,"RamGauge");
            PortableMonitorWindow.ApplyGfMeter(gauge,GfMeterScale.Frame(GfMeterKind.Usage,ram.UsedPercent,(V269Theme)theme),(V269Theme)theme);
            gauge.Visibility=Visibility.Visible;
            if(memorySamples.Count==60)memorySamples.Dequeue();
            memorySamples.Enqueue(Math.Clamp((double)ram.UsedPercent,0,100));
            RefreshMemoryTrace();
        }
        else
        {
            SetHome("Metric2_0",absent);SetHome("Metric2_5",absent);SetHome("Metric2_6",absent);
            Set(5,"RamUsage",absent.Text);Set(5,"RamFree","Disponível: "+absent.Text);Set(5,"RamCache","Cache: "+absent.Text);
            memorySamples.Clear();
            memoryTrace.Points=null;
            AutomationProperties.SetHelpText(memoryTrace,"Sem leitura válida");
            Get<ProgressBar>(5,"RamGauge").Visibility=Visibility.Hidden;
        }
    }
    // The shared frame is outside the nine page trees; theme its canonical mark
    // with the original GF colors, never replace customized designer artwork.
    Image? brandMark;
    ImageSource? brandDark,brandBlue,brandLight;
    const string CanonicalBrandSha256="6FFA9BD0D55A7465B0F3BB101CD0581D572EF33C2CC736FB0AF917916C8730C5";
    static bool IsCanonicalBrand(ImageSource source)
    {
        if(source is not System.Windows.Media.Imaging.BitmapSource actual)return false;
        try
        {
            using var resource=Application.GetResourceStream(new Uri("pack://application:,,,/GerenciadorFinal;component/Brand.png"))?.Stream;
            if(resource==null || Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(resource))!=CanonicalBrandSha256)return false;
            resource.Position=0;
            var canonical=System.Windows.Media.Imaging.BitmapFrame.Create(resource,
                System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            if(actual.PixelWidth!=canonical.PixelWidth||actual.PixelHeight!=canonical.PixelHeight)return false;
            byte[] Pixels(System.Windows.Media.Imaging.BitmapSource bmp)
            {
                var converted=new System.Windows.Media.Imaging.FormatConvertedBitmap(bmp,PixelFormats.Bgra32,null,0);
                int stride=converted.PixelWidth*4;
                var bytes=new byte[stride*converted.PixelHeight];
                converted.CopyPixels(bytes,stride,0);
                return bytes;
            }
            return Pixels(actual).AsSpan().SequenceEqual(Pixels(canonical));
        }
        catch(Exception ex) when(ex is IOException or InvalidOperationException or NotSupportedException or ArgumentException)
        {return false;}
    }
    static DrawingImage CreateBrandMark(int theme)
    {
        if(theme is <0 or >2)throw new ArgumentOutOfRangeException(nameof(theme));
        var (top,bottom,angle,border)=theme switch{0=>("1A7BB0","0D57B0",135d,"58A8D8"),1=>("6D747B","3A4046",145d,"A7B2BA"),_=>("2271AA","124A79",145d,"58A8D8")};
        // Match the frozen HTML gradient geometry; the GF glyph remains native WPF text geometry.
        double radians=angle*Math.PI/180,dx=Math.Sin(radians),dy=-Math.Cos(radians);
        double span=Math.Abs(dx)+Math.Abs(dy);
        var brush=new LinearGradientBrush{StartPoint=new Point(.5-dx*span/2,.5-dy*span/2),
            EndPoint=new Point(.5+dx*span/2,.5+dy*span/2)};
        brush.GradientStops.Add(new GradientStop(Ink(top).Color,0));
        brush.GradientStops.Add(new GradientStop(Ink(bottom).Color,theme==0?.85:1));
        var group=new DrawingGroup();
        using(var dc=group.Open())
        {
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,68,68));
            dc.DrawRoundedRectangle(brush,new Pen(Ink(border),1),new Rect(.5,.5,67,67),13,13);
            var text=new FormattedText("GF",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),
                30,Brushes.White,1.0);
            dc.DrawGeometry(Brushes.White,null,text.BuildGeometry(new Point((68-text.Width)/2,(68-text.Height)/2)));
        }
        group.Freeze();
        var image=new DrawingImage(group);image.Freeze();return image;
    }
    static ImageSource LoadIcon(Stream stream)
    {
        using(stream)
        {
            var image=System.Windows.Media.Imaging.BitmapFrame.Create(stream,
                System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            image.Freeze();
            return image;
        }
    }
    readonly Dictionary<string,Brush> original=new();
    int theme=1;
    Brush themeSelection=selected,themeText=idleText;
    static SolidColorBrush Ink(string hex)
    {
        var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));
        brush.Freeze();
        return brush;
    }
    static Brush InventoryPalette(string key,bool light)
    {
        Brush Gradient(string a,string b,bool horizontal)
        {
            var brush=new LinearGradientBrush(Ink(a).Color,Ink(b).Color,
                horizontal?new Point(0,.5):new Point(0,0),horizontal?new Point(1,.5):new Point(0,1));
            brush.Freeze();return brush;
        }
        return key switch
        {
            "GFInventoryRow"=>Ink(light?"EAF4FB":"091D2D"),
            "GFInventoryAlternate"=>Ink(light?"E4F2FD":"0C273A"),
            "GFInventoryHover"=>Ink(light?"CFE7F7":"12293D"),
            "GFInventorySeparator"=>Ink(light?"B7D1E2":"1A3345"),
            "GFInventoryText"=>Ink(light?"17374C":"E4EDF6"),
            "GFInventorySelectedText"=>Ink(light?"20435F":"EEF7FF"),
            "GFInventorySelectedBorder"=>light?Ink("78A9CB"):new SolidColorBrush(Color.FromArgb(140,92,151,195)),
            "GFInventoryRail"=>Ink("7BC2FF"),
            "GFInventoryFocus"=>Ink(light?"1769A5":"8DD4FF"),
            "GFInventoryHeaderText"=>Ink(light?"143E60":"BFD2DF"),
            "GFInventoryHeader"=>Ink(light?"BCDCF3":"17364A"),
            "GFInventoryDetailLabel"=>Ink(light?"456781":"9EB6C9"),
            "GFInventoryDetailValue"=>Ink(light?"17374C":"E4EDF6"),
            "GFInventorySelected"=>light?Gradient("DCEBF7","D1E3F1",true):Gradient("1A456D","143555",true),
            "GFInventoryPrimary"=>light?Gradient("2A8AC7","13649E",false):Ink("205F95"),
            "GFInventoryPrimaryHover"=>Ink(light?"155F92":"2A6DA5"),
            "GFInventoryPrimaryBorder"=>Ink(light?"1C6798":"6EA7CF"),
            "GFInventoryPrimaryText"=>Ink(light?"FFFFFF":"EFF8FF"),
            _=>throw new InvalidOperationException("Unknown inventory visual token: "+key)
        };
    }
    static Brush Palette(string key,bool light)
    {
        if(key.StartsWith("GFSurface-"))
        {
            var part=key.Split('-');
            var (a,b,angle)=part[4] switch
            {
                "292C30"=>light?("E4F3FF","C6E0F2",25):("0D3047","06111E",25),
                "1E2024"=>light?("D5EAF9","C6E0F2",90):("081C31","0B2539",90),
                "25282B"=>light?("E4F3FF","D7E9F8",65):("0A2539","071A2B",55),
                _=>light?("EEF8FF","DCEEFA",70):("0D3047","0B2237",65)
            };
            var gradient=new LinearGradientBrush(Ink(a).Color,Ink(b).Color,angle);
            gradient.Freeze();
            return gradient;
        }
        var (clear,blue)=key switch
        {
            "GFInventoryUpdateReadyBackground"=>("D8F0E3","184333"),
            "GFInventoryUpdateReadyForeground"=>("1B7544","44C17B"),
            "GFInventoryUpdateReadyBorderBrush"=>("1B7544","44C17B"),
            "GFInventoryUpdateNeutralBackground"=>("F0F8FD","173249"),
            "GFInventoryUpdateNeutralForeground"=>("5F97BF","BFD9EC"),
            "GFInventoryUpdateNeutralBorderBrush"=>("9EBED6","4B6981"),
            "GFInventoryRemoveReadyBackground"=>("F8E1E4","4E2931"),
            "GFInventoryRemoveReadyForeground"=>("B42C3C","E7606A"),
            "GFInventoryRemoveReadyBorderBrush"=>("B42C3C","E7606A"),
            "GFInventoryRemoveNeutralBackground"=>("E5EDF3","263743"),
            "GFInventoryRemoveNeutralForeground"=>("9BA8B4","8997A3"),
            "GFInventoryRemoveNeutralBorderBrush"=>("B5C4D0","435766"),
            "GF151719"=>("DBEAF6","06111E"),
            "GF202327" or "StudioShell"=>("E4F3FF","091D30"),
            "GF191B1E" or "GF1D2023" or "GF24272B" or "GF24282C"=>("EAF4FC","0E2334"),
            "GFFFFFFF" or "GFE3E6E9" or "GFE0E3E6" or "GFDCE0E4" or "GFF1F6FC"=>("17374C","E4EDF6"),
            "GFB9C6D2" or "GFADB6BE" or "GFA5AFB8" or "StudioMuted"=>("3F627A","9AB0C2"),
            "GF72C4ED"=>("126DA0","72C4ED"),
            "GFF5A273"=>("AC4F24","F5A273"),
            "GF95CA74"=>("3F752B","95CA74"),
            "GF63C9B7"=>("007882","63C9B7"),
            "GF848D94"=>("237AB9","2A7CBC"),
            "GFD9E6EF"=>("FFFFFF","E4EDF6"),
            "GFFDC044"=>("926408","FFDF00"),
            "GFFF8A00"=>("994700","FF8A00"),
            "GFAppsNativeRowSeparator"=>("9CBAD0","30526B"),
            "GF60C5FF" or "StudioAccent"=>("2374AB","2D9CDB"),
            "GF49555F" or "GF515861" or "GF383E44" or "GF225875"=>("BBDDF4","155FA6"),
            "GF363C42" or "GF353A40" or "GF2D3136" or "GF222629" or "GF282B2F" or
            "GF50585F" or "GF50575E" or "GF454B50" or "GF464E56"=>("D5EAF9","153951"),
            _=>("8DB1CA","25445F")
        };
        return Ink(light?clear:blue);
    }
    readonly Dictionary<string,ImageSource> artwork=new();
    ImageSource ThemedImage(string id,ImageSource dark)
    {
        if(theme==1)return dark;
        var key=$"Theme{theme}{id}";
        if(!artwork.TryGetValue(key,out var image))
        {
            var uri=new Uri($"pack://application:,,,/GerenciadorFinal;component/{key}.png");
            image=LoadIcon(Application.GetResourceStream(uri).Stream);
            artwork.Add(key,image);
        }
        return image;
    }

    // Canonical-scale decorative scene. No input, accessibility, inventory or navigation is painted here.
    // The existing native nodes remain authoritative and are restored on any reflow or custom authored geometry.
    sealed class PreparedAppsLayer : FrameworkElement
    {
        DrawingGroup? drawing;
        public PreparedAppsLayer(){IsHitTestVisible=false;Focusable=false;RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.NearestNeighbor);}
        protected override Size MeasureOverride(Size available)=>new(1690,911);
        protected override void OnRender(DrawingContext dc){if(drawing!=null)dc.DrawDrawing(drawing);}
        public void Set(DrawingGroup? value){if(ReferenceEquals(value,drawing))return;drawing=value;InvalidateVisual();}
    }
    PreparedAppsLayer? preparedApps;
    readonly Grid preparedAppsRoot;
    readonly Dictionary<FrameworkElement,double> preparedNativeOpacity=new();
    int preparedAppsTheme=-1;
    bool preparedUnavailable;
    readonly List<Action> preparedControlsRestore=new();
    void RestorePreparedApps()
    {
        if(preparedAppsTheme<0)return;
        foreach(var restore in preparedControlsRestore)restore();
        preparedControlsRestore.Clear();
        if(views[1].FindName("LocalInventory") is ListBox priorList)
        {
            GfLayoutRegion.SetPreparedSelection(priorList,false);
            priorList.Resources.Remove("GFAppsSelectedPrepared");
        }
        foreach(var (node,opacity) in preparedNativeOpacity)node.Opacity=opacity;
        preparedNativeOpacity.Clear();
        preparedApps?.Set(null);
        preparedAppsTheme=-1;
    }
    bool UsePreparedApps(bool eligible)
    {
        if(!eligible||preparedUnavailable){RestorePreparedApps();return false;}
        var view=views[1];
        if(view.FindName("V269BrandTitle") is not TextBlock brandTitle||
            brandTitle.Text!="GERENCIADOR FINAL"||Math.Abs(Canvas.GetLeft(brandTitle)-92.5)>.01||
            Math.Abs(brandTitle.FontSize-28.75)>.01){RestorePreparedApps();return false;}
        var spec=new (string Id,string? Material,double X,double Y,double W,double H,int Px,int Py,int Pw,int Ph)[]{
            ("GFAppsSidebar","sidebar",15,101.25,295,794.75,15,101,295,796),
            ("GFAppsMain","content",323.75,101.25,1351.25,794.75,323,101,1352,796),
            ("GFAppsDetails","details",1276.25,203.75,381.25,674.75,1276,203,382,677),
            ("GFAppsTable","table",341.25,271.25,903.75,607.25,341,271,904,608),
            ("GFAppsTableHead","tablehead",342.5,272.5,901.25,52.5,342,272,902,53),
            ("GFAppsHeaderArc",null,1.25,1.25,1687.5,86.25,0,0,0,0)};
        var nodes=new FrameworkElement[spec.Length];
        static bool Near(double a,double b)=>Math.Abs(a-b)<.001;
        for(int i=0;i<spec.Length;i++)
        {
            var s=spec[i];
            if(view.FindName(s.Id) is not FrameworkElement e || !Near(Canvas.GetLeft(e),s.X)||!Near(Canvas.GetTop(e),s.Y)||
               !Near(e.Width,s.W)||!Near(e.Height,s.H)){RestorePreparedApps();return false;}
            nodes[i]=e;
        }
        if(preparedAppsTheme==theme)return true;
        RestorePreparedApps();
        var drawings=new DrawingGroup();
        ImageBrush preparedSelected;
        var toolbarSpec=new[]{
            ("V269AppsSearch","search-wrap",481,205,507.6,52.5,"GFAppsSearchFill","GFAppsSearchEdge"),
            ("V269AppSort","toolbar-select",1000,205,245d,52.5,"GFAppsSortFill","GFAppsSortEdge"),
            ("V269AppsVerify","toolbar-btn-primary",341,207,128.65,47.5,null,null),
            ("V269NavAplicativos","nav-active",26,188,272.5,70d,"GFAppsNavActive","GFAppsNavActiveEdge"),
            ("V269NavInicio","nav-0",26,113,272.5,70d,"GFAppsNavIdle","GFAppsNavIdleEdge"),
            ("V269NavDrivers","nav-2",26,263,272.5,70d,"GFAppsNavIdle","GFAppsNavIdleEdge"),
            ("V269NavLimpeza","nav-3",26,338,272.5,70d,"GFAppsNavIdle","GFAppsNavIdleEdge"),
            ("V269NavReparo","nav-4",26,413,272.5,70d,"GFAppsNavIdle","GFAppsNavIdleEdge"),
            ("V269NavSistema","nav-5",26,488,272.5,70d,"GFAppsNavIdle","GFAppsNavIdleEdge"),
            ("V269NavInicializacao","nav-6",26,563,272.5,70d,"GFAppsNavIdle","GFAppsNavIdleEdge"),
            ("V269NavConfiguracoes","nav-7",26,764,206.52,70d,"GFAppsNavIdle","GFAppsNavIdleEdge")};
        var toolbar=new List<(Control Target,ImageBrush Brush,string? Back,string? Edge)>();
        if(view.FindName("LocalInventory") is not ListBox list)return false;
        try
        {
            BitmapSource LoadMaterial(string role)
            {
                var uri=new Uri($"pack://application:,,,/GerenciadorFinal;component/AppsFlow-{role}-{theme}.png");
                var resource=Application.GetResourceStream(uri)??throw new FileNotFoundException(role);
                using var file=resource.Stream;
                var frame=BitmapFrame.Create(file,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                if(frame.PixelWidth<=0||frame.PixelHeight<=0||frame.PixelWidth>1690||frame.PixelHeight>911)throw new InvalidDataException(role);
                frame.Freeze();return frame;
            }
            var tint=LoadMaterial("selected");
            if(tint.PixelWidth!=903||tint.PixelHeight!=8)throw new InvalidDataException("selected");
            preparedSelected=new ImageBrush(tint){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(-.5,0,903,8),
                TileMode=TileMode.Tile,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,Stretch=Stretch.Fill};
            preparedSelected.Freeze();
            foreach(var (id,role,x,y,w,h,back,edge) in toolbarSpec)
            {
                if(view.FindName(id) is not Control c || !Near(c.Width,w)|| !Near(c.Height,h))continue;
                if(Math.Abs(Canvas.GetLeft(c)-x)>=1||Math.Abs(Canvas.GetTop(c)-y)>=1)continue;
                var source=LoadMaterial(role);
                var brush=new ImageBrush(source){ViewportUnits=BrushMappingMode.Absolute,
                    Viewport=new Rect(x-Canvas.GetLeft(c),y-Canvas.GetTop(c),source.PixelWidth,source.PixelHeight),
                    TileMode=TileMode.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,Stretch=Stretch.Fill};
                brush.Freeze();toolbar.Add((c,brush,back,edge));
            }
            using(var ctx=drawings.Open())
            {
                // Do not hide the real logo in SharedFrame, even for a custom authored logo.
                var bounds=new RectangleGeometry(new Rect(0,0,1690,911));
                var brand=new RectangleGeometry(new Rect(12,10,72,68));
                var cut=new CombinedGeometry(GeometryCombineMode.Exclude,bounds,brand);cut.Freeze();
                ctx.PushClip(cut);
                foreach(var (key,x,y,w,h) in new[]{("root0",0,0,1690,102),("root1",0,100,16,798),
                    ("root2",308,100,17,798),("root3",1674,100,16,798),("root4",0,896,1690,15),("header",1,1,1688,87)})
                    ctx.DrawImage(LoadMaterial(key),new Rect(x,y,w,h));
                ctx.Pop();
                // This bitmap is only decorative "GF" art compiled from editable authoring.
                // A custom Brand.png never qualifies for this prepared package.
                ctx.DrawImage(LoadMaterial("brand"),new Rect(12,10,72,68));
                foreach(var s in spec)
                {
                    if(s.Material==null)continue;
                    var image=LoadMaterial(s.Material);
                    if(image.PixelWidth!=s.Pw||image.PixelHeight!=s.Ph)throw new InvalidDataException(s.Material);
                    ctx.DrawImage(image,new Rect(s.Px,s.Py,s.Pw,s.Ph));
                }
            }
            drawings.Freeze();
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or NotSupportedException or InvalidOperationException)
        {preparedUnavailable=true;Log("apps-decoration fallback "+ex.GetType().Name);return false;}
        if(preparedApps==null)
        {
            preparedApps=new PreparedAppsLayer();
            // Keep the existing individual decorations outside the clipped page subtree.
            // Inactive decorations remain underneath the opaque shared frame.
            Panel.SetZIndex(preparedApps,current==1?0:-1);
            preparedAppsRoot.Children.Insert(1,preparedApps);
        }
        foreach(var node in nodes){preparedNativeOpacity.Add(node,node.Opacity);node.Opacity=0;}
        preparedNativeOpacity.Add(brandTitle,brandTitle.Opacity);brandTitle.Opacity=0;
        foreach(var (control,brush,background,edge) in toolbar)
        {
            control.Background=brush;control.BorderBrush=Brushes.Transparent;
            int navSlot=control.Name switch{
                "V269NavInicio"=>0,"V269NavAplicativos"=>1,"V269NavDrivers"=>2,"V269NavLimpeza"=>3,
                "V269NavReparo"=>4,"V269NavSistema"=>5,"V269NavInicializacao"=>6,"V269NavConfiguracoes"=>7,_=>-1};
            if(navSlot>=0)
            {
                var rail=navSlot==1?view.FindName("GFAppsNavRail") as FrameworkElement:null;
                var badge=(view.FindName("Navigation"+navSlot) as Canvas)?.Children.OfType<Border>().SingleOrDefault(b=>b.Name=="GFAppsNavIconBack"+navSlot);
                foreach(var node in new FrameworkElement?[]{rail,badge}.OfType<FrameworkElement>())
                    if(preparedNativeOpacity.TryAdd(node,node.Opacity))node.Opacity=0;
            }
            preparedControlsRestore.Add(()=>{
                if(background==null)control.ClearValue(Control.BackgroundProperty);else control.SetResourceReference(Control.BackgroundProperty,background);
                if(edge==null)control.ClearValue(Control.BorderBrushProperty);else control.SetResourceReference(Control.BorderBrushProperty,edge);
            });
        }
        list.Resources["GFAppsSelectedPrepared"]=preparedSelected;
        GfLayoutRegion.SetPreparedSelection(list,true);
        preparedApps.Set(drawings);
        preparedAppsTheme=theme;
        Log("apps-material-resident "+theme);
        return true;
    }

    Brush themeBorder=selectedBorder;
    // Decode at initial layout / explicit theme or size change, never on
    // tab navigation. Exact device-pixel density only; compact and scaled
    // windows use editable WPF gradient fallback rather than stretched dither.
    void RefreshAppsPaint()
    {
        if(!AppsPrototype||appsPaintHost==null||appsPaintHost.ActualWidth<=0||appsPaintHost.ActualHeight<=0)return;
        if(resident!=null&&!residentChanging&&!ResidentGeometry())RestoreResidentScenes("details-geometry");
        var dpi=VisualTreeHelper.GetDpi(appsPaintHost);
        double w=appsPaintHost.ActualWidth,h=appsPaintHost.ActualHeight,scale=Math.Min(w/1690,h/911);
        bool eligible=w>=1290&&w/h>=1.45&&Math.Abs(scale*dpi.DpiScaleX-1)<.00001&&Math.Abs(scale*dpi.DpiScaleY-1)<.00001;
        if(UsePreparedApps(eligible))return;
        if(!eligible&&!appsPaintActive)return;
        if(appsPaintTheme!=theme){appsPaint.Clear();appsPaintTheme=theme;}
        foreach(var (id,key,width,tile) in new[]{("GFAppsSidebar","GFAppsSidebarSurface",295d,true),
            ("GFAppsMain","GFAppsMainSurface",1351.25,false),("GFAppsDetails","GFAppsDetailsSurface",381.25,true)})
        {
            if(views[1].FindName(id) is not Border node||node.Tag is not string tag||!tag.StartsWith("AppsPaint:",StringComparison.Ordinal))continue;
            if(!eligible||Math.Abs(node.Width-width)>.001||!tag[10..].Split(',').Contains(theme.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            {
                if(node.Background is ImageBrush)node.SetResourceReference(Border.BackgroundProperty,key);
                continue;
            }
            if(!appsPaint.TryGetValue(node,out var paint))
            {
                var uri=new Uri($"pack://application:,,,/GerenciadorFinal;component/AppsPaint-{id}-{theme}.png");
                using var stream=Application.GetResourceStream(uri).Stream;
                var image=new System.Windows.Media.Imaging.BitmapImage();image.BeginInit();image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;image.StreamSource=stream;image.EndInit();image.Freeze();
                double x=Canvas.GetLeft(node),y=Canvas.GetTop(node);
                paint=new ImageBrush(image){Stretch=Stretch.Fill,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,
                    TileMode=tile?TileMode.Tile:TileMode.None,ViewportUnits=BrushMappingMode.Absolute,
                    Viewport=new Rect(Math.Floor(x)-x,Math.Floor(y)-y,image.PixelWidth,image.PixelHeight)};
                paint.Freeze();appsPaint.Add(node,paint);
            }
            if(!ReferenceEquals(node.Background,paint))node.Background=paint;
        }
        appsPaintActive=eligible;
    }
    readonly bool settingsVisualRequested=false;
    bool settingsVisualInitialized,settingsVisualActive,settingsVisualChanging;
    int settingsVisualTheme=-1;
    readonly Button[] settingsVisualNav=new Button[8];
    readonly Image[] settingsVisualIcons=new Image[8];
    PreparedAppsLayer? settingsPaint;
    DrawingGroup? settingsPaintInitial,settingsPaintScrolled;
    SceneGuardScrollViewer? settingsScroll;
    Canvas? settingsScrollCanvas;
    Border[] settingsScrollPanels=[];
    readonly List<SettingsVisualSnapshot> settingsSnapshots=new();
    sealed record SettingsVisualSnapshot(FrameworkElement Node,int Index,double X,double Y,double W,double H,double Opacity,
        Visibility Visibility,Brush? Background,Brush? BorderBrush,Brush? Foreground,double FontSize,FontWeight Weight,Thickness Padding);
    void SetupSettingsVisual()
    {
        if(!settingsVisualRequested)return;
        var view=views[7];
        foreach(var e in view.Children.OfType<FrameworkElement>().ToArray())
        {
            var c=e as Control;var text=e as TextBlock;
            settingsSnapshots.Add(new(e,view.Children.IndexOf(e),Canvas.GetLeft(e),Canvas.GetTop(e),e.Width,e.Height,e.Opacity,e.Visibility,
                c?.Background,c?.BorderBrush,c?.Foreground??text?.Foreground,c?.FontSize??text?.FontSize??0,c?.FontWeight??text?.FontWeight??FontWeights.Normal,c?.Padding??new Thickness()));
        }
        settingsVisualInitialized=true;
        foreach(var node in settingsVisualNav.OfType<Button>())node.Visibility=Visibility.Collapsed;
        foreach(var node in settingsVisualIcons.OfType<Image>())node.Visibility=Visibility.Collapsed;
        RefreshSettingsVisual();
    }
    bool UsesSettingsLocalChrome(int page)=>page==7&&settingsVisualActive;
    bool UsesNewChrome(int page)=>page==1&&AppsPrototype||UsesSettingsLocalChrome(page)||page==5&&systemVisualActive||page==4&&repairVisualActive||page==3&&cleanupVisualActive||page==2&&driversVisualActive||page==6&&startupVisualActive;
    void SetLocalChrome(bool local)
    {
        sharedMenuHost!.SelectPage(!local);
        if(retainedLegacyGroup!=null&&AppsVectors)
        {
            retainedLegacyGroup.Clip=local?Geometry.Empty:null;ApplyRetainedShellBrush(local);
        }
        else
        {
            if(legacyChrome!=null)legacyChrome.Clip=local?Geometry.Empty:null;
            if(AppsVectors&&bodyOutline!=null)bodyOutline.Clip=local?Geometry.Empty:null;
            if(appsShellKey!=null)sharedFrame!.SetResourceReference(Canvas.BackgroundProperty,local?appsShellKey:"GF151719");
        }
    }
    bool SettingsVisualGeometry()=>settingsVisualInitialized&&appsPaintHost!=null&&preparedAppsRoot.Width==1690&&preparedAppsRoot.Height==911
        &&appsPaintHost.ActualWidth>0&&appsPaintHost.ActualHeight>0;
    bool SettingsVisualExact()
    {
        if(!SettingsVisualGeometry())return false;
        var dpi=VisualTreeHelper.GetDpi(appsPaintHost);
        return Math.Abs(dpi.DpiScaleX-1.25)<.00001&&Math.Abs(dpi.DpiScaleY-1.25)<.00001
            &&Math.Abs(appsPaintHost!.ActualWidth*dpi.DpiScaleX-1690)<.02&&appsPaintHost.ActualHeight*dpi.DpiScaleY>=911;
    }
    void RefreshSettingsVisual()
    {
        if(!settingsVisualInitialized||settingsVisualChanging)return;
        bool wanted=SettingsVisualGeometry();
        if(wanted==settingsVisualActive&&(!wanted||settingsVisualTheme==theme))return;
        settingsVisualChanging=true;
        try
        {
            if(settingsVisualActive)RestoreSettingsVisual();
            if(wanted)ActivateSettingsVisual();
            if(current==7)SetLocalChrome(settingsVisualActive);
        }
        finally{settingsVisualChanging=false;}
    }
    static void SetRect(FrameworkElement e,double x,double y,double w,double h)
    {Canvas.SetLeft(e,x);Canvas.SetTop(e,y);e.Width=w;e.Height=h;}
    static bool IsSettingsScrollContent(string n)=>n.StartsWith("V269SettingTitle")||n.StartsWith("V269SettingDescription")||n.StartsWith("SettingsArt")||
       n is "V269Administrator" or "V269StartWindows" or "V269Notifications" or "V269MinimizeTray" or "V269Collect" or "V269PrivacyInfo"
         or "V269GenerateDiagnostic" or "V269History" or "V269GeneralTab" or "V269MonitorTab" or "V269AppearanceTitle" or "V269ThemeLabel" or "V269ThemeChoice" or "Itemgfn0059";
    DrawingGroup MakeSettingsPaint(bool scrolled,string profile="SettingsFlow")
    {
        BitmapSource Material(string prefix,string role)
        {
            var uri=new Uri($"pack://application:,,,/GerenciadorFinal;component/{prefix}-{role}-{theme}.png");
            using var stream=Application.GetResourceStream(uri)?.Stream??throw new InvalidOperationException("Settings paint resource");
            var bmp=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);bmp.Freeze();return bmp;
        }
        var group=new DrawingGroup();
        using(var ctx=group.Open())
        {
            foreach(var (role,x,y,w,h) in new[]{("root0",0,0,1690,102),("root1",0,100,16,798),("root2",308,100,17,798),("root3",1674,100,16,798),("root4",0,896,1690,15),("header",1,1,1688,87),("brand",12,10,72,68)})
                ctx.DrawImage(Material("AppsFlow",role),new Rect(x,y,w,h));
            ctx.DrawImage(Material(profile,"sidebar"),new Rect(15,101,295,796));
            ctx.DrawImage(Material(scrolled?"AppsFlow":profile,"content"),new Rect(323,101,1352,796));
        }
        group.Freeze();return group;
    }
    void ActivateSettingsVisual()
    {
        var view=views[7];if(settingsVisualNav.Any(x=>x==null)||settingsVisualIcons.Any(x=>x==null))return;
        settingsVisualActive=true;settingsVisualTheme=theme;
        settingsPaint=new PreparedAppsLayer{Width=1690,Height=911};if(!SettingsVisualExact())RenderOptions.SetBitmapScalingMode(settingsPaint,BitmapScalingMode.HighQuality);
        settingsPaintInitial=MakeSettingsPaint(false);settingsPaintScrolled=MakeSettingsPaint(true);settingsPaint.Set(settingsPaintInitial);
        view.Children.Insert(0,settingsPaint);
        foreach(var s in settingsSnapshots)
        {
            if(s.Node is Border&&s.Node.Name.Length==0&&Math.Abs(s.X-300)<1&&Math.Abs(s.W-1359)<1)s.Node.Visibility=Visibility.Collapsed;
        }
        // The real controls are never baked. Navigation positions are reused from the validated native Apps profile.
        for(int i=0;i<8;i++)
        {
            var b=settingsVisualNav[i];var a=appsNav[i];
            SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);b.Padding=a.Padding;b.FontSize=a.FontSize;
            b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;
            b.Foreground=i==7?(theme==1?activeText:Brushes.White):theme==1?idleText:themeText;
            b.FontWeight=i==7?FontWeights.Bold:FontWeights.Normal;b.Visibility=Visibility.Visible;
            var image=settingsVisualIcons[i];var vector=appsIcons[i];
            SetRect(image,Canvas.GetLeft(vector),Canvas.GetTop(vector),vector.Width,vector.Height);
            image.Source=i==7?active[i]:normal[i];image.Visibility=Visibility.Visible;
        }
        var title=Get<TextBlock>(7,"V269PageTitle");SetRect(title,412.5,131.68,1250,36);title.FontSize=27.5;title.FontWeight=FontWeights.Bold;
        SetRect(Get<TextBlock>(7,"V269PageSubtitle"),412.5,167.05,1245,22);
        SetRect(Get<FrameworkElement>(7,"Heading7"),346.875,138.125,42.5,42.5);
        var brandTitle=Get<TextBlock>(7,"V269BrandTitle");brandTitle.Opacity=0;
        foreach(var id in new[]{"V269BrandSubtitle","V269HomeCopyright","V269HomeMinimize","V269HomeClose"})
        {
            var a=Get<FrameworkElement>(1,id);var b=Get<FrameworkElement>(7,id);SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);
            if(a is TextBlock at&&b is TextBlock bt){bt.FontSize=at.FontSize;bt.FontWeight=at.FontWeight;}
        }
        var canvas=new Canvas{Width=1313.75,Height=773};
        settingsScrollCanvas=canvas;
        settingsScroll=new SceneGuardScrollViewer{Width=1316.25,Height=674.75,Content=canvas,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,Background=Brushes.Transparent,BorderThickness=new Thickness(0)};
        SetRect(settingsScroll,341.25,203.75,1316.25,674.75);
        AutomationProperties.SetAutomationId(settingsScroll,"GFSettingsScroll");
        AutomationProperties.SetName(settingsScroll,"Configurações gerais");
        settingsScrollPanels=new[]{
            new Border{Width=1313.75,Height=523.75,CornerRadius=new CornerRadius(13),BorderThickness=new Thickness(1)},
            new Border{Width=1313.75,Height=240,CornerRadius=new CornerRadius(13),BorderThickness=new Thickness(1)}
        };
        for(int i=0;i<2;i++)
        {
            var panel=settingsScrollPanels[i];panel.SetResourceReference(Border.BackgroundProperty,"GF303438");panel.SetResourceReference(Border.BorderBrushProperty,"GF565C62");
            Canvas.SetTop(panel,i==0?0:532.5);canvas.Children.Add(panel);panel.Opacity=0;
        }
        foreach(var s in settingsSnapshots.Where(x=>IsSettingsScrollContent(x.Node.Name)).ToArray())
        {view.Children.Remove(s.Node);canvas.Children.Add(s.Node);}
        void Rect(string n,double x,double y,double w,double h)
        {var node=view.FindName(n) as FrameworkElement??settingsSnapshots.Select(s=>s.Node).Single(x=>x.Name==n);SetRect(node,x-341.25,y-203.75,w,h);}
        for(int i=0;i<6;i++)
        {
            double delta=i==5?.63:0;
            Rect("V269SettingTitle"+i,410,280+75*i+delta,i==5?827.6:i==4?1010.25:1146.25,20);
            Rect("V269SettingDescription"+i,410,301.25+75*i+delta,i==5?827.6:i==4?1010.25:1146.25,17.5);
            ((TextBlock)settingsSnapshots.Select(s=>s.Node).Single(x=>x.Name=="V269SettingDescription"+i)).FontSize=12.5;
            Rect("SettingsArt"+i,362.5,285+75*i+delta,28.75,28.75);
        }
        string[] switches={"V269Administrator","V269StartWindows","V269Notifications","V269MinimizeTray","V269Collect"};
        for(int i=0;i<switches.Length;i++)Rect(switches[i],i==4?1439:1575,283.125+75*i,58.75,32.5);
        Rect("V269PrivacyInfo",1507.75,580.625,126,37.5);
        Rect("V269GenerateDiagnostic",1256.35,656.25,174.59,37.5);
        Rect("V269History",1440.94,656.25,192.81,37.5);
        Rect("V269GeneralTab",399,218.75,85,36.25);Rect("V269MonitorTab",490,218.75,90,36.25);
        Rect("SettingsArt7",362.5,222.5,28.75,28.75);
        Rect("V269AppearanceTitle",399,751.25,1200,36.25);Rect("SettingsArt6",362.5,754.5,28.75,28.75);
        Rect("V269ThemeLabel",358.75,796.25,420,17.5);Rect("V269ThemeChoice",358.75,816.25,420.41,38.75);
        view.Children.Add(settingsScroll);
        settingsScroll.ScrollChanged+=(_,e)=>{
            if(!settingsVisualActive||settingsPaint==null)return;
            bool scrolled=settingsScroll.VerticalOffset>.01;
            settingsPaint.Set(scrolled?settingsPaintScrolled:settingsPaintInitial);
            foreach(var panel in settingsScrollPanels)panel.Opacity=scrolled?1:0;
        };
    }
    void RestoreSettingsVisual()
    {
        if(!settingsVisualActive)return;
        var view=views[7];
        if(settingsScroll!=null)view.Children.Remove(settingsScroll);
        if(settingsPaint!=null)view.Children.Remove(settingsPaint);
        foreach(var s in settingsSnapshots.OrderBy(x=>x.Index))
        {
            var e=s.Node;
            if(settingsScrollCanvas?.Children.Contains(e)==true)settingsScrollCanvas.Children.Remove(e);
            if(!view.Children.Contains(e))view.Children.Insert(Math.Min(s.Index,view.Children.Count),e);
            SetRect(e,s.X,s.Y,s.W,s.H);e.Opacity=s.Opacity;e.Visibility=s.Visibility;
            if(e is Control control){control.FontSize=s.FontSize;control.FontWeight=s.Weight;control.Padding=s.Padding;}
            if(e is TextBlock text){text.FontSize=s.FontSize;text.FontWeight=s.Weight;}
        }
        foreach(var node in settingsVisualNav.OfType<Button>())node.Visibility=Visibility.Collapsed;
        foreach(var node in settingsVisualIcons.OfType<Image>())node.Visibility=Visibility.Collapsed;
        settingsScroll=null;settingsScrollCanvas=null;settingsPaint=null;settingsPaintInitial=null;settingsPaintScrolled=null;settingsScrollPanels=[];
        settingsVisualActive=false;settingsVisualTheme=-1;
        if(preparedAppsRoot.Width!=1690)layouts[7].Arrange(true,preparedAppsRoot.Height);
    }

    readonly bool systemVisualRequested=false;
    bool systemVisualInitialized,systemVisualActive,systemVisualChanging;
    int systemVisualTheme=-1;
    readonly Button[] systemVisualNav=new Button[8];
    readonly Image[] systemVisualIcons=new Image[8];
    PreparedAppsLayer? systemPaint;
    TextBlock? systemHint,systemRestoreCaption;object? systemGaugePriorTemplate;
    readonly List<SystemVisualSnapshot> systemSnapshots=new();
    sealed record SystemVisualSnapshot(FrameworkElement Node,double X,double Y,double W,double H,double Opacity,Visibility Visibility,
        double FontSize,FontWeight Weight,Thickness Padding,Transform Transform,TextAlignment Alignment);
    void SetupSystemVisual()
    {
        if(!systemVisualRequested)return;
        foreach(var e in views[5].Children.OfType<FrameworkElement>())
        {
            var c=e as Control;var t=e as TextBlock;
            systemSnapshots.Add(new(e,Canvas.GetLeft(e),Canvas.GetTop(e),e.Width,e.Height,e.Opacity,e.Visibility,
                c?.FontSize??t?.FontSize??0,c?.FontWeight??t?.FontWeight??FontWeights.Normal,c?.Padding??new Thickness(),e.RenderTransform,t?.TextAlignment??TextAlignment.Left));
        }
        systemVisualInitialized=true;
        foreach(var b in systemVisualNav.OfType<Button>())b.Visibility=Visibility.Collapsed;
        foreach(var i in systemVisualIcons.OfType<Image>())i.Visibility=Visibility.Collapsed;
        RefreshSystemVisual();
    }
    bool SystemVisualGeometry()=>systemVisualInitialized&&appsPaintHost!=null&&preparedAppsRoot.Width==1690&&preparedAppsRoot.Height==911
        &&appsPaintHost.ActualWidth>0&&appsPaintHost.ActualHeight>0;
    void RefreshSystemVisual()
    {
        if(!systemVisualInitialized||systemVisualChanging)return;
        bool wanted=SystemVisualGeometry();
        if(wanted==systemVisualActive&&(!wanted||systemVisualTheme==theme))return;
        systemVisualChanging=true;
        try
        {
            if(systemVisualActive)RestoreSystemVisual();
            if(wanted)ActivateSystemVisual();
            if(current==5)SetLocalChrome(systemVisualActive);
        }
        finally{systemVisualChanging=false;}
    }
    void ActivateSystemVisual()
    {
        var v=views[5];
        if(systemVisualNav.Any(x=>x==null)||systemVisualIcons.Any(x=>x==null))return;
        systemVisualActive=true;systemVisualTheme=theme;
        systemPaint=new PreparedAppsLayer{Width=1690,Height=911};
        var dpi=VisualTreeHelper.GetDpi(appsPaintHost!);
        if(Math.Abs(appsPaintHost!.ActualWidth*dpi.DpiScaleX-1690)>.02)RenderOptions.SetBitmapScalingMode(systemPaint,BitmapScalingMode.HighQuality);
        systemPaint.Set(MakeSettingsPaint(false,"SystemFlow"));v.Children.Insert(0,systemPaint);
        foreach(var s in systemSnapshots)
            if(s.Node is Border&&s.Node.Name.Length==0&&(Math.Abs(s.X-300)<1||Math.Abs(s.X-1326)<1))s.Node.Visibility=Visibility.Collapsed;
        for(int i=0;i<8;i++)
        {
            var b=systemVisualNav[i];var a=appsNav[i];
            SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);b.Padding=a.Padding;b.FontSize=a.FontSize;
            b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;
            b.Foreground=i==5?(theme==1?activeText:Brushes.White):theme==1?idleText:themeText;
            b.FontWeight=i==5?FontWeights.Bold:FontWeights.Normal;b.Visibility=Visibility.Visible;
            var img=systemVisualIcons[i];var vec=appsIcons[i];
            SetRect(img,Canvas.GetLeft(vec),Canvas.GetTop(vec),vec.Width,vec.Height);
            img.Source=i==5?active[i]:normal[i];img.Visibility=Visibility.Visible;img.Opacity=0;
        }
        void Rect(string n,double x,double y,double w,double h,double font=0)
        {
            var e=Get<FrameworkElement>(5,n);SetRect(e,x,y,w,h);
            if(font>0){if(e is TextBlock t)t.FontSize=font;if(e is Control c)c.FontSize=font;}
        }
        void Bold(string n)=>Get<TextBlock>(5,n).FontWeight=FontWeights.Bold;
        Rect("V269PageTitle",412.5,131.68,1250,36,27.5);Bold("V269PageTitle");
        Rect("V269PageSubtitle",412.5,167.05,1245,22,15);Rect("Heading5",346.875,138.125,42.5,42.5);
        Get<TextBlock>(5,"V269BrandTitle").Opacity=0;
        foreach(var id in new[]{"V269BrandSubtitle","V269HomeCopyright","V269HomeMinimize","V269HomeClose"})
        {
            var a=Get<FrameworkElement>(1,id);var b=Get<FrameworkElement>(5,id);SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);
            if(a is TextBlock at&&b is TextBlock bt){bt.FontSize=at.FontSize;bt.FontWeight=at.FontWeight;}
        }
        Rect("Itemgfn0038",398.75,224,470,28,18.75);Bold("Itemgfn0038");
        Rect("Itemgfn0039",904.88,218.75,196.43,37.5,15);Rect("V269WindowsUpdateHistory",1110.06,218.75,114.94,37.5,15);
        systemHint=new TextBlock{Text="Consulta sob comando do usuário.",FontSize=13.75,IsHitTestVisible=false};
        systemHint.SetResourceReference(TextBlock.ForegroundProperty,"GFB9C6D2");SetRect(systemHint,358.75,276.25,866.25,18.75);v.Children.Add(systemHint);
        Rect("Itemgfn0041",358.75,312,866.25,33,13.75);
        Rect("Itemgfn0046",398.75,386.25,826,29,18.75);Bold("Itemgfn0046");
        string[] titles={"Itemgfn0049","Itemgfn0054","Itemgfn0059"},descs={"Itemgfn0050","Itemgfn0055","Itemgfn0060"},
            states={"Itemgfn0051","Itemgfn0056","Itemgfn0061"},buttons={"Itemgfn0052","Itemgfn0057","Itemgfn0062"};
        double[] xs={358.75,650.82,942.91};
        for(int i=0;i<3;i++)
        {
            double x=xs[i];Rect(titles[i],x+45,432.5,228,22,16.25);Bold(titles[i]);Rect(descs[i],x+8.75,461.25,264.5,20,13.75);
            Rect(states[i],x+8.75,492.5,175,23.75,11.75);Rect(buttons[i],x+185.5,485.875,85,32.5,13.75);
        }
        Rect("Itemgfn0064",386,537.5,94,28,15);Rect("V269Hibernation",484.3,535,58.75,32.5);Rect("Itemgfn0066",553.05,541.875,270,23,13.75);
        systemRestoreCaption=new TextBlock{Text="Restaurar plano anterior",FontSize=13.75,IsHitTestVisible=false};systemRestoreCaption.SetResourceReference(TextBlock.ForegroundProperty,"GFB9C6D2");SetRect(systemRestoreCaption,950.72,541.875,146.2,19);v.Children.Add(systemRestoreCaption);
        Rect("Itemgfn0067",1106.93,532.5,118.07,37.5,15);
        Rect("Itemgfn0069",398.75,607.5,620,29,18.75);Bold("Itemgfn0069");
        Rect("V269RamUsageCaption",358.75,642.5,520,20,15);Rect("RamUsage",900,642.5,325,20,15);Get<TextBlock>(5,"RamUsage").TextAlignment=TextAlignment.Right;Bold("RamUsage");
                Rect("RamGauge",358.75,672.5,866.25,10);
        // Keep the real ProgressBar and PART_Indicator. The decorative track is already
        // painted at its authored location; do not cover it with the legacy opaque track.
        var gauge=Get<ProgressBar>(5,"RamGauge");systemGaugePriorTemplate=gauge.ReadLocalValue(Control.TemplateProperty);
        var track=new FrameworkElementFactory(typeof(Grid),"PART_Track");track.SetValue(Panel.BackgroundProperty,Brushes.Transparent);
        var indicator=new FrameworkElementFactory(typeof(Border),"PART_Indicator");indicator.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left);
        indicator.SetValue(Border.CornerRadiusProperty,new CornerRadius(4));
        indicator.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Foreground"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        track.AppendChild(indicator);gauge.Template=new ControlTemplate(typeof(ProgressBar)){VisualTree=track};
        if(v.Children.OfType<Canvas>().FirstOrDefault(e=>AutomationProperties.GetAutomationId(e)=="MemoryHistory") is {} plot)
        {
            Canvas.SetLeft(plot,358.75);Canvas.SetTop(plot,687.5);
            plot.RenderTransform=new ScaleTransform(866.25/949,51.25/92);plot.Background=Brushes.Transparent;
        }
        Rect("RamFree",358.75,759.375,185,20,13.75);Rect("RamCache",550,759.375,180,20,13.75);
        Rect("GFRamRelieve",754,749,170,37.5,15);Rect("GFRamAuto",941,749,284,37.5,15);
        Rect("V269PanelTitle",1293.75,220,346.25,45,22.5);
        Rect("Itemgfn0091",1366.25,289.375,260,25,20);Bold("Itemgfn0091");
        Rect("Itemgfn0092",1366.25,320.625,270,20,14.6);
        Rect("V269AppDescriptionHeading",1293.75,396.25,346.25,24,16.25);
        Rect("Itemgfn0096",1293.75,427.5,346.25,47.97,15);
        Rect("Itemgfn0093",1293.75,489.22,100,20,15);Rect("Itemgfn0094",1440,489.22,200,20,15);Get<TextBlock>(5,"Itemgfn0094").TextAlignment=TextAlignment.Right;
        Rect("V269AppDetailNote",1293.75,545.47,346.25,87.23,15);
        foreach(var text in v.Children.OfType<TextBlock>())
        {
            if(text.Text=="Última atividade")SetRect(text,1293.75,675,346.25,24);
            if(text.Name.Length==0&&AutomationProperties.GetAutomationId(text)=="ContextResult5")SetRect(text,1293.75,705,346.25,100);
        }
    }
    void RestoreSystemVisual()
    {
        if(!systemVisualActive)return;
        var v=views[5];if(systemPaint!=null)v.Children.Remove(systemPaint);
        if(systemHint!=null)v.Children.Remove(systemHint);if(systemRestoreCaption!=null)v.Children.Remove(systemRestoreCaption);
        foreach(var s in systemSnapshots)
        {
            var e=s.Node;SetRect(e,s.X,s.Y,s.W,s.H);e.Opacity=s.Opacity;e.RenderTransform=s.Transform;
            if(e is Border&&e.Name.Length==0&&(Math.Abs(s.X-300)<1||Math.Abs(s.X-1326)<1))e.Visibility=s.Visibility;
            if(e is Control c){c.FontSize=s.FontSize;c.FontWeight=s.Weight;c.Padding=s.Padding;}
            if(e is TextBlock text){text.FontSize=s.FontSize;text.FontWeight=s.Weight;text.TextAlignment=s.Alignment;}
        }
        foreach(var b in systemVisualNav.OfType<Button>())b.Visibility=Visibility.Collapsed;
        foreach(var i in systemVisualIcons.OfType<Image>())i.Visibility=Visibility.Collapsed;
        if(v.Children.OfType<Canvas>().FirstOrDefault(e=>AutomationProperties.GetAutomationId(e)=="MemoryHistory") is {} plot)plot.SetResourceReference(Panel.BackgroundProperty,"GF202327");if(systemGaugePriorTemplate!=null){var gauge=Get<ProgressBar>(5,"RamGauge");if(systemGaugePriorTemplate==DependencyProperty.UnsetValue)gauge.ClearValue(Control.TemplateProperty);else gauge.SetValue(Control.TemplateProperty,systemGaugePriorTemplate);systemGaugePriorTemplate=null;}systemPaint=null;systemHint=null;systemRestoreCaption=null;systemVisualActive=false;systemVisualTheme=-1;
        if(preparedAppsRoot.Width!=1690)layouts[5].Arrange(true,preparedAppsRoot.Height);
    }

    readonly bool repairVisualRequested=false;
    bool repairVisualInitialized,repairVisualActive,repairVisualChanging;
    int repairVisualTheme=-1;
    readonly Button[] repairVisualNav=new Button[8];
    readonly Image[] repairVisualIcons=new Image[8];
    PreparedAppsLayer? repairPaint;
    Image? repairSelectedDecoration,repairDetailGlyph;
    EventHandler? repairSelectionListener;
    System.ComponentModel.DependencyPropertyDescriptor? repairSelectionDescriptor;
    readonly List<SystemVisualSnapshot> repairSnapshots=new();
    void SetupRepairVisual()
    {
        if(!repairVisualRequested)return;
        foreach(var e in views[4].Children.OfType<FrameworkElement>())
        {
            var c=e as Control;var t=e as TextBlock;
            repairSnapshots.Add(new(e,Canvas.GetLeft(e),Canvas.GetTop(e),e.Width,e.Height,e.Opacity,e.Visibility,
                c?.FontSize??t?.FontSize??0,c?.FontWeight??t?.FontWeight??FontWeights.Normal,c?.Padding??new Thickness(),e.RenderTransform,t?.TextAlignment??TextAlignment.Left));
        }
        repairVisualInitialized=true;
        foreach(var b in repairVisualNav.OfType<Button>())b.Visibility=Visibility.Collapsed;
        foreach(var i in repairVisualIcons.OfType<Image>())i.Visibility=Visibility.Collapsed;
        RefreshRepairVisual();
    }
    bool RepairVisualGeometry()=>repairVisualInitialized&&appsPaintHost!=null&&preparedAppsRoot.Width==1690&&preparedAppsRoot.Height==911
        &&appsPaintHost.ActualWidth>0&&appsPaintHost.ActualHeight>0;
    void RefreshRepairVisual()
    {
        if(!repairVisualInitialized||repairVisualChanging)return;
        bool wanted=RepairVisualGeometry();
        if(wanted==repairVisualActive&&(!wanted||repairVisualTheme==theme))return;
        repairVisualChanging=true;
        try
        {
            if(repairVisualActive)RestoreRepairVisual();
            if(wanted)ActivateRepairVisual();
            if(current==4)SetLocalChrome(repairVisualActive);
        }
        finally{repairVisualChanging=false;}
    }
    void ActivateRepairVisual()
    {
        var v=views[4];
        if(repairVisualNav.Any(x=>x==null)||repairVisualIcons.Any(x=>x==null))return;
        repairVisualActive=true;repairVisualTheme=theme;
        repairPaint=new PreparedAppsLayer{Width=1690,Height=911};
        var dpi=VisualTreeHelper.GetDpi(appsPaintHost!);
        if(Math.Abs(appsPaintHost!.ActualWidth*dpi.DpiScaleX-1690)>.02)RenderOptions.SetBitmapScalingMode(repairPaint,BitmapScalingMode.HighQuality);
        repairPaint.Set(MakeSettingsPaint(false,"RepairFlow"));v.Children.Insert(0,repairPaint);
        foreach(var s in repairSnapshots)
            if(s.Node is Border&&s.Node.Name.Length==0&&s.Y>=200)s.Node.Visibility=Visibility.Collapsed;
            else if(s.Node is Image&&s.Node.Name.StartsWith("CardIcon4_"))s.Node.Opacity=0;
        for(int i=0;i<8;i++)
        {
            var b=repairVisualNav[i];var a=appsNav[i];
            SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);b.Padding=a.Padding;b.FontSize=a.FontSize;
            b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;
            b.Foreground=i==4?(theme==1?activeText:Brushes.White):theme==1?idleText:themeText;
            b.FontWeight=i==4?FontWeights.Bold:FontWeights.Normal;b.Visibility=Visibility.Visible;
            var img=repairVisualIcons[i];var vec=appsIcons[i];
            SetRect(img,Canvas.GetLeft(vec),Canvas.GetTop(vec),vec.Width,vec.Height);
            img.Source=i==4?active[i]:normal[i];img.Visibility=Visibility.Visible;img.Opacity=0;
        }
        void Rect(string n,double x,double y,double w,double h,double font=0)
        {
            var e=Get<FrameworkElement>(4,n);SetRect(e,x,y,w,h);
            if(font>0){if(e is TextBlock t)t.FontSize=font;if(e is Control c)c.FontSize=font;}
        }
        void Bold(string n)=>Get<TextBlock>(4,n).FontWeight=FontWeights.Bold;
        Rect("V269PageTitle",412.5,131.68,1250,36,27.5);Bold("V269PageTitle");
        Rect("V269PageSubtitle",412.5,167.05,1245,22,15);Rect("Heading4",346.875,138.125,42.5,42.5);
        Get<TextBlock>(4,"V269BrandTitle").Opacity=0;
        foreach(var id in new[]{"V269BrandSubtitle","V269HomeCopyright","V269HomeMinimize","V269HomeClose"})
        {
            var a=Get<FrameworkElement>(1,id);var b=Get<FrameworkElement>(4,id);SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);
            if(a is TextBlock at&&b is TextBlock bt){bt.FontSize=at.FontSize;bt.FontWeight=at.FontWeight;}
        }
        Rect("Itemgfn0039",397.5,228.59,220.0,24,16.25);Bold("Itemgfn0039");Rect("V269RepairCommand0",508.11,292.5,109.39,37.5,15);
        Rect("Itemgfn0042",701.25,228.59,220.0,24,16.25);Bold("Itemgfn0042");Rect("V269RepairCommand1",814.96,292.5,106.29,37.5,15);
        Rect("Itemgfn0045",1005,228.59,220.0,24,16.25);Bold("Itemgfn0045");Rect("V269RepairCommand2",1116.89,292.5,108.11,37.5,15);
        Rect("Itemgfn0048",397.5,382.34,220.0,24,16.25);Bold("Itemgfn0048");Rect("V269RepairCommand3",511.21,446.25,106.29,37.5,15);
        Rect("Itemgfn0051",701.25,382.34,220.0,24,16.25);Bold("Itemgfn0051");Rect("V269RepairCommand4",813.14,446.25,108.11,37.5,15);
        Rect("Itemgfn0054",1005,382.34,220.0,24,16.25);Bold("Itemgfn0054");Rect("V269RepairCommand5",1116.89,446.25,108.11,37.5,15);
        Rect("Itemgfn0057",397.5,536.09,220.0,24,16.25);Bold("Itemgfn0057");Rect("V269RepairCommand6",509.39,600,108.11,37.5,15);
        Rect("Itemgfn0060",701.25,536.09,220.0,24,16.25);Bold("Itemgfn0060");Rect("V269RepairCommand7",813.14,600,108.11,37.5,15);
        Rect("Itemgfn0063",1005,536.09,220.0,24,16.25);Bold("Itemgfn0063");Rect("V269RepairCommand8",1116.89,600,108.11,37.5,15);
        Rect("Itemgfn0066",394.86,681.25,222.64,40.63,16.25);Bold("Itemgfn0066");Rect("V269RepairCommand9",499.43,753.75,118.07,37.5,15);
        Rect("Itemgfn0069",701.25,689.84,220.0,24,16.25);Bold("Itemgfn0069");Rect("V269RepairCommand10",835.33,753.75,85.92,37.5,15);
        Rect("Itemgfn0072",1003.89,681.25,221.11,40.63,16.25);Bold("Itemgfn0072");Rect("V269RepairCommand11",1137.11,753.75,87.89,37.5,15);

        foreach(var id in new[]{"Itemgfn0066","Itemgfn0072"})Get<TextBlock>(4,id).TextTrimming=TextTrimming.None;
        Rect("V269PanelTitle",1293.75,220,346.25,45,22.5);
        Rect("Itemgfn0086",1366.25,289.375,273,28,20);Bold("Itemgfn0086");
        Rect("Itemgfn0087",1366.25,320.625,273,20,14.6);
        Rect("V269AppDescriptionHeading",1293.75,396.25,346.25,24,16.25);
        Rect("Itemgfn0089",1293.75,427.5,346.25,60,15);
        Rect("Itemgfn0090",1293.75,489.22,100,20,15);Rect("Itemgfn0091",1400,489.22,240,38,15);Get<TextBlock>(4,"Itemgfn0091").TextAlignment=TextAlignment.Right;
        Rect("V269AppDetailNote",1293.75,545.47,346.25,110.47,15);
        var label=Get<TextBlock>(4,"Itemgfn0086");
        repairSelectedDecoration=new Image{IsHitTestVisible=false,Stretch=Stretch.Fill};
        repairDetailGlyph=new Image{IsHitTestVisible=false,Stretch=Stretch.Uniform};
        v.Children.Insert(1,repairSelectedDecoration);SetRect(repairDetailGlyph,1305,296,37.5,37.5);v.Children.Add(repairDetailGlyph);
        var boxes=new[]{new Rect(341,203,293,144),new Rect(645,203,293,144),new Rect(948,203,294,144),new Rect(341,357,293,143),new Rect(645,357,293,143),new Rect(948,357,294,143),new Rect(341,511,293,143),new Rect(645,511,293,143),new Rect(948,511,294,143),new Rect(341,665,293,143),new Rect(645,665,293,143),new Rect(948,665,294,143)};
        var glyphs=repairSnapshots.Where(x=>x.Node is Image im&&im.Name.StartsWith("CardIcon4_")).OrderBy(x=>x.Y).ThenBy(x=>x.X).Select(x=>(Image)x.Node).ToArray();
        var cards=new[]{"Integridade do Windows","Reparar Windows","Analisar rede","Reparar rede","Diagnosticar áudio","Diagnosticar impressora","Diagnosticar USB","Diagnosticar chipset","Diagnosticar tela azul","Restaurar configurações da rede","Criar ponto de restauração","Escolher ponto de restauração"};
        void Selection()
        {
            int k=label.Text=="Verificação do Windows"||label.Text=="Verificar Windows"?0:label.Text=="Rede"?2:Array.IndexOf(cards,label.Text);
            bool selected=k>=0&&k<boxes.Length&&k<glyphs.Length;
            repairSelectedDecoration.Visibility=repairDetailGlyph.Visibility=selected?Visibility.Visible:Visibility.Collapsed;
            if(!selected)return;
            var b=boxes[k];SetRect(repairSelectedDecoration,b.X,b.Y,b.Width,b.Height);
            var uri=new Uri($"pack://application:,,,/GerenciadorFinal;component/RepairFlow-selected-{theme}-{k}.png");
            using var stream=Application.GetResourceStream(uri)?.Stream??throw new InvalidOperationException("Repair selection resource");
            var bmp=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);bmp.Freeze();repairSelectedDecoration.Source=bmp;
            repairDetailGlyph.Source=glyphs[k].Source;
        }
        repairSelectionDescriptor=System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty,typeof(TextBlock));
        repairSelectionListener=(_,_)=>Selection();repairSelectionDescriptor.AddValueChanged(label,repairSelectionListener);Selection();
        foreach(var text in v.Children.OfType<TextBlock>())
        {
            if(text.Text=="Última atividade")SetRect(text,1293.75,675,346.25,24);
            if(text.Name.Length==0&&AutomationProperties.GetAutomationId(text)=="ContextResult4")SetRect(text,1293.75,705,346.25,100);
        }
    }
    void RestoreRepairVisual()
    {
        if(!repairVisualActive)return;
        var v=views[4];if(repairPaint!=null)v.Children.Remove(repairPaint);
        if(repairSelectionDescriptor!=null&&repairSelectionListener!=null)repairSelectionDescriptor.RemoveValueChanged(Get<TextBlock>(4,"Itemgfn0086"),repairSelectionListener);
        repairSelectionDescriptor=null;repairSelectionListener=null;
        if(repairSelectedDecoration!=null)v.Children.Remove(repairSelectedDecoration);if(repairDetailGlyph!=null)v.Children.Remove(repairDetailGlyph);
        repairSelectedDecoration=null;repairDetailGlyph=null;
        foreach(var id in new[]{"Itemgfn0066","Itemgfn0072"})Get<TextBlock>(4,id).TextTrimming=TextTrimming.CharacterEllipsis;
        foreach(var s in repairSnapshots)
        {
            var e=s.Node;SetRect(e,s.X,s.Y,s.W,s.H);e.Opacity=s.Opacity;e.RenderTransform=s.Transform;
            if(e is Border&&e.Name.Length==0&&s.Y>=200)e.Visibility=s.Visibility;
            if(e is Control c){c.FontSize=s.FontSize;c.FontWeight=s.Weight;c.Padding=s.Padding;}
            if(e is TextBlock text){text.FontSize=s.FontSize;text.FontWeight=s.Weight;text.TextAlignment=s.Alignment;}
        }
        foreach(var b in repairVisualNav.OfType<Button>())b.Visibility=Visibility.Collapsed;
        foreach(var i in repairVisualIcons.OfType<Image>())i.Visibility=Visibility.Collapsed;
        repairPaint=null;repairVisualActive=false;repairVisualTheme=-1;
        if(preparedAppsRoot.Width!=1690)layouts[4].Arrange(true,preparedAppsRoot.Height);
    }

    readonly bool cleanupVisualRequested=false;
    bool cleanupVisualInitialized,cleanupVisualActive,cleanupVisualChanging;
    int cleanupVisualTheme=-1;
    readonly Button[] cleanupVisualNav=new Button[8];
    readonly Image[] cleanupVisualIcons=new Image[8];
    PreparedAppsLayer? cleanupPaint;
    Image? cleanupSelectedDecoration,cleanupDetailGlyph;
    EventHandler? cleanupSelectionListener;
    System.ComponentModel.DependencyPropertyDescriptor? cleanupSelectionDescriptor;
    readonly List<SystemVisualSnapshot> cleanupSnapshots=new();
    void SetupCleanupVisual()
    {
        if(!cleanupVisualRequested)return;
        foreach(var e in views[3].Children.OfType<FrameworkElement>())
        {
            var c=e as Control;var t=e as TextBlock;
            cleanupSnapshots.Add(new(e,Canvas.GetLeft(e),Canvas.GetTop(e),e.Width,e.Height,e.Opacity,e.Visibility,
                c?.FontSize??t?.FontSize??0,c?.FontWeight??t?.FontWeight??FontWeights.Normal,c?.Padding??new Thickness(),e.RenderTransform,t?.TextAlignment??TextAlignment.Left));
        }
        cleanupVisualInitialized=true;
        foreach(var b in cleanupVisualNav.OfType<Button>())b.Visibility=Visibility.Collapsed;
        foreach(var i in cleanupVisualIcons.OfType<Image>())i.Visibility=Visibility.Collapsed;
        RefreshCleanupVisual();
    }
    bool CleanupVisualGeometry()=>cleanupVisualInitialized&&appsPaintHost!=null&&preparedAppsRoot.Width==1690&&preparedAppsRoot.Height==911
        &&appsPaintHost.ActualWidth>0&&appsPaintHost.ActualHeight>0;
    void RefreshCleanupVisual()
    {
        if(!cleanupVisualInitialized||cleanupVisualChanging)return;
        bool wanted=CleanupVisualGeometry();
        if(wanted==cleanupVisualActive&&(!wanted||cleanupVisualTheme==theme))return;
        cleanupVisualChanging=true;
        try
        {
            if(cleanupVisualActive)RestoreCleanupVisual();
            if(wanted)ActivateCleanupVisual();
            if(current==3)SetLocalChrome(cleanupVisualActive);
        }
        finally{cleanupVisualChanging=false;}
    }
    void ActivateCleanupVisual()
    {
        var v=views[3];
        if(cleanupVisualNav.Any(x=>x==null)||cleanupVisualIcons.Any(x=>x==null))return;
        cleanupVisualActive=true;cleanupVisualTheme=theme;
        cleanupPaint=new PreparedAppsLayer{Width=1690,Height=911};
        var dpi=VisualTreeHelper.GetDpi(appsPaintHost!);
        if(Math.Abs(appsPaintHost!.ActualWidth*dpi.DpiScaleX-1690)>.02)RenderOptions.SetBitmapScalingMode(cleanupPaint,BitmapScalingMode.HighQuality);
        cleanupPaint.Set(MakeSettingsPaint(false,"CleanupFlow"));v.Children.Insert(0,cleanupPaint);
        foreach(var s in cleanupSnapshots)
            if(s.Node is Border&&s.Node.Name.Length==0&&s.Y>=200)s.Node.Visibility=Visibility.Collapsed;
            else if(s.Node is Image&&s.Node.Name.StartsWith("CardIcon3_"))s.Node.Opacity=0;
        for(int i=0;i<8;i++)
        {
            var b=cleanupVisualNav[i];var a=appsNav[i];
            SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);b.Padding=a.Padding;b.FontSize=a.FontSize;
            b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;
            b.Foreground=i==3?(theme==1?activeText:Brushes.White):theme==1?idleText:themeText;
            b.FontWeight=i==3?FontWeights.Bold:FontWeights.Normal;b.Visibility=Visibility.Visible;
            var img=cleanupVisualIcons[i];var vec=appsIcons[i];
            SetRect(img,Canvas.GetLeft(vec),Canvas.GetTop(vec),vec.Width,vec.Height);
            img.Source=i==3?active[i]:normal[i];img.Visibility=Visibility.Visible;img.Opacity=0;
        }
        void Rect(string n,double x,double y,double w,double h,double font=0)
        {
            var e=Get<FrameworkElement>(3,n);SetRect(e,x,y,w,h);
            if(font>0){if(e is TextBlock t)t.FontSize=font;if(e is Control c)c.FontSize=font;}
        }
        void Bold(string n)=>Get<TextBlock>(3,n).FontWeight=FontWeights.Bold;
        Rect("V269PageTitle",412.5,131.68,1250,36,27.5);Bold("V269PageTitle");
        Rect("V269PageSubtitle",412.5,167.05,1245,22,15);Rect("Heading3",346.875,138.125,42.5,42.5);
        Get<TextBlock>(3,"V269BrandTitle").Opacity=0;
        foreach(var id in new[]{"V269BrandSubtitle","V269HomeCopyright","V269HomeMinimize","V269HomeClose"})
        {
            var a=Get<FrameworkElement>(1,id);var b=Get<FrameworkElement>(3,id);SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);
            if(a is TextBlock at&&b is TextBlock bt){bt.FontSize=at.FontSize;bt.FontWeight=at.FontWeight;}
        }
        Rect("Itemgfn0040",396.25,228.59,222.5,25,16.25);Bold("Itemgfn0040");Rect("V269CleanupCommand0",518.2,292.5,100.55,37.5,15);
        Rect("Itemgfn0043",701.25,228.59,222.5,25,16.25);Bold("Itemgfn0043");Rect("V269CleanupCommand1",823.2,292.5,100.55,37.5,15);
        Rect("Itemgfn0046",1006.25,228.59,222.5,25,16.25);Bold("Itemgfn0046");Rect("V269CleanupCommand2",1128.2,292.5,100.55,37.5,15);
        Rect("Itemgfn0049",396.25,382.34,222.5,25,16.25);Bold("Itemgfn0049");Rect("V269CleanupCommand3",518.2,446.25,100.55,37.5,15);
        Rect("Itemgfn0052",701.25,382.34,222.5,25,16.25);Bold("Itemgfn0052");Rect("V269CleanupCommand4",835.86,446.25,87.89,37.5,15);
        Rect("Itemgfn0055",1006.25,382.34,222.5,25,16.25);Bold("Itemgfn0055");Rect("V269CleanupCommand5",1128.2,446.25,100.55,37.5,15);

        Rect("V269DiskHeading",398.75,528.75,828.75,42.5,22.5);Bold("V269DiskHeading");
        Rect("Itemgfn0060",358.75,576.88,165.14,37.5,15);
        Rect("Itemgfn0061",535.14,576.88,203.46,37.5,15);
        Rect("Itemgfn0062",749.84,576.88,159.8,37.5,15);
        Rect("Itemgfn0064",358.75,648.75,500,25,15);Bold("Itemgfn0064");
        string[] labels={"Itemgfn0066","Itemgfn0068","Itemgfn0070","Itemgfn0072","Itemgfn0074"},values={"Itemgfn0067","Itemgfn0069","Itemgfn0071","Itemgfn0073","Itemgfn0075"};
        for(int i=0;i<5;i++)
        {
            double x=i%2==0?363.75:716.875,y=685+38.75*(i/2);
            Rect(labels[i],x,y,205,20,13.75);Rect(values[i],x+208,y,128,20,13.75);
            Get<TextBlock>(3,values[i]).TextAlignment=TextAlignment.Right;
        }
        Rect("Itemgfn0076",1070,758,155,35,12.5);
        Rect("Itemgfn0081",426.25,816.25,240,20,15);Bold("Itemgfn0081");
        Rect("Itemgfn0082",675,816.25,418,22,12.5);Get<TextBlock>(3,"Itemgfn0082").TextAlignment=TextAlignment.Right;
        // Per-volume actions are hosted by the disk list.
        if(v.Children.OfType<ScrollViewer>().FirstOrDefault(e=>AutomationProperties.GetAutomationId(e)=="DiskUsage") is {} disks)
            SetRect(disks,426.25,840,659,37);
        Rect("V269PanelTitle",1293.75,220,346.25,45,22.5);
        Rect("Itemgfn0097",1366.25,289.375,273,28,20);Bold("Itemgfn0097");
        Rect("Itemgfn0098",1366.25,320.625,273,20,14.6);
        Rect("Itemgfn0099",1293.75,382.5,120,20,15);Rect("Itemgfn0100",1450,382.5,190,20,15);Get<TextBlock>(3,"Itemgfn0100").TextAlignment=TextAlignment.Right;
        Rect("Itemgfn0101",1293.75,431.25,130,20,15);Rect("Itemgfn0102",1435,431.25,205,36,15);Get<TextBlock>(3,"Itemgfn0102").TextAlignment=TextAlignment.Right;
        Rect("V269AppDescriptionHeading",1293.75,493.75,346.25,24,16.25);
        Rect("Itemgfn0104",1293.75,525,346.25,60,15);
        Rect("V269AppDetailNote",1293.75,594.22,346.25,80,15);
        var label=Get<TextBlock>(3,"Itemgfn0097");
        cleanupSelectedDecoration=new Image{IsHitTestVisible=false,Stretch=Stretch.Fill};
        cleanupDetailGlyph=new Image{IsHitTestVisible=false,Stretch=Stretch.Uniform};
        v.Children.Insert(1,cleanupSelectedDecoration);SetRect(cleanupDetailGlyph,1305,296,37.5,37.5);v.Children.Add(cleanupDetailGlyph);
        var boxes=new[]{new Rect(341,203,294,144),new Rect(646,203,294,144),new Rect(951,203,294,144),new Rect(341,357,294,143),new Rect(646,357,294,143),new Rect(951,357,294,143)};
        var glyphs=cleanupSnapshots.Where(x=>x.Node is Image im&&im.Name.StartsWith("CardIcon3_")).OrderBy(x=>x.Y).ThenBy(x=>x.X).Select(x=>(Image)x.Node).ToArray();
        var cards=new[]{"Temporários do usuário","Temporários do Windows","Cache do Windows Update","Esvaziar Lixeira","Limpeza avançada","Cache de shaders DirectX"};
        void Selection()
        {
            int k=Array.IndexOf(cards,label.Text);
            bool selected=k>=0&&k<boxes.Length&&k<glyphs.Length;
            cleanupSelectedDecoration.Visibility=cleanupDetailGlyph.Visibility=selected?Visibility.Visible:Visibility.Collapsed;
            if(!selected)return;
            var b=boxes[k];SetRect(cleanupSelectedDecoration,b.X,b.Y,b.Width,b.Height);
            var uri=new Uri($"pack://application:,,,/GerenciadorFinal;component/CleanupFlow-selected-{theme}-{k}.png");
            using var stream=Application.GetResourceStream(uri)?.Stream??throw new InvalidOperationException("Cleanup selection resource");
            var bmp=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);bmp.Freeze();cleanupSelectedDecoration.Source=bmp;
            cleanupDetailGlyph.Source=glyphs[k].Source;
        }
        cleanupSelectionDescriptor=System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty,typeof(TextBlock));
        cleanupSelectionListener=(_,_)=>Selection();cleanupSelectionDescriptor.AddValueChanged(label,cleanupSelectionListener);Selection();
        foreach(var text in v.Children.OfType<TextBlock>())
        {
            if(text.Text=="Última atividade")SetRect(text,1293.75,675,346.25,24);
            if(text.Name.Length==0&&AutomationProperties.GetAutomationId(text)=="ContextResult3")SetRect(text,1293.75,705,346.25,100);
        }
    }
    void RestoreCleanupVisual()
    {
        if(!cleanupVisualActive)return;
        var v=views[3];if(cleanupPaint!=null)v.Children.Remove(cleanupPaint);
        if(cleanupSelectionDescriptor!=null&&cleanupSelectionListener!=null)cleanupSelectionDescriptor.RemoveValueChanged(Get<TextBlock>(3,"Itemgfn0097"),cleanupSelectionListener);
        cleanupSelectionDescriptor=null;cleanupSelectionListener=null;
        if(cleanupSelectedDecoration!=null)v.Children.Remove(cleanupSelectedDecoration);if(cleanupDetailGlyph!=null)v.Children.Remove(cleanupDetailGlyph);
        cleanupSelectedDecoration=null;cleanupDetailGlyph=null;
        foreach(var s in cleanupSnapshots)
        {
            var e=s.Node;SetRect(e,s.X,s.Y,s.W,s.H);e.Opacity=s.Opacity;e.RenderTransform=s.Transform;
            if(e is Border&&e.Name.Length==0&&s.Y>=200)e.Visibility=s.Visibility;
            if(e is Control c){c.FontSize=s.FontSize;c.FontWeight=s.Weight;c.Padding=s.Padding;}
            if(e is TextBlock text){text.FontSize=s.FontSize;text.FontWeight=s.Weight;text.TextAlignment=s.Alignment;}
        }
        foreach(var b in cleanupVisualNav.OfType<Button>())b.Visibility=Visibility.Collapsed;
        foreach(var i in cleanupVisualIcons.OfType<Image>())i.Visibility=Visibility.Collapsed;
        cleanupPaint=null;cleanupVisualActive=false;cleanupVisualTheme=-1;
        if(preparedAppsRoot.Width!=1690)layouts[3].Arrange(true,preparedAppsRoot.Height);
    }


    readonly bool driversVisualRequested=false;
    bool driversVisualInitialized,driversVisualActive,driversVisualChanging;
    int driversVisualTheme=-1;
    readonly Button[] driversVisualNav=new Button[8];
    readonly Image[] driversVisualIcons=new Image[8];
    PreparedAppsLayer? driversPaint;
    DataTemplate? driverOriginalItemTemplate;Style? driverOriginalItemStyle;ControlTemplate? driverOriginalListTemplate;
    object? driverOriginalBackground,driverOriginalBorder;
    Style? driverSearchStyle,driverSortStyle;object? driverSearchHint;
    Border? driverDetailsOld;SceneGuardScrollViewer? driverDetailsNew;


    readonly List<SystemVisualSnapshot> driversSnapshots=new();
    void SetupDriversVisual()
    {
        if(!driversVisualRequested)return;
        foreach(var e in views[2].Children.OfType<FrameworkElement>())
        {
            var c=e as Control;var t=e as TextBlock;
            driversSnapshots.Add(new(e,Canvas.GetLeft(e),Canvas.GetTop(e),e.Width,e.Height,e.Opacity,e.Visibility,
                c?.FontSize??t?.FontSize??0,c?.FontWeight??t?.FontWeight??FontWeights.Normal,c?.Padding??new Thickness(),e.RenderTransform,t?.TextAlignment??TextAlignment.Left));
        }
        driversVisualInitialized=true;
        foreach(var b in driversVisualNav.OfType<Button>())b.Visibility=Visibility.Collapsed;
        foreach(var i in driversVisualIcons.OfType<Image>())i.Visibility=Visibility.Collapsed;
        RefreshDriversVisual();
    }
    bool DriversVisualGeometry()=>driversVisualInitialized&&appsPaintHost!=null&&preparedAppsRoot.Width==1690&&preparedAppsRoot.Height==911
        &&appsPaintHost.ActualWidth>0&&appsPaintHost.ActualHeight>0;
    void RefreshDriversVisual()
    {
        if(!driversVisualInitialized||driversVisualChanging)return;
        bool wanted=DriversVisualGeometry();
        if(wanted==driversVisualActive&&(!wanted||driversVisualTheme==theme))return;
        driversVisualChanging=true;
        try
        {
            if(driversVisualActive)RestoreDriversVisual();
            if(wanted)ActivateDriversVisual();
            if(current==2)SetLocalChrome(driversVisualActive);
        }
        finally{driversVisualChanging=false;}
    }
    void ActivateDriversVisual()
    {
        var v=views[2];
        if(driversVisualNav.Any(x=>x==null)||driversVisualIcons.Any(x=>x==null))return;
        driversVisualActive=true;driversVisualTheme=theme;
        driversPaint=new PreparedAppsLayer{Width=1690,Height=911};
        var dpi=VisualTreeHelper.GetDpi(appsPaintHost!);
        if(Math.Abs(appsPaintHost!.ActualWidth*dpi.DpiScaleX-1690)>.02)RenderOptions.SetBitmapScalingMode(driversPaint,BitmapScalingMode.HighQuality);
        driversPaint.Set(MakeSettingsPaint(false,"DriversFlow"));v.Children.Insert(0,driversPaint);
        foreach(var s in driversSnapshots)
            if(s.Node is Border&&s.Node.Name.Length==0&&s.Y>=200&&AutomationProperties.GetAutomationId(s.Node)!="InventoryDetails")s.Node.Visibility=Visibility.Collapsed;
        for(int i=0;i<8;i++)
        {
            var b=driversVisualNav[i];var a=appsNav[i];
            SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);b.Padding=a.Padding;b.FontSize=a.FontSize;
            b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;
            b.Foreground=i==2?(theme==1?activeText:Brushes.White):theme==1?idleText:themeText;
            b.FontWeight=i==2?FontWeights.Bold:FontWeights.Normal;b.Visibility=Visibility.Visible;
            var img=driversVisualIcons[i];var vec=appsIcons[i];
            SetRect(img,Canvas.GetLeft(vec),Canvas.GetTop(vec),vec.Width,vec.Height);
            img.Source=i==2?active[i]:normal[i];img.Visibility=Visibility.Visible;img.Opacity=0;
        }
        void Rect(string n,double x,double y,double w,double h,double font=0)
        {
            var e=Get<FrameworkElement>(2,n);SetRect(e,x,y,w,h);
            if(font>0){if(e is TextBlock t)t.FontSize=font;if(e is Control c)c.FontSize=font;}
        }
        void Bold(string n)=>Get<TextBlock>(2,n).FontWeight=FontWeights.Bold;
        Rect("V269PageTitle",412.5,131.68,1250,36,27.5);Bold("V269PageTitle");
        Rect("V269PageSubtitle",412.5,167.05,1245,22,15);Rect("Heading2",346.875,138.125,42.5,42.5);
        Get<TextBlock>(2,"V269BrandTitle").Opacity=0;
        foreach(var id in new[]{"V269BrandSubtitle","V269HomeCopyright","V269HomeMinimize","V269HomeClose"})
        {
            var a=Get<FrameworkElement>(1,id);var b=Get<FrameworkElement>(2,id);SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);
            if(a is TextBlock at&&b is TextBlock bt){bt.FontSize=at.FontSize;bt.FontWeight=at.FontWeight;}
        }

        Rect("V269PanelTitle",1293.75,220,346.25,45,22.5);
        Rect("Itemgfn0035",341.25,207.5,128.65,47.5,17.5);
        Rect("Itemgfn0037",481.15,205,530.1,52.5,17.5);
        Rect("V269DriversSort",1022.5,205,222.5,52.5,17.5);
        var verify=Get<Button>(2,"Itemgfn0035");verify.Background=Brushes.Transparent;verify.BorderBrush=Brushes.Transparent;
        var search=Get<TextBox>(2,"Itemgfn0037");driverSearchStyle=search.Style;driverSearchHint=search.ToolTip;search.Style=(Style)FindResource("GFAppsNativeSearch");search.Background=Brushes.Transparent;search.BorderBrush=Brushes.Transparent;search.ToolTip="Pesquisar driver ou dispositivo...";
        var sort=Get<ComboBox>(2,"V269DriversSort");driverSortStyle=sort.Style;sort.Style=(Style)FindResource("GFDriversNativeSort");sort.Background=Brushes.Transparent;sort.BorderBrush=Brushes.Transparent;
        var headings=v.Children.OfType<TextBlock>().Where(z=>z.Name.Length==0&&new[]{"Dispositivo / Driver","Versão atual","Versão disponível","Ações"}.Contains(z.Text)).OrderBy(z=>Canvas.GetLeft(z)).ToArray();
        double[] xs={353.75,781.13,966.95,1152.79},ws={416.13,174.57,174.59,90.94};
        for(int i=0;i<headings.Length&&i<4;i++){SetRect(headings[i],xs[i],287,ws[i],28);headings[i].FontSize=15;headings[i].FontWeight=FontWeights.Bold;}
        var list=Get<ListBox>(2,"LocalInventory");
        driverOriginalItemTemplate=list.ItemTemplate;driverOriginalItemStyle=list.ItemContainerStyle;driverOriginalListTemplate=list.Template;
        driverOriginalBackground=list.ReadLocalValue(Control.BackgroundProperty);driverOriginalBorder=list.ReadLocalValue(Control.BorderThicknessProperty);
        SetRect(list,342.5,325,901.25,552.25);list.Background=Brushes.Transparent;list.BorderThickness=new Thickness(0);
        list.ItemTemplate=(DataTemplate)FindResource("GFDriversVisualRow");list.ItemContainerStyle=(Style)FindResource("GFDriversVisualItemStyle");list.Template=(ControlTemplate)FindResource("GFAppsListTemplate");
        // Same canonical selected gradient as the approved Apps scene; use the independent authored horizontal paint, not a screenshot of inventory.
        var uri=new Uri($"pack://application:,,,/GerenciadorFinal;component/DriversFlow-selected-{theme}.png");
        using(var stream=Application.GetResourceStream(uri)!.Stream)
        {
            var bitmap=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);bitmap.Freeze();
            var selected=new ImageBrush(bitmap){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(-.5,2,903,8),TileMode=TileMode.Tile,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,Stretch=Stretch.Fill};
            RenderOptions.SetBitmapScalingMode(selected,BitmapScalingMode.NearestNeighbor);
            selected.Freeze();list.Resources["GFDriversSelectedPrepared"]=selected;
        }
        GfLayoutRegion.SetPreparedSelection(list,true);
        if(v.Children.OfType<Border>().FirstOrDefault(z=>AutomationProperties.GetAutomationId(z)=="InventoryDetails") is {} pane)
        {
            driverDetailsOld=pane;pane.Visibility=Visibility.Collapsed;
            var detail=new StackPanel();
            var identity=new DockPanel{Margin=new Thickness(0,5,0,15),MinHeight=68};
            var badge=new ContentControl{ContentTemplate=(DataTemplate)FindResource("DriverBadge"),Focusable=false};
            badge.SetBinding(ContentControl.ContentProperty,new System.Windows.Data.Binding("SelectedItem"){Source=list});
            var box=new Viewbox{Width=60,Height=60,Child=badge,Margin=new Thickness(0,0,12.5,0),VerticalAlignment=VerticalAlignment.Top};DockPanel.SetDock(box,Dock.Left);identity.Children.Add(box);
            TextBlock Field(string binding,double font,bool strong,string resource)
            {
                var text=new TextBlock{FontSize=font,FontWeight=strong?FontWeights.Bold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap};
                text.SetResourceReference(TextBlock.ForegroundProperty,resource);
                text.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("SelectedItem."+binding){Source=list,TargetNullValue="N/D",FallbackValue="N/D"});return text;
            }
            var id=new StackPanel{Margin=new Thickness(0,4.375,0,0)};id.Children.Add(Field("Name",20,true,"GFInventoryDetailValue"));var publisher=Field("Publisher",14.6,false,"GFInventoryDetailLabel");publisher.Margin=new Thickness(0,6.25,0,0);id.Children.Add(publisher);identity.Children.Add(id);detail.Children.Add(identity);
            void Line(string label,string binding)
            {
                var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.35,GridUnitType.Star)});
                var caption=new TextBlock{Text=label,FontSize=15,TextWrapping=TextWrapping.Wrap};caption.SetResourceReference(TextBlock.ForegroundProperty,"GFInventoryDetailLabel");row.Children.Add(caption);
                var value=Field(binding,15,true,"GFInventoryDetailValue");value.TextAlignment=TextAlignment.Right;Grid.SetColumn(value,1);row.Children.Add(value);
                var edge=new Border{Child=row,MinHeight=48.75,Padding=new Thickness(0,13.75,0,10),BorderThickness=new Thickness(0,0,0,1)};edge.SetResourceReference(Border.BorderBrushProperty,"GFInventorySeparator");detail.Children.Add(edge);
            }
            Line("Categoria","Category");Line("Fabricante","Publisher");Line("Assinatura","DriverSignature");Line("Barramento","DriverBus");Line("Versão instalada","Version");Line("Oferta","AvailableVersion");
            var caution=new TextBlock{Text="Drivers críticos permanecem bloqueados para atualização ou remoção. As operações disponíveis exigem revisão e confirmação.",FontSize=15,TextWrapping=TextWrapping.Wrap,LineHeight=23.25};caution.SetResourceReference(TextBlock.ForegroundProperty,"GFInventoryDetailLabel");
            var note=new Border{Child=caution,Margin=new Thickness(0,21.25,0,0),Padding=new Thickness(13.75,8.75,0,8.75),BorderThickness=new Thickness(2.5,0,0,0)};note.SetResourceReference(Border.BorderBrushProperty,"GFAppsNoteEdge");detail.Children.Add(note);
            var metadata=Field("DriverMetadata",14,false,"GFInventoryDetailLabel");metadata.Margin=new Thickness(0,12.5,0,0);detail.Children.Add(metadata);
            driverDetailsNew=new SceneGuardScrollViewer{Content=detail,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Template=(ControlTemplate)FindResource("GFAppsScrollFrame")};
            AutomationProperties.SetAutomationId(driverDetailsNew,"DriverDetailsNative");SetRect(driverDetailsNew,1293.75,280,346.25,582);v.Children.Add(driverDetailsNew);
        }
    }
    void RestoreDriversVisual()
    {
        if(!driversVisualActive)return;
        var v=views[2];if(driversPaint!=null)v.Children.Remove(driversPaint);
        if(driverDetailsNew!=null)v.Children.Remove(driverDetailsNew);driverDetailsNew=null;
        if(driverDetailsOld!=null)driverDetailsOld.Visibility=Visibility.Visible;driverDetailsOld=null;
        var list=Get<ListBox>(2,"LocalInventory");GfLayoutRegion.SetPreparedSelection(list,false);list.Resources.Remove("GFDriversSelectedPrepared");list.ItemTemplate=driverOriginalItemTemplate??(DataTemplate)FindResource("InventoryRow");list.ItemContainerStyle=driverOriginalItemStyle;list.Template=driverOriginalListTemplate;
        var verify=Get<Button>(2,"Itemgfn0035");verify.ClearValue(Control.BackgroundProperty);verify.ClearValue(Control.BorderBrushProperty);
        var search=Get<TextBox>(2,"Itemgfn0037");search.Style=driverSearchStyle;search.ToolTip=driverSearchHint;search.SetResourceReference(Control.BackgroundProperty,"GF363C42");search.SetResourceReference(Control.BorderBrushProperty,"GF59626A");
        var sort=Get<ComboBox>(2,"V269DriversSort");sort.Style=driverSortStyle;sort.SetResourceReference(Control.BackgroundProperty,"GF363C42");sort.SetResourceReference(Control.BorderBrushProperty,"GF59626A");
        list.SetResourceReference(Control.BackgroundProperty,"GF24272B");
        if(driverOriginalBorder==DependencyProperty.UnsetValue)list.ClearValue(Control.BorderThicknessProperty);else list.SetValue(Control.BorderThicknessProperty,driverOriginalBorder);
        foreach(var s in driversSnapshots)
        {
            var e=s.Node;SetRect(e,s.X,s.Y,s.W,s.H);e.Opacity=s.Opacity;e.RenderTransform=s.Transform;
            if(e is Border&&e.Name.Length==0&&s.Y>=200&&AutomationProperties.GetAutomationId(e)!="InventoryDetails")e.Visibility=s.Visibility;
            if(e is Control c){c.FontSize=s.FontSize;c.FontWeight=s.Weight;c.Padding=s.Padding;}
            if(e is TextBlock text){text.FontSize=s.FontSize;text.FontWeight=s.Weight;text.TextAlignment=s.Alignment;}
        }
        foreach(var b in driversVisualNav.OfType<Button>())b.Visibility=Visibility.Collapsed;
        foreach(var i in driversVisualIcons.OfType<Image>())i.Visibility=Visibility.Collapsed;
        driversPaint=null;driversVisualActive=false;driversVisualTheme=-1;
        if(preparedAppsRoot.Width!=1690)layouts[2].Arrange(true,preparedAppsRoot.Height);
    }

    readonly bool startupVisualRequested=false;
    bool startupVisualInitialized,startupVisualActive,startupVisualChanging;
    int startupVisualTheme=-1;
    readonly Button[] startupVisualNav=new Button[8];
    readonly Image[] startupVisualIcons=new Image[8];
    PreparedAppsLayer? startupPaint;
    readonly List<FrameworkElement> startupDetailNodes=new();
    readonly Dictionary<int,ImageBrush> startupCardPaint=new();
    readonly Dictionary<int,ImageBrush> startupSelectedPaint=new();

    readonly List<SystemVisualSnapshot> startupSnapshots=new();
    void SetupStartupVisual()
    {
        if(!startupVisualRequested)return;
        foreach(var e in views[6].Children.OfType<FrameworkElement>())
        {
            var c=e as Control;var t=e as TextBlock;
            startupSnapshots.Add(new(e,Canvas.GetLeft(e),Canvas.GetTop(e),e.Width,e.Height,e.Opacity,e.Visibility,
                c?.FontSize??t?.FontSize??0,c?.FontWeight??t?.FontWeight??FontWeights.Normal,c?.Padding??new Thickness(),e.RenderTransform,t?.TextAlignment??TextAlignment.Left));
        }
        startupVisualInitialized=true;
        foreach(var b in startupVisualNav.OfType<Button>())b.Visibility=Visibility.Collapsed;
        foreach(var i in startupVisualIcons.OfType<Image>())i.Visibility=Visibility.Collapsed;
        RefreshStartupVisual();
    }
    bool StartupVisualGeometry()=>startupVisualInitialized&&appsPaintHost!=null&&preparedAppsRoot.Width==1690&&preparedAppsRoot.Height==911
        &&appsPaintHost.ActualWidth>0&&appsPaintHost.ActualHeight>0;
    void RefreshStartupVisual()
    {
        if(!startupVisualInitialized||startupVisualChanging)return;
        bool wanted=StartupVisualGeometry();
        if(wanted==startupVisualActive&&(!wanted||startupVisualTheme==theme))return;
        startupVisualChanging=true;
        try
        {
            if(startupVisualActive)RestoreStartupVisual();
            if(wanted)ActivateStartupVisual();
            if(current==6)SetLocalChrome(startupVisualActive);
        }
        finally{startupVisualChanging=false;}
    }
    void ActivateStartupVisual()
    {
        var v=views[6];
        if(startupVisualNav.Any(x=>x==null)||startupVisualIcons.Any(x=>x==null))return;
        startupVisualActive=true;startupVisualTheme=theme;
        startupPaint=new PreparedAppsLayer{Width=1690,Height=911};
        var dpi=VisualTreeHelper.GetDpi(appsPaintHost!);
        if(Math.Abs(appsPaintHost!.ActualWidth*dpi.DpiScaleX-1690)>.02)RenderOptions.SetBitmapScalingMode(startupPaint,BitmapScalingMode.HighQuality);
        startupPaint.Set(MakeSettingsPaint(false,"StartupFlow"));v.Children.Insert(0,startupPaint);
        foreach(var s in startupSnapshots)
            if(s.Node is Border&&s.Node.Name.Length==0&&s.Y>=200)s.Node.Visibility=Visibility.Collapsed;
        for(int i=0;i<8;i++)
        {
            var b=startupVisualNav[i];var a=appsNav[i];
            SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);b.Padding=a.Padding;b.FontSize=a.FontSize;
            b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;
            b.Foreground=i==6?(theme==1?activeText:Brushes.White):theme==1?idleText:themeText;
            b.FontWeight=i==6?FontWeights.Bold:FontWeights.Normal;b.Visibility=Visibility.Visible;
            var img=startupVisualIcons[i];var vec=appsIcons[i];
            SetRect(img,Canvas.GetLeft(vec),Canvas.GetTop(vec),vec.Width,vec.Height);
            img.Source=i==6?active[i]:normal[i];img.Visibility=Visibility.Visible;img.Opacity=0;
        }
        void Rect(string n,double x,double y,double w,double h,double font=0)
        {
            var e=Get<FrameworkElement>(6,n);SetRect(e,x,y,w,h);
            if(font>0){if(e is TextBlock t)t.FontSize=font;if(e is Control c)c.FontSize=font;}
        }
        void Bold(string n)=>Get<TextBlock>(6,n).FontWeight=FontWeights.Bold;
        Rect("V269PageTitle",412.5,131.68,1250,36,27.5);Bold("V269PageTitle");
        Rect("V269PageSubtitle",412.5,167.05,1245,22,15);Rect("Heading6",346.875,138.125,42.5,42.5);
        Get<TextBlock>(6,"V269BrandTitle").Opacity=0;
        foreach(var id in new[]{"V269BrandSubtitle","V269HomeCopyright","V269HomeMinimize","V269HomeClose"})
        {
            var a=Get<FrameworkElement>(1,id);var b=Get<FrameworkElement>(6,id);SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);
            if(a is TextBlock at&&b is TextBlock bt){bt.FontSize=at.FontSize;bt.FontWeight=at.FontWeight;}
        }

        foreach(var text in v.Children.OfType<TextBlock>().Where(x=>x.Name.Length==0&&x.Text=="Detalhes da entrada")){SetRect(text,1293.75,220,346.25,45);text.FontSize=22.5;text.FontWeight=FontWeights.Bold;}
        foreach(var id in new[]{"StartupSelected","StartupOrigin","StartupRange"})Get<FrameworkElement>(6,id).Opacity=0;
        foreach(var text in v.Children.OfType<TextBlock>().Where(x=>AutomationProperties.GetAutomationId(x)=="StartupAccess"))text.Opacity=0;
        ApplyStartupCardLayout();
    }
    void UpdateStartupDetails(GfNativeData.Row row)
    {
        if(!startupVisualActive)return;
        var v=views[6];foreach(var e in startupDetailNodes)v.Children.Remove(e);startupDetailNodes.Clear();
        void Label(string text,double x,double y,double w,double h,double size,bool bold=false,bool right=false)
        {
            var e=new TextBlock{Text=text,FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,TextAlignment=right?TextAlignment.Right:TextAlignment.Left,IsHitTestVisible=false};e.SetResourceReference(TextBlock.ForegroundProperty,bold?"GFInventoryDetailValue":"GFInventoryDetailLabel");SetRect(e,x,y,w,h);v.Children.Add(e);startupDetailNodes.Add(e);
        }
        Label("⏻",1307,298,35,35,25,true);Label(row.Name,1366.25,289,273,54,20,true);Label(row.Publisher,1366.25,346,273,25,14.6);
        string[] labels={"Origem","Escopo","Tipo","Situação"},values={row.Publisher,row.Category,string.IsNullOrWhiteSpace(row.InventoryStatus)?row.Publisher:row.InventoryStatus,row.Installation};
        for(int i=0;i<4;i++){Label(labels[i],1293.75,398.75+48.75*i,105,25,15);Label(values[i],1405,398.75+48.75*i,235,30,15,true,true);}
        Label("Local da entrada",1293.75,607,346.25,25,16.25,true);Label(row.StartupPath,1293.75,637.5,346.25,50,14);
        Label(row.Details,1308,692.5,331,87,15);
        ApplyStartupSelection();
    }
    ImageBrush StartupTile(int index,bool active)
    {
        var cache=active?startupSelectedPaint:startupCardPaint;int k=index%12;if(cache.TryGetValue(k,out var b))return b;
        var uri=new Uri($"pack://application:,,,/GerenciadorFinal;component/StartupFlow-{(active?"selected":"card")}-{theme}-{k}.png");
        using var stream=Application.GetResourceStream(uri)!.Stream;var bitmap=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);bitmap.Freeze();
        b=new ImageBrush(bitmap){Stretch=Stretch.Fill};RenderOptions.SetBitmapScalingMode(b,BitmapScalingMode.NearestNeighbor);b.Freeze();cache[k]=b;return b;
    }
    void ApplyStartupSelection()
    {
        if(!startupVisualActive)return;
        var scroll=views[6].Children.OfType<ScrollViewer>().FirstOrDefault(x=>AutomationProperties.GetAutomationId(x)=="StartupScroll");
        if(scroll?.Content is not Canvas canvas)return;
        var faces=canvas.Children.OfType<Border>().ToArray();
        for(int i=0;i<faces.Length;i++)faces[i].Background=StartupTile(i,ReferenceEquals(faces[i].DataContext,canvas.Tag));
    }
    void ApplyStartupCardLayout()
    {
        if(!startupVisualActive)return;
        var scroll=views[6].Children.OfType<ScrollViewer>().FirstOrDefault(x=>AutomationProperties.GetAutomationId(x)=="StartupScroll");
        if(scroll?.Content is not Canvas canvas)return;
        SetRect(scroll,341,203,904,675);scroll.Template=(ControlTemplate)FindResource("GFAppsScrollFrame");canvas.Width=904;
        canvas.HorizontalAlignment=HorizontalAlignment.Left;canvas.VerticalAlignment=VerticalAlignment.Top;scroll.HorizontalContentAlignment=HorizontalAlignment.Left;scroll.VerticalContentAlignment=VerticalAlignment.Top;
        int count=canvas.Children.Count/5;double y=0;
        for(int row=0;row<(count+2)/3;row++)
        {
            var entries=Enumerable.Range(3*row,Math.Min(3,count-row*3)).Select(i=>((Border)canvas.Children[5*i]).DataContext as GfNativeData.Row).ToArray();
            double h=entries.Any(x=>x?.Name.Length>30)?149.86:entries.Any(x=>x?.CanReview==true)?146.74:142.5;
            for(int col=0;col<entries.Length;col++)
            {
                int i=row*3+col;double x=303.75*col;var face=(Border)canvas.Children[5*i];var icon=(TextBlock)canvas.Children[5*i+1];var title=(TextBlock)canvas.Children[5*i+2];var scope=(TextBlock)canvas.Children[5*i+3];var button=(Button)canvas.Children[5*i+4];var entry=entries[col]!;
                double px=Math.Floor(341.25+x)-341,py=Math.Floor(203.75+y)-203,pw=Math.Ceiling(341.25+x+292.5)-341-px,ph=Math.Ceiling(203.75+y+h)-203-py;
                SetRect(face,px,py,pw,ph);face.CornerRadius=new CornerRadius(0);face.BorderThickness=new Thickness(0);face.Background=StartupTile(i,ReferenceEquals(canvas.Tag,entry));
                SetRect(icon,x+16.25,y+17,35,35);icon.Text=entry.Name.Contains("Gerenciador",StringComparison.OrdinalIgnoreCase)?"▦":entry.Publisher=="Windows"?"▱":"▤";icon.FontSize=24;
                icon.Foreground=new SolidColorBrush((Color)ColorConverter.ConvertFromString(theme==2?"#7461B4":"#B6A0E9"));
                SetRect(title,x+55,y+15,222,48);title.FontSize=16.25;title.FontWeight=FontWeights.Bold;title.TextTrimming=TextTrimming.None;
                SetRect(scope,x+16.25,y+63.75,260,22);scope.FontSize=14.6;scope.Text=entry.Category;
                bool editable=GfNativeData.StartupActionAvailable(entry),enabled=entry.Installation=="Habilitado";double bw=editable?(enabled?223.55:200.35):137.13,bh=editable?37.5:31.25;
                SetRect(button,x+292.5-16.25-bw,y+h-16.25-bh,bw,bh);button.FontSize=editable?15:13.75;
                button.Content=editable?(enabled?"Desativar na inicialização":"Ativar na inicialização"):"Somente leitura";
                button.Template=(ControlTemplate)FindResource(editable?"GFStartupActionTemplate":"GFStartupBadgeTemplate");
                string[][] palette=editable?new[]{new[]{"#102638","#416783","#C5D6E1"},new[]{"#3A3F45","#68717A","#D1D6DB"},new[]{"#D8EAF7","#89ABC3","#173D59"}}:new[]{new[]{"#112A3E","#32516A","#9DB8C9"},new[]{"#3B4045","#6D747C","#E9EDF1"},new[]{"#D8E9F5","#B7D1E2","#17374C"}};
                var pp=palette[theme];button.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(pp[0]));button.BorderBrush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(pp[1]));button.Foreground=new SolidColorBrush((Color)ColorConverter.ConvertFromString(pp[2]));
                button.ToolTip=editable?"Revisar alteração; confirmação obrigatória":"Somente leitura — ver detalhes";
                GfNativeData.ProjectStartupCard(entry,icon,button,false);
            }
            y+=h+11.25;
        }
        canvas.Height=Math.Max(675,Math.Ceiling(y-11.25));
        if(canvas.Tag is GfNativeData.Row selected)UpdateStartupDetails(selected);
    }
    void RestoreStartupVisual()
    {
        if(!startupVisualActive)return;
        var v=views[6];if(startupPaint!=null)v.Children.Remove(startupPaint);foreach(var e in startupDetailNodes)v.Children.Remove(e);startupDetailNodes.Clear();
        var scroll=v.Children.OfType<ScrollViewer>().FirstOrDefault(x=>AutomationProperties.GetAutomationId(x)=="StartupScroll");
        if(scroll?.Content is Canvas canvas&&scroll.Tag is (Border face,TextBlock icon,TextBlock title,TextBlock scope,Button button)[] slots)
        {
            SetRect(scroll,300,203,1014,681);scroll.ClearValue(Control.TemplateProperty);scroll.ClearValue(Control.HorizontalContentAlignmentProperty);scroll.ClearValue(Control.VerticalContentAlignmentProperty);canvas.ClearValue(FrameworkElement.HorizontalAlignmentProperty);canvas.ClearValue(FrameworkElement.VerticalAlignmentProperty);canvas.Width=992;int count=canvas.Children.Count/5;canvas.Height=Math.Max(0,((count+2)/3)*169-12);
            for(int i=0;i<count;i++)
            {
                var a=slots[i<12?i:9+i%3];FrameworkElement[] from={a.face,a.icon,a.title,a.scope,a.button};
                for(int j=0;j<5;j++){var node=(FrameworkElement)canvas.Children[5*i+j];var orig=from[j];SetRect(node,Canvas.GetLeft(orig)-300,Canvas.GetTop(orig)-203+Math.Max(0,i/3-3)*169,orig.Width,orig.Height);if(node is TextBlock text&&orig is TextBlock ot){text.FontSize=ot.FontSize;text.FontWeight=ot.FontWeight;text.TextTrimming=TextTrimming.CharacterEllipsis;}if(node is Button btn&&orig is Button ob){btn.FontSize=ob.FontSize;btn.ToolTip="Mostrar origem";btn.Content=ob.Content;btn.ClearValue(Control.TemplateProperty);btn.Background=ob.Background;btn.BorderBrush=ob.BorderBrush;btn.Foreground=ob.Foreground;}}
                var face=(Border)canvas.Children[5*i];face.CornerRadius=a.face.CornerRadius;face.BorderThickness=a.face.BorderThickness;face.Background=a.face.Background;face.BorderBrush=a.face.BorderBrush;
                if(face.DataContext is GfNativeData.Row entry){((TextBlock)canvas.Children[5*i+3]).Text=entry.Version;GfNativeData.ProjectStartupCard(entry,(TextBlock)canvas.Children[5*i+1],(Button)canvas.Children[5*i+4],true);}
            }
        }
        foreach(var s in startupSnapshots)
        {
            var e=s.Node;SetRect(e,s.X,s.Y,s.W,s.H);e.Opacity=s.Opacity;e.RenderTransform=s.Transform;
            if(e is Border&&e.Name.Length==0&&s.Y>=200)e.Visibility=s.Visibility;
            if(e is Control c){c.FontSize=s.FontSize;c.FontWeight=s.Weight;c.Padding=s.Padding;}
            if(e is TextBlock text){text.FontSize=s.FontSize;text.FontWeight=s.Weight;text.TextAlignment=s.Alignment;}
        }
        foreach(var b in startupVisualNav.OfType<Button>())b.Visibility=Visibility.Collapsed;
        foreach(var i in startupVisualIcons.OfType<Image>())i.Visibility=Visibility.Collapsed;
        startupPaint=null;startupCardPaint.Clear();startupSelectedPaint.Clear();startupVisualActive=false;startupVisualTheme=-1;
        if(preparedAppsRoot.Width!=1690)layouts[6].Arrange(true,preparedAppsRoot.Height);
    }


    readonly bool homeVisualRequested=false;
    bool homeVisualInitialized,homeVisualActive,homeVisualChanging,homeMenuApplied;
    int homeVisualTheme=-1;
    PreparedAppsLayer? homePaint;
    TextBlock? homeIllustrationNotice;
    readonly List<SystemVisualSnapshot> homeSnapshots=new(),homeMenuSnapshots=new();
    readonly List<(Image Node,ImageSource Source,Geometry? Clip,Stretch Stretch)> homeArtwork=new();
    double homeRailOpacity;
    void SetupHomeVisual()
    {
        if(!homeVisualRequested)return;
        SystemVisualSnapshot Snap(FrameworkElement e)
        {
            var c=e as Control;var t=e as TextBlock;
            return new(e,Canvas.GetLeft(e),Canvas.GetTop(e),e.Width,e.Height,e.Opacity,e.Visibility,c?.FontSize??t?.FontSize??0,c?.FontWeight??t?.FontWeight??FontWeights.Normal,c?.Padding??new Thickness(),e.RenderTransform,t?.TextAlignment??TextAlignment.Left);
        }
        foreach(var e in views[0].Children.OfType<FrameworkElement>())homeSnapshots.Add(Snap(e));
        foreach(var b in nav)homeMenuSnapshots.Add(Snap(b));foreach(var img in icons)homeMenuSnapshots.Add(Snap(img));
        foreach(var img in views[0].Children.OfType<Image>().Where(x=>x.Name.StartsWith("Hardware")))homeArtwork.Add((img,img.Source,img.Clip,img.Stretch));
        homeRailOpacity=rail.Opacity;homeVisualInitialized=true;RefreshHomeVisual();
    }
    void ApplyHomeMenu()
    {
        if(!homeVisualActive)return;
        homeMenuApplied=true;rail.Opacity=0;
        for(int i=0;i<8;i++)
        {
            var b=nav[i];var a=appsNav[i];SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);b.Padding=a.Padding;b.FontSize=a.FontSize;
            b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;b.Foreground=i==0?(theme==1?activeText:Brushes.White):theme==1?idleText:themeText;
            b.FontWeight=i==0?FontWeights.Bold:FontWeights.Normal;
            var img=icons[i];var vec=appsIcons[i];SetRect(img,Canvas.GetLeft(vec),Canvas.GetTop(vec),vec.Width,vec.Height);img.Opacity=0;
        }
    }
    void RestoreHomeMenu()
    {
        if(!homeMenuApplied)return;
        foreach(var s in homeMenuSnapshots)
        {
            var e=s.Node;SetRect(e,s.X,s.Y,s.W,s.H);e.Opacity=s.Opacity;
            if(e is Control c){c.FontSize=s.FontSize;c.FontWeight=s.Weight;c.Padding=s.Padding;}
        }
        rail.Opacity=homeRailOpacity;homeMenuApplied=false;
        for(int i=0;i<8;i++)Highlight(i,i==Math.Min(current,7));
    }
    void RefreshHomeVisual()
    {
        if(!homeVisualInitialized||homeVisualChanging)return;
        bool wanted=appsPaintHost!=null&&preparedAppsRoot.Width==1690&&preparedAppsRoot.Height==911&&appsPaintHost.ActualWidth>0&&appsPaintHost.ActualHeight>0;
        if(wanted==homeVisualActive&&(!wanted||homeVisualTheme==theme))return;
        homeVisualChanging=true;
        try{if(homeVisualActive)RestoreHomeVisual();if(wanted)ActivateHomeVisual();}
        finally{homeVisualChanging=false;}
    }
    void ActivateHomeVisual()
    {
        var v=views[0];homeVisualActive=true;homeVisualTheme=theme;
        homePaint=new PreparedAppsLayer{Width=1690,Height=911};
        var dpi=VisualTreeHelper.GetDpi(appsPaintHost!);
        if(Math.Abs(appsPaintHost!.ActualWidth*dpi.DpiScaleX-1690)>.02)RenderOptions.SetBitmapScalingMode(homePaint,BitmapScalingMode.HighQuality);
        homePaint.Set(MakeSettingsPaint(false,"HomeFlow"));v.Children.Insert(0,homePaint);
        foreach(var s in homeSnapshots)
            if(s.Node is Border&&s.Node.Name.Length==0&&s.Y>=200)s.Node.Visibility=Visibility.Collapsed;
            else if(s.Node is Image im&&im.Name.StartsWith("CardIconHome"))im.Opacity=0;
        void Rect(string name,double x,double y,double w,double h,double font=0)
        {
            var e=Get<FrameworkElement>(0,name);SetRect(e,x,y,w,h);if(font>0){if(e is TextBlock t)t.FontSize=font;if(e is Control c)c.FontSize=font;}
        }
        Rect("V269PageTitle",412.5,131.68,1250,36,27.5);Get<TextBlock>(0,"V269PageTitle").FontWeight=FontWeights.Bold;
        Rect("V269PageSubtitle",412.5,167.05,1245,22,15);Rect("Heading0",346.875,138.125,42.5,42.5);
        Get<TextBlock>(0,"V269BrandTitle").Opacity=0;
        foreach(var id in new[]{"V269BrandSubtitle","V269HomeCopyright","V269HomeMinimize","V269HomeClose"})
        {
            var a=Get<FrameworkElement>(1,id);var b=Get<FrameworkElement>(0,id);SetRect(b,Canvas.GetLeft(a),Canvas.GetTop(a),a.Width,a.Height);
            if(a is TextBlock at&&b is TextBlock bt){bt.FontSize=at.FontSize;bt.FontWeight=at.FontWeight;}
        }
        foreach(var heading in v.Children.OfType<TextBlock>().Where(z=>z.Name.Length==0&&z.Text=="Processador (CPU)")){SetRect(heading,400.0,222.5,580.0,35);heading.FontSize=17.5;heading.FontWeight=FontWeights.Bold;}
        foreach(var heading in v.Children.OfType<TextBlock>().Where(z=>z.Name.Length==0&&z.Text=="Placa de vídeo (GPU)")){SetRect(heading,1060.0,222.5,580.0,35);heading.FontSize=17.5;heading.FontWeight=FontWeights.Bold;}
        foreach(var heading in v.Children.OfType<TextBlock>().Where(z=>z.Name.Length==0&&z.Text=="Memória (RAM)")){SetRect(heading,400.0,451.17,580.0,35);heading.FontSize=17.5;heading.FontWeight=FontWeights.Bold;}
        foreach(var heading in v.Children.OfType<TextBlock>().Where(z=>z.Name.Length==0&&z.Text=="Placa-mãe / Chipset")){SetRect(heading,1060.0,451.17,580.0,35);heading.FontSize=17.5;heading.FontWeight=FontWeights.Bold;}
        foreach(var heading in v.Children.OfType<TextBlock>().Where(z=>z.Name.Length==0&&z.Text=="Windows")){SetRect(heading,400.0,661.17,1240.0,35);heading.FontSize=17.5;heading.FontWeight=FontWeights.Bold;}
        Rect("Model0",492.5,261.25,258.18,25,16.25);Get<TextBlock>(0,"Model0").FontWeight=FontWeights.Bold;
        Rect("Model1",1152.5,261.25,258.18,25,16.25);Get<TextBlock>(0,"Model1").FontWeight=FontWeights.Bold;
        Metric("Metric0_0",492.500,295.000,123.926,750.680);
        Metric("Metric0_1",492.500,318.980,123.926,750.680);
        Metric("Metric0_2",492.500,342.970,123.926,750.680);
        Metric("Metric0_3",492.500,366.950,123.926,750.680);
        Metric("Metric0_4",492.500,390.940,123.926,750.680);
        Metric("Metric0_5",780.680,265.000,95.674,980.000);
        Metric("Metric0_6",780.680,288.980,95.674,980.000);
        Metric("Metric0_7",780.680,312.970,95.674,980.000);
        Metric("Metric0_8",780.680,336.950,96.980,980.000);
        Metric("Metric1_0",1152.500,295.000,123.926,1410.680);
        Metric("Metric1_1",1152.500,318.980,123.926,1410.680);
        Metric("Metric1_2",1152.500,342.970,123.926,1410.680);
        Metric("Metric1_3",1152.500,366.950,123.926,1410.680);
        Metric("Metric1_4",1152.500,390.940,123.926,1410.680);
        Metric("Metric1_5",1440.680,265.000,95.674,1640.000);
        Metric("Metric1_6",1440.680,288.980,95.674,1640.000);
        Metric("Metric1_7",1440.680,312.970,95.674,1640.000);
        Metric("Metric1_8",1440.680,336.950,97.820,1640.000);
        Metric("Metric2_0",505.000,493.670,127.622,770.880);
        Metric("Metric2_1",505.000,517.660,127.622,770.880);
        Metric("Metric2_2",505.000,541.640,127.622,770.880);
        Metric("Metric2_3",505.000,565.630,127.622,770.880);
        Metric("Metric2_4",505.000,589.610,127.622,770.880);
        Metric("Metric2_5",800.880,493.670,85.978,980.000);
        Metric("Metric2_6",800.880,517.660,85.978,980.000);
        Metric("Metric3_0",1165.000,493.670,127.622,1430.880);
        Metric("Metric3_1",1165.000,517.660,127.622,1430.880);
        Metric("Metric3_2",1165.000,541.640,127.622,1430.880);
        Metric("Metric3_3",1165.000,565.630,127.622,1430.880);
        Metric("Metric3_4",1165.000,589.610,127.622,1430.880);
        Metric("Metric3_5",1460.880,493.670,85.978,1640.000);
        Metric("Metric3_6",1460.880,517.660,85.978,1640.000);
        Metric("Metric4_0",492.500,703.670,297.048,1111.350);
        Metric("Metric4_1",492.500,727.660,297.048,1111.350);
        Metric("Metric4_2",492.500,751.640,297.048,1111.350);
        Metric("Metric4_3",492.500,775.630,297.048,1111.350);
        Metric("Metric4_4",1141.350,703.670,239.352,1640.000);
        Metric("Metric4_5",1141.350,727.660,239.352,1640.000);
        Metric("Metric4_6",1141.350,751.640,239.352,1640.000);

        void Metric(string id,double x,double y,double labelWidth,double right)
        {
            var val=Get<TextBlock>(0,id);int i=v.Children.IndexOf(val);if(i<1||v.Children[i-1] is not TextBlock label)throw new InvalidOperationException("Home metric label "+id);
            SetRect(label,x,y,labelWidth,19);label.FontSize=12.5;
            SetRect(val,x+labelWidth,y,right-x-labelWidth,19);val.FontSize=12.5;val.FontWeight=FontWeights.SemiBold;val.TextAlignment=TextAlignment.Right;
        }
        Art(0,360,262,117,117);
        Art(1,1020,262,117,117);
        Art(2,360,491,129,129);
        Art(3,1020,491,129,129);
        Art(4,360,701,117,118);

        void Art(int id,double x,double y,double w,double h)
        {
            var art=Get<Image>(0,"Hardware"+id);var uri=new Uri($"pack://application:,,,/GerenciadorFinal;component/HomeFlow-art-{theme}-{id}.png");
            using var stream=Application.GetResourceStream(uri)!.Stream;var bmp=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);bmp.Freeze();
            art.Source=bmp;art.Clip=null;art.Stretch=Stretch.Fill;SetRect(art,x,y,w,h);
        }
        homeIllustrationNotice=new TextBlock{Text="Imagens ilustrativas. N/D = informação ou sensor indisponível.",FontSize=13.75,IsHitTestVisible=false};
        homeIllustrationNotice.SetResourceReference(TextBlock.ForegroundProperty,"GFInventoryDetailLabel");SetRect(homeIllustrationNotice,343.75,842.42,1311.25,23);v.Children.Add(homeIllustrationNotice);
        if(current==0)ApplyHomeMenu();
    }
    void RestoreHomeVisual()
    {
        if(!homeVisualActive)return;
        RestoreHomeMenu();var v=views[0];if(homePaint!=null)v.Children.Remove(homePaint);if(homeIllustrationNotice!=null)v.Children.Remove(homeIllustrationNotice);homeIllustrationNotice=null;
        foreach(var a in homeArtwork){a.Node.Source=a.Source;a.Node.Clip=a.Clip;a.Node.Stretch=a.Stretch;}
        foreach(var s in homeSnapshots)
        {
            var e=s.Node;SetRect(e,s.X,s.Y,s.W,s.H);e.Opacity=s.Opacity;e.RenderTransform=s.Transform;
            if(e is Border&&e.Name.Length==0&&s.Y>=200)e.Visibility=s.Visibility;
            if(e is Control c){c.FontSize=s.FontSize;c.FontWeight=s.Weight;c.Padding=s.Padding;}
            if(e is TextBlock text){text.FontSize=s.FontSize;text.FontWeight=s.Weight;text.TextAlignment=s.Alignment;}
        }
        homePaint=null;homeVisualActive=false;homeVisualTheme=-1;
        if(preparedAppsRoot.Width!=1690)layouts[0].Arrange(true,preparedAppsRoot.Height);
    }

    void SetupTheme()
    {
        var resources=Application.Current.Resources;
        foreach(var key in resources.Keys.OfType<string>().ToArray())
            if((key.StartsWith("GF")||key.StartsWith("Studio"))&&resources[key] is Brush brush)
                original[key]=brush;
        for(int row=0;row<8;row++)
        {
            var key="SettingsArt"+row;
            var uri=new Uri($"pack://application:,,,/GerenciadorFinal;component/Theme1{key}.png");
            var art=new Image{Name=key,Width=26,Height=26,IsHitTestVisible=false,Source=LoadIcon(Application.GetResourceStream(uri).Stream)};
            var anchor=Get<FrameworkElement>(7,row<6?"V269SettingTitle"+row:row==6?"V269AppearanceTitle":"GFSettingsGeneralHeading");
            Canvas.SetLeft(art,GfTesterProfile.Enabled&&row is 4 or 5?1009:318);
            Canvas.SetTop(art,Canvas.GetTop(anchor)+(row<6?5:row==6?0:2));

            views[7].Children.Add(art);
        }
        var headings=views.SelectMany(v=>v.Children.OfType<Image>()).Where(c=>c.Name.StartsWith("Heading")||c.Name.StartsWith("CardIcon3_")||c.Name.StartsWith("CardIcon4_")||c.Name.StartsWith("SettingsArt")).Select(c=>(Node:c,Dark:c.Source)).ToArray();
        var darkNormal=normal.ToArray();var darkActive=active.ToArray();
        var choices=views.SelectMany(v=>v.Children.OfType<ComboBox>()).Where(c=>c.Name=="V269ThemeChoice").ToArray();
        string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GF-WPF","Preferencias");
        string file=Path.Combine(folder,"tema.txt");
        void Apply(int next,bool save)
        {
            next=GfTesterProfile.Theme(next);
            if(!GfTesterProfile.ThemeChangesAllowed)save=false;
            if(next is <0 or >2)return;
            RestoreResidentScenes("theme");
            theme=next;
            for(int i=0;i<8;i++)
            {
                normal[i]=ThemedImage("Navigation"+i,darkNormal[i]);
                active[i]=ThemedImage("SelectedNavigation"+i,darkActive[i]);
            }
            foreach(var h in headings)h.Node.Source=ThemedImage(h.Node.Name,h.Dark);
            if(brandMark!=null && brandBlue!=null && brandLight!=null)
                brandMark.Source=next==0?brandBlue:next==2?brandLight:brandDark;
            themeSelection=new LinearGradientBrush(Ink(next==2?"6F97BC":"246AAE").Color,
                Ink(next==2?"5A7DA1":"1B4F91").Color,4);
            themeSelection.Freeze();
            themeBorder=next==1?selectedBorder:Ink(next==2?"7AA7D0":"6EA9D1");
            themeText=Palette("GFE3E6E9",next==2);
            foreach(var c in choices)c.SelectedIndex=next;
            foreach(var (key,dark) in original)resources[key]=next==1?dark:Palette(key,next==2);
            foreach(var (meter,percent) in diskMeters)PortableMonitorWindow.ApplyGfMeter(meter,GfMeterScale.Frame(GfMeterKind.Usage,percent,(V269Theme)next),(V269Theme)next);
            UpdateOperationMeterVisual();
            RefreshConnectionQualityColors();
            Background=next==1?Ink("151719"):Palette("GF151719",next==2);
            status.Foreground=next==1?Brushes.White:Palette("GFE3E6E9",next==2);
            rail.Background=next==1?Ink("C8D0D7"):Brushes.White;
            for(int i=0;i<8;i++)Highlight(i,i==Math.Min(current,7));
            if(AppsPrototype)for(int i=0;i<8;i++){if(appsIcons[i] is Image localImage)localImage.Source=i==1?active[i]:normal[i];}
            UpdateRetainedShellBrushes();
            RefreshAppsPaint();RefreshSettingsVisual();RefreshSystemVisual();RefreshRepairVisual();RefreshCleanupVisual();RefreshDriversVisual();RefreshStartupVisual();RefreshHomeVisual();
            if(!save)return;
            try
            {
                Directory.CreateDirectory(folder);
                var tmp=file+"."+Guid.NewGuid().ToString("N");
                try{File.WriteAllText(tmp,next.ToString());File.Move(tmp,file,true);}
                finally{File.Delete(tmp);}
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
            {State(current,"Tema aplicado apenas nesta sessão.");}
        }
        if(!GfTesterProfile.ThemeChangesAllowed)
        {
            Apply(0,false); // ignore full-build preference; never overwrite it
            foreach(var c in choices)
            {
                c.IsEnabled=false;
                c.ToolTip="Tema Azul GF fixo nesta edição de testes.";
                AutomationProperties.SetHelpText(c,"Tema Azul GF fixo.");
                ToolTipService.SetShowOnDisabled(c,true);
            }
            return;
        }
        int initial=choices.FirstOrDefault()?.SelectedIndex??1;
        try{if(File.Exists(file)&&int.TryParse(File.ReadAllText(file),out int value)&&value is >=0 and <=2)initial=value;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Log("theme unavailable");}
        foreach(var c in choices)
        {
            c.IsEnabled=true;
            c.ToolTip="Tema da interface";
            AutomationProperties.SetName(c,"Tema da interface");
            AutomationProperties.SetHelpText(c,"Aplica às oito páginas e salva a preferência local.");
            c.SelectionChanged+=(_,_)=>{if(c.SelectedIndex!=theme)Apply(c.SelectedIndex,true);};
        }
        if(initial!=1)Apply(initial,false);

    }
    void Highlight(int i,bool on)
    {
        nav[i].Background=on?(theme==1?selected:themeSelection):Brushes.Transparent;
        nav[i].BorderBrush=on?themeBorder:idle;
        nav[i].Foreground=theme==1?(on?activeText:idleText):(on?Brushes.White:themeText);
        nav[i].FontWeight=on?FontWeights.Bold:FontWeights.Normal;
        icons[i].Source=on?active[i]:normal[i];
        if(on)
        {
            // Move the indicator without invalidating layout of the navigation canvas.
            var position=(TranslateTransform)rail.RenderTransform;
            position.X=Canvas.GetLeft(nav[i])+1;
            position.Y=Canvas.GetTop(nav[i])+9;
        }
    }
    void Switch(int dest)
    {
        if(dest==current||!GfTesterProfile.PageAllowed(dest))return;
        if(SwitchResident(dest))return;
        if(dest==current)return;
        long dispatch=Stopwatch.GetTimestamp();
        long diagnosticAllocated=GC.GetAllocatedBytesForCurrentThread();
        int from=current;
        bool transferFocus=from>=0&&hosts[from].IsKeyboardFocusWithin;
        if(from>=0)hosts[from].SelectPage(false);
        current=dest;
        if(parkInactiveAppsPulse&&(from==1||dest==1))appsInventoryPulseOwned?.Invoke();
        if(preparedApps!=null&&(from==1)!=(dest==1))Panel.SetZIndex(preparedApps,dest==1?0:-1);
        if(!residentChanging)ProductActionsPage(dest);
        hosts[dest].SelectPage(true);
        if(AppsPrototype&&UsesNewChrome(from)!=UsesNewChrome(dest))SetLocalChrome(UsesNewChrome(dest));
        if(transferFocus)NavigationButton(dest).Focus();
        // Apply the transition only to the decorative icon in Apps, never to the inventory surface.
        UIElement transitionTarget=dest==1?appsTransitionIcon:views[dest];
        if(handoffDispatcherClock)StopHandoffClock();
        if(animate)
        {
            if(handoffDispatcherClock&&AppsPrototype&&(from==1||dest==1))StartHandoffClock(transitionTarget);
            else transitionTarget.BeginAnimation(OpacityProperty,fade);
        }
        else if(transitionTarget.HasAnimatedProperties)transitionTarget.BeginAnimation(OpacityProperty,null);
        // Geral e Monitor compartilham o mesmo botão de navegação.
        if(Math.Min(from,7)!=Math.Min(dest,7))
        {
            if(from>=0)Highlight(Math.Min(from,7),false);
            Highlight(Math.Min(dest,7),true);
        }
        if(homeVisualActive){if(dest==0)ApplyHomeMenu();else if(!UsesNewChrome(dest))RestoreHomeMenu();}
        ShowState();
        if(from>=0&&!residentChanging)PortableDiagnosticSession.Navigation(dest,dispatch,diagnosticAllocated);
        if(trace&&from>=0)
        {
            var start=input;
            long selection=Stopwatch.GetTimestamp();
            string id=$"{from}>{dest} {kind} {start} {selection} {animate}";
            Log("selection "+id);
            Log($"dispatch {start} {dispatch}");
            void Frame(object? s,EventArgs e)
            {
                CompositionTarget.Rendering-=Frame;
                Log((current==dest?"render ":"skipped ")+id);
            }
            if(kind!="owned-route")CompositionTarget.Rendering+=Frame;
        }
    }
    static readonly Brush selected=new LinearGradientBrush(Color.FromRgb(102,109,116),Color.FromRgb(80,87,94),
        new Point(-.033,.462),new Point(1.033,.538)),selectedBorder=new SolidColorBrush(Color.FromRgb(182,192,200)),
        idle=new SolidColorBrush(Color.FromArgb(5,255,255,255)),idleText=new SolidColorBrush(Color.FromRgb(198,205,211)),
        activeText=new SolidColorBrush(Color.FromRgb(227,230,233));
    T Get<T>(int p,string id) where T:FrameworkElement{if(p==7&&settingsVisualInitialized&&settingsSnapshots.Select(x=>x.Node).OfType<T>().SingleOrDefault(x=>x.Name==id) is {} retained)return retained;return layouts[p].Controls.OfType<T>().Single(x=>x.Name==id);}
    void Text(int p,string id,string value)
    {
        var label=Get<TextBlock>(p,id);
        label.Text=value;
        if(label.TextTrimming!=TextTrimming.None)label.ToolTip=string.IsNullOrEmpty(value)?null:value;
    }
    void Bind(int p,string id,Action run,string help="Navegação")
    {
        var b=Get<Button>(p,id);
        if(!GfTesterProfile.AllowsCommand(id))
        {
            b.IsEnabled=false;
            b.ToolTip=GfTesterProfile.RestrictedMessage;
            AutomationProperties.SetHelpText(b,GfTesterProfile.RestrictedMessage);
            ToolTipService.SetShowOnDisabled(b,true);
            return; // no click delegate registered in the tester edition
        }
        b.IsEnabled=true;
        b.ToolTip=help;
        AutomationProperties.SetHelpText(b,help);
        b.Click+=(_,_)=>{if(GfTesterProfile.AllowsCommand(id)&&SceneAccess.Allowed(b))run();};
    }
    void ShowState()
    {
        if(compactShell)return; // Product status belongs to its contextual panel, not engineering chrome.
        EnsureStatus(current);
        var text=(animate?retainedStatusOn[current]:retainedStatusOff[current])!;
        if(!string.Equals(status.Text,text,StringComparison.Ordinal))status.Text=text;
    }
    readonly Dictionary<int,TextBlock> results=new();
    void SetupContextPanels()
    {
        foreach(int page in new[]{3,4,5})
        {
            var caption=new TextBlock{Text="Última atividade",FontSize=16,FontWeight=FontWeights.SemiBold,Width=295,Height=26};
            caption.SetResourceReference(TextBlock.ForegroundProperty,"GFE3E6E9");
            Canvas.SetLeft(caption,1344);Canvas.SetTop(caption,page==3?683:726);
            views[page].Children.Add(caption);
            var message=results[page]=new TextBlock{Text="Nenhuma consulta realizada.",TextWrapping=TextWrapping.Wrap,FontSize=15,Margin=new Thickness(0,0,10,0)};
            AutomationProperties.SetAutomationId(message,"OperationResult"+page);
            message.SetResourceReference(TextBlock.ForegroundProperty,"GFB9C6D2");
            var scroll=new ScrollViewer{Content=message,Width=300,Height=compactShell?(page==3?110:72):(page==3?150:109),HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            Canvas.SetLeft(scroll,1344);Canvas.SetTop(scroll,page==3?715:760);
            views[page].Children.Add(scroll);
            if(compactShell)
            {
                var history=ContextHistoryButton(page);history.Width=300;history.Height=32;
                Canvas.SetLeft(history,1344);Canvas.SetTop(history,838);views[page].Children.Add(history);
            }
        }
    }
    void State(int p,string text)
    {
        state[p]=text;
        if(results.TryGetValue(p,out var message))
        {
            message.Text=text;
            if(message.Parent is ScrollViewer scroll)scroll.ScrollToTop();
        }
        if(p==current)ShowState();
    }
    async Task Read(int p,Func<Task> work,string? id=null)
    {
        var b=id==null?null:Get<Button>(p,id);
        if(b!=null)b.IsEnabled=false;
        State(p,"Consultando…");
        PortableDiagnosticSession.Operation(p,"inicio");
        try{await work();Log("ready "+p+" "+id);}
        catch(GfNativeData.DriverInventoryUnavailable ex) when(p==2)
        {
            if(hardwareStop.IsCancellationRequested)return;
            State(p,"Falha na consulta de drivers • inventário incompleto, sem registros válidos. Tente Verificar novamente.");
            Log("error "+p+" "+ex.GetType().Name);
            PortableDiagnosticSession.Failure("DRIVERS.CONSULTA_FALHA",ex);
        }
        catch(OperationCanceledException) when(hardwareStop.IsCancellationRequested){}
        catch(Exception ex){if(!hardwareStop.IsCancellationRequested){State(p,"Falha na consulta: "+ex.GetType().Name);Log("error "+p+" "+ex.GetType().Name);PortableDiagnosticSession.Failure("CONSULTA.FALHA",ex);}}
        finally{if(b!=null&&!hardwareStop.IsCancellationRequested)b.IsEnabled=GfTesterProfile.AllowsCommand(id!);PortableDiagnosticSession.Operation(p,"fim");}
    }
    readonly Dictionary<int,Func<Task>> refreshers=new();
    readonly bool[] inventoryReadActive=new bool[9];
    readonly SemaphoreSlim[] inventoryLocks=Enumerable.Range(0,9).Select(_=>new SemaphoreSlim(1,1)).ToArray();
    readonly bool[] explicitInventoryVerification=new bool[9];
    async Task RefreshInventory(int page,bool verify=false)
    {
        await inventoryLocks[page].WaitAsync();
        try
        {
            if(!maintaining&&actionPage==page&&page is 1 or 2)CloseActionPane();
            explicitInventoryVerification[page]=verify;
            if(!hardwareStop.IsCancellationRequested)await refreshers[page]();
        }
        finally{explicitInventoryVerification[page]=false;inventoryLocks[page].Release();}
    }
    void SetupAppsSplitter()
    {
        var splitter=Get<System.Windows.Controls.Primitives.Thumb>(1,"GFAppsSplitter");
        var table=Get<Border>(1,"GFAppsTable");var frame=Get<Border>(1,"GFAppsTableHead");
        var list=Get<ListBox>(1,"LocalInventory");var detail=Get<Border>(1,"GFAppsDetails");
        var fields=Enumerable.Range(0,6).Select(i=>Get<TextBlock>(1,"GFAppsColumn"+i)).ToArray();
        var widths=fields.Select(e=>e.Width).ToArray();
        var cols=(GfAppsColumnGeometry)Application.Current.Resources["GFAppsColumns"];
        var heading=Get<TextBlock>(1,"V269PanelTitle");var rule=Get<Border>(1,"GFAppsDetailsTitleRule");
        var search=Get<TextBox>(1,"V269AppsSearch");var sort=Get<ComboBox>(1,"V269AppSort");
        var pane=views[1].Children.OfType<Border>().Single(e=>AutomationProperties.GetAutomationId(e)=="InventoryDetails");
        var busy=views[1].Children.OfType<ProgressBar>().Single();
        var sortChevron=views[1].FindName("GFAppsSortChevron") as FrameworkElement;
        var anchors=new[]{table,frame,(FrameworkElement)list,detail,heading,rule,search,sort,pane,busy,splitter}.Concat(fields)
            .ToDictionary(e=>e,e=>(X:Canvas.GetLeft(e),W:e.Width));
        if(sortChevron!=null)anchors[sortChevron]=(Canvas.GetLeft(sortChevron),sortChevron.Width);
        double offset=0;
        void Change(double step)
        {
            if(views[1].Width!=1690||!double.IsFinite(step))return;
            double initial=anchors[detail].W;
            offset=Math.Clamp(offset+step,Math.Min(0,Math.Max(initial-575,650-anchors[table].W)),Math.Max(0,initial-300));
            foreach(var e in new FrameworkElement[]{table,frame,list,search})e.Width=anchors[e].W+offset;
            foreach(var e in new FrameworkElement[]{sort,splitter})Canvas.SetLeft(e,anchors[e].X+offset);
            if(sortChevron!=null)Canvas.SetLeft(sortChevron,anchors[sortChevron].X+offset);
            foreach(var e in new FrameworkElement[]{detail,heading,rule,pane,busy}){
                Canvas.SetLeft(e,anchors[e].X+offset);e.Width=Math.Max(1,anchors[e].W-offset);
            }
            double total=widths.Take(5).Sum(),factor=(total+offset)/total;
            var next=widths.Select((v,i)=>i==5?v:v*factor).ToArray();cols.Apply(next);
            double shift=0;
            for(int i=0;i<6;i++){Canvas.SetLeft(fields[i],anchors[fields[i]].X+shift);fields[i].Width=next[i];shift+=next[i]-widths[i];}
        }
        AutomationProperties.SetName(splitter,"Redimensionar painel de detalhes");
        AutomationProperties.SetHelpText(splitter,"Arraste ou use as setas esquerda e direita para ajustar a largura.");
        splitter.DragDelta+=(_,e)=>Change(e.HorizontalChange);
        splitter.KeyDown+=(_,e)=>{if(e.Key is Key.Left or Key.Right){Change(e.Key==Key.Left?-12.5:12.5);e.Handled=true;}};
    }
    void Inventory(int p,bool drivers)
    {
        var list=Get<ListBox>(p,"LocalInventory");
        var details=new StackPanel{Margin=new Thickness(0,0,views[p].Name=="GFAppsV269"?0:9,0)};
        var selectedBadge=new ContentControl{Focusable=false,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0),
            ContentTemplate=(DataTemplate)Application.Current.Resources[views[p].Name=="GFAppsV269"?"GFAppsDetailBadge":drivers?"DriverBadge":"ApplicationBadge"]};
        bool apps=views[p].Name=="GFAppsV269";
        var detailSurface=views[p].Children.OfType<Border>().FirstOrDefault(e=>p==1&&!apps?e.Name=="GFNativeAppsDetails":p==2&&e.Name=="GFNativeDriversDetails"||GfLayoutRegion.GetRole(e)=="Details"&&(apps?e.Name=="GFAppsDetails":Canvas.GetLeft(e)==1276.25));
        bool nativeApps=p==1&&!apps||p==2&&detailSurface?.Name=="GFNativeDriversDetails";
        var detailHeading=apps?Get<TextBlock>(p,"V269PanelTitle"):null;
        double detailLeft=detailHeading!=null?Canvas.GetLeft(detailHeading):detailSurface==null?1344:Canvas.GetLeft(detailSurface)+18;
        double detailWidth=detailHeading?.Width??(detailSurface==null?301:detailSurface.Width-32);
        double detailTop=detailHeading!=null?Canvas.GetTop(detailHeading)+detailHeading.Height+15:269;
        var pane=new Border{Child=details,Width=detailWidth,Height=576};
        ScrollViewer? overflow=null;
        if(nativeApps){pane.Child=null;overflow=new SceneGuardScrollViewer{Content=details,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};pane.Child=overflow;}
        if(apps){pane.Child=null;overflow=new SceneGuardScrollViewer{Content=details,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                Template=(ControlTemplate)Application.Current.Resources["GFAppsScrollFrame"]};pane.Child=overflow;}
        Canvas.SetLeft(pane,detailLeft);Canvas.SetTop(pane,detailTop);
        AutomationProperties.SetAutomationId(pane,"InventoryDetails");
        GfLayoutRegion.SetRole(pane,"Details");
        var fields=new Dictionary<string,TextBlock>();
        foreach(var field in views[p].Children.OfType<TextBlock>().Where(t=>Canvas.GetLeft(t)==1344).OrderBy(t=>Canvas.GetTop(t)).ToArray())
        {
            views[p].Children.Remove(field);
            field.Width=field.Height=double.NaN;
            field.TextTrimming=TextTrimming.None;
            field.TextWrapping=TextWrapping.Wrap;
            field.Margin=new Thickness(0,4,0,4);
            if(field.Name.Length>0)fields.Add(field.Name,field);
            if(field.Name=="SelectedName")
            {
                var header=new DockPanel();
                header.Children.Add(selectedBadge);
                header.Children.Add(field);
                details.Children.Add(header);
            }
            else
            {
                details.Children.Add(field);
                if(nativeApps&&field.Name=="SelectedVersion")
                {
                    var divider=new Border{Height=1,Opacity=.65,Margin=new Thickness(0,0,0,0),IsHitTestVisible=false};
                    divider.SetResourceReference(Border.BackgroundProperty,"GF59626A");details.Children.Add(divider);
                }
            }
        }
        var extra=new StackPanel();
        details.Children.Add(extra);
        if(compactShell)
        {
            if(!drivers)details.Children.Add(ContextPanelButton(p,"Catálogo de instalação","GFContextAppCatalog",ShowReviewedMsiCatalog));
            else if(GfTesterProfile.DriverInterventionsAllowed)
                details.Children.Add(ContextPanelButton(p,"Ferramentas do driver","GFContextDriverTools",OpenProductActions));
            details.Children.Add(ContextHistoryButton(p));
        }
        views[p].Children.Add(pane);
        void AddInfo(string title,string value)
        {
            var caption=new TextBlock{Text=title,FontSize=14,Margin=new Thickness(0,7,0,2)};
            caption.SetResourceReference(TextBlock.ForegroundProperty,"GFB9C6D2");
            var content=new TextBlock{Text=value,FontSize=16,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,7)};
            content.SetResourceReference(TextBlock.ForegroundProperty,"GFE3E6E9");
            var line=new Border{Height=1,Opacity=.65};
            line.SetResourceReference(Border.BackgroundProperty,"GF59626A");
            extra.Children.Add(line);extra.Children.Add(caption);extra.Children.Add(content);
        }
        var busy=new ProgressBar{Width=detailWidth-11,Height=9,Visibility=Visibility.Hidden,Minimum=0,Maximum=1,Value=1};
        busy.SetResourceReference(Control.ForegroundProperty,"StudioAccent");
        AutomationProperties.SetName(busy,"Consultando inventário");
        Canvas.SetLeft(busy,detailLeft);Canvas.SetTop(busy,apps?Canvas.GetTop(detailSurface!)+detailSurface!.Height-22.5:856);GfLayoutRegion.SetRole(busy,"Details");views[p].Children.Add(busy);
        list.AddHandler(Button.ClickEvent,new RoutedEventHandler((_,e)=>{
            if(e.OriginalSource is not Button {Tag:string tag,DataContext:GfNativeData.Row row} ||
               tag is not ("GFRowUpdate" or "GFRowRemove") || current!=p || maintaining || inventoryReadActive[p] || row.IsStale || !SceneAccess.Allowed(list) ||
               !list.Items.Cast<GfNativeData.Row>().Any(r=>ReferenceEquals(r,row)))return;
            e.Handled=true;
            if(drivers&&!GfTesterProfile.DriverInterventionsAllowed)return;
            list.SelectedItem=row;
            if(!ReferenceEquals(list.SelectedItem,row)||!row.CanReview)return;
            actionTicket.Cancel();
            bool remove=tag=="GFRowRemove";
            if(!drivers&&(remove?!row.CanAppRemoveReview:!row.CanAppUpdateReview))return;

            PresentAction((remove?"Desinstalar • ":"Atualizar • ")+row.Name);
            if(!drivers)_=ShowAppActions(remove);
            else if(string.IsNullOrEmpty(row.Identity))ExplainAction("Dispositivo sem identificação.");
            else if(remove)_=ShowDriverPackage(row.Identity);
            else _=ShowDriverOffers(row.Identity);
        }));

        var search=Get<TextBox>(p,drivers?"Itemgfn0037":"V269AppsSearch");
        var sort=Get<ComboBox>(p,drivers?"V269DriversSort":"V269AppSort");
        search.ToolTip=drivers?"Pesquisar driver ou dispositivo…":"Pesquisar aplicativo…";
        AutomationProperties.SetName(search,(string)search.ToolTip);
        sort.IsEnabled=true;
        sort.ToolTip="Ordenar inventário";
        AutomationProperties.SetHelpText(sort,"Ordenação local");
        string id=drivers?"Itemgfn0035":"V269AppsVerify";
        // ItemsSource replacement raises both collection and selection events.
        // Publish the final selection once; do not rebuild and measure the same pane
        // for transient selections while the inventory is being reconciled.
        bool publishingInventory=false,hasRenderedDetails=false;
        GfNativeData.Row? renderedDetails=null;long? renderedAppSize=null;
        void Details()
        {
            if(publishingInventory)return;
            var row=list.SelectedItem as GfNativeData.Row;
            if(hasRenderedDetails&&ReferenceEquals(row,renderedDetails)&&(drivers||row?.AppSizeBytes==renderedAppSize))
            {
                State(p,(list.Items.Count==0?"Nenhum resultado":$"{list.Items.Count} registros locais")+(list.Tag as string));
                return;
            }
            extra.Children.Clear();
            overflow?.ScrollToTop();
            selectedBadge.Content=row;
            selectedBadge.Visibility=row==null?Visibility.Collapsed:Visibility.Visible;
            fields["SelectedName"].Text=row?.Name??"Nenhum resultado";
            fields["SelectedVersion"].Text=string.IsNullOrWhiteSpace(row?.Version)?"N/D":row.Version;
            fields["SelectedPublisher"].Text=string.IsNullOrWhiteSpace(row?.Publisher)?"N/D":row.Publisher;
            if(row!=null)
            {
                if(!drivers){AddInfo("Tamanho",row.AppSizeLabel);AddInfo("Desinstalação",row.CanAppRemoveReview?"Elegível para revisão":"Bloqueada / somente leitura");}
                foreach(var part in row.Details.Split('\n'))
                {
                    int split=part.IndexOf(": ",StringComparison.Ordinal);
                    if(split>0)AddInfo(part[..split],part[(split+2)..]);
                    else if(part.Length>0)AddInfo("Estado",part);
                }
            }
            else AddInfo("Pesquisa","Altere o filtro ou clique em Verificar para reler o inventário.");
            if(drivers&&driversVisualActive)
            {
                hasRenderedDetails=true;renderedDetails=row;
                State(p,(list.Items.Count==0?"Nenhum resultado":$"{list.Items.Count} registros locais")+(list.Tag as string));
                return;
            }
            details.Measure(new Size(pane.Width,double.PositiveInfinity));
            if(details.DesiredSize.Height>pane.Height)
            {
                if(overflow==null)
                {
                    pane.Child=null;
                    overflow=new ScrollViewer{Content=details,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                        HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
                    pane.Child=overflow;
                }
            }
            else if(overflow!=null&&!apps)
            {
                overflow.Content=null;
                pane.Child=details;
                overflow=null;
            }
            hasRenderedDetails=true;
            renderedDetails=row;renderedAppSize=row?.AppSizeBytes;
            State(p,(list.Items.Count==0?"Nenhum resultado":$"{list.Items.Count} registros locais")+(list.Tag as string));
        }
        list.SelectionChanged+=(_,_)=>{
            if(drivers)InvalidateDriverConsultation(list.SelectedItem as GfNativeData.Row);
            if(drivers&&driversVisualRequested)
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.DataBind,new Action(Details));
            else Details();
        };
        ((System.Collections.Specialized.INotifyCollectionChanged)list.Items).CollectionChanged+=(_,_)=>{
            if(drivers&&driversVisualRequested)
            {
                // WPF Selector processes the collection reset internally. Do not write its selection reentrantly.
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.DataBind,new Action(()=>{
                    if(publishingInventory)return;
                    if(list.Items.Count>0&&list.SelectedItem==null)list.SelectedIndex=0;
                    Details();
                }));
                return;
            }
            if(list.Items.Count>0)list.SelectedIndex=0;
            Details();
        };
        bool appsInventoryActive=false, pulseActive=false;
        System.Windows.Media.Animation.DoubleAnimation CreatePulse()=>new(.2,1,TimeSpan.FromMilliseconds(550))
            {AutoReverse=true,RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever};
        var retainedPulse=CreatePulse();
        retainedPulse.Freeze();
        bool scopedPulse=p==1&&parkInactiveAppsPulse;
        void SetAppsPulse()
        {
            bool wanted=appsInventoryActive&&current==1&&animate;
            if(wanted==pulseActive)return;
            busy.BeginAnimation(OpacityProperty,wanted?retainedPulse:null);
            pulseActive=wanted;
        }
        if(scopedPulse)appsInventoryPulseOwned=SetAppsPulse;
        refreshers[p]=()=>Read(p,async ()=>{
            busy.Visibility=Visibility.Visible;
            PortableMonitorWindow.ApplyGfMeter(busy,GfMeterScale.Frame(GfMeterKind.Progress,null,(V269Theme)theme,state:GfMeterState.Indeterminate),(V269Theme)theme);
            if(scopedPulse){appsInventoryActive=true;SetAppsPulse();}
            else busy.BeginAnimation(OpacityProperty,CreatePulse());
            // Keep the previous inventory legible and scrollable. Revoke authorization, not WPF visibility/contrast.
            inventoryReadActive[p]=true;
            try{await GfNativeData.Populate(list,search,sort,drivers,false,value=>publishingInventory=value,hardwareStop.Token,drivers?null:reliability,explicitInventoryVerification[p],IsAdministrator());}
                        finally
            {
                if(scopedPulse){appsInventoryActive=false;SetAppsPulse();}
                if(!hardwareStop.IsCancellationRequested)
                {
                    inventoryReadActive[p]=false;
                    if(!scopedPulse)busy.BeginAnimation(OpacityProperty,null);
                    busy.Visibility=Visibility.Hidden;
                }
            }
            if(hardwareStop.IsCancellationRequested)return;
            if(drivers&&driversVisualRequested&&list.Items.Count>0&&list.SelectedItem==null)list.SelectedIndex=0;
            Details();
            Log($"rows {p} {list.Items.Count}");
        },id);
        Bind(p,id,()=>_=RefreshInventory(p,true),"Verificar inventário e consultar atualizações oficiais");
        reads.Add(()=>RefreshInventory(p));
    }
    void Startup()
    {
        var view=views[6];
        if(compactShell)
        {
            var history=ContextHistoryButton(6);history.Width=300;history.Height=32;
            Canvas.SetLeft(history,1344);Canvas.SetTop(history,830);view.Children.Add(history);
        }
        var access=view.Children.OfType<TextBlock>().Single(t=>t.Text=="Somente leitura");
        access.Text="";access.Width=300;access.Height=125;access.TextWrapping=TextWrapping.Wrap;
        AutomationProperties.SetAutomationId(access,"StartupAccess");
        var elements=view.Children.OfType<FrameworkElement>().Where(e=>e.Name.StartsWith("Startup")).ToDictionary(e=>e.Name);
        refreshers[6]=()=>Read(6,async ()=>{
            startupSelection.Invalidate();
            if(!maintaining&&actionPage==6&&startupActionCard!=null)CloseActionPane();
            ((TextBlock)elements["StartupSelected"]).Text="Sem seleção";
            ((TextBlock)elements["StartupOrigin"]).Text="";
            access.Text="Consultando…";
            try
            {
                var observed=await Task.Run(StartupManager.ReadDetailed);
                var cards=PortableStartupSelection.CreateCards(observed.Items,observed.RegistryComplete,observed.FolderComplete);
                var rows=cards.Select(card=>new GfNativeData.Row(
                    card.Entry.Name,(card.Scope=="Usuário atual"?"Usuário":"Computador")+(card.Entry.Enabled?" • Ativa":" • Inativa"),card.Origin)
                    {StartupCard=card,CanReview=card.CanReview,Identity=card.Ticket,Category=card.Scope,Installation=card.Entry.Enabled?"Habilitado":"Desabilitado",StartupPath=card.Entry.Locator,
                     Details=card.CanReview?"Alteração disponível em Ver detalhes. O efeito é esperado no próximo login.":"Somente leitura; entrada compartilhada, inválida ou ambígua."}).ToList();
                bool compact=view.Width==1034;
                double height=view.Height;
                if(compact)layouts[6].Arrange(false,911);
                startupSelection.Replace(cards);
                access.Text="";
                try
                {
                    GfNativeData.StartupList(view,rows,id=>elements[id],row=>{access.Text=row.Details;if(startupVisualActive)UpdateStartupDetails(row);},row=>{
                        if(current!=6||maintaining||!GfNativeData.StartupActionAvailable(row))return;
                        PresentAction("Inicialização • "+row.Name);ShowStartupActions();
                    },row=>{
                        if(row.StartupCard is not {} card||!startupSelection.TrySelect(card,!maintaining))return false;
                        if(!maintaining&&actionPage==6&&startupActionCard!=null&&!ReferenceEquals(startupActionCard,card))
                            CloseActionPane();
                        return true;
                    });
                    if(startupVisualActive)ApplyStartupCardLayout();
                }
                finally{if(compact)layouts[6].Arrange(true,height);}
                State(6,$"{rows.Count} itens de inicialização"+(observed.Partial?" • leitura parcial; apenas origens incompletas protegidas":""));
            }
            catch
            {
                startupSelection.Invalidate();
                ((TextBlock)elements["StartupSelected"]).Text="Sem seleção";
                ((TextBlock)elements["StartupOrigin"]).Text="";
                access.Text="Consulta não confirmada; ações indisponíveis.";
                throw;
            }
        });
        reads.Add(()=>RefreshInventory(6));
    }
    bool maintaining;
    void Maintenance()
    {
        Closing+=(_,e)=>{if(maintaining){e.Cancel=true;State(current,"Aguarde a conclusão da manutenção.");}};
        BindCleanupCategories();
        BindPowerActions();
        var repair=Get<Button>(4,"V269RepairCommand1");
        var check=Get<Button>(4,"V269RepairCommand0");
        var expiry=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMinutes(30)};
        long? verified=null;
        void InvalidateCheck()
        {
            expiry.Stop();
            verified=null;
            repair.IsEnabled=false;
        }
        expiry.Tick+=(_,_)=>InvalidateCheck();
        Closed+=(_,_)=>InvalidateCheck();
        Bind(4,"V269RepairCommand0",async ()=>{
            if(maintaining||reviewing||current!=4)return;
            InvalidateCheck();
            maintaining=true;
            check.IsEnabled=false;
            var id=Guid.NewGuid();
            runningPage=4;runningMeterKind=GfMeterKind.Progress;
            runningTitle="Verificar Windows";
            runningDetail="Integridade da imagem e dos arquivos protegidos. Sem reparo.";
            phaseText="Verificando permissões…";
            phasePercent=null;
            ShowRunning();
            int stamp=runningStamp=actionView;
            Log($"operation {id:N} V269RepairCommand0 4 start");
            string result;
            try
            {
                if(!IsAdministrator())result="Verificação requer execução como administrador. Nenhum comando executado.";
                else
                {
                    OperationPhase(4,stamp,"Etapa 1/2 • DISM /ScanHealth • sem reparo");
                    var (dc,ds)=await RunSystem("dism.exe",["/Online","/Cleanup-Image","/ScanHealth"]);
                    OperationPhase(4,stamp,"Etapa 2/2 • SFC /verifyonly • sem reparo");
                    var (sc,ss)=await RunSystem("sfc.exe",["/verifyonly"]);
                    var detail=WindowsIntegrityAssessment.Assess(dc,ds,sc,ss);
                    result=detail.Overall switch{
                        IntegrityState.Repairable=>GfTesterProfile.AdvancedRepairAllowed?"Problema reparável. Uma revisão disponível por até 30 minutos.":"Problema reparável identificado. Reparo indisponível nesta edição.",
                        IntegrityState.Healthy=>"Integridade verificada. Reparo desnecessário.",
                        _=>"Diagnóstico inconclusivo. Reparo bloqueado."};
                    result+=" "+detail.Summary;
                    if(dc!=0||sc!=0)result+=$" DISM 0x{dc:X8} • SFC 0x{sc:X8}";
                    if(detail.Overall==IntegrityState.Repairable&&GfTesterProfile.AdvancedRepairAllowed)
                    {
                        verified=System.Diagnostics.Stopwatch.GetTimestamp();
                        expiry.Start();
                        repair.IsEnabled=GfTesterProfile.AdvancedRepairAllowed;
                    }
                }
            }
            catch(Exception ex) when(ex is not OutOfMemoryException)
            {
                InvalidateCheck();
                result=$"Verificação inconclusiva (0x{ex.HResult:X8}). Reparo bloqueado.";
            }
            finally{maintaining=false;check.IsEnabled=true;}
            CompletePanelOperation(id,4,"V269RepairCommand0",runningTitle,runningDetail,result);
        },"Diagnosticar com DISM e SFC sem reparar");
        Bind(4,"V269RepairCommand1",()=>{
            if(maintaining||reviewing||current!=4||verified is not long issued)return;
            InvalidateCheck();
            if(!Valid(issued)){State(4,"Diagnóstico expirado. Verifique novamente.");return;}
            if(WindowsIntegrityAssessment.InspectRebootReadOnly()!=WindowsRepairRebootState.Clear)
            {
                PresentAction("Reparar Windows");
                ExplainAction("Reinicialização pendente ou inconclusiva. Reparo bloqueado. Verifique novamente após reiniciar.");
                return;
            }
            ReviewAction("V269RepairCommand1","Reparar Windows","windows-repair",
                "Executar DISM e SFC no Windows atual? Isso pode modificar arquivos do sistema, baixar componentes e demorar. Não haverá reinício automático.",
                run=>RepairWindows(run,issued));
        },"Exige diagnóstico reparável recente. Cancelar exige nova verificação.");
        InvalidateCheck();
        static bool Valid(long issued)=>System.Diagnostics.Stopwatch.GetElapsedTime(issued)<TimeSpan.FromMinutes(30);
        async Task<string> RepairWindows(int run,long issued)
        {
            if(!GfTesterProfile.AdvancedRepairAllowed)return GfTesterProfile.RestrictedMessage;
            if(!Valid(issued))return "Diagnóstico expirado. Nenhum comando executado.";
            using var identity=System.Security.Principal.WindowsIdentity.GetCurrent();
            if(!new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator))
                return "Reparo requer execução como administrador. Nenhum comando executado.";
            if(WindowsIntegrityAssessment.InspectRebootReadOnly().ToString()!="Clear")
                return "Reinicialização pendente ou estado inconclusivo. Reparo bloqueado.";
            return await ReportRepair(RunSystem,step=>OperationPhase(4,run,step));
        }
    }
    internal static async Task<string> ReportRepair(
        Func<string,string[],Task<(int,string)>> execute,Action<string> progress)
    {
        string summary="", verdict="";
        int code=await WindowsFileRepair.RunAsync(execute,step=>{
            if(step.StartsWith("Etapa",StringComparison.Ordinal))progress(step);
            else if(step.StartsWith("WINREPAIR:",StringComparison.Ordinal))verdict=step;
            else if(!string.IsNullOrWhiteSpace(step))summary=step;
        });
        bool verified=code==0 && verdict==WindowsIntegrityAssessment.PostRepairWire(IntegrityState.Healthy);
        string title=verified?"Pós-verificação aprovada":"Reparo não confirmado";
        if(code!=0)title+=code<0?$" (0x{code:X8})":$" ({code})";
        if(code==unchecked((int)0x800F081F))
            summary="O Windows não encontrou os arquivos de origem para o reparo. "+summary;
        return string.IsNullOrWhiteSpace(summary)?title:title+" • "+summary.Trim();
    }
    static async Task<(int,string)> RunSystem(string tool,string[] args)
    {
        if(tool is not ("dism.exe" or "sfc.exe"))throw new InvalidOperationException();
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,tool)){
            WorkingDirectory=Environment.SystemDirectory,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true};
        if(tool=="sfc.exe")start.StandardOutputEncoding=System.Text.Encoding.Unicode;
        foreach(var arg in args)start.ArgumentList.Add(arg);
        using var child=Process.Start(start)??throw new InvalidOperationException();
        var stdout=child.StandardOutput.ReadToEndAsync();
        var stderr=child.StandardError.ReadToEndAsync();
        await child.WaitForExitAsync();
        return (child.ExitCode,await stdout+await stderr);
    }
    readonly StackPanel diskUsageRows=new();
    readonly List<(ProgressBar Meter,double? Percent)> diskMeters=new();
    readonly Dictionary<string,ImageSource> diskArtwork=new();
    ImageSource DiskArtwork(string kind)
    {
        string name=kind switch{"HD" or "HDD"=>"DiskHdd.png","SSD SATA" or "SSD"=>"DiskSsd.png","SSD NVMe"=>"DiskNvme.png",_=>"DiskGeneric.png"};
        if(!diskArtwork.TryGetValue(name,out var image))
        {
            var bitmap=new BitmapImage();bitmap.BeginInit();
            bitmap.UriSource=new Uri("pack://application:,,,/GerenciadorFinal;component/"+name);
            bitmap.DecodePixelWidth=64;bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.EndInit();bitmap.Freeze();
            diskArtwork[name]=image=bitmap;
        }
        return image;
    }
    PortableDiskInfo[]? diskSnapshot;
    bool diskReading;
    readonly List<Button> diskButtons=new();
    bool CurrentDisk(PortableDiskInfo drive)=>diskSnapshot?.Any(x=>ReferenceEquals(x,drive))==true;
    void RevokeDiskSnapshot(){diskSnapshot=null;foreach(var button in diskButtons)button.IsEnabled=false;}
    void RenderDiskRows(PortableDiskInfo[] drives,Dictionary<string,string> media)
    {
        diskUsageRows.Children.Clear();diskMeters.Clear();diskButtons.Clear();
        foreach(var drive in drives)
        {
            var kind=media.GetValueOrDefault(drive.Name[..1],"Tipo N/D");
            var used=drive.TotalSize-drive.AvailableFreeSpace;
            double? pct=drive.TotalSize>0&&used>=0&&used<=drive.TotalSize?100d*used/drive.TotalSize:null;
            string name=(string.IsNullOrWhiteSpace(drive.Label)?"Disco local":drive.Label)+" ("+drive.Name[..2]+")";
            var label=new TextBlock{Text=name,FontSize=15,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=name};
            var desc=new TextBlock{Text=pct.HasValue?$"{used/1073741824d:N1} de {drive.TotalSize/1073741824d:N1} GiB ({pct:N0}%)":"N/D",FontSize=14,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
            var meta=new TextBlock{Text=$"{kind} · {(string.IsNullOrEmpty(drive.Format)?"N/D":drive.Format)} · {(pct.HasValue?$"{drive.AvailableFreeSpace/1073741824d:N1} GiB livres":"espaço livre N/D")}",FontSize=14,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
            foreach(var text in new[]{label,desc})text.SetResourceReference(TextBlock.ForegroundProperty,"GFE3E6E9");
            meta.SetResourceReference(TextBlock.ForegroundProperty,"GFB9C6D2");
            var bar=new ProgressBar{Height=8,Value=pct??0,Maximum=100,VerticalAlignment=VerticalAlignment.Center,Visibility=pct.HasValue?Visibility.Visible:Visibility.Hidden};
            var frame=GfMeterScale.Frame(GfMeterKind.Usage,pct,(V269Theme)theme);
            PortableMonitorWindow.ApplyGfMeter(bar,frame,(V269Theme)theme);diskMeters.Add((bar,pct));
            bar.ToolTip=meta.Text;AutomationProperties.SetName(bar,label.Text+" · "+desc.Text);
            var header=new Grid();header.ColumnDefinitions.Add(new ColumnDefinition());header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            Grid.SetColumn(desc,1);header.Children.Add(label);header.Children.Add(desc);
            var data=new Grid();data.RowDefinitions.Add(new RowDefinition{Height=new GridLength(18)});data.RowDefinitions.Add(new RowDefinition{Height=new GridLength(9)});data.RowDefinitions.Add(new RowDefinition{Height=new GridLength(17)});
            Grid.SetRow(bar,1);Grid.SetRow(meta,2);data.Children.Add(header);data.Children.Add(bar);data.Children.Add(meta);
            var icon=new Image{Source=DiskArtwork(kind),Width=37,Height=37,Stretch=Stretch.Uniform,IsHitTestVisible=false};
            var iconTile=new Border{Child=icon,Width=42,Height=42,CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),Margin=new Thickness(0,0,10,0)};
            iconTile.SetResourceReference(Border.BackgroundProperty,"GF363C42");iconTile.SetResourceReference(Border.BorderBrushProperty,"GF59626A");
            var optimize=new SceneGuardButton{Content="Otimizar",Width=125,Height=37,FontSize=14,IsEnabled=PortableVolumeOptimization.CanOffer(drive),
                Margin=new Thickness(10,0,0,0),ContentTemplate=(DataTemplate)FindResource("CleanupOptimizeCaption"),VerticalAlignment=VerticalAlignment.Center};
            optimize.SetResourceReference(Control.BackgroundProperty,"GF363C42");optimize.SetResourceReference(Control.BorderBrushProperty,"GF59626A");optimize.SetResourceReference(Control.ForegroundProperty,"GFE3E6E9");
            AutomationProperties.SetName(optimize,"Otimizar somente "+drive.Name[..2]);AutomationProperties.SetAutomationId(optimize,"OptimizeVolume"+drive.Name[..1]);
            optimize.ToolTip=optimize.IsEnabled?"Revisar otimização somente desta unidade; exige confirmação e sessão administrativa.":"Otimização indisponível: identidade ou sistema de arquivos não verificado.";
            optimize.Click+=(_,_)=>{
                if(diskReading||current!=3||maintaining||reviewing||!SceneAccess.Allowed(optimize)||!CurrentDisk(drive)||!PortableVolumeOptimization.CanOffer(drive))return;
                if(!IsAdministrator()){PresentAction("Otimizar "+drive.Name[..2]);ExplainAction("A otimização exige sessão administrativa. Nenhuma operação iniciada.");return;}
                var task=SingleVolumeOptimization.TaskForRoot(drive.Name)!;
                ReviewAction("OptimizeVolume"+drive.Name[..1],"Otimizar "+drive.Name[..2],task+"|"+drive.VolumeId,
                    "Otimizar somente "+name+"? O Windows selecionará o método adequado ao tipo de mídia. A identidade do volume será revalidada após a confirmação.",
                    async run=>{
                        if(!CurrentDisk(drive))return "Fotografia anterior. Consulte os discos novamente.";
                        RevokeDiskSnapshot();
                        return await Task.Run(()=>PortableVolumeOptimization.Run(drive,step=>OperationPhase(3,run,step)));
                    });
            };
            var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            Grid.SetColumn(data,1);Grid.SetColumn(optimize,2);row.Children.Add(iconTile);row.Children.Add(data);row.Children.Add(optimize);
            var card=new Border{Child=row,Height=52,Margin=new Thickness(0,0,0,1),Padding=new Thickness(9,3,9,3),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8)};
            card.SetResourceReference(Border.BorderBrushProperty,"GF565C62");card.SetResourceReference(Border.BackgroundProperty,"GF24272B");
            diskUsageRows.Children.Add(card);diskButtons.Add(optimize);
        }
        diskSnapshot=drives;
    }
    void Diagnostics()
    {
        Text(0,"Itemgfn0039","");
        foreach(var field in HomeField.All)
            SetHome(field.Key,field.Value==HomeSource.Unverified?HomeField.Absent:HomeField.Pending);
        Text(1,"V269PageSubtitle","Programas instalados, atualizações e remoção controlada.");
        Text(2,"V269PageSubtitle","Consulte dispositivos, verifique atualizações e gerencie drivers elegíveis.");
        Text(3,"Itemgfn0104","Estima o volume de temporários elegíveis sem excluir arquivos.");
        Text(5,"Itemgfn0066","Não consultada");
        SetupWindowsUpdateOffers();
        Text(5,"Itemgfn0096","Consulta ofertas oficiais de software sob comando. Instalação individual exige confirmação.");
        Text(3,"Itemgfn0076","Consultando discos…");
        Text(3,"Itemgfn0082","—");
        readHomeInventory=()=>Read(0,async ()=>{
            using var measurement=LocalPerformanceMetrics.Measure(PerformanceStage.HardwareInventory);
            var values=await Task.Run(()=>GfNativeData.HardwareInventory(hardwareStop.Token,platform=>Volatile.Write(ref diagnosticPlatform,platform)));
            if(hardwareStop.IsCancellationRequested)return;
            foreach(var (key,value) in values)SetHome(key,value);
            State(0,"Hardware local • N/D: indisponível • Falha: erro de leitura");
        });
        var volumes=new SceneGuardScrollViewer{Content=diskUsageRows,Width=978,Height=160,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        AutomationProperties.SetAutomationId(volumes,"DiskUsage");
        Canvas.SetLeft(volumes,318);Canvas.SetTop(volumes,718);views[3].Children.Add(volumes);
        async Task Disks()
        {
            if(diskReading||maintaining||reviewing)return;
            diskReading=true;RevokeDiskSnapshot();
            try{await Read(3,async ()=>{
            var drives=await Task.Run(PortableVolumeOptimization.ReadDisks);
            Text(3,"Itemgfn0076",$"{drives.Length} unidades locais");
            var media=await Task.Run(GfNativeData.StorageMedia);
            RenderDiskRows(drives,media);
            var d=drives.FirstOrDefault();
            Text(3,"Itemgfn0081",d?.Name??"Nenhuma unidade");
            Text(3,"Itemgfn0082",d is null||d.TotalSize<=0||d.AvailableFreeSpace<0||d.AvailableFreeSpace>d.TotalSize?"N/D":
                $"{d.AvailableFreeSpace/1073741824d:F1} GiB livres de {d.TotalSize/1073741824d:F1} GiB");
            State(3,"Discos consultados");
            },"Itemgfn0062");}
            finally{diskReading=false;}
        }
        refreshers[3]=Disks;reads.Add(()=>RefreshInventory(3));
        Bind(3,"Itemgfn0062",()=>_=RefreshInventory(3),"Consultar discos");
        Text(4,"Itemgfn0039","Integridade do Windows");
        Text(4,"Itemgfn0086","Verificação do Windows");
        Text(4,"Itemgfn0089","Verificar executa DISM e SFC sem reparar. Reparar exige diagnóstico recente e confirmação.");
        BindRepairDiagnostics();
        BindRepairMaintenance();
        Bind(5,"Itemgfn0039",()=>_=ShowSoftwareOffers(),"Consultar ofertas de software sob comando do usu\u00e1rio.");
        Bind(5,"V269WindowsUpdateHistory",()=>_=ShowWindowsUpdateHistory(),"Histórico local detalhado do Windows Update");
        Bind(7,"V269GenerateDiagnostic",()=>_=ExportDiagnostic(),"Gerar GF-DIAG-1 local, sem envio automático");
        Bind(7,"V269History",()=>_=ShowDiagnosticHistory(),"Consultar resumo técnico local");
    }


    [STAThread]
    static void Main(string[] args)
    {
        if(args.Contains("--gf-prova-software")) RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
        bool monitorOnly=args.Length==1&&(args[0]==StartupTrayRegistration.MonitorArgument||args[0]=="--monitor-request");
        if(monitorOnly&&!GfTesterProfile.MonitorAllowed)return;
        bool handoffRequested=GfAdminHandoffEvents.Requested(args);
        using var handoff=handoffRequested?GfAdminHandoffEvents.Open(args):null;
        if(handoffRequested&&(monitorOnly||handoff is null))return;
        V269AdminLaunchTicket? restart=null;
        GfMonitorSessionLease? transferredShell=null;
        using(var shell=monitorOnly||handoffRequested?null:GfMonitorSessionLease.TryTake(GfMonitorSessionLease.Shell))
        {
        if(!monitorOnly&&!handoffRequested&&shell is null)return;
        Application CreateApp()
        {
            var application=new Application();
            application.Resources=(ResourceDictionary)Load("Skin");
            application.Resources["StudioScrollSize"]=11d;
            return application;
        }
        if(monitorOnly){PortableMonitorStandalone.Run(CreateApp(),args[0]==StartupTrayRegistration.MonitorArgument);return;}
        if(!PortableDiagnosticSession.Start(deferRecovery:handoffRequested))
        {
            MessageBox.Show("Não foi possível criar o diagnóstico local. Nenhuma operação foi iniciada.",
                "Diagnóstico indisponível",MessageBoxButton.OK,MessageBoxImage.Error);
            return;
        }
        bool normal=false;
        try
        {
            var app=CreateApp();
            app.DispatcherUnhandledException+=(_,e)=>PortableDiagnosticSession.Failure("APP.FALHA_INTERFACE",e.Exception);
            var window=new Product(!handoffRequested&&PortableTrayPolicy.StartInTray(args));
            if(handoff is not null)
            {
                window.IsEnabled=false;
                bool rendered=false,accepted=false;
                var deadline=Stopwatch.StartNew();
                var poll=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
                window.ContentRendered+=(_,_)=>{
                    if(!rendered){rendered=handoff.SignalRendered();if(!rendered)window.Close();}
                };
                poll.Tick+=(_,_)=>{
                    if(handoff.Canceled||deadline.Elapsed>TimeSpan.FromSeconds(45))
                    {poll.Stop();window.Close();return;}
                    if(!rendered||!handoff.Committed)return;
                    transferredShell=GfMonitorSessionLease.TryTake(GfMonitorSessionLease.Shell);
                    if(transferredShell is null)return;
                    poll.Stop();
                    LocalDiagnosticReport.Session.StartRecovery(DiagnosticTrace.LogFilePath);
                    accepted=true;window.IsEnabled=true;window.Activate();
                };
                window.Closed+=(_,_)=>poll.Stop();
                poll.Start();
                app.Run(window);normal=accepted;
            }
            else{app.Run(window);normal=true;restart=window.ConsumeAdminRestart();}
        }
        catch(Exception ex){PortableDiagnosticSession.Failure("APP.FALHA_NAO_TRATADA",ex);throw;}
        finally{try{PortableDiagnosticSession.Stop(normal);}finally{transferredShell?.Dispose();}}
        }
        if(restart is not null&&!V269AdminSessionLauncher.RequestOnce(restart))Environment.ExitCode=1;
    }

    bool memoryDetailsReady;

}


public sealed class SceneAccess
{
    public bool Active{get;set;}
    public static readonly DependencyProperty GateProperty=DependencyProperty.RegisterAttached("Gate",typeof(SceneAccess),typeof(SceneAccess),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.Inherits));
    // Never propagate a DP value on every handoff; mutate this one stable state object.
    public static void SetGate(DependencyObject d,SceneAccess? state)=>d.SetValue(GateProperty,state);
    public static SceneAccess? GetGate(DependencyObject d)=>(SceneAccess?)d.GetValue(GateProperty);
    public static bool Allowed(DependencyObject d)=>GetGate(d)?.Active??true;
    internal static void Demand(DependencyObject d){if(!Allowed(d))throw new ElementNotEnabledException();}
}

public sealed class SceneGuardCheckBox:CheckBox
{
    protected override AutomationPeer OnCreateAutomationPeer()=>new ScenePeer(this);
    sealed class ScenePeer(SceneGuardCheckBox owner):CheckBoxAutomationPeer(owner)
    {
        protected override bool IsEnabledCore()=>SceneAccess.Allowed(owner)&&base.IsEnabledCore();
        protected override bool IsOffscreenCore()=>!SceneAccess.Allowed(owner)||base.IsOffscreenCore();
        protected override void SetFocusCore(){SceneAccess.Demand(owner);base.SetFocusCore();}
    }
}
public sealed class SceneGuardButton:Button
{
    protected override AutomationPeer OnCreateAutomationPeer()=>new ScenePeer(this);
    sealed class ScenePeer(SceneGuardButton owner):ButtonAutomationPeer(owner)
    {
        protected override bool IsEnabledCore()=>SceneAccess.Allowed(owner)&&base.IsEnabledCore();
        protected override bool IsOffscreenCore()=>!SceneAccess.Allowed(owner)||base.IsOffscreenCore();
        protected override void SetFocusCore(){SceneAccess.Demand(owner);base.SetFocusCore();}
    }
}

public sealed class SceneGuardTextBox:TextBox
{
    protected override AutomationPeer OnCreateAutomationPeer()=>new ScenePeer(this);
    sealed class ScenePeer(SceneGuardTextBox owner):TextBoxAutomationPeer(owner)
    {
        protected override bool IsEnabledCore()=>SceneAccess.Allowed(owner)&&base.IsEnabledCore();
        protected override bool IsOffscreenCore()=>!SceneAccess.Allowed(owner)||base.IsOffscreenCore();
        protected override void SetFocusCore(){SceneAccess.Demand(owner);base.SetFocusCore();}
    }
}

public sealed class SceneGuardThumb:System.Windows.Controls.Primitives.Thumb
{
    protected override AutomationPeer OnCreateAutomationPeer()=>new ScenePeer(this);
    sealed class ScenePeer(SceneGuardThumb owner):ThumbAutomationPeer(owner)
    {
        protected override bool IsEnabledCore()=>SceneAccess.Allowed(owner)&&base.IsEnabledCore();
        protected override bool IsOffscreenCore()=>!SceneAccess.Allowed(owner)||base.IsOffscreenCore();
        protected override void SetFocusCore(){SceneAccess.Demand(owner);base.SetFocusCore();}
    }
}

public sealed class SceneGuardScrollBar:System.Windows.Controls.Primitives.ScrollBar
{
    protected override AutomationPeer OnCreateAutomationPeer()=>new ScenePeer(this);
    sealed class ScenePeer(SceneGuardScrollBar owner):ScrollBarAutomationPeer(owner)
    {
        protected override bool IsEnabledCore()=>SceneAccess.Allowed(owner)&&base.IsEnabledCore();
        protected override bool IsOffscreenCore()=>!SceneAccess.Allowed(owner)||base.IsOffscreenCore();
        protected override void SetFocusCore(){SceneAccess.Demand(owner);base.SetFocusCore();}
    }
}

public sealed class SceneGuardScrollViewer:ScrollViewer
{
    protected override AutomationPeer OnCreateAutomationPeer()=>new ScenePeer(this);
    sealed class ScenePeer(SceneGuardScrollViewer owner):ScrollViewerAutomationPeer(owner)
    {
        protected override bool IsEnabledCore()=>SceneAccess.Allowed(owner)&&base.IsEnabledCore();
        protected override bool IsOffscreenCore()=>!SceneAccess.Allowed(owner)||base.IsOffscreenCore();
        protected override void SetFocusCore(){SceneAccess.Demand(owner);base.SetFocusCore();}
    }
}

public sealed class SceneGuardRepeatButton:System.Windows.Controls.Primitives.RepeatButton
{
    protected override AutomationPeer OnCreateAutomationPeer()=>new ScenePeer(this);
    sealed class ScenePeer(SceneGuardRepeatButton owner):RepeatButtonAutomationPeer(owner)
    {
        protected override bool IsEnabledCore()=>SceneAccess.Allowed(owner)&&base.IsEnabledCore();
        protected override bool IsOffscreenCore()=>!SceneAccess.Allowed(owner)||base.IsOffscreenCore();
        protected override void SetFocusCore(){SceneAccess.Demand(owner);base.SetFocusCore();}
    }
}

public sealed class SceneGuardToggleButton:System.Windows.Controls.Primitives.ToggleButton
{
    protected override AutomationPeer OnCreateAutomationPeer()=>new ScenePeer(this);
    sealed class ScenePeer(SceneGuardToggleButton owner):ToggleButtonAutomationPeer(owner)
    {
        protected override bool IsEnabledCore()=>SceneAccess.Allowed(owner)&&base.IsEnabledCore();
        protected override bool IsOffscreenCore()=>!SceneAccess.Allowed(owner)||base.IsOffscreenCore();
        protected override void SetFocusCore(){SceneAccess.Demand(owner);base.SetFocusCore();}
    }
}

public sealed class SceneGuardComboBox:ComboBox
{
    protected override AutomationPeer OnCreateAutomationPeer()=>new ScenePeer(this);
    sealed class ScenePeer(SceneGuardComboBox owner):ComboBoxAutomationPeer(owner),System.Windows.Automation.Provider.IValueProvider
    {
        protected override bool IsEnabledCore()=>SceneAccess.Allowed(owner)&&base.IsEnabledCore();
        protected override bool IsOffscreenCore()=>!SceneAccess.Allowed(owner)||base.IsOffscreenCore();
        protected override void SetFocusCore(){SceneAccess.Demand(owner);base.SetFocusCore();}
        protected override ItemAutomationPeer CreateItemAutomationPeer(object item)=>new SceneItemPeer(item,this,owner);
        void System.Windows.Automation.Provider.IValueProvider.SetValue(string value)
        {
            SceneAccess.Demand(owner);
            if(owner.IsReadOnly||!owner.IsEditable)throw new InvalidOperationException();
            owner.Text=value;
        }
        string System.Windows.Automation.Provider.IValueProvider.Value=>owner.Text;
        bool System.Windows.Automation.Provider.IValueProvider.IsReadOnly=>owner.IsReadOnly||!owner.IsEditable;
    }
}
public sealed class SceneGuardListBox:ListBox
{
    protected override AutomationPeer OnCreateAutomationPeer()=>new ScenePeer(this);
    sealed class ScenePeer(SceneGuardListBox owner):ListBoxAutomationPeer(owner)
    {
        protected override bool IsEnabledCore()=>SceneAccess.Allowed(owner)&&base.IsEnabledCore();
        protected override bool IsOffscreenCore()=>!SceneAccess.Allowed(owner)||base.IsOffscreenCore();
        protected override void SetFocusCore(){SceneAccess.Demand(owner);base.SetFocusCore();}
        protected override ItemAutomationPeer CreateItemAutomationPeer(object item)=>new SceneItemPeer(item,this,owner);
    }
}
internal sealed class SceneItemPeer(object item,SelectorAutomationPeer peer,System.Windows.Controls.Primitives.Selector owner): ListBoxItemAutomationPeer(item,peer),System.Windows.Automation.Provider.IScrollItemProvider
{
    protected override bool IsEnabledCore()=>SceneAccess.Allowed(owner)&&base.IsEnabledCore();
    protected override bool IsOffscreenCore()=>!SceneAccess.Allowed(owner)||base.IsOffscreenCore();
    protected override void SetFocusCore(){SceneAccess.Demand(owner);base.SetFocusCore();}
    void System.Windows.Automation.Provider.IScrollItemProvider.ScrollIntoView()
    {
        SceneAccess.Demand(owner);
        if(!IsEnabled())throw new ElementNotEnabledException();
        if(owner is ListBox list)list.ScrollIntoView(Item);
        else if(owner.ItemContainerGenerator.ContainerFromItem(Item) is FrameworkElement element)element.BringIntoView();
    }
}
