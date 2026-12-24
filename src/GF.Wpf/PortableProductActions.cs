using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace GerenciadorAplicativos;

sealed partial class Product
{
    readonly ProductActionTicket actionTicket=new();
    Border? actionPane;
    Button? actionEntry;
    readonly bool retainedFooterRequested=V269AdminSessionLauncher.PresentationEnabled("--gf-cenas-footer-retido");
    readonly bool measureFooter=Environment.GetCommandLineArgs().Contains("--gf-cenas-interativo-ensaio");
    readonly SceneAccess footerAccess=new(){Active=false};
    FooterActionSlot? footerActionSlot;
    long footerVisibilityBytes;
    // A stable slot preserves the existing footer footprint and keeps all
    // hidden input paths closed without Visibility's subtree invalidation.
    sealed class FooterActionSlot:Decorator
    {
        bool active;
        bool pendingPeerUpdate;
        sealed class SlotPeer(FooterActionSlot host):System.Windows.Automation.Peers.FrameworkElementAutomationPeer(host)
        {
            protected override List<System.Windows.Automation.Peers.AutomationPeer>? GetChildrenCore()=>host.active?base.GetChildrenCore():null;
            protected override bool IsOffscreenCore()=>!host.active||base.IsOffscreenCore();
            protected override bool IsControlElementCore()=>false;
            protected override bool IsContentElementCore()=>false;
        }
        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer()=>new SlotPeer(this);
        void RefreshPeer(){pendingPeerUpdate=false;System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(this)?.InvalidatePeer();}
        public void Select(bool value)
        {
            if(active==value && Clip==(value?null:Geometry.Empty))return;
            active=value;
            Clip=value?null:Geometry.Empty;
            if(Child is Button button && button.Focusable!=value)button.Focusable=value;
            if(!pendingPeerUpdate&&System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(this)!=null)
            {
                pendingPeerUpdate=true;Dispatcher.InvokeAsync(RefreshPeer,System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }
    }
    StackPanel? actionBody;
    TextBlock? actionTitle;
    System.Windows.Shapes.Path? actionHeaderIcon;
    int actionPage=-1;
    int actionView;
    sealed record OperationRecord(Guid Id,int Page,string ActionId,DateTime At,string Title,string Detail,string Result);
    readonly List<OperationRecord> operationLog=new();
    readonly HashSet<Guid> dismissedInlineResults=new();
    readonly Dictionary<int,OperationRecord> recent=new();
    sealed record ResidualOffer(Guid OperationId,IntegratedResidualPlan Plan,DateTimeOffset Expires);
    ResidualOffer? residueOffer;
    bool ResidueCurrent(Guid operationId)=>residueOffer is { } o&&o.OperationId==operationId&&o.Expires>DateTimeOffset.UtcNow&&
        recent.TryGetValue(1,out var record)&&record.Id==operationId&&IntegratedResidualCleanup.ValidPlan(o.Plan);
    void ReviewResidualCleanup(Guid operationId)
    {
        if(current!=1||maintaining||!ResidueCurrent(operationId)||residueOffer is not { } offer)return;
        var plan=offer.Plan;
        var targets=plan.Files.Select(f=>f.Path).Concat(plan.Directories.Select(d=>d.Path)).Concat(plan.Keys.Select(k=>k.Hive+" | "+k.View+" | "+k.Subkey)).ToArray();
        string detail=plan.Context.App.Name+" • "+plan.Context.App.Version+"\n"+PortableResidualInspection.Format(plan)+"\n"+
            string.Join("\n",targets.Take(30))+(targets.Length>30?"\nMais "+(targets.Length-30)+" itens nos locais exclusivos verificados.":"")+
            "\nDados pessoais e itens compartilhados permanecem protegidos. Uma nova instalação ou alteração cancela a limpeza.";
        ReviewAction("GFResidualCleanup","Limpar resíduos da desinstalação",operationId.ToString("N"),detail,
            run=>Task.Run(async ()=>{
                if((DiagnosticTrace.LogFilePath=="(indisponivel)"&&(GfTesterProfile.Enabled||!DiagnosticTrace.Start()))||!DiagnosticTrace.Write(IntegratedResidualCleanup.Audit(plan.Context.App,"consent","confirmed")))
                    return "Diário indisponível. Nenhuma limpeza iniciada.";
                OperationPhase(1,run,"Revalidando identidade, arquivos e registro.");
                var result=await IntegratedResidualCleanup.DeleteAsync(plan,true,
                    ()=>Task.FromResult(PortableRegisteredUninstall.Capture()),audit:line=>{if(!DiagnosticTrace.Write(line))throw new System.IO.IOException("Diário indisponível.");});
                return (result.Verified?"Limpeza confirmada após verificação independente.":"Limpeza parcial ou bloqueada; itens não confirmados preservados.")+
                    $" Arquivos: {result.Files}; pastas: {result.Directories}; chaves: {result.Keys}; preservados: {result.Preserved}; falhas: {result.Failed}.";
            }),expectedResidue:operationId);
    }
    UIElement? returnFocus;
    bool reviewing;
    IDisposable? reviewPreparation;
    CancellationTokenSource? driverSnapshotHistoryRun;
    GfNativeData.Row? driverConsultationRow;
    readonly PortableStartupSelection startupSelection=new();
    PortableStartupCard? startupActionCard;
    CancellationTokenSource? driverOfferRun;
    void CancelDriverOffer()
    {
        driverOfferRun?.Cancel();
        driverOfferRun=null;
    }
    void InvalidateDriverConsultation(GfNativeData.Row? selected)
    {
        if(driverConsultationRow!=null&&!ReferenceEquals(driverConsultationRow,selected))
            CloseActionPane();
    }
    void CancelDriverSnapshotHistory()
    {
        var run=driverSnapshotHistoryRun;
        driverSnapshotHistoryRun=null;
        run?.Cancel();
    }
    void DisposeReviewPreparation(){var saved=reviewPreparation;reviewPreparation=null;saved?.Dispose();}
    int runningPage=-1,runningStamp=-1;
    string runningTitle="",runningDetail="",phaseText="";
    double? phasePercent;
    GfMeterKind runningMeterKind=GfMeterKind.Progress;
    static GfMeterKind OperationMeterKind(string actionId)=>actionId is "GFRemoveApp" or "GFRemoveRegisteredExe" or "GFResidualCleanup" or "GFRemoveMsix" or "GFDriverUninstall"?GfMeterKind.InvertedProgress:GfMeterKind.Progress;
    ScrollViewer? actionScroll;
    ProgressBar? operationBar;
    Action? repaintWait;
    TextBlock? operationStatus,operationPercent;
    Button? historyEntry;
    readonly Dictionary<int,Button> contextHistories=new();
    Button ContextPanelButton(int page,string title,string id,Action action)
    {
        var button=new SceneGuardButton{Content=title,MinHeight=32,Padding=new Thickness(7,2,7,2),Margin=new Thickness(0,3,0,3)};
        StyleAction(button);AutomationProperties.SetAutomationId(button,id);
        button.Click+=(_,_)=>{if(current==page&&SceneAccess.Allowed(button)&&GfTesterProfile.AllowsCommand(id))action();};
        return button;
    }
    Button ContextHistoryButton(int page)
    {
        var b=ContextPanelButton(page,"Histórico","GFContextHistory"+page,ShowOperationHistory);
        b.Visibility=operationLog.Any(x=>x.Page==page)?Visibility.Visible:Visibility.Collapsed;
        contextHistories[page]=b;return b;
    }
    void RefreshContextHistories()
    {
        foreach(var (page,button) in contextHistories)
        {
            var visibility=operationLog.Any(x=>x.Page==page)?Visibility.Visible:Visibility.Collapsed;
            if(button.Visibility!=visibility)button.Visibility=visibility;
        }
    }

    void SetupProductActions(DockPanel shell,Grid surface)
    {
        if(!compactShell)
        {
        actionEntry=retainedFooterRequested?new SceneGuardButton():new Button();
        actionEntry.Content="Ações";actionEntry.Width=104;actionEntry.Height=26;actionEntry.Margin=new Thickness(3);actionEntry.Visibility=retainedFooterRequested?Visibility.Visible:Visibility.Hidden;
        StyleAction(actionEntry);
        AutomationProperties.SetAutomationId(actionEntry,"GFProductActions");
        actionEntry.Click+=(_,_)=>{if(SceneAccess.Allowed(actionEntry)&&current is 1 or 2 or 5 or 6)OpenProductActions();};
        shell.Children.Remove(status);
        var footer=new Grid{MinHeight=32};
        status.VerticalAlignment=VerticalAlignment.Center;status.Margin=new Thickness(10,3,230,3);
        actionEntry.HorizontalAlignment=HorizontalAlignment.Right;
        historyEntry=NewAction("Histórico","GFOperationHistory",ShowOperationHistory);
        historyEntry.Visibility=Visibility.Collapsed;
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        actions.Children.Add(historyEntry);
        if(retainedFooterRequested)
        {
            footerActionSlot=new FooterActionSlot{Child=actionEntry};
            SceneAccess.SetGate(actionEntry,footerAccess);
            footerActionSlot.Select(false);
            actions.Children.Add(footerActionSlot);
        }
        else actions.Children.Add(actionEntry);
        footer.Children.Add(status);footer.Children.Add(actions);
        DockPanel.SetDock(footer,Dock.Bottom);shell.Children.Insert(0,footer);
        }
        actionTitle=new TextBlock{FontWeight=FontWeights.SemiBold,FontSize=19,TextWrapping=TextWrapping.Wrap,Foreground=Brushes.White};
        actionBody=new StackPanel{Margin=new Thickness(0,8,12,0)};
        var panel=new DockPanel();
        var header=new DockPanel();
        var close=NewAction("Voltar","GFActionBack",CloseActionPane);close.Margin=new Thickness(0,0,12,0);
        DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
        actionHeaderIcon=new System.Windows.Shapes.Path{Width=21,Height=21,Stretch=Stretch.Uniform,StrokeThickness=1.9,StrokeLineJoin=PenLineJoin.Round,
            VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0),Visibility=Visibility.Collapsed,IsHitTestVisible=false};
        DockPanel.SetDock(actionHeaderIcon,Dock.Left);header.Children.Add(actionHeaderIcon);header.Children.Add(actionTitle);
        DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);
        actionScroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=actionBody};
        panel.Children.Add(actionScroll);
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==System.Windows.Input.Key.Escape && actionPane?.IsVisible==true)
            {
                e.Handled=true;
                CloseActionPane();
            }
        };
        Closing+=(_,_)=>{CancelDriverSnapshotHistory();CancelDriverOffer();actionTicket.Cancel();DisposeReviewPreparation();};
        actionPane=new Border{Width=333,Margin=new Thickness(0,203,31,27),Padding=new Thickness(18,14,6,14),CornerRadius=new CornerRadius(13),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Stretch,
            Background=new SolidColorBrush(Color.FromRgb(21,27,35)),BorderBrush=Brushes.SlateGray,
            BorderThickness=new Thickness(1),Visibility=Visibility.Collapsed,Child=panel};
        actionTitle.SetResourceReference(TextBlock.ForegroundProperty,"GFE3E6E9");
        actionPane.SetResourceReference(Border.BackgroundProperty,"GF202327");
        actionPane.SetResourceReference(Border.BorderBrushProperty,"GF59626A");
        AutomationProperties.SetAutomationId(actionPane,"GFProductActionPane");
        Panel.SetZIndex(actionPane,20);surface.Children.Add(actionPane);
    }

    static void StyleAction(Button button)
    {
        button.SetResourceReference(Control.BackgroundProperty,"GF363C42");
        button.SetResourceReference(Control.ForegroundProperty,"GFE3E6E9");
        button.SetResourceReference(Control.BorderBrushProperty,"GF59626A");
    }
    static Button NewAction(string text,string id,Action click)
    {
        var b=new Button{Content=text,MinHeight=32,Padding=new Thickness(7,2,7,2),Margin=new Thickness(0,3,0,3)};
        StyleAction(b);AutomationProperties.SetAutomationId(b,id);
        if(!GfTesterProfile.AllowsCommand(id))
        {
            b.IsEnabled=false;b.ToolTip=GfTesterProfile.RestrictedMessage;
            AutomationProperties.SetHelpText(b,GfTesterProfile.RestrictedMessage);
            ToolTipService.SetShowOnDisabled(b,true);
        }
        else b.Click+=(_,_)=>{if(GfTesterProfile.AllowsCommand(id))click();};
        return b;
    }
    void ButtonAction(string text,string id,Action click)=>actionBody!.Children.Add(NewAction(text,id,click));
    void ExplainAction(string text)
    {
        var message=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(0,3,0,6)};
        message.SetResourceReference(TextBlock.ForegroundProperty,"GFE3E6E9");
        actionBody!.Children.Add(message);
    }
    Border PanelRule()
    {
        var rule=new Border{Height=1,Opacity=.65,Margin=new Thickness(0,12,0,10),IsHitTestVisible=false};
        rule.SetResourceReference(Border.BackgroundProperty,"GF59626A");return rule;
    }
    TextBlock PaneText(string text,double size,bool bold,string resource="GFE3E6E9")
    {
        var t=new TextBlock{Text=text,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap};
        t.SetResourceReference(TextBlock.ForegroundProperty,resource);return t;
    }
    void StageHeader(string statusLabel,string title,string detail,bool waiting)
    {
        actionBody!.Children.Add(PaneText(title==QualityTitle?"TESTE DE REDE · HTTPS":"OPERAÇÃO LOCAL · WINDOWS",13,false,"GFB9C6D2"));
        actionBody.Children.Add(PanelRule());
        var badgeText=PaneText(statusLabel,14,true);
        var dot=new System.Windows.Shapes.Ellipse{Width=10,Height=10,Margin=new Thickness(0,0,9,0),VerticalAlignment=VerticalAlignment.Center};
        dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,waiting?"GFFDC044":"GF72C4ED");
        var badgeRow=new StackPanel{Orientation=Orientation.Horizontal};badgeRow.Children.Add(dot);badgeRow.Children.Add(badgeText);
        var badge=new Border{Child=badgeRow,CornerRadius=new CornerRadius(8),Padding=new Thickness(9,10,9,10),Margin=new Thickness(0,5,0,12),BorderThickness=new Thickness(1)};
        badge.SetResourceReference(Border.BackgroundProperty,"GF24272B");badge.SetResourceReference(Border.BorderBrushProperty,"GF565C62");
        actionBody.Children.Add(badge);
        var task=PaneText(title,18,true);task.Margin=new Thickness(0,4,0,8);actionBody.Children.Add(task);
        var desc=PaneText(detail,14,false,"GFB9C6D2");desc.Margin=new Thickness(0,0,0,8);actionBody.Children.Add(desc);
    }
    void AppendInlineHistory(int page,Guid? excluded=null)
    {
        if(actionBody==null)return;
        var records=operationLog.Where(r=>r.Page==page).Take(4).Where(r=>r.Id!=excluded&&!dismissedInlineResults.Contains(r.Id)).ToArray();
        if(records.Length==0)return;
        var section=new StackPanel();AutomationProperties.SetAutomationId(section,"GFInlineHistory");
        section.Children.Add(PanelRule());section.Children.Add(PaneText("Resultados anteriores",15,true));
        foreach(var item in records)
        {
            var block=new StackPanel{Margin=new Thickness(0,8,0,0)};
            var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            var text=new StackPanel{Margin=new Thickness(0,0,8,0)};
            text.Children.Add(PaneText(item.Title,14,true));
            var result=PaneText(item.Result,13,false,"GFB9C6D2");result.Margin=new Thickness(0,3,0,0);text.Children.Add(result);
            var dismiss=NewAction("Dispensar","GFInlineDismiss"+item.Id.ToString("N"),()=>{
                if(actionPage!=page)return;dismissedInlineResults.Add(item.Id);section.Children.Remove(block);
                if(section.Children.Count==2)actionBody.Children.Remove(section);
            });
            dismiss.FontSize=12;dismiss.MinHeight=30;dismiss.VerticalAlignment=VerticalAlignment.Top;
            Grid.SetColumn(dismiss,1);row.Children.Add(text);row.Children.Add(dismiss);
            block.Children.Add(row);block.Children.Add(PanelRule());section.Children.Add(block);
        }
        actionBody.Children.Add(section);
    }
    void ShowOperationHistory()
    {
        if(maintaining||current is <1 or >6)return;
        PresentAction("Histórico • "+pages[current]);
        foreach(var item in operationLog.Where(x=>x.Page==current))
        {
            ExplainAction(item.At.ToString("HH:mm:ss")+" • "+item.Title);
            ExplainAction(item.Detail);ExplainAction(item.Result);
        }
    }
    void ArrangeContextPane()
    {
        if(actionPane==null)return;
        // Details and action modes occupy the same authored right-hand region.
        bool compact=preparedAppsRoot.Width<1400;
        double width=compact?(672+(compactShell&&sidebarCollapsed?SidebarGain:0)):333;
        if(actionPane.Width!=width)actionPane.Width=width;
        var margin=new Thickness(0,203,compact?Math.Max(31,preparedAppsRoot.Width-972):31,27);
        if(actionPane.Margin!=margin)actionPane.Margin=margin;
    }
    void PresentAction(string title)
    {
        RestoreResidentScenes("action-pane");
        CancelDriverOffer();
        CancelDriverSnapshotHistory();
        driverConsultationRow=null;
        startupActionCard=null;
        if(actionPane?.Visibility!=Visibility.Visible)
            returnFocus=System.Windows.Input.Keyboard.FocusedElement as UIElement;
        reviewing=false;
        DisposeReviewPreparation();
        actionTicket.Cancel();
        repaintWait=null;operationBar=null;operationStatus=operationPercent=null;
        actionView++;actionPage=current;actionTitle!.Text=title;actionBody!.Children.Clear();
        if(actionHeaderIcon!=null)
        {
            string? shape=title switch{
                "Confirmação da ação"=>"M10,1 L18,4 V10 Q18,15 10,20 Q2,15 2,10 V4 Z M6,10 L9,13 L14,7",
                "Operação em andamento"=>"M18,4 A8,8 0 0 0 3,9 M18,1 V7 H12 M2,16 A8,8 0 0 0 17,11 M2,19 V13 H8",
                "Resultado da ação"=>"M4,2 H13 L18,7 V20 H4 Z M13,2 V7 H18 M7,11 H15 M7,15 H15",_=>null};
            if(shape==null)actionHeaderIcon.Visibility=Visibility.Collapsed;
            else
            {
                actionHeaderIcon.Data=Geometry.Parse(shape);actionHeaderIcon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,title=="Confirmação da ação"?"GF63C9B7":"GF72C4ED");
                actionHeaderIcon.Visibility=Visibility.Visible;
            }
        }
        ArrangeContextPane();actionPane!.Visibility=Visibility.Visible;
        actionScroll?.ScrollToTop();
    }
    void CloseActionPane()
    {
        CancelDriverOffer();
        CancelDriverSnapshotHistory();
        driverConsultationRow=null;
        startupActionCard=null;
        if(actionPage<0)return;
        bool restore=reviewing && actionPage==current && recent.ContainsKey(current);
        if(reviewing)PortableDiagnosticSession.Operation(actionPage,"cancelado");
        actionTicket.Cancel();
        DisposeReviewPreparation();
        reviewing=false;
        actionView++;actionPage=-1;
        if(actionPane is not null)actionPane.Visibility=Visibility.Collapsed;
        var focus=returnFocus;
        returnFocus=null;
        if(focus is {IsVisible:true,IsEnabled:true} && focus.Focusable)focus.Focus();
        else if(current>=0)nav[Math.Min(current,7)].Focus();
        if(restore)ShowResult(recent[current]);
    }
    void ProductActionsPage(int next)
    {
        if(historyEntry!=null)
        {
            bool found=false;
            foreach(var record in operationLog)if(record.Page==next){found=true;break;}
            var visibility=found?Visibility.Visible:Visibility.Collapsed;
            if(historyEntry.Visibility!=visibility)historyEntry.Visibility=visibility;
        }
        long footerStart=measureFooter?GC.GetAllocatedBytesForCurrentThread():0;
        if(actionEntry is not null)
        {
            bool eligible=next is 1 or 2 or 5 or 6;
            if(footerActionSlot!=null)
            {
                if(footerAccess.Active!=eligible)
                {
                    // If keyboard focus was in the departing slot, transfer to
                    // the current navigation button before making it non-focusable.
                    if(!eligible&&actionEntry.IsKeyboardFocusWithin&&IsActive)NavigationButton(Math.Min(next,7)).Focus();
                    footerAccess.Active=eligible;
                    footerActionSlot.Select(eligible);
                }
            }
            else
            {
                var visibility=eligible?Visibility.Visible:Visibility.Hidden;
                if(actionEntry.Visibility!=visibility)actionEntry.Visibility=visibility;
            }
        }
        if(measureFooter)footerVisibilityBytes=GC.GetAllocatedBytesForCurrentThread()-footerStart;
        if(actionPage!=next&&actionPane is {Visibility:Visibility.Visible})
        {
            returnFocus=nav[Math.Min(next,7)];
            CloseActionPane();
        }
        if(next==runningPage)ShowRunning();
        else if(recent.TryGetValue(next,out var pending))ShowResult(pending);
        if(next==7)_=RefreshGeneralSettings();
    }

    void OpenProductActions()
    {
        if(current is 1 or 2 && inventoryReadActive[current]){State(current,"Consulta em andamento; ações temporariamente bloqueadas.");return;}
        if(maintaining){State(current,"Outra operação está em andamento.");return;}
        actionTicket.Cancel();
        int page=current;
        PresentAction(pages[page]+" • ações");
        switch(page)
        {
            case 1: _=ShowAppActions();break;
            case 2: ShowDriverActions();break;
            case 5:
                ExplainAction("Pesquisa explícita do Windows Update. Só software, com seleção individual.");
                ButtonAction("Pesquisar ofertas de software","GFScanSoftware",()=>_=ShowSoftwareOffers());break;
            case 6: ShowStartupActions();break;
        }
    }

    bool InView(int page,int stamp)=>current==page&&actionPage==page&&actionView==stamp;

    WindowsUpdateScan? latestSoftwareScan;
    (Guid Id,string Text)? latestSoftwareHistory;
    static Task<WindowsUpdateScan> ReadSoftwareOffers()
    {
        return WindowsUpdateClient.ScanAsync();
    }
    static Task<string> ReadSoftwareHistory()
    {
        return WindowsUpdateClient.ReadHistoryAsync();
    }

    void ShowResult(OperationRecord record)
    {
        PresentAction("Resultado da ação");
        StageHeader("Resultado registrado",record.Title,record.Detail,false);
        ExplainAction(record.Result);
        if(record.ActionId=="GFScanSoftware" && latestSoftwareScan is { } scan)
        {
            if(scan.RebootRequired==false)ShowOfferChoices(scan);
            else foreach(var offer in scan.Offers.Take(30))ExplainAction(offer.Title+" "+offer.Kb);
            if(scan.Offers.Count>30)ExplainAction("Exibindo as primeiras 30 ofertas desta consulta; selecione outras pela interface oficial do Windows Update.");
        }
        if(record.ActionId=="GFWindowsUpdateHistory" && latestSoftwareHistory is { } history && history.Id==record.Id)
            ExplainAction(history.Text);
        if(record.Page==1&&ResidueCurrent(record.Id))ButtonAction("Revisar limpeza de resíduos","GFReviewResidualCleanup",()=>ReviewResidualCleanup(record.Id));
        ButtonAction("Dispensar","GFDismissResult",()=>{
            if(current!=record.Page||!recent.TryGetValue(record.Page,out var visible)||visible.Id!=record.Id)return;
            if(residueOffer?.OperationId==record.Id)residueOffer=null;
            recent.Remove(record.Page);dismissedInlineResults.Add(record.Id);CloseActionPane();
        });
        ButtonAction("Histórico","GFPanelHistory",ShowOperationHistory);
        AppendInlineHistory(record.Page,record.Id);
    }

    void UpdateOperationMeterVisual()
    {
        if(operationBar==null)return;
        var selected=(V269Theme)theme;
        var frame=GfMeterScale.Frame(runningMeterKind,phasePercent,selected,state:phasePercent.HasValue?GfMeterState.Running:GfMeterState.Indeterminate);
        PortableMonitorWindow.ApplyGfMeter(operationBar,frame,selected);
    }
    void ShowRunning()
    {
        PresentAction("Operação em andamento");
        StageHeader("Executando operação",runningTitle,runningDetail,false);
        operationBar=new ProgressBar{Height=11,IsIndeterminate=!phasePercent.HasValue,Value=phasePercent??0,
            Margin=new Thickness(0,6,0,8)};
        // The shared gauge template has no indeterminate state. Keep its measured
        // fill for real percentages and animate only a segment during waits.
        var bar=operationBar;
        void PaintWait()
        {
            bar.ApplyTemplate();
            if(bar.Template.FindName("PART_Indicator",bar) is not FrameworkElement fill)return;
            if(fill.Clip is RectangleGeometry old && !old.IsFrozen)old.BeginAnimation(RectangleGeometry.RectProperty,null);
            if(!bar.IsIndeterminate||!bar.IsVisible)
            {
                fill.ClearValue(ClipProperty);
                return;
            }
            double width=bar.ActualWidth;
            if(width<=0)return;
            double span=width*.28;
            var clip=new RectangleGeometry(new Rect(0,0,span,bar.Height),4,4);
            fill.Clip=clip;
            if(!SystemParameters.ClientAreaAnimation)return;
            var movement=new System.Windows.Media.Animation.RectAnimation(
                new Rect(0,0,span,bar.Height),new Rect(width-span,0,span,bar.Height),
                new Duration(TimeSpan.FromMilliseconds(950)))
            {
                AutoReverse=true,RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever
            };
            clip.BeginAnimation(RectangleGeometry.RectProperty,movement);
        }
        bar.IsVisibleChanged+=(_,_)=>PaintWait();
        bar.SizeChanged+=(_,_)=>PaintWait();
        repaintWait=PaintWait;
        UpdateOperationMeterVisual();
        AutomationProperties.SetAutomationId(operationBar,"V269PanelProgress");
        AutomationProperties.SetName(operationBar,"Progresso da operação");
        var phase=new Grid();phase.ColumnDefinitions.Add(new ColumnDefinition());phase.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        operationStatus=PaneText(phaseText,14,false,"GFB9C6D2");
        AutomationProperties.SetAutomationId(operationStatus,"GFOperationPhase");
        operationPercent=PaneText(phasePercent.HasValue?$"{phasePercent.Value:0}%":"",14,true);
        Grid.SetColumn(operationPercent,1);phase.Children.Add(operationStatus);phase.Children.Add(operationPercent);
        actionBody!.Children.Add(phase);actionBody.Children.Add(operationBar);
        ExplainAction("Você pode navegar pelas abas sem perder o acompanhamento. O progresso é informado pelo motor quando disponível.");
        if(runningCleanupCancellation is { } cleanupCancellation)
            ButtonAction("Cancelar","GFCancelCleanup",()=>{if(ReferenceEquals(runningCleanupCancellation,cleanupCancellation))cleanupCancellation.Cancel();});
        if(runningDiagnosticCancellation is { } cancellation)
            ButtonAction("Cancelar consulta","GFCancelRepairDiagnostic",()=>{if(ReferenceEquals(runningDiagnosticCancellation,cancellation))cancellation.Cancel();});
        AppendInlineHistory(runningPage);
    }

    void ReviewAction(string actionId,string title,string identity,string detail,Func<int,Task<string>> execute,GfNativeData.Row? expectedRow=null,Func<bool>? refreshAfter=null,IDisposable? preparation=null,PortableStartupCard? expectedStartup=null,Func<IntegratedResidualPlan?>? residualAfter=null,Guid? expectedResidue=null,Action? afterComplete=null)
    {
        if(maintaining||reviewing||(current is 1 or 2 && inventoryReadActive[current])){preparation?.Dispose();return;}
        if(!GfTesterProfile.AllowsCommand(actionId)){preparation?.Dispose();State(current,GfTesterProfile.RestrictedMessage);return;}
        PresentAction("Confirmação da ação");
        reviewPreparation=preparation;
        startupActionCard=expectedStartup;
        reviewing=true;
        int page=current,stamp=actionView;
        actionTicket.Arm(actionId,identity,page,DateTimeOffset.UtcNow);
        StageHeader("Aguardando autorização",title,detail,true);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,4)};
        var cancel=NewAction("Cancelar","GFRejectAction",CloseActionPane);cancel.Width=125;cancel.Margin=new Thickness(0,0,8,0);
        var confirm=NewAction("Confirmar","GFAcceptAction",async ()=>{
            if(maintaining||!InView(page,stamp)||!IsVisible||(page is 1 or 2&&inventoryReadActive[page]))return;
            if(!GfTesterProfile.AllowsCommand(actionId)){actionTicket.Cancel();CloseActionPane();return;}
            if(!actionTicket.Take(actionId,identity,page,DateTimeOffset.UtcNow))
            {
                CloseActionPane();State(page,"Confirmação expirada. Revise a operação novamente.");return;
            }
            if(expectedResidue is {} residueId&&!ResidueCurrent(residueId)){CloseActionPane();State(page,"Revisão de resíduos expirou ou mudou.");return;}
            if(page==1&&expectedResidue is null&&!((actionId=="GFInstallReviewedMsi"&&expectedRow is null&&identity.StartsWith("msi:",StringComparison.Ordinal))||(actionId=="GFInstallReviewedRuntime"&&expectedRow is null&&identity=="msi:vc14")||(expectedRow is null&&PortableFreshExe.CatalogAction(actionId,identity)))&&(Get<ListBox>(1,"LocalInventory").SelectedItem is not GfNativeData.Row selected||
                selected.IsStale||!selected.CanReview||selected.Identity!=identity||
                (expectedRow!=null&&!ReferenceEquals(selected,expectedRow))))
            {
                PresentAction("Aplicativos");ExplainAction("A seleção mudou; nenhuma operação iniciada.");return;
            }
            if(actionId=="GFStartupToggle"&&(page!=6||expectedStartup is null||!startupSelection.CanReview(expectedStartup)))
            {
                PresentAction("Inicialização");ExplainAction("A seleção mudou; nenhuma operação iniciada.");return;
            }
            // Take ownership before ShowRunning replaces the review panel.
            var acceptedPreparation=reviewPreparation;reviewPreparation=null;
            residueOffer=null;
            var activeRow=page is 1 or 2&&actionId is not ("GFInstallReviewedMsi" or "GFInstallReviewedRuntime" or "GFInstallFreshExe")?Get<ListBox>(page,"LocalInventory").SelectedItem as GfNativeData.Row:null;
            activeRow?.SetCurrentActionBusy(true);
            maintaining=true;
            PortableDiagnosticSession.Operation(page,"confirmado");
            PortableDiagnosticSession.Operation(page,"inicio");
            var operationId=Guid.NewGuid();
            runningPage=page;runningTitle=title;runningDetail=detail;
            runningMeterKind=OperationMeterKind(actionId);
            phaseText="Executando…";phasePercent=null;
            string result;
            try
            {
                ShowRunning();
                int run=runningStamp=actionView;
                Log($"operation {operationId:N} {actionId} {page} start");
                result=await execute(run);
            }
            catch(Exception ex) when(ex is not OutOfMemoryException)
            {
                result="Operação não confirmada ("+ex.GetType().Name+"). Confira o estado antes de tentar novamente.";
                PortableDiagnosticSession.Failure("OPERACAO.FALHA",ex);
            }
            finally{acceptedPreparation?.Dispose();}
            try
            {
                if(refreshers.ContainsKey(page)&&refreshAfter?.Invoke()!=false)
                {
                    await RefreshInventory(page);
                    if(state[page].StartsWith("Falha na consulta",StringComparison.Ordinal))
                        result+=" • Lista desatualizada: "+state[page];
                }
            }
            catch(Exception ex) when(ex is not OutOfMemoryException)
            {
                result+=" • Falha ao reler inventário: "+ex.GetType().Name;
            }
            finally {activeRow?.SetCurrentActionBusy(false);maintaining=false;PortableDiagnosticSession.Operation(page,"fim");}
            if(residualAfter?.Invoke() is {} candidate&&IntegratedResidualCleanup.ValidPlan(candidate))
                residueOffer=new(operationId,candidate,DateTimeOffset.UtcNow.AddMinutes(10));
            CompletePanelOperation(operationId,page,actionId,title,detail,result);
            afterComplete?.Invoke();
        });
        confirm.Width=125;confirm.Margin=new Thickness(0,0,8,0);cancel.Margin=new Thickness(0);confirm.SetResourceReference(Control.BackgroundProperty,"GF225875");confirm.SetResourceReference(Control.BorderBrushProperty,"GF60C5FF");
        actions.Children.Add(confirm);actions.Children.Add(cancel);
        actionBody!.Children.Add(actions);cancel.Focus();
        AppendInlineHistory(page);
    }

    void CompletePanelOperation(Guid operationId,int page,string actionId,string title,string detail,string result,string? summary=null,bool showIfCurrent=true)
    {
        runningPage=runningStamp=-1;runningMeterKind=GfMeterKind.Progress;
        PortableDiagnosticSession.Operation(page,"resultado");
        var record=new OperationRecord(operationId,page,actionId,DateTime.Now,title,detail,result);
        operationLog.Insert(0,record);
        recent[page]=record;
        Log($"operation {operationId:N} {actionId} {page} end");
        if(operationLog.Count>100){dismissedInlineResults.Remove(operationLog[100].Id);operationLog.RemoveAt(100);}
        if(historyEntry!=null)historyEntry.Visibility=operationLog.Any(x=>x.Page==current)?Visibility.Visible:Visibility.Collapsed;
        if(compactShell)RefreshContextHistories();
        State(page,summary??result);
        if(showIfCurrent&&current==page)ShowResult(record);
        NotifyTrayResult();

    }

    void ShowReviewedMsiCatalog()
    {
        if(maintaining||inventoryReadActive[1]||current!=1)return;
        PresentAction("Catálogo de instalações verificadas");
        int stamp=actionView;
        ExplainAction("Receitas revisadas, pacotes oficiais, sem instaladores desconhecidos. Nenhuma instalação iniciada.");
        _=LoadCatalog();
        async Task LoadCatalog()
        {
            try
            {
                var options=await Task.Run(()=>PortableReviewedMsi.Catalog.Select(r=>
                    (Package:r,Missing:PortableReviewedMsi.MissingPrerequisite(r),Plan:PortableReviewedMsi.Prepare(r,null))).ToArray());
                if(!InView(1,stamp))return;
                foreach(var family in PortableFreshExe.Families)
                {
                    ExplainAction(family.Name+" • instalador oficial");
                    if(await Task.Run(()=>PortableFreshExe.AbsentFor(family)))
                    {
                        if(!InView(1,stamp))return;
                        ButtonAction("Consultar instalação do "+family.Name,
                            family==PortableFreshExe.Krita?"GFQueryFreshExe":"GFQueryFreshExe"+family.Id.Replace(".",""),()=>_=ShowFreshExe(family));
                    }
                    else ExplainAction(family.Name+" presente ou ausência não comprovada.");
                }
                foreach(var option in options)
                {
                    ExplainAction(option.Package.ProductName+" • "+option.Package.Publisher);
                    if(option.Missing is {} missing)
                    {
                        ExplainAction("Pré-requisito: "+missing);
                        if(missing.StartsWith("Visual C++",StringComparison.Ordinal))
                        ButtonAction("Preparar Visual C++","GFInstallReviewedRuntime",()=>ReviewAction(
                            "GFInstallReviewedRuntime","Preparar dependências","msi:vc14",
                            "Instalar somente as versões Microsoft Visual C++ x64/x86 ausentes? São dependências compartilhadas de vários programas, preservadas após desinstalações. O Windows pode solicitar UAC.",
                            run=>Task.Run(()=>PortableReviewedMsi.InstallRuntimesAsync((phase,pct)=>OperationPhase(1,run,phase,pct)))));
                    }
                    else if(option.Plan is {} plan)
                        ButtonAction("Instalar "+option.Package.Family,"GFInstallReviewedMsi",()=>ReviewAction(
                            "GFInstallReviewedMsi","Instalar aplicativo","msi:"+plan.Package.Id,
                            "Instalar "+plan.Package.ProductName+" em modo silencioso? "+(ReviewedMsiRemovalFirst.UsesReviewedSelfIssued(plan.Package)?"Pacote oficial com certificado autoassinado; integridade autenticada pelo catálogo Microsoft e identidade MSI. Nenhum certificado será instalado. ":PortableReviewedMsi.IsMariaDb(plan.Package)?"Somente binários, sem criar banco ou serviço e sem componentes de terceiros. ":"")+"O GF valida origem, assinatura, código MSI e dependências. O Windows pode solicitar UAC.",
                            run=>Task.Run(()=>PortableReviewedMsi.ExecuteAsync(plan,(phase,pct)=>OperationPhase(1,run,phase,pct)))));
                    else ExplainAction("Instalação existente, inventário incompleto ou diretório residual; consulte a lista.");
                }
            }
            catch(Exception ex) when(ex is not OutOfMemoryException){if(InView(1,stamp))ExplainAction("Catálogo não confirmado: "+ex.GetType().Name);}
        }
    }
    async Task ShowFreshExe(PortableFreshExe.Family family)
    {
        if(maintaining||current!=1)return;
        PresentAction("Instalação oficial do "+family.Name);int stamp=actionView;
        ExplainAction("Consultando catálogo autenticado. Nenhuma instalação iniciada.");
        try
        {
            using var ct=new CancellationTokenSource(TimeSpan.FromSeconds(60));
            var offer=await Task.Run(()=>PortableFreshExe.QueryForAsync(family,ct.Token));
            if(!InView(1,stamp))return;
            if(offer is null){ExplainAction("Oferta ou ausência do aplicativo não comprovada.");return;}
            ExplainAction(family.Name+" "+offer.Version+" • "+(family.Profile is not null?"perfil revisado (sem player, sem alterar associações); pacote sem assinatura, SHA-256 oficial e catálogo autenticado.":"instalação silenciosa x64."));
            string tag=PortableFreshExe.ActionTag(family);
            ButtonAction("Instalar "+family.Name+" "+offer.Version,tag,()=>ReviewAction(tag,"Instalar aplicativo","fresh:"+family.Id,
                (family.Profile is not null?"Instalar "+family.Name+" "+offer.Version+" no perfil revisado sem player, sem alterar associações? O pacote não é assinado: o GF confere SHA-256 oficial e catálogo Microsoft. Configurações novas seguem o perfil informado.":"Instalar "+family.Name+" "+offer.Version+"? O GF verifica assinatura, integridade e identidade; recursos de usuário existentes não serão removidos pelo GF."),
                run=>Task.Run(()=>PortableFreshExe.ExecuteForAsync(family,offer,(p,v)=>OperationPhase(1,run,p,v)))));
        }
        catch(Exception ex) when(ex is not OutOfMemoryException){if(InView(1,stamp))ExplainAction("Consulta não confirmada: "+ex.GetType().Name);}
    }
    async Task ShowAppActions(bool? removeOnly=null)
    {
        if(removeOnly is null)ButtonAction("Catálogo de instalação","GFReviewedMsiCatalog",ShowReviewedMsiCatalog);
        var row=Get<ListBox>(1,"LocalInventory").SelectedItem as GfNativeData.Row;
        if(row?.Identity is not { Length:>0 } id){ExplainAction("Selecione um aplicativo do inventário.");return;}
        if(!row.CanReview){ExplainAction(row.IsStale?"Fotografia anterior. Clique em Verificar para reler o inventário.":row.Name+" • MSIX • Somente inventário do usuário atual.");return;}
        if(row.TerminalUpdate is {} terminal){if(removeOnly!=true)await ShowTerminalUpdate(row,terminal);return;}
        if(row.MsixRemoval is {} package){await ShowMsixRemoval(row,package,removeOnly);return;}
        int stamp=actionView;
        ExplainAction("Conferindo identidade local…");
        try
        {
            var data=await Task.Run(()=>{
                var inv=PortableAppActions.Scan();
                var a=PortableAppActions.Resolve(inv,id);
                return (App:a,
                    Remove:a is not null&&PortableAppActions.CanRemove(a,inv),
                    SharedEditions:a is not null&&PortableAppActions.SharedSevenZipEditions(a,inv.Items),
                    MsiUpdate:a is null?null:PortableReviewedMsi.Catalog.Select(r=>PortableReviewedMsi.Prepare(r,a)).FirstOrDefault(p=>p!=null));
            });
            if(!InView(1,stamp)||!ReferenceEquals(Get<ListBox>(1,"LocalInventory").SelectedItem,row))return;
            if(data.App is not { } app){ExplainAction("Inventário incompleto ou identidade não confirmada.");return;}
            ExplainAction(app.Name+" • "+app.Version+" • "+app.Publisher);
            if(removeOnly!=true)
            {
            if(data.MsiUpdate is {} msiPlan)
            {
                row.SetAppPublishedVersion(true);
                ButtonAction("Atualizar para "+msiPlan.Package.Version,"GFUpdateReviewedMsi",()=>ReviewAction(
                    "GFUpdateReviewedMsi","Atualizar aplicativo",id,
                    "Atualizar "+msiPlan.Package.Family+" para "+msiPlan.Package.Version+" silenciosamente, preservando os dados? "+(ReviewedMsiRemovalFirst.For(msiPlan.Package)!=null?"O fabricante exige remover a versão anterior. O GF valida previamente os dois pacotes, prepara recuperação e não altera a confiança do Windows.":"O código de produto pode mudar; a família MSI deve permanecer a mesma."),
                    run=>Task.Run(()=>PortableReviewedMsi.ExecuteAsync(msiPlan,(phase,pct)=>OperationPhase(1,run,phase,pct),reliability.RecordUpdateAttempt)),row));
            }
            ButtonAction("Consultar versão na fonte oficial","GFAppOfficialVersion",()=>_=ShowAppOfficialVersion(row,app));
            }
            if(removeOnly==false)return;
            if(data.Remove)ButtonAction("Desinstalar MSI","GFRemoveApp",()=>{
                IntegratedResidualPlan? residue=null;
                ReviewAction("GFRemoveApp","Desinstalar aplicativo",
                    id,"Remover "+app.Name+" "+app.Version+"? "+(PortableReviewedMsi.MariaDbSensitive(app)?"O GF exige preservação do diretório do banco de dados e não executará limpeza automática nele. Mantenha um backup.":"O instalador pode remover dados. Após confirmação de ausência o GF oferecerá revisão separada de resíduos elegíveis."),
                    run=>Task.Run(()=>PortableAppActions.RemoveAsync(app,phase=>OperationPhase(1,run,phase),x=>residue=x,reliability.RecordUninstallStage)),
                    expectedRow:row,residualAfter:()=>residue);
            });
            else if(!data.SharedEditions&&PortableRegisteredUninstall.CanOffer(app))
                ButtonAction("Revisar desinstalador EXE registrado","GFReviewRegisteredExe",()=>_=ShowRegisteredRemoval(row,app));
            else ExplainAction(data.SharedEditions
                ?"Há mais de uma edição do 7-Zip. As instalações podem compartilhar arquivos; remoção isolada bloqueada."
                :"Remoção disponível somente para uma instalação registrada, única e não protegida.");
        }
        catch(Exception ex) when(ex is not OutOfMemoryException){if(InView(1,stamp))ExplainAction("Identidade bloqueada: "+ex.GetType().Name);}
    }

    async Task ShowRegisteredRemoval(GfNativeData.Row row,PortableApp app)
    {
        if(maintaining||!row.CanAppRemoveReview||!ReferenceEquals(Get<ListBox>(1,"LocalInventory").SelectedItem,row))return;
        PresentAction("Verificar desinstalador registrado");
        int stamp=actionView;
        ExplainAction("Conferindo inventário, relações, arquivo e assinatura. Nenhuma execução iniciada.");
        PortableRegisteredUninstall? plan=null;
        try
        {
            plan=await Task.Run(()=>PortableRegisteredUninstall.Prepare(app));
            if(!InView(1,stamp)||!ReferenceEquals(Get<ListBox>(1,"LocalInventory").SelectedItem,row)||!row.CanAppRemoveReview)return;
            var owned=plan;
            IntegratedResidualPlan? residue=null;
            ReviewAction("GFRemoveRegisteredExe","Confirmar desinstalação registrada",app.InventoryId,owned.Review,
                run=>Task.Run(()=>owned.ExecuteAsync(phase=>OperationPhase(1,run,phase),x=>residue=x,reliability.RecordUninstallStage)),expectedRow:row,preparation:plan,residualAfter:()=>residue);
            plan=null;
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            if(InView(1,stamp))ExplainAction("Desinstalador não autorizado: "+ex.GetType().Name+". Nenhuma execução iniciada.");
        }
        finally{plan?.Dispose();}
    }

    async Task ShowAppOfficialVersion(GfNativeData.Row row,PortableApp app)
    {
        if(maintaining||!ReferenceEquals(Get<ListBox>(1,"LocalInventory").SelectedItem,row))return;
        PresentAction("Versão publicada");
        int stamp=actionView;
        bool Current()=>InView(1,stamp)&&!row.IsStale&&row.CanReview&&ReferenceEquals(Get<ListBox>(1,"LocalInventory").SelectedItem,row);
        row.SetAppPublishedVersion(false);
        ExplainAction("Consultando fontes oficiais e catálogo autenticado da Microsoft; nenhum instalador será baixado.");
        try
        {
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var result=await Task.Run(async ()=>{
                var inv=PortableAppActions.Scan();
                var evidence=await PortableAppOfficial.QueryAsync(app,inv,timeout.Token);
                var fresh=PortableAppActions.Scan();
                bool same=PortableAppActions.Resolve(fresh,app.InventoryId)==app;
                var reviewed=same?PortableReviewedExe.Prepare(app,evidence):null;
                bool update=same&&PortableAppActions.CanUpdate(app,fresh);
                PortableAutomaticDiscovery.Evidence? automatic=null;
                if(same&&reviewed is null&&!(update&&PortableAppOfficial.MatchesSevenZip(evidence,PortableSevenZipPolicy.Target,DateTimeOffset.UtcNow)))
                {
                    using var catalogTimeout=new CancellationTokenSource(TimeSpan.FromSeconds(60));
                    automatic=await PortableAutomaticDiscovery.QueryAsync(app,catalogTimeout.Token);
                }
                return (Evidence:same?evidence:null,Update:update,Reviewed:reviewed,Automatic:automatic);
            });
            if(!Current())return;
            row.SetAppPublishedVersion(PortableAppOfficial.HasFreshPublishedUpdate(result.Evidence,DateTimeOffset.UtcNow)||PortableAutomaticExecution.CanOffer(result.Automatic));
            if(result.Evidence is not {} evidence){ExplainAction("Inventário incompleto ou identidade alterada. Consulte novamente.");return;}
            if(result.Automatic is not {Version.Length:>0})
            {
                ExplainAction(evidence.Match.EvidenceLabel);
                ExplainAction(evidence.Match.StateLabel);
            }
            foreach(var source in evidence.Match.Observations)
                ExplainAction(source.Provider+" • "+source.Version+" • "+source.EvidenceKind);
            foreach(var diagnostic in evidence.Scan.Diagnostics.Where(d=>d.Status!="ok"))
                ExplainAction(diagnostic.Provider+" • consulta indisponível");
            if(evidence.Match.Observations.Count==0&&result.Automatic is not {Version.Length:>0})ExplainAction("Nenhuma versão confiável confirmada nesta consulta.");
            if(result.Update&&PortableAppOfficial.MatchesSevenZip(evidence,PortableSevenZipPolicy.Target,DateTimeOffset.UtcNow))
                ButtonAction("Atualizar para 7-Zip "+PortableSevenZipPolicy.TargetLabel,"GFUpdateApp",()=>ReviewAction("GFUpdateApp","Atualizar aplicativo",
                    app.InventoryId,"Baixar e verificar a receita oficial fixada de "+app.Name+". O Windows pode pedir autorização; feche o aplicativo antes.",
                    run=>Task.Run(()=>PortableAppActions.UpdateAsync(app,(phase,pct)=>OperationPhase(1,run,phase,pct),reliability.RecordUpdateAttempt)),row));
            else if(result.Reviewed is {} plan)
                ButtonAction("Atualizar para "+plan.Recipe.Version,"GFUpdateReviewedExe",()=>ReviewAction("GFUpdateReviewedExe","Atualizar aplicativo",
                    app.InventoryId,"Atualizar "+plan.Recipe.ProductName+" para "+plan.Recipe.Version+"? Feche o aplicativo e programas que usam seus arquivos. O GF verifica assinatura, versão e identidade; o Windows pode solicitar UAC.",
                    run=>Task.Run(()=>PortableReviewedExe.UpdateAsync(plan,(phase,pct)=>OperationPhase(1,run,phase,pct),reliability.RecordUpdateAttempt)),row));
            else if(result.Automatic is {} catalog)
            {
                if(catalog.Version.Length>0)
                {
                    ExplainAction(catalog.Provider+" • "+catalog.Version);
                    if(PortableAutomaticExecution.CanOffer(catalog))
                      {
                          ExplainAction("Candidato silencioso: identidade e catálogo autenticados; o pacote será verificado antes da execução.");
                          if(ReviewedInnoProfiles.IsOffer(catalog))
                              ExplainAction("Pacote sem assinatura digital; SHA-256 publicado pelo fornecedor e confirmado pelo catálogo Microsoft. Componentes e configurações atuais vinculados à confirmação.");
                          ButtonAction("Atualizar para "+catalog.Version,"GFUpdateAutomaticExe",()=>ReviewAction("GFUpdateAutomaticExe","Atualizar aplicativo",
                              app.InventoryId,(ReviewedInnoProfiles.IsOffer(catalog)?"Atualizar "+app.Name+" para "+catalog.Version+" preservando componentes e opções atuais? O instalador não é assinado; o GF confere SHA-256 oficial e catálogo Microsoft, sem alterar a proteção do Windows. Feche programas que utilizam esses arquivos.":"Atualizar "+app.Name+" para "+catalog.Version+"? Feche o aplicativo. O GF verificará o pacote e preservará a confirmação até a releitura da instalação."),
                              run=>Task.Run(()=>PortableAutomaticExecution.ExecuteAsync(app,catalog,(phase,pct)=>OperationPhase(1,run,phase,pct),reliability.RecordUpdateAttempt)),row));
                      }
                      else ExplainAction(catalog.SilentCandidate?"Candidato silencioso ainda sem política revisada.":"Versão consultiva; nenhuma execução autorizada.");
                }
                else ExplainAction("Catálogo autenticado: nenhuma atualização elegível confirmada.");
                if(!PortableAutomaticExecution.CanOffer(catalog))
                      ExplainAction(catalog.Assessment=="vendor_sensitive_operation"?"Instalador exige análise específica de proteção e dados.":ApplicationCapabilitySnapshot.Reason(catalog.Assessment));
            }
            else ExplainAction("Consulta informativa. Nenhuma receita de instalação direta confirmada.");
        }
        catch(Exception ex) when(ex is not OutOfMemoryException){if(Current())ExplainAction("Consulta não confirmada: "+ex.GetType().Name);}
        finally{if(Current())GfNativeData.RefreshEvidenceOrdering(Get<TextBox>(1,"V269AppsSearch"));}
    }

    static bool IsAdministrator()
    {
        using var identity=System.Security.Principal.WindowsIdentity.GetCurrent();
        return new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }

    void ShowDriverActions()
    {
        if(!GfTesterProfile.DriverInterventionsAllowed){ExplainAction("Inventário de drivers: somente consulta nesta edição.");return;}
        ButtonAction("Comparar histórico local de inventário","GFDriverSnapshotHistory",()=>_=ShowDriverSnapshotHistory());
        ButtonAction("Gerenciar pacotes locais","GFDriverLocalPackages",()=>_=ShowStagedDriverPackages());
        var row=Get<ListBox>(2,"LocalInventory").SelectedItem as GfNativeData.Row;
        if(row?.Identity is not {Length:>0} device){ExplainAction("Selecione um dispositivo identificado.");return;}
        if(!row.IsStale&&row.DriverEvidence!=null)
            ButtonAction("Evidências do dispositivo","GFDriverDeviceEvidence",()=>ShowDriverDeviceEvidence(row));
        if(!row.CanReview){ExplainAction("Inventário de drivers anterior, parcial ou sem identificação válida. Somente leitura; clique em Verificar para reler.");return;}
        ExplainAction(row.Name+" • "+row.Version+" • "+row.Publisher);
        ButtonAction("Histórico de instalação (Windows)","GFDriverInstallationHistory",()=>ShowDriverInstallationHistory(row));
        ButtonAction("Consultar oferta oficial","GFDriverOfficial",()=>_=ShowDriverOffers(device));
        ButtonAction("Verificar backup e remoção OEM","GFDriverPackageReview",()=>_=ShowDriverPackage(device));
        ButtonAction("Consultar backups OEM","GFDriverBackups",()=>_=ShowDriverBackups());

    }

    void ShowDriverDeviceEvidence(GfNativeData.Row row)
    {
        if(!GfTesterProfile.DriverInterventionsAllowed)return;
        if(maintaining||current!=2||actionPage!=2||row.IsStale||
            !ReferenceEquals(Get<ListBox>(2,"LocalInventory").SelectedItem,row)||row.DriverEvidence is not {} evidence)return;
        PresentAction("Drivers • evidências do dispositivo");
        driverConsultationRow=row;
        ExplainAction(row.Name+" • "+row.Version+" • "+row.Publisher);
        ExplainAction(evidence.Coverage);
        ExplainAction("PnP: "+evidence.Pnp);
        ExplainAction("Presença: "+evidence.Presence);
        ExplainAction(evidence.Association);
        ExplainAction("Associação local: "+evidence.Binding);
        ExplainAction("Driver Store: "+evidence.Store);
        ExplainAction("Assinatura relatada pelo Windows: "+evidence.Signature);
        ExplainAction(PortableDriverDeviceEvidence.Limit);
    }

    async Task ShowDriverSnapshotHistory()
    {
        if(!GfTesterProfile.DriverInterventionsAllowed)return;
        if(maintaining||current!=2||actionPage!=2)return;
        PresentAction("Drivers • histórico local de inventário");
        int stamp=actionView;
        using var run=CancellationTokenSource.CreateLinkedTokenSource(hardwareStop.Token);
        run.CancelAfter(TimeSpan.FromMinutes(2));
        driverSnapshotHistoryRun=run;
        ExplainAction("Comparando uma nova consulta WMI com a fotografia local anterior. Somente hashes e contagens; nenhum driver será alterado.");
        ButtonAction("Cancelar consulta","GFDriverSnapshotHistoryCancel",CloseActionPane);
        try
        {
            var result=await Task.Run(()=>PortableDriverSnapshotHistory.CaptureAndRecord(run.Token),run.Token);
            if(!InView(2,stamp)||!ReferenceEquals(driverSnapshotHistoryRun,run))return;
            actionBody!.Children.Clear();
            if(run.IsCancellationRequested)
            {
                ExplainAction("Consulta cancelada ou tempo esgotado. Nenhum resultado tardio exibido.");
                return;
            }
            ExplainAction(result.Message);
            if(result.Saved&&!string.IsNullOrWhiteSpace(result.Timeline))ExplainAction(result.Timeline);
            ExplainAction("Comparação de fotografias de inventário. Não prova instalação, desinstalação ou remoção de pacotes.");
        }
        catch(OperationCanceledException)
        {
            if(InView(2,stamp)&&ReferenceEquals(driverSnapshotHistoryRun,run))
                ExplainAction("Consulta cancelada ou tempo esgotado.");
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            if(InView(2,stamp)&&ReferenceEquals(driverSnapshotHistoryRun,run))
                ExplainAction("Histórico local indisponível; consulta não confirmada.");
        }
        finally
        {
            if(ReferenceEquals(driverSnapshotHistoryRun,run))driverSnapshotHistoryRun=null;
        }
    }

    void ShowDriverInstallationHistory(GfNativeData.Row row)
    {
        if(!GfTesterProfile.DriverInterventionsAllowed)return;
        if(maintaining||current!=2||actionPage!=2||!row.CanReview||row.IsStale||
            !ReferenceEquals(Get<ListBox>(2,"LocalInventory").SelectedItem,row))return;
        PresentAction("Drivers • histórico de instalação");
        driverConsultationRow=row;
        ExplainAction(row.Name+" • "+row.Version+" • "+row.Publisher);
        var report=row.DriverHistory;
        if(report is null)
        {
            ExplainAction("Histórico Windows indisponível nesta fotografia. Verifique novamente para atualizar.");
            return;
        }
        ExplainAction("Fonte: setupapi.dev.log • INF: "+report.Inf);
        ExplainAction(report.Coverage);
        foreach(var item in report.Lines)ExplainAction(item.Display);
        ExplainAction(PortableDriverHistoryView.Limit);
    }

    bool DriverViewIsCurrent(string device,int stamp)
    {
        bool Valid()=>InView(2,stamp)&&Get<ListBox>(2,"LocalInventory").SelectedItem is GfNativeData.Row r&&
            r.CanReview&&!r.IsStale&&string.Equals(r.Identity,device,StringComparison.OrdinalIgnoreCase);
        return Dispatcher.CheckAccess()?Valid():Dispatcher.Invoke(Valid);
    }

    void OperationPhase(int page,int stamp,string text,double? percent=null)
    {
        void Apply()
        {
            if(runningPage!=page||runningStamp!=stamp)return;
            phaseText=text;
            phasePercent=percent is >=0 and <=100?percent:null;
            if(current!=page||actionPage!=page||operationStatus==null||operationBar==null)return;
            operationStatus.Text=text;
            if(operationPercent!=null)operationPercent.Text=phasePercent.HasValue?$"{phasePercent.Value:0}%":"";
            bool changed=operationBar.IsIndeterminate==phasePercent.HasValue;
            operationBar.IsIndeterminate=!phasePercent.HasValue;
            operationBar.Value=phasePercent??0;
            UpdateOperationMeterVisual();
            if(changed)repaintWait?.Invoke();
            State(page,text);
        }
        if(Dispatcher.CheckAccess())Apply();
        else _=Dispatcher.BeginInvoke(Apply);
    }

    async Task ShowDriverPackage(string device)
    {
        if(!GfTesterProfile.DriverInterventionsAllowed)return;
        if(maintaining)return;
        maintaining=true;
        var colorRow=Get<ListBox>(2,"LocalInventory").SelectedItem as GfNativeData.Row;
        colorRow?.SetDriverRemovalAllowed(false);
        PresentAction("Driver Store • verificar pacote");
        int stamp=actionView;
        ExplainAction("Verificando identidade OEM, vínculos e possibilidade de backup.");
        try
        {
            using var search=new CancellationTokenSource(TimeSpan.FromMinutes(3));
            var snapshot=await Task.Run(()=>DriverStoreAudit.CaptureWithPackages(search.Token),search.Token);
            var found=snapshot.Items.Where(x=>string.Equals(x.DeviceId,device,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
            if(!DriverViewIsCurrent(device,stamp))return;
            if(snapshot.Partial||found is not [var entry]){ExplainAction("Inventário parcial ou dispositivo não confirmado.");return;}
            ExplainAction(entry.DeviceName+" • "+entry.InfName);
            if(!IsAdministrator()){ExplainAction("Backup e remoção exigem sessão elevada.");return;}
            if(DriverRecoveryVault.CanExport(snapshot,entry))ButtonAction("Revisar exportação do backup","GFDriverBackup",()=>
                ReviewAction("GFDriverBackup","Exportar backup OEM",device+"|"+entry.InfName,
                    "Exportar uma cópia conferida de "+entry.InfName+" no cofre local do GF, sem alterar o driver?",async run=>{
                        using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(5));
                        var r=await DriverRecoveryVault.ExportAsync(snapshot,entry,true,()=>DriverViewIsCurrent(device,run),stop.Token);
                        return r.Message+(r.Folder is { } folder?" • "+folder:"");
                    }));
            var removal=DriverSilentUninstall.Evaluate(snapshot,entry);
            if(colorRow is not null&&ReferenceEquals(Get<ListBox>(2,"LocalInventory").SelectedItem,colorRow))colorRow.SetDriverRemovalAllowed(removal.Allowed);
            if(removal.Allowed)ButtonAction("Revisar remoção OEM","GFDriverUninstall",()=>ReviewAction("GFDriverUninstall","Remover pacote OEM",
                device+"|"+entry.InfName,
                "Remover somente "+entry.InfName+" de "+entry.DeviceName+" após backup conferido? Sem remoção forçada e sem reinício automático.",
                async run=>{
                    var r=await DriverSilentUninstall.Execute(snapshot,entry,true,()=>DriverViewIsCurrent(device,run),
                        text=>OperationPhase(2,run,text));
                    return r.State+": "+r.Message+(r.BackupPath is { } path?" • Backup: "+path:"");
                }));
            else ExplainAction(removal.Reason);
        }
        catch(Exception ex) when(ex is not OutOfMemoryException){if(InView(2,stamp))ExplainAction("Verificação não confirmada: "+ex.GetType().Name);}
        finally{maintaining=false;}
    }

    async Task ShowStagedDriverPackages()
    {
        if(!GfTesterProfile.DriverInterventionsAllowed||maintaining)return;
        PresentAction("Drivers • pacotes locais");
        int stamp=actionView;
        ExplainAction("Inclusão de INF assinado no Driver Store, sem ativação em dispositivos. Remoção limitada aos pacotes incluídos pelo GF, sem vínculos PnP e com backup verificado.");
        if(!IsAdministrator()){ExplainAction("Exige sessão elevada.");return;}
        ButtonAction("Selecionar pacote INF","GFDriverSelectLocalInf",()=>_=ReviewLocalDriverInf(stamp));
        try
        {
            var staged=await Task.Run(DriverStagedPackages.Browse);
            if(!InView(2,stamp))return;
            // Joint review is explicit and lists every OEM; it does not loosen
            // the individual shared-dependency guard.
            if(staged.Length is >1 and <=32)
            {
                var ids=staged.Select(x=>x.Id).ToArray();
                ButtonAction("Revisar remoção conjunta","GFDriverRemoveStagedGroup",()=>ReviewAction(
                    "GFDriverRemoveStagedGroup","Remover grupos locais",string.Join("|",ids),
                    "Remover somente estes OEMs: "+string.Join(", ",staged.SelectMany(x=>x.Owned).Select(x=>x.PublishedInf))+
                    "\nTodos terão backup verificado; nenhum dispositivo será desinstalado.",
                    async run=>{
                        using var life=new CancellationTokenSource(TimeSpan.FromMinutes(20));
                        bool Current()=>Dispatcher.CheckAccess()?InView(2,run):Dispatcher.Invoke(()=>InView(2,run));
                        var result=await Task.Run(()=>DriverStagedPackages.RemoveGroupAsync(ids,true,Current,life.Token));
                        return result.Message;
                    }));
            }
            foreach(var item in staged.Take(30))
            {
                ExplainAction(item.OriginalInf+" • "+item.PublishedInf+" • "+item.Signer);
                ButtonAction("Revisar remoção de "+item.PublishedInf,"GFDriverRemoveStaged",()=>ReviewAction(
                    "GFDriverRemoveStaged","Remover pacote local",item.Id.ToString("N"),
                    "Remover os OEMs novos deste grupo: "+string.Join(", ",item.Owned.Select(x=>x.PublishedInf))+"? Backup de todos, sem desinstalar dispositivos.",
                    async run=>{
                        using var life=new CancellationTokenSource(TimeSpan.FromMinutes(20));
                        bool Current()=>Dispatcher.CheckAccess()?InView(2,run):Dispatcher.Invoke(()=>InView(2,run));
                        var result=await Task.Run(()=>DriverStagedPackages.RemoveAsync(item.Id,true,Current,life.Token));
                        return result.Message;
                    }));
            }
        }
        catch(Exception ex) when(ex is not OutOfMemoryException){if(InView(2,stamp))ExplainAction("Cofre indisponível: "+ex.Message);}
    }

    async Task ReviewLocalDriverInf(int stamp)
    {
        if(!GfTesterProfile.DriverInterventionsAllowed||!IsAdministrator()||!InView(2,stamp)||maintaining)return;
        var picker=new Microsoft.Win32.OpenFileDialog { Filter="Pacote de driver (*.inf)|*.inf", CheckFileExists=true, Multiselect=false };
        if(picker.ShowDialog(this)!=true||!InView(2,stamp))return;
        string file=picker.FileName;
        using var life=new CancellationTokenSource(TimeSpan.FromMinutes(2));
        DriverLocalInf[] graph;
        try{graph=await Task.Run(()=>DriverCopyInfGraph.Inspect(file,life.Token));}
        catch(Exception ex) when(ex is not OutOfMemoryException){if(InView(2,stamp))ExplainAction("INF ou dependência não confirmada: "+ex.Message);return;}
        if(!InView(2,stamp))return;
        string reviewed=DriverCopyInfGraph.Digest(graph);
        ReviewAction("GFDriverStageLocal","Incluir pacote local",reviewed,
            string.Join("\n",graph.Select(x=>x.Name+" • "+x.Signer))+"\nIncluir o INF e dependências CopyINF assinadas no Driver Store, sem ativar dispositivos? O Windows validará os arquivos.",
            async run=>{
                using var actionLife=new CancellationTokenSource(TimeSpan.FromMinutes(20));
                bool Current()=>Dispatcher.CheckAccess()?InView(2,run):Dispatcher.Invoke(()=>InView(2,run));
                var result=await Task.Run(()=>DriverStagedPackages.StageAsync(file,reviewed,true,Current,actionLife.Token));
                return result.Message;
            });
    }
    async Task ShowDriverBackups()
    {
        if(!GfTesterProfile.DriverInterventionsAllowed)return;
        if(maintaining)return;
        maintaining=true;
        PresentAction("Drivers • backups locais");
        int stamp=actionView;
        try
        {
            var vault=await Task.Run(()=>DriverRecoveryVault.BrowseBackups());
            if(!InView(2,stamp))return;
            ExplainAction(vault.Partial?"Consulta parcial; resultados são somente informativos.":"A consulta não autoriza instalar ou reassociar drivers.");
            foreach(var item in vault.Items.Take(30))
            {
                ExplainAction(item.PublishedInf+" • "+item.Message);
                if(vault.Partial||item.State!=DriverBackupCatalogState.Valid||!IsAdministrator())continue;
                ButtonAction("Revisar inclusão no Driver Store","GFDriverStage",()=>ReviewAction("GFDriverStage","Incluir backup OEM no Driver Store",
                    item.Folder,"Incluir somente o INF verificado deste backup? Isso não instala no dispositivo e não reassocia o driver.",
                    async run=>{
                        using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(5));
                        bool Current()=>Dispatcher.CheckAccess()?InView(2,run):Dispatcher.Invoke(()=>InView(2,run));
                        var r=await DriverRecoveryVault.StageAsync(item.Folder,true,Current,stop.Token);
                        return r.Message+(r.RequiresReconciliation?" • Requer nova conferência.":"");
                    }));
            }
        }
        catch(Exception ex) when(ex is not OutOfMemoryException){if(InView(2,stamp))ExplainAction("Cofre não confirmado: "+ex.GetType().Name);}
        finally{maintaining=false;}
    }

    async Task ShowDriverOffers(string device)
    {
        if(!GfTesterProfile.DriverInterventionsAllowed)return;
        if(maintaining)return;
        maintaining=true;
        if(Get<ListBox>(2,"LocalInventory").SelectedItem is not GfNativeData.Row target ||
            !target.CanReview||!string.Equals(target.Identity,device,StringComparison.OrdinalIgnoreCase)){maintaining=false;return;}
        target.ShowOffers(null);
        PresentAction("Drivers • Windows Update");
        driverConsultationRow=target;
        int stamp=actionView;
        ExplainAction("Conferindo inventário e oferta oficial, sem instalar…");
        using var search=CancellationTokenSource.CreateLinkedTokenSource(hardwareStop.Token);
        search.CancelAfter(TimeSpan.FromMinutes(3));
        driverOfferRun=search;
        bool Current()=>InView(2,stamp)&&ReferenceEquals(driverOfferRun,search)&&
            ReferenceEquals(target,Get<ListBox>(2,"LocalInventory").SelectedItem)&&target.CanReview&&!target.IsStale;
        try
        {
            var inventory=await Task.Run(()=>DriverStoreAudit.CaptureWithPackages(search.Token),search.Token);
            var selected=inventory.Items.Where(d=>string.Equals(d.DeviceId,device,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
            if(!Current())return;
            search.Token.ThrowIfCancellationRequested();
            if(inventory.Partial||selected.Length!=1){ExplainAction("Inventário parcial ou dispositivo ambíguo; não é possível concluir ausência de ofertas.");return;}
            var official=await DriverOfficialLookup.Start(inventory,search.Token).WaitAsync(search.Token);
            if(!Current())return;
            search.Token.ThrowIfCancellationRequested();
            var report=await Task.Run(()=>PortableDriverOfferReviewView.Create(inventory,selected[0],official,search.Token),search.Token);
            if(!Current())return;
            search.Token.ThrowIfCancellationRequested();
            target.ShowOffers(report,IsAdministrator());
            ExplainAction(report.Summary);
            ExplainAction(report.Classification);
            ExplainAction(report.Coverage);
            foreach(var line in report.Lines)
            {
                ExplainAction(line.Title+" • revisão "+line.Revision);
                ExplainAction(line.Reason);
                if(line.Choice is not {} choice)continue;
                if(!IsAdministrator()){ExplainAction("Instalação G3.2 exige sessão elevada.");continue;}
                ButtonAction("Revisar instalação OEM","GFDriverReview",()=>ReviewAction("GFDriverReview","Instalar driver oficial",
                    choice.UpdateId+"@"+choice.Revision+"|"+choice.DeviceId,
                    choice.Title+" • revisão "+choice.Revision+"\nDispositivo: "+choice.DeviceId+
                    "\nVocê autoriza instalar esta oferta neste Windows físico? Backup OEM verificado e diário são obrigatórios. Pode exigir reinício, sem rollback automático.",
                    run=>RunDriverOffer(inventory,selected[0],choice,run)));
            }
        }
        catch(OperationCanceledException){if(Current())ExplainAction("Consulta cancelada ou tempo esgotado; nenhuma oferta concluída.");}
        catch(Exception ex) when(ex is not OutOfMemoryException){if(Current())ExplainAction("Consulta não confirmada: "+ex.GetType().Name);}
        finally
        {
            if(ReferenceEquals(driverOfferRun,search))driverOfferRun=null;
            maintaining=false;
            if(InView(2,stamp))GfNativeData.RefreshEvidenceOrdering(Get<TextBox>(2,"Itemgfn0037"));
        }
    }

    async Task<string> RunDriverOffer(DriverInventoryResult inventory,DriverInventoryEntry selected,DriverUpdatePilotChoice choice,int stamp)
    {
        if(!IsAdministrator()||!DriverG32RecoveryTicket.CanOffer(inventory,selected,choice)||!DriverG32RecoveryTicket.TryBeginOperation())
            return "Gate G3.2 bloqueou a instalação.";
        try
        {
            var acceptedAt=DateTimeOffset.UtcNow;
            using var life=new CancellationTokenSource(TimeSpan.FromMinutes(20));
            bool Current()=>DriverViewIsCurrent(choice.DeviceId,stamp);
            var backup=await DriverG32RecoveryTicket.PrepareAsync(inventory,selected,choice,Current,life.Token);
            if(backup.Ticket is not { } ticket)return backup.Reason;
            using var journal=new DriverUpdatePilotFileJournal(DriverUpdatePilotFileJournal.SuggestedPath);
            var approval=new DriverUpdatePilotApproval(choice.UpdateId,choice.Revision,choice.DeviceId,
                true,false,acceptedAt){PhysicalWindowsApproved=true};
            var result=await DriverUpdatePilot.Execute(choice,approval,new DriverWuaNativeBackend(),journal,life.Token,
                stillCurrent:Current,progress:text=>OperationPhase(2,stamp,text),recovery:ticket);
            return result.State+": "+result.Reason+" • Backup OEM: "+ticket.BackupFolder;
        }
        finally{DriverG32RecoveryTicket.EndOperation();}
    }

    // These five adapters only invoke the original read-only domain motors.
    static (string Summary,string Report) ReadAudioDiagnosis()
    {
        var result=AudioOutputDiagnostic.Read();
        return (result.Summary,result.Describe());
    }
    static (string Summary,string Report) ReadPrinterDiagnosis()
    {
        var result=PrinterQueueDiagnostic.Evaluate(DetailedHardware.ReadLocalWmi(
            "SELECT PrinterStatus, ExtendedPrinterStatus, DetectedErrorState FROM Win32_Printer WHERE Default = TRUE",
            "PrinterStatus","ExtendedPrinterStatus","DetectedErrorState"));
        return (result.Summary,result.Describe());
    }
    static (string Summary,string Report) ReadUsbDiagnosis()
    {
        var observations=new List<UsbPnpObservation>();
        var snapshot=MaintenanceAudit.ReadPnpDevices((id,present,code)=>{
            if(UsbPnpDiagnostic.IsUsbInstance(id))observations.Add(new(id,present,code));
        });
        var result=UsbPnpDiagnostic.Evaluate(observations,snapshot.Partial||!snapshot.Supported);
        return (result.Summary,result.Describe());
    }
    static (string Summary,string Report) ReadChipsetDiagnosis()
    {
        var result=ChipsetPnpDiagnostic.Evaluate(DriverInventory.Capture(CancellationToken.None));
        return (result.Summary,result.Describe());
    }
    static (string Summary,string Report) ReadBlueScreenDiagnosis()
    {
        var result=BlueScreenEventLog.Read();
        return (result.Summary,result.Describe());
    }

    readonly Dictionary<string,Task<(string Summary,string Report)>> deviceReads=new();
    async Task ShowDeviceDiagnosis(string actionId,string title,string detail,Func<(string Summary,string Report)> read)
    {
        if(maintaining||reviewing||current!=4)return;
        maintaining=true;
        var id=Guid.NewGuid();
        runningPage=4;runningTitle=title;runningDetail=detail;
        phaseText="Consultando o Windows…";phasePercent=null;
        ShowRunning();
        runningStamp=actionView;
        Log($"operation {id:N} {actionId} 4 start");
        Text(4,"Itemgfn0086",title);
        Text(4,"Itemgfn0089",detail);
        Text(4,"Itemgfn0091","Consultando…");
        string result,summary;
        try
        {
            // Like the original WinForms timeout, keep the read task until it
            // completes, so another click cannot launch duplicate native work.
            if(!deviceReads.TryGetValue(actionId,out var query)||query.IsCompleted)
            {
                if(query?.IsFaulted==true)_=query.Exception;
                deviceReads[actionId]=query=Task.Run(read);
            }
            (summary,result)=await query.WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch(TimeoutException)
        {
            summary="Consulta ainda em andamento; resultado inconclusivo.";
            result=summary+" O Windows ainda não respondeu. Consulte novamente após a leitura terminar.";
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            summary="Consulta inconclusiva.";
            result=$"{summary} {ex.GetType().Name} (0x{ex.HResult:X8}).";
        }
        finally{maintaining=false;}
        result+="\n\nNenhuma configuração alterada.";
        Text(4,"Itemgfn0091",summary);
        CompletePanelOperation(id,4,actionId,title,detail,result,summary,
            showIfCurrent:actionPage==4&&actionPane?.Visibility==Visibility.Visible);
    }

    internal static (string Summary,string Report) DescribeNetworkDiagnosis(NetworkScan scan)
    {
        bool warning=scan.HasWarnings||scan.Checks.Any(c=>c.State=="Atenção");
        bool incomplete=scan.Checks.Count==0||scan.Checks.Any(c=>c.State is not ("OK" or "Atenção"));
        string summary=incomplete?(warning?"Diagnóstico parcial, com alertas.":"Diagnóstico parcial ou inconclusivo."):
            warning?"Diagnóstico de rede com alertas.":"Sem falhas nos testes disponíveis.";
        string advice=NetworkDiagnostics.SuggestTargetedRepair(scan) switch
        {
            "flush-dns"=>"Dois nomes de teste não resolveram. O diagnóstico original sugere avaliar o cache DNS.",
            "network-repair-winsock"=>"DNS respondeu e os dois testes TCP falharam. O diagnóstico original sugere avaliar Winsock.",
            _=>"Nenhum reparo orientado identificado com as evidências disponíveis."
        };
        return (summary,string.Join(Environment.NewLine,new[]{summary,"",
            string.Join(Environment.NewLine,scan.Checks.Select(c=>$"{c.Name} [{c.State}]: {c.Detail}")),"",
            advice,"Diagnóstico consultivo; o teste TCP/443 não verifica TLS nem comprova acesso geral à Internet.",
            "Nenhuma configuração alterada. Reparar rede exige diagnóstico recente e confirmação explícita."}));
    }

    async Task ShowNetworkDiagnosis()
    {
        if(!GfTesterProfile.NetworkDiagnosticsAllowed)return;
        if(maintaining||reviewing||current!=4)return;
        maintaining=true;
        InvalidateRepairNetwork();
        const string title="Analisar rede";
        const string detail="Consultar adaptador, gateway, ICMP, DNS e TCP/443 nos destinos de teste Microsoft e Cloudflare. Sem alterações.";
        var id=Guid.NewGuid();
        runningPage=4;runningTitle=title;runningDetail=detail;
        phaseText="Consultando adaptador, gateway e destinos de teste…";phasePercent=null;
        ShowRunning();
        runningStamp=actionView;
        Log($"operation {id:N} V269RepairCommand2 4 start");
        Text(4,"Itemgfn0086",title);
        Text(4,"Itemgfn0089",detail);
        Text(4,"Itemgfn0091","Consultando…");
        string result,summary;
        try
        {
            var scan=await Task.Run(NetworkDiagnostics.AnalyzeAsync);
            (summary,result)=DescribeNetworkDiagnosis(scan);
            StoreRepairNetwork(scan);
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            summary="Diagnóstico de rede inconclusivo.";
            result=$"{summary} {ex.GetType().Name} (0x{ex.HResult:X8}). Nenhuma configuração alterada.";
        }
        finally{maintaining=false;}
        Text(4,"Itemgfn0091",summary);
        CompletePanelOperation(id,4,"V269RepairCommand2",title,detail,result,summary,
            showIfCurrent:actionPage==4&&actionPane?.Visibility==Visibility.Visible);
    }

    async Task ShowWindowsUpdateHistory()
    {
        if(maintaining||current!=5)return;
        maintaining=true;
        const string title="Windows Update • histórico local";
        const string detail="Ler os eventos locais do agente Windows Update, sem pesquisar, baixar ou instalar atualizações.";
        var id=Guid.NewGuid();
        runningPage=5;runningTitle=title;runningDetail=detail;
        phaseText="Consultando o histórico local…";phasePercent=null;
        ShowRunning();
        runningStamp=actionView;
        Log($"operation {id:N} V269WindowsUpdateHistory 5 start");
        Text(5,"Itemgfn0091","Histórico");
        Text(5,"Itemgfn0096","Consulta detalhes dos eventos locais. Não comprova que a atualização permanece instalada.");
        Text(5,"Itemgfn0094","Consultando…");
        string result,summary;
        try
        {
            // Reuse the original STA entrypoint: returns actual dated events
            // (up to 50), outcome, error code and truncation information.
            result=await WindowsUpdateClient.ReadHistoryAsync();
            summary="Histórico local consultado. Consulte os detalhes no painel.";
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            summary="Histórico não confirmado.";
            result=$"{summary} {ex.GetType().Name} (0x{ex.HResult:X8}). Nenhuma instalação iniciada.";
        }
        finally{maintaining=false;}
        Text(5,"Itemgfn0094",summary);
        Text(5,"Itemgfn0041",summary);
        CompletePanelOperation(id,5,"V269WindowsUpdateHistory",title,detail,result,summary,
            showIfCurrent:actionPage==5&&actionPane?.Visibility==Visibility.Visible);
    }

    async Task ShowSoftwareOffers()
    {
        if(maintaining||reviewing||current!=5)return;
        maintaining=true;
        const string title="Windows Update • software";
        const string detail="Pesquisar ofertas de software sem instalar atualizações.";
        var id=Guid.NewGuid();
        latestSoftwareScan=null;RenderUpdateOffers(null);
        Text(5,"Itemgfn0091","Pesquisa de software");
        Text(5,"Itemgfn0096","Pesquisa explícita de ofertas oficiais, sem baixar ou instalar.");
        Text(5,"Itemgfn0094","Consultando…");
        runningPage=5;runningTitle=title;runningDetail=detail;runningMeterKind=GfMeterKind.Progress;
        phaseText="Consultando o Windows Update oficial…";phasePercent=null;
        ShowRunning();
        runningStamp=actionView;
        Log($"operation {id:N} GFScanSoftware 5 start");
        string result;
        try
        {
            var scan=await ReadSoftwareOffers();
            latestSoftwareScan=scan;RenderUpdateOffers(scan);
            result=scan.Offers.Count==0?"Nenhuma oferta de software.":$"Ofertas de software: {scan.Offers.Count}.";
            if(scan.RebootRequired!=false)result+=" Reinício pendente ou inconclusivo. Instalação bloqueada.";
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            result=$"Consulta não confirmada • {ex.GetType().Name} (0x{ex.HResult:X8}). Nenhuma instalação iniciada.";
        }
        finally{maintaining=false;}
        Text(5,"Itemgfn0094",result);
        Text(5,"Itemgfn0041",result);
        CompletePanelOperation(id,5,"GFScanSoftware",title,detail,result,
            showIfCurrent:actionPage==5&&actionPane?.Visibility==Visibility.Visible);
    }

    async Task ShowSoftwareHistory()
    {
        if(maintaining)return;
        maintaining=true;
        const string title="Hist\u00f3rico do Windows Update";
        const string detail="Consulta local, sem pesquisar, baixar ou instalar atualiza\u00e7\u00f5es.";
        var id=Guid.NewGuid();
        latestSoftwareHistory=null;
        runningPage=5;runningTitle=title;runningDetail=detail;runningMeterKind=GfMeterKind.Progress;
        phaseText="Lendo registros locais.";phasePercent=null;
        ShowRunning();runningStamp=actionView;
        Log($"operation {id:N} GFWindowsUpdateHistory 5 start");
        string result;
        try
        {
            string history=await ReadSoftwareHistory();
            latestSoftwareHistory=(id,history);
            result="Hist\u00f3rico consultado. Veja os registros abaixo.";
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            result=$"Hist\u00f3rico n\u00e3o confirmado ({ex.GetType().Name}).";
        }
        finally{maintaining=false;}
        CompletePanelOperation(id,5,"GFWindowsUpdateHistory",title,detail,result);
    }

    readonly StackPanel updateOfferRows=new();
    ScrollViewer? updateOfferScroll;
    void SetupWindowsUpdateOffers()
    {
        updateOfferScroll=new SceneGuardScrollViewer{Name="GFUpdateOfferList",Width=980,Height=54,Content=updateOfferRows,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            Visibility=Visibility.Collapsed};
        AutomationProperties.SetAutomationId(updateOfferScroll,"GFUpdateOfferList");
        Canvas.SetLeft(updateOfferScroll,315);Canvas.SetTop(updateOfferScroll,274);views[5].Children.Add(updateOfferScroll);
    }
    void RenderUpdateOffers(WindowsUpdateScan? scan)
    {
        if(updateOfferScroll==null)return;
        updateOfferRows.Children.Clear();
        bool any=scan?.Offers.Count>0;
        updateOfferScroll.Visibility=any?Visibility.Visible:Visibility.Collapsed;
        Get<TextBlock>(5,"Itemgfn0041").Visibility=any?Visibility.Collapsed:Visibility.Visible;
        if(!any)return;
        // Native scan remains the only authority. Every row is accessible; no
        // simulated offer, automatic elevation or implicit installation.
        foreach(var offer in scan!.Offers)
        {
            var row=new Grid{Height=27,Margin=new Thickness(0,0,0,0)};
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(114)});
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(142)});
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(100)});
            TextBlock Label(string value,bool emphasis=false)
            {
                var label=new TextBlock{Text=value,FontSize=14,FontWeight=emphasis?FontWeights.SemiBold:FontWeights.Normal,
                    VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=value,Margin=new Thickness(0,0,7,0)};
                label.SetResourceReference(TextBlock.ForegroundProperty,emphasis?"GFE3E6E9":"GFB9C6D2");return label;
            }
            var title=Label(offer.Title,true);
            var kb=Label(string.IsNullOrWhiteSpace(offer.Kb)?"KB N/D":offer.Kb);
            var availability=Label(scan.RebootRequired!=false?"Reinício pendente":!offer.EulaAccepted?"Licença pendente":!IsAdministrator()?"Requer elevação":offer.Downloaded?"Baixada":"Pendente");
            var install=new SceneGuardButton{Content="Instalar",Height=25,FontSize=13,Margin=new Thickness(2,1,1,1),
                ToolTip="Revisar somente esta atualização; exige autorização e sessão administrativa."};
            StyleAction(install);
            AutomationProperties.SetName(install,"Instalar "+offer.Title);
            AutomationProperties.SetAutomationId(install,"GFInlineWuaOffer");
            install.Click+=(_,_)=>{if(SceneAccess.Allowed(install))RequestOfferReview(scan,offer);};
            Grid.SetColumn(kb,1);Grid.SetColumn(availability,2);Grid.SetColumn(install,3);
            row.Children.Add(title);row.Children.Add(kb);row.Children.Add(availability);row.Children.Add(install);
            var surface=new Border{Child=row,BorderThickness=new Thickness(0,0,0,1)};
            surface.SetResourceReference(Border.BorderBrushProperty,"GF565C62");updateOfferRows.Children.Add(surface);
        }
        updateOfferScroll.ScrollToTop();
    }
    void ShowOfferChoices(WindowsUpdateScan scan)
    {
        foreach(var offer in scan.Offers.Take(30))
        {
            ExplainAction($"{offer.Title} • {offer.Kb}");
            if(!offer.EulaAccepted)ExplainAction("Licença pendente. Consulte a interface do Windows Update.");
            else if(!IsAdministrator())ExplainAction("Requer sessão elevada para instalar.");
            ButtonAction("Instalar / revisar","GFWuaOffer",()=>RequestOfferReview(scan,offer));
        }
    }
    void RequestOfferReview(WindowsUpdateScan scan,WinUpdateChoice offer)
    {
        if(current!=5||maintaining||reviewing)return;
        if(!ReferenceEquals(latestSoftwareScan,scan)||scan.Offers.Count(x=>string.Equals(x.Id,offer.Id,StringComparison.OrdinalIgnoreCase))!=1)
        {PresentAction("Windows Update");ExplainAction("Oferta anterior ou ambígua. Verifique novamente.");return;}
        if(scan.RebootRequired!=false||!offer.EulaAccepted||!IsAdministrator())
        {
            PresentAction("Instalar atualização");
            ExplainAction(offer.Title+" • "+offer.Kb);
            if(scan.RebootRequired!=false)ExplainAction("Reinício pendente ou inconclusivo. Instalação bloqueada.");
            else if(!offer.EulaAccepted)ExplainAction("Licença pendente. Consulte o Windows Update.");
            else
            {
                ExplainAction("Instalação exige sessão administrativa. Abra Configurações, ative Modo Administrador e verifique as ofertas novamente.");
                ButtonAction("Abrir Configurações","GFWuaElevationSettings",()=>{CloseActionPane();Switch(7);});
            }
            return;
        }
        ReviewAction("GFWuaOffer","Instalar software do Windows Update",offer.Id,
            offer.Title+" • "+offer.Kb+"\nInstalar somente esta revisão? Não há reinício automático.",
            async run=>{
                if(!IsAdministrator())return "Instalação bloqueada: sessão sem elevação.";
                if(!ReferenceEquals(latestSoftwareScan,scan)||scan.RebootRequired!=false||!offer.EulaAccepted)
                    return "Oferta anterior ou autorização indisponível; pesquise novamente. Nenhuma instalação iniciada.";
                latestSoftwareScan=null;RenderUpdateOffers(null);
                var result=await WindowsUpdateClient.InstallAsync(new HashSet<string>(StringComparer.OrdinalIgnoreCase){offer.Id},
                    phase=>OperationPhase(5,run,WindowsUpdateOperation.PhaseText(phase)));
                return PortableSoftwareUpdateResult.Describe(offer,result);
            });
    }

    void ShowStartupActions()
    {
        ExplainAction("Somente entradas existentes do usuário atual podem ser alteradas; o efeito é esperado no próximo login.");
        if(startupSelection.Selected is not {} card)
        {
            ExplainAction("Nenhuma entrada selecionada em uma fotografia válida.");return;
        }
        startupActionCard=card;
        ExplainAction(card.Description);
        if(!startupSelection.CanReview(card))
        {
            ExplainAction("Somente leitura: entrada compartilhada, inválida, ambígua ou com destino ocupado.");return;
        }
        string verb=card.Entry.Enabled?"Desabilitar":"Habilitar";
        int stamp=actionView;
        ButtonAction(verb,"GFStartupToggle",()=>{
            if(!InView(6,stamp)||!startupSelection.CanReview(card))return;
            ReviewAction("GFStartupToggle",verb+" entrada na inicialização",card.Ticket,
                verb+" "+card.Description+" no próximo login?",_=>Task.Run(()=>PortableStartupReview.Execute(card.Entry)),expectedStartup:card);
        });
    }
}

