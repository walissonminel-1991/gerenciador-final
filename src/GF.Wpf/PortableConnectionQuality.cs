using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Gf.ConnectionQuality;

namespace GerenciadorAplicativos;

sealed partial class Product
{
    const string QualityTitle="Qualidade da conexão";
    static readonly Guid QualityEndpointId=Guid.Parse("27dc6bc2-d6fe-4678-b087-1b3c6acc2c52");
    // Public service address, no client credential. No discovery and no automatic WAN.
    static readonly Uri? QualityEndpoint=null; // Public candidate has no configured measurement endpoint.
    CancellationTokenSource? qualityRun;
    ConnectionHistoryStore? qualityHistory;
    ConnectionSessionResult? qualityLast;
    bool qualityLocalBusy;
    readonly Dictionary<string,TextBlock> qualityText=new(StringComparer.Ordinal);
    Button? qualityStart, qualityHistoryButton, qualityExport;
    Polyline? qualityDownGraph,qualityUpGraph;
    TextBlock Q(string name)=>qualityText[name];
    T QualityControl<T>(string suffix) where T:FrameworkElement =>
        views[4].FindName("GFConnectionQuality"+suffix) as T ??
        throw new InvalidOperationException("Missing connection quality control: "+suffix);
    ConnectionHistoryStore QualityStore()=>qualityHistory??=new ConnectionHistoryStore(
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GF-WPF","QualidadeConexao"));

    void SetupConnectionQuality()
    {
        if(!GfTesterProfile.NetworkDiagnosticsAllowed)return;
        qualityStart=QualityControl<Button>("Start");qualityHistoryButton=QualityControl<Button>("History");qualityExport=QualityControl<Button>("Export");
        foreach(var name in new[]{"DL","UL","Ping","Jitter","DLGraphEmpty","ULGraphEmpty","Comparison","CompareDL","CompareUL","ComparePing","CompareJitter","Status"})
            qualityText.Add(name,QualityControl<TextBlock>(name));
        qualityDownGraph=QualityControl<Polyline>("DLGraph");qualityUpGraph=QualityControl<Polyline>("ULGraph");
        qualityStart.IsEnabled=qualityHistoryButton.IsEnabled=qualityExport.IsEnabled=true;
        AutomationProperties.SetName(qualityStart,"Iniciar teste de conexão");
        AutomationProperties.SetHelpText(qualityStart,"Teste explícito de tráfego sintético, até 256 MiB de payload. O servidor Cloudflare processa IP técnico; o histórico fica local.");
        qualityStart.Click+=async (_,_)=>{if(GfTesterProfile.NetworkDiagnosticsAllowed&&SceneAccess.Allowed(qualityStart))await RunQuality();};
        qualityHistoryButton.Click+=async (_,_)=>{if(GfTesterProfile.NetworkDiagnosticsAllowed&&SceneAccess.Allowed(qualityHistoryButton))await ShowQualityHistory();};
        qualityExport.Click+=async (_,_)=>{if(GfTesterProfile.NetworkDiagnosticsAllowed&&SceneAccess.Allowed(qualityExport))await ExportQualityHistory();};
        RefreshConnectionQualityColors();
    }
    static string QualityNumber(double? value,string unit="")=>value is double v&&double.IsFinite(v)?v.ToString("0.0",CultureInfo.CurrentCulture)+unit:"N/D";
    static string QualityState(PhaseOutcome outcome)=>outcome switch{
        PhaseOutcome.Complete=>"Concluído",PhaseOutcome.Bounded=>"Amostra limitada",PhaseOutcome.Cancelled=>"Cancelado",
        PhaseOutcome.Partial=>"Inconclusivo",PhaseOutcome.Failed=>"Falhou",_=>"Não executado"};
    static string QualityAmount(long bytes)=>(bytes/(double)MeasurementOptions.MiB).ToString("0.#",CultureInfo.CurrentCulture)+" MiB";
    void QualityButtons(bool running,bool local=false)
    {
        if(qualityStart is null)return;
        qualityStart.IsEnabled=!local;
        qualityStart.Content=running?"Cancelar teste":"Iniciar teste";
        AutomationProperties.SetName(qualityStart,running?"Cancelar teste de conexão":"Iniciar teste de conexão");
        if(qualityHistoryButton!=null)qualityHistoryButton.IsEnabled=!running&&!local;
        if(qualityExport!=null)qualityExport.IsEnabled=!running&&!local;
    }
    void QualityClear()
    {
        qualityLast=null;
        foreach(var name in new[]{"DL","UL","Ping","Jitter"})Q(name).Text="N/D";
        foreach(var name in new[]{"CompareDL","CompareUL","ComparePing","CompareJitter"})Q(name).Text="";
        Q("Comparison").Text="Aguardando resultado confirmado.";
        Q("DLGraphEmpty").Text=Q("ULGraphEmpty").Text="Medindo";
        Q("DLGraphEmpty").Visibility=Q("ULGraphEmpty").Visibility=Visibility.Visible;
        qualityDownGraph!.Points=new PointCollection();qualityUpGraph!.Points=new PointCollection();
        RefreshConnectionQualityColors();
    }
    async Task RunQuality()
    {
        if(!GfTesterProfile.NetworkDiagnosticsAllowed||current!=4)return;
        if(QualityEndpoint is null){State(4,"Servidor de teste não configurado nesta edição pública.");return;}
        if(qualityRun!=null){qualityRun.Cancel();Q("Status").Text="Cancelando…";return;}
        if(maintaining||reviewing||qualityLocalBusy){State(4,"Aguarde a operação anterior.");return;}
        using var life=CancellationTokenSource.CreateLinkedTokenSource(hardwareStop.Token);
        qualityRun=runningDiagnosticCancellation=life;
        maintaining=true;QualityButtons(true);QualityClear();
        Q("Status").Text="Medindo conexão HTTPS. Você pode cancelar; dados são sintéticos.";
        var id=Guid.NewGuid();runningPage=4;runningMeterKind=GfMeterKind.Progress;
        runningTitle=QualityTitle;
        runningDetail="Teste sob demanda com servidor Cloudflare; até 256 MiB de payload sintético. O IP técnico é usado pelo provedor para conexão e limites. Sem alteração no Windows.";
        phaseText="Medindo download, upload e latência…";phasePercent=null;
        ShowRunning();runningStamp=actionView;
        Log($"operation {id:N} GFConnectionQualityStart 4 start");
        PortableDiagnosticSession.Operation(4,"inicio");
        string result="Consulta não confirmada.";
        try
        {
            var store=QualityStore();
            var sessionResult=await Task.Run(async ()=>{
                using var session=new ConnectionSession(new ApprovedEndpointRegistry(new[]{(QualityEndpointId,QualityEndpoint)}),store);
                return await session.RunAsync(QualityEndpointId,life.Token).ConfigureAwait(false);
            });
            qualityLast=sessionResult;RenderQuality(sessionResult);
            var m=sessionResult.Measurement;
            result=$"Download: {QualityState(m.Download.Outcome)} · Upload: {QualityState(m.Upload.Outcome)}\nLatência sob carga: download {QualityNumber(m.Download.Latency.MedianMs," ms")}, upload {QualityNumber(m.Upload.Latency.MedianMs," ms")}\nDados confirmados: {QualityAmount(m.Download.ConfirmedBytes+m.Upload.ConfirmedBytes)}; reserva: {QualityAmount(m.Download.AllocatedBytes+m.Upload.AllocatedBytes)}.\n"+
                (sessionResult.HistoryStatus==HistorySaveStatus.Saved?"Histórico salvo localmente.":"Histórico não salvo; resultado desta sessão preservado.")+
                "\nMedição de goodput desta rota, não a velocidade contratada. Falhas HTTP não provam perda de pacotes.";
            if(m.Cancelled)result="Teste cancelado. "+result;
        }
        catch(OperationCanceledException){Q("Status").Text="Teste cancelado.";result="Teste cancelado, sem resultado confirmado.";}
        catch(Exception ex) when(ex is not OutOfMemoryException){Q("Status").Text="Não foi possível medir. Tente novamente mais tarde.";result="Teste inconclusivo. Servidor indisponível, limite de uso ou falha local. Nenhuma velocidade inventada.";PortableDiagnosticSession.Failure("REDE.QUALIDADE_FALHA",ex);}
        finally
        {
            qualityRun=null;runningDiagnosticCancellation=null;maintaining=false;QualityButtons(false);
            CompletePanelOperation(id,4,"GFConnectionQualityStart",QualityTitle,runningDetail,result,Q("Status").Text);
        }
    }
    void RenderQuality(ConnectionSessionResult session)
    {
        var m=session.Measurement;
        Q("DL").Text=QualityNumber(m.Download.ObservedGoodputMbps);
        Q("UL").Text=QualityNumber(m.Upload.ObservedGoodputMbps);
        Q("Ping").Text=QualityNumber(m.IdleLatency.MedianMs);
        Q("Jitter").Text=QualityNumber(m.IdleLatency.JitterMs);
        DrawQualityGraph(m.Download,qualityDownGraph!,Q("DLGraphEmpty"));
        DrawQualityGraph(m.Upload,qualityUpGraph!,Q("ULGraphEmpty"));
        var comparison=session.History?.Comparison;
        if(comparison!=null)
        {
            var p=comparison.Previous;var c=comparison.Current;
            Q("Comparison").Text="Anterior → atual · mesmo método e servidor";
            Q("CompareDL").Text=$"Download: {QualityNumber(p.Download.GoodputMbps)} → {QualityNumber(c.Download.GoodputMbps)}";
            Q("CompareUL").Text=$"Upload: {QualityNumber(p.Upload.GoodputMbps)} → {QualityNumber(c.Upload.GoodputMbps)}";
            Q("ComparePing").Text=$"Ping: {QualityNumber(p.Idle.MedianMs)} → {QualityNumber(c.Idle.MedianMs)} ms";
            Q("CompareJitter").Text=$"Jitter: {QualityNumber(p.Idle.JitterMs)} → {QualityNumber(c.Idle.JitterMs)} ms";
        }
        else Q("Comparison").Text="Sem teste anterior comparável.";
        Q("Status").Text=(m.Cancelled?"Cancelado":m.Download.Outcome==PhaseOutcome.Complete&&m.Upload.Outcome==PhaseOutcome.Complete?"Concluído": "Amostra inconclusiva ou limitada")+
            $" · {QualityAmount(m.Download.ConfirmedBytes+m.Upload.ConfirmedBytes)} confirmados · "+(session.HistoryStatus==HistorySaveStatus.Saved?"histórico local":"não salvo");
        RefreshConnectionQualityColors();
    }
    static void DrawQualityGraph(PhaseResult result,Polyline line,TextBlock empty)
    {
        var points=new List<(double Time,double Mbps)>(80);double previousTime=0;long previousBytes=0;
        if(result.Outcome==PhaseOutcome.Complete)
            foreach(var s in result.Samples)
            {
                double dt=s.ElapsedSeconds-previousTime;long db=s.TransferredBytes-previousBytes;
                if(dt>0&&db>=0)points.Add((s.ElapsedSeconds,db*8d/(dt*1e6)));
                previousTime=s.ElapsedSeconds;previousBytes=s.TransferredBytes;
            }
        double max=points.Count>1?points.Max(x=>x.Mbps):0;
        if(max<=0||result.ElapsedSeconds<=0){line.Points=new PointCollection();empty.Text="Sem série suficiente";empty.Visibility=Visibility.Visible;return;}
        var path=new PointCollection(points.Select(x=>new Point(Math.Clamp(x.Time/result.ElapsedSeconds,0,1)*240,34-Math.Clamp(x.Mbps/max,0,1)*32)));path.Freeze();line.Points=path;
        empty.Visibility=Visibility.Collapsed;
    }
    void RefreshConnectionQualityColors()
    {
        if(qualityStart is null)return;
        var palette=V269VisualTokens.MeterInkColors((V269Theme)theme);
        Brush InkColor(System.Drawing.Color c){var brush=new SolidColorBrush(Color.FromRgb(c.R,c.G,c.B));brush.Freeze();return brush;}
        var blue=InkColor(palette.Blue);var green=InkColor(palette.Green);var yellow=InkColor(palette.Yellow);var red=InkColor(palette.Red);
        void Set(string n,Brush? color){if(color==null)Q(n).SetResourceReference(TextBlock.ForegroundProperty,"GFB9C6D2");else Q(n).Foreground=color;}
        var m=qualityLast?.Measurement;
        Set("DL",m?.Download.ObservedGoodputMbps!=null?blue:null);Set("UL",m?.Upload.ObservedGoodputMbps!=null?blue:null);
        Brush? Latency(double? value,double good,double warn)=>value is not double v?null:v<=good?green:v<=warn?yellow:red;
        Set("Ping",Latency(m?.IdleLatency.MedianMs,25,75));Set("Jitter",Latency(m?.IdleLatency.JitterMs,5,15));
        qualityDownGraph!.Stroke=qualityUpGraph!.Stroke=blue;
        var comparison=qualityLast?.History?.Comparison;
        Brush? Delta(double? old,double? next,bool highGood,double floor)
        {if(old is not double a||next is not double b||Math.Abs(b-a)<=Math.Max(floor,Math.Abs(a)*.03))return null;return (b>a)==highGood?green:red;}
        Set("CompareDL",Delta(comparison?.Previous.Download.GoodputMbps,comparison?.Current.Download.GoodputMbps,true,.5));
        Set("CompareUL",Delta(comparison?.Previous.Upload.GoodputMbps,comparison?.Current.Upload.GoodputMbps,true,.5));
        Set("ComparePing",Delta(comparison?.Previous.Idle.MedianMs,comparison?.Current.Idle.MedianMs,false,1));
        Set("CompareJitter",Delta(comparison?.Previous.Idle.JitterMs,comparison?.Current.Idle.JitterMs,false,.5));
    }
    async Task ShowQualityHistory()
    {
        if(!GfTesterProfile.NetworkDiagnosticsAllowed||current!=4||maintaining||reviewing||qualityLocalBusy)return;
        qualityLocalBusy=true;QualityButtons(false,true);
        PresentAction("Histórico de conexão");int stamp=actionView;ExplainAction("Lendo histórico local…");
        try
        {
            var entries=await QualityStore().ReadAsync(hardwareStop.Token);
            if(current!=4||actionView!=stamp)return;
            PresentAction("Histórico de conexão");
            ExplainAction(entries.Count==0?"Nenhum teste registrado.":$"{entries.Count} teste(s) locais. Últimos 20 abaixo; exportação inclui todos.");
            foreach(var e in entries.OrderByDescending(x=>x.TimestampUtc).Take(20))
            {
                actionBody!.Children.Add(PanelRule());
                ExplainAction($"{e.TimestampUtc.LocalDateTime:g} · método {e.MethodVersion} · {(e.Comparable?"Confirmado":"Não comparável")}\nDL {QualityNumber(e.Download.GoodputMbps," Mbps")} / UL {QualityNumber(e.Upload.GoodputMbps," Mbps")}\nPing {QualityNumber(e.Idle.MedianMs," ms")} / Jitter {QualityNumber(e.Idle.JitterMs," ms")}");
            }
            ButtonAction("Exportar histórico","GFConnectionQualityExportPane",()=>{_=ExportQualityHistory();});
        }catch(Exception ex) when(ex is not OutOfMemoryException){if(current==4&&actionView==stamp){PresentAction("Histórico de conexão");ExplainAction("Histórico indisponível; arquivo anterior preservado.");}}
        finally{qualityLocalBusy=false;QualityButtons(false);}
    }
    async Task ExportQualityHistory()
    {
        if(!GfTesterProfile.NetworkDiagnosticsAllowed||current!=4||maintaining||reviewing||qualityLocalBusy)return;
        qualityLocalBusy=true;QualityButtons(false,true);
        try
        {
            var data=await QualityStore().ExportAsync(hardwareStop.Token);
            if(current!=4)return;
            var dialog=new Microsoft.Win32.SaveFileDialog{FileName="GF-Qualidade-Conexao-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),DefaultExt=".json",Filter="Histórico GF (*.json)|*.json",AddExtension=true,OverwritePrompt=true,InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)};
            if(dialog.ShowDialog(this)==true){await File.WriteAllBytesAsync(dialog.FileName,data,hardwareStop.Token);State(4,"Histórico exportado para o arquivo escolhido.");}
        }
        catch(Exception ex) when(ex is not OutOfMemoryException){State(4,"Histórico não exportado.");}
        finally{qualityLocalBusy=false;QualityButtons(false);}
    }
}