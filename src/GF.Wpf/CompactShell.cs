using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace GerenciadorAplicativos;
sealed partial class Product
{
    readonly bool compactShell=V269AdminSessionLauncher.PresentationEnabled("--gf-shell-compacto");
    const double HeaderCut=100, SidebarGain=180;
    bool sidebarCollapsed;
    Canvas? logoOverlay;
    Button? logoToggle;
    readonly Dictionary<FrameworkElement,(double X,double W,Visibility V)> sidebarGeometry=new();
    readonly Dictionary<ListBox,double> sidebarNameWidths=new();
    readonly string[] sidebarCaptions=new string[8];
    double VisibleRootHeight(double h)=>h-(compactShell?HeaderCut:0);
    FrameworkElement WrapShell(Grid root)
    {
        if(!compactShell)return root;
        var crop=new Canvas{Width=root.Width,Height=VisibleRootHeight(root.Height),ClipToBounds=true,UseLayoutRounding=false};
        Canvas.SetLeft(root,0);Canvas.SetTop(root,-HeaderCut);crop.Children.Add(root);return crop;
    }
    void DetachViewport(Viewbox view)
    {
        if(compactShell&&view.Child is Canvas crop&&crop.Children.Count==1&&crop.Children[0] is Grid root)crop.Children.Remove(root);
        view.Child=null;
    }
    Viewbox NewShellViewport(Grid root)=>new(){Child=WrapShell(root),Stretch=Stretch.Uniform};
    void UpdateViewportSize(Grid root)
    {
        if(compactShell&&root.Parent is Canvas crop){crop.Width=root.Width;crop.Height=VisibleRootHeight(root.Height);}
    }
    void SetupCompactShell(Grid grid)
    {
        if(!compactShell)return;
        // The logo remains genuine artwork, and the transparent accessible button owns the toggle.
        var overlay=logoOverlay=new Canvas{Width=grid.Width,Height=grid.Height};
        var button=logoToggle=new Button{Width=55,Height=55,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Cursor=Cursors.Hand};
        var icon=new Image{Width=55,Height=55,Clip=new RectangleGeometry(new Rect(0,0,55,55),10,10),IsHitTestVisible=false};
        icon.SetBinding(Image.SourceProperty,new System.Windows.Data.Binding(nameof(Image.Source)){Source=brandMark});button.Content=icon;
        var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(presenter);
        button.Template=new ControlTemplate(typeof(Button)){VisualTree=border};
        AutomationProperties.SetAutomationId(button,"GFMenuToggle");
        Canvas.SetLeft(button,31);Canvas.SetTop(button,120);overlay.Children.Add(button);grid.Children.Add(overlay);
        button.Click+=(_,_)=>ToggleCompactSidebar();
        for(int i=0;i<8;i++){sidebarCaptions[i]=nav[i].Content?.ToString()??"";AutomationProperties.SetName(nav[i],sidebarCaptions[i]);}
        ApplyCompactShell();
    }
    void RestoreSidebarGeometry()
    {
        if(!compactShell)return;
        foreach(var (e,g) in sidebarGeometry){Canvas.SetLeft(e,g.X);e.Width=g.W;e.Visibility=g.V;}
        sidebarGeometry.Clear();
        foreach(var (list,w) in sidebarNameWidths)list.ClearValue(GfLayoutRegion.InventoryNameWidthProperty);
        sidebarNameWidths.Clear();
    }
    void SaveSidebar(FrameworkElement e)
    {
        if(!sidebarGeometry.ContainsKey(e))sidebarGeometry.Add(e,(Canvas.GetLeft(e),e.Width,e.Visibility));
    }
    static void PlaceHorizontal(FrameworkElement e,double x,double w){Canvas.SetLeft(e,x);e.Width=w;}
    void ApplyCompactShell()
    {
        if(!compactShell||logoOverlay==null||sharedFrame==null)return;
        bool narrow=preparedAppsRoot.Width<1400;
        logoOverlay.Width=preparedAppsRoot.Width;logoOverlay.Height=preparedAppsRoot.Height;Canvas.SetLeft(logoToggle!,sidebarCollapsed?25.5:31);
        foreach(var e in sharedFrame.Children.OfType<FrameworkElement>())
        {

            if(e is Border&&Canvas.GetTop(e)==113)
            {
                if(Canvas.GetLeft(e)==13){SaveSidebar(e);e.Width=sidebarCollapsed?80:260;}
                else if(Canvas.GetLeft(e)==285){SaveSidebar(e);if(sidebarCollapsed)PlaceHorizontal(e,105,e.Width+SidebarGain);}
            }
        }
        for(int p=0;p<views.Length;p++)
        {
            var title=(TextBlock)views[p].FindName("V269BrandTitle");var subtitle=(TextBlock)views[p].FindName("V269BrandSubtitle");
            if(title!=null){PlaceHorizontal(title,94,165);Canvas.SetTop(title,121);title.Height=51;title.FontSize=19;title.Text="GERENCIADOR\nFINAL";title.Visibility=sidebarCollapsed?Visibility.Collapsed:Visibility.Visible;}
            if(subtitle!=null){PlaceHorizontal(subtitle,94,165);Canvas.SetTop(subtitle,168);subtitle.Height=19;subtitle.FontSize=12;subtitle.Text="Manutenção do Windows";subtitle.Visibility=sidebarCollapsed?Visibility.Collapsed:Visibility.Visible;}
            if(views[p].FindName("V269HomeCopyright") is TextBlock copyright){PlaceHorizontal(copyright,35,sidebarCollapsed?56:228);copyright.Text=sidebarCollapsed?"GF\nV2.6.9":"GF · V2.6.9\n© 2026 Walisson Minel";}
            if(views[p].FindName("V269HomeMinimize") is Button min){Canvas.SetLeft(min,preparedAppsRoot.Width-114);Canvas.SetTop(min,121);AutomationProperties.SetName(min,"Minimizar janela");}
            if(views[p].FindName("V269HomeClose") is Button close){Canvas.SetLeft(close,preparedAppsRoot.Width-66);Canvas.SetTop(close,121);AutomationProperties.SetName(close,"Fechar janela");}
            if(views[p].FindName("V269PageTitle") is FrameworkElement pageTitle)pageTitle.Width=preparedAppsRoot.Width-371-126;
            if(views[p].FindName("V269PageSubtitle") is FrameworkElement pageSub)pageSub.Width=preparedAppsRoot.Width-371-28;
            if(sidebarCollapsed)ExpandPageArea(p,narrow);
        }
        for(int i=0;i<8;i++)
        {
            if(i<7){Canvas.SetTop(nav[i],198+66*i);Canvas.SetTop(icons[i],205+66*i);}
            nav[i].Width=sidebarCollapsed?60:240;nav[i].Content=sidebarCollapsed?"":sidebarCaptions[i];nav[i].Padding=sidebarCollapsed?new Thickness(0):new Thickness(71,0,0,0);
            Canvas.SetLeft(icons[i],sidebarCollapsed?28:35);
        }
        if(current>=0)Highlight(Math.Min(current,7),true);
        string description=sidebarCollapsed?"Expandir menu":"Recolher menu";logoToggle!.ToolTip=description;AutomationProperties.SetName(logoToggle,description);
    }
    void ExpandPageArea(int p,bool narrow)
    {
        var view=views[p];
        // Reflow retains fonts, icons and hit targets; expansion affects geometry only.
        var inventory=p is 1 or 2;
        var parents=view.Children.OfType<FrameworkElement>().ToArray();
        foreach(var e in parents)
        {
            double x=Canvas.GetLeft(e),y=Canvas.GetTop(e),w=e.Width;
            if(!double.IsFinite(x+y+w)||x<285||e.Name is "V269HomeMinimize" or "V269HomeClose"||e.Visibility==Visibility.Collapsed)continue;
            if(y<203){SaveSidebar(e);Canvas.SetLeft(e,x-SidebarGain);if(e is TextBlock)e.Width=w+SidebarGain;continue;}
            if(narrow&&e is ScrollViewer scroll&&scroll.Content is Canvas body&&AutomationProperties.GetAutomationId(scroll)=="PageScroll"+p)
            {
                SaveSidebar(scroll);PlaceHorizontal(scroll,x-SidebarGain,w+SidebarGain);SaveSidebar(body);body.Width+=SidebarGain;
                ExpandBody(body,p,680,0,inventory,true);continue;
            }
            if(narrow)continue;
            double end=p==0||p==7||p==8?1659:1314;
            if(x>=end)continue;
            ExpandElement(e,p,300,end,inventory,false);
        }
    }
    void ExpandBody(Canvas body,int p,double end,double start,bool inventory,bool narrow)
    {
        foreach(var e in body.Children.OfType<FrameworkElement>())
        {
            double x=Canvas.GetLeft(e);if(!double.IsFinite(x+e.Width)||x<0||x>=end||e.Visibility==Visibility.Collapsed)continue;
            ExpandElement(e,p,start,end,inventory,narrow);
        }
    }
    void ExpandElement(FrameworkElement e,int p,double start,double end,bool inventory,bool narrow)
    {
        double x=Canvas.GetLeft(e),w=e.Width,y=Canvas.GetTop(e);SaveSidebar(e);
        if(inventory)
        {
            // Give the new width to the name column and search, keeping action/metadata columns aligned.
            double nameStart=narrow?17:315;double nameEnd=narrow?(p==1?266:352):(p==1?589:739);
            double originShift=narrow?0:-SidebarGain;
            if(e is ListBox list)
            {
                PlaceHorizontal(list,x+originShift,w+SidebarGain);
                double baseWidth=narrow?(p==1?208:286):(p==1?230:380);
                sidebarNameWidths[list]=baseWidth;GfLayoutRegion.SetInventoryNameWidth(list,baseWidth+SidebarGain);return;
            }
            if(narrow&&e is Border&&y>=490){e.Width=w+SidebarGain;return;}
            if(e is Border||e is ProgressBar){PlaceHorizontal(e,x+originShift,w+SidebarGain);return;}
            if(e.Name is "V269AppsSearch" or "Itemgfn0037"){PlaceHorizontal(e,x+originShift,w+SidebarGain);return;}
            if(e.Name is "V269AppsVerify" or "Itemgfn0035"){Canvas.SetLeft(e,x+originShift);return;}
            if(e is TextBlock&&Math.Abs(x-nameStart)<2){PlaceHorizontal(e,x+originShift,w+SidebarGain);return;}
            if(x>=nameEnd||e is ComboBox)Canvas.SetLeft(e,x+originShift+SidebarGain);
            else Canvas.SetLeft(e,x+originShift);
            return;
        }
        double span=end-start;if(span<=0)return;
        double gain=SidebarGain;double map(double v)=>narrow?v+gain*(v-start)/span:v-gain+gain*(v-start)/span;
        double nx=map(x);
        // Preserve physical glyph/artwork size. Expand semantic containers rather than scaling visuals.
        if(e is Image||e is System.Windows.Shapes.Path){Canvas.SetLeft(e,nx);return;}
        PlaceHorizontal(e,nx,Math.Max(w,map(x+w)-nx));
    }
    void ToggleCompactSidebar()
    {
        if(!compactShell||residentChanging||maintaining||runningPage>=0||actionPane?.Visibility==Visibility.Visible)return;
        int selected=current;bool wasAnimated=animate;
        RestoreResidentScenes("sidebar-toggle");RestoreSidebarGeometry();sidebarCollapsed=!sidebarCollapsed;
        ApplyCompactShell();
        // Rebuild native scenes once for the new geometry, never on ordinary navigation.
        if(selected is >=0 and <8&&residentRequested){
            animate=false;if(current!=0)Switch(0);residentRetryAfter=0;UpdateLayout();
            if(ResidentCanPrepare())PrepareResidentScenes(selected);
            if(current!=selected)Switch(selected);
            animate=wasAnimated;ResidentAnimationChanged();
        }
        if(IsActive)logoToggle?.Focus();
    }
}
public sealed class InventoryNameWidthConverter : System.Windows.Data.IValueConverter
{
    public object Convert(object value,System.Type targetType,object parameter,System.Globalization.CultureInfo culture)=>value is double w&&double.IsFinite(w)?w:double.Parse(parameter.ToString()!,System.Globalization.CultureInfo.InvariantCulture);
    public object ConvertBack(object value,System.Type targetType,object parameter,System.Globalization.CultureInfo culture)=>throw new NotSupportedException();
}
