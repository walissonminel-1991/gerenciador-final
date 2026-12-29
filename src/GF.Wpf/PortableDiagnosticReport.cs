using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace GerenciadorAplicativos;

// Projection seam for the original, pinned GF-DIAG-1 engine. The WPF
// controller measures its own interval and hands the numbers to the engine
// off the UI thread; no raw UI text or data identities enter the journal.
internal sealed partial class LocalDiagnosticReport
{
    internal static string SaveToDocuments(string header,ExportSnapshot snapshot,string exportCode) =>
        SaveToFolderCore(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments,
            Environment.SpecialFolderOption.DoNotVerify),stream=>snapshot.WriteTo(stream,header),exportCode);

    internal string PortableRecentHistory()
    {
        lock(_gate)return Summary().ToString()+Environment.NewLine+_recovery.FormatPrevious();
    }
    internal void RecordPortableNavigation(V269Page page,DateTimeOffset at,double elapsed,long bytes)
    {
        lock(_gate)
        {
            Append(_ui,FormattableString.Invariant(
                $"{at:O} etapa={DiagnosticUiStage.Navigation} aba={page} duracao_ms={elapsed:F3} alocacoes_thread_ui_bytes={bytes}"),
                ref _uiTotal);
            _recovery.Record(DiagnosticRecoveryKind.Navigation,(long)page,(long)elapsed);
        }
    }
}

// Original v1 recovery slots, same parser and safe numeric formatter.
internal sealed partial class DiagnosticRecoveryJournal
{
    private RecoveryRead? previousNormal;
    private void RememberPreviousNormal(IEnumerable<RecoveryRead> existing)
    {
        previousNormal=existing.Where(x=>x.Normal&&!x.Partial).OrderByDescending(x=>x.Start).FirstOrDefault();
    }
    internal string FormatPrevious()
    {
        lock(_gate)return FormatRecovery(_previous,false)+Environment.NewLine+FormatRecovery(previousNormal,true);
    }
}

// One bounded consumer for the session, never a task or disk write per tab.
// Full queues report omitted records; loss is not silently classified as zero.
// Only explicit export saves a readable report for the volunteer to share.
internal sealed class PortableDiagnosticQueue
{
    private readonly record struct Entry(int Page,DateTimeOffset At,double Elapsed,long Bytes,
        Action? Work,TaskCompletionSource? Barrier);
    private readonly Channel<Entry> channel;
    private readonly Action<V269Page,DateTimeOffset,double,long> navigation;
    private readonly Task pump;
    private long omitted,failed;
    internal PortableDiagnosticQueue(Action<V269Page,DateTimeOffset,double,long> nav,int capacity=4096)
    {
        navigation=nav;
        channel=Channel.CreateBounded<Entry>(new BoundedChannelOptions(capacity)
        {SingleReader=true,SingleWriter=false,FullMode=BoundedChannelFullMode.Wait,
            AllowSynchronousContinuations=false});
        pump=Task.Run(ConsumeAsync);
    }
    internal long Omitted=>Interlocked.Read(ref omitted);
    internal long Failed=>Interlocked.Read(ref failed);
    private void Offer(Entry value)
    {
        if(!channel.Writer.TryWrite(value))Interlocked.Increment(ref omitted);
    }
    internal void Navigation(int page,DateTimeOffset at,double elapsed,long bytes)
    {
        // The Monitor settings subpage shares the Configurações identity.
        if(page is <0 or >8||!double.IsFinite(elapsed)||elapsed<0||bytes<0)return;
        Offer(new(Math.Min(page,7),at,elapsed,bytes,null,null));
    }
    internal void Record(Action action)=>Offer(new(-1,default,0,0,action,null));
    private async Task ConsumeAsync()
    {
        await foreach(var entry in channel.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            if(entry.Barrier is { } barrier){barrier.TrySetResult();continue;}
            try
            {
                if(entry.Page>=0)navigation((V269Page)entry.Page,entry.At,entry.Elapsed,entry.Bytes);
                else entry.Work?.Invoke();
            }
            catch(Exception ex) when(ex is not OutOfMemoryException)
            {Interlocked.Increment(ref failed);}
        }
    }
    internal async Task FlushAsync()
    {
        var barrier=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await channel.Writer.WriteAsync(new(-1,default,0,0,null,barrier)).ConfigureAwait(false);
        await barrier.Task.ConfigureAwait(false);
    }
    internal async Task CompleteAsync()
    {
        channel.Writer.TryComplete();
        await pump.ConfigureAwait(false);
    }
}

internal static class PortableDiagnosticSession
{
    private static PortableDiagnosticQueue? queue;
    internal static long Omitted=>Volatile.Read(ref queue)?.Omitted??0;
    internal static long Failed=>Volatile.Read(ref queue)?.Failed??0;
    private static bool StartTesterTrace()
    {
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string temp="";
        try{temp=Path.GetTempPath();}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){}
        return DiagnosticTrace.StartInFolders(PortableDiagnosticQuality.TesterTraceFolders(local,temp));
    }
    internal static bool Start(bool deferRecovery=false)
    {
        if(!(GfTesterProfile.Enabled?StartTesterTrace():DiagnosticTrace.Start()))return false;
        var report=LocalDiagnosticReport.Session;
        try
        {
            report.StartJournal(DiagnosticTrace.LogFilePath);
            if(!deferRecovery)report.StartRecovery(DiagnosticTrace.LogFilePath);
            var writer=new PortableDiagnosticQueue(report.RecordPortableNavigation);
            Volatile.Write(ref queue,writer);
            DiagnosticTrace.LocalEventSink=evt=>writer.Record(()=>report.RecordEvent(evt));
            DiagnosticTrace.LocalFailureSink=(stage,error)=>writer.Record(()=>report.RecordFailure(stage,error));
            LocalPerformanceMetrics.Sink=sample=>writer.Record(()=>report.RecordPerformance(sample));
            if(!DiagnosticTrace.Write("APP.INICIALIZACAO_INICIO")){Stop(false);return false;}
            LocalPerformanceMetrics.BeginStartup();
            return true;
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            Stop(false);
            return false;
        }
    }
    internal static void Navigation(int page,long start,long allocated)
    {
        long finished=Stopwatch.GetTimestamp();
        long bytes=Math.Max(0,GC.GetAllocatedBytesForCurrentThread()-allocated);
        var target=Volatile.Read(ref queue);
        if(target is null)return;
        target.Navigation(page,DateTimeOffset.UtcNow,Stopwatch.GetElapsedTime(start,finished).TotalMilliseconds,bytes);
    }
    internal static void Operation(int page,string state)
    {
        if(page is <0 or >8)return;
        Volatile.Read(ref queue)?.Record(()=>LocalDiagnosticReport.Session.RecordOperation((V269Page)Math.Min(page,7),state));
    }
    internal static void Failure(string stage,Exception error)=>
        Volatile.Read(ref queue)?.Record(()=>LocalDiagnosticReport.Session.RecordFailure(stage,error));
    internal static void Sample(HardwareSensorPortfolio? snapshot,bool tray,bool maintenance)
    {
        Volatile.Read(ref queue)?.Record(()=>{
            var report=LocalDiagnosticReport.Session;
            if(snapshot!=null)report.SampleHardware(snapshot);
            report.SampleProcess(tray,maintenance);
        });
    }
    internal static Task FlushAsync()=>Volatile.Read(ref queue)?.FlushAsync()??Task.CompletedTask;
    internal static void Stop(bool normal)
    {
        if(normal)DiagnosticTrace.Write("APP.ENCERRAMENTO_NORMAL");
        LocalPerformanceMetrics.Sink=null;
        DiagnosticTrace.LocalEventSink=null;
        DiagnosticTrace.LocalFailureSink=null;
        var writer=Interlocked.Exchange(ref queue,null);
        try{writer?.CompleteAsync().GetAwaiter().GetResult();}
        finally
        {
            try{LocalDiagnosticReport.Session.CloseRecovery(normal);}
            finally{LocalDiagnosticReport.Session.CloseJournal();DiagnosticTrace.Stop();}
        }
    }
}

sealed partial class Product
{
    private readonly PortableReliabilitySession reliability=new();
    private WindowsPlatformHardwareSnapshot? diagnosticPlatform;
    private long nextDiagnosticSample;
    private bool exportingDiagnostic;
    private Task<(HardwareSensorPortfolio Snapshot,PortableDiskInfo[]? Volumes)>? diagnosticAcquisition;
    private bool DiagnosticReadInFlight=>diagnosticAcquisition is {IsCompleted:false};
    private sealed record DiagnosticAcquisition(HardwareSensorPortfolio? Snapshot,PortableDiskInfo[]? Volumes,bool Fresh,string State);
    private async Task<DiagnosticAcquisition> ReadDiagnosticHardware()
    {
        // Original full read, explicitly requested, serialized with the single
        // shared monitor collector. Nothing is added to the periodic UI path.
        var previous=DiagnosticHardware();
        using var request=CancellationTokenSource.CreateLinkedTokenSource(hardwareStop.Token);
        request.CancelAfter(TimeSpan.FromSeconds(60));
        var token=request.Token;
        try
        {
            diagnosticAcquisition=StaWorker.Run(()=>GfMonitorSessionLease.Capture(()=>{
                var fresh=HardwareSensorPortfolioReader.CaptureOnDemand(hardwareEngine,token);
                token.ThrowIfCancellationRequested();
                PortableDiskInfo[]? volumes=null;
                try{volumes=PortableVolumeOptimization.ReadDisks();}
                catch(Exception ex) when(ex is not OutOfMemoryException)
                {PortableDiagnosticSession.Failure("DIAGNOSTICO.VOLUMES_FALHA",ex);}
                token.ThrowIfCancellationRequested();
                return (fresh,volumes);
            },token));
            var result=await diagnosticAcquisition.WaitAsync(token);
            return new(result.Snapshot,result.Volumes,true,"NOVA LEITURA SOLICITADA");
        }
        catch(OperationCanceledException) when(request.IsCancellationRequested)
        {
            // If a provider has not returned, observe any later fault and keep
            // the original mutex occupied until its real read exits.
            _=diagnosticAcquisition?.ContinueWith(t=>{_ = t.Exception;},
                CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
            return new(previous,null,false,previous is null?"TEMPO LIMITE; SEM FOTOGRAFIA":"TEMPO LIMITE; FOTOGRAFIA ANTERIOR");
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            PortableDiagnosticSession.Failure("DIAGNOSTICO.COLETAR_HARDWARE_FALHA",ex);
            return new(previous,null,false,previous is null?"FALHA; SEM FOTOGRAFIA":"FALHA; FOTOGRAFIA ANTERIOR");
        }
    }

    private HardwareSensorPortfolio? DiagnosticHardware()
    {
        var live=LatestHardware;
        var previous=monitorPortfolio;
        var platform=Volatile.Read(ref diagnosticPlatform);
        if(live is null&&previous is null&&platform is null)return null;
        var cached=previous??GfMonitorSampling.CountersOnly(live??
            GfMonitorSampling.UnavailableCounters(DateTimeOffset.UtcNow));
        return cached with {WindowsCounters=live??cached.WindowsCounters,PlatformHardware=platform??cached.PlatformHardware};
    }
    private void SampleDiagnostic(bool force=false)
    {
        long now=Environment.TickCount64;
        if(!force&&now<nextDiagnosticSample)return;
        nextDiagnosticSample=now+10_000;
        PortableDiagnosticSession.Sample(DiagnosticHardware(),WindowState==WindowState.Minimized||!IsVisible,
            maintaining||reviewing);
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorRect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct MonitorInformation
    {
        public int Size; public MonitorRect Monitor,Work;public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Device;
    }
    // DEVMODEW fixed layout; only fields needed for current DISPLAY settings.
    // Microsoft Win32 EnumDisplaySettingsW, ENUM_CURRENT_SETTINGS = -1.
    [StructLayout(LayoutKind.Explicit,Size=220,CharSet=CharSet.Unicode)]
    private struct DisplayMode
    {
        [FieldOffset(68)] public ushort Size;
        [FieldOffset(72)] public uint Fields;
        [FieldOffset(184)] public uint Frequency;
    }
    [DllImport("user32.dll",ExactSpelling=true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
    [DllImport("user32.dll",ExactSpelling=true,EntryPoint="GetMonitorInfoW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInformation info);
    [DllImport("user32.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplaySettingsW(string device,int mode,ref DisplayMode settings);
    private (string Detail,bool Confirmed) DiagnosticDisplay()
    {
        var dpi=VisualTreeHelper.GetDpi(this);
        var info=new MonitorInformation{Size=Marshal.SizeOf<MonitorInformation>(),Device=""};
        var screen=MonitorFromWindow(new WindowInteropHelper(this).Handle,2);
        bool ok=screen!=IntPtr.Zero&&GetMonitorInfo(screen,ref info);
        var bounds=ok?PortableDiagnosticQuality.Bounds(info.Monitor.Left,info.Monitor.Top,info.Monitor.Right,info.Monitor.Bottom):null;
        var mode=new DisplayMode{Size=(ushort)Marshal.SizeOf<DisplayMode>()};
        bool modeOk=ok&&!string.IsNullOrWhiteSpace(info.Device)&&EnumDisplaySettingsW(info.Device,-1,ref mode);
        var hz=PortableDiagnosticQuality.NominalFrequency(modeOk,mode.Fields,mode.Frequency);
        string text=bounds is {} b?$"{b.Width}x{b.Height}":"N/D";
        return (FormattableString.Invariant($"Tela na leitura UTC {DateTimeOffset.UtcNow:O}: {text}; Hz nominal modo Windows={PortableDiagnosticQuality.Metric(hz)}; DPI X={dpi.PixelsPerInchX:F0} Y={dpi.PixelsPerInchY:F0}; escala X={dpi.DpiScaleX:P0} Y={dpi.DpiScaleY:P0}; Hz não é medida física nem VRR."),bounds.HasValue&&hz.HasValue);
    }
    private async Task ShowDiagnosticHistory()
    {
        if(current!=7||reviewing||maintaining||exportingDiagnostic)return;
        int stamp=actionView;
        try
        {
            await PortableDiagnosticSession.FlushAsync();
            var summary=await Task.Run(()=>LocalDiagnosticReport.Session.PortableRecentHistory()+Environment.NewLine+reliability.TryReport());
            if(hardwareStop.IsCancellationRequested||current!=7||maintaining||reviewing||actionView!=stamp)return;
            PresentAction("Histórico técnico local");
            const int previewLimit=8000;
            ExplainAction(summary.Length<=previewLimit?summary:summary[..previewLimit]+
                Environment.NewLine+"Prévia limitada. Gere o diagnóstico GF-DIAG-1 para a cronologia completa disponível.");
            ButtonAction("Gerar diagnóstico completo","GFExportDiagnosticHistory",()=>_=ExportDiagnostic());
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            PortableDiagnosticSession.Failure("DIAGNOSTICO.HISTORICO_FALHA",ex);
            if(current==7&&!hardwareStop.IsCancellationRequested)
                State(7,"Histórico técnico indisponível.");
        }
    }
    private async Task ExportDiagnostic()
    {
        if(exportingDiagnostic||reviewing||maintaining)return;
        if(DiagnosticReadInFlight){State(7,"A consulta anterior ainda está encerrando. Tente novamente em instantes.");return;}
        exportingDiagnostic=true;
        maintaining=true;
        var button=Get<Button>(7,"V269GenerateDiagnostic");
        button.IsEnabled=false;
        State(7,"Consultando configuração e hardware locais…");
        try
        {
            var code=PortableDiagnosticQuality.ReportCode();
            var monitor=DiagnosticDisplay();
            var acquisition=await ReadDiagnosticHardware();
            var snapshot=acquisition.Snapshot;
            bool confirmed=PortableDiagnosticQuality.CoreConfirmed(snapshot,acquisition.Fresh,monitor.Confirmed);
            string currentTheme=theme switch{0=>"Azul GF",1=>"Dark",2=>"Claro",_=>"N/D"};
            string header=$"GERENCIADOR FINAL — diagnóstico local{Environment.NewLine}Formato: GF-DIAG-1{Environment.NewLine}Código desta exportação: {code}{Environment.NewLine}"+
                $"Gerado (UTC): {DateTimeOffset.UtcNow:O}{Environment.NewLine}Versão do assembly: {DiagnosticTrace.VersionLabel}{Environment.NewLine}Perfil GF: {GfTesterProfile.Name}{Environment.NewLine}"+
                $"Windows: {Environment.OSVersion.Version}; arquitetura: {RuntimeInformation.OSArchitecture}; processo: {RuntimeInformation.ProcessArchitecture}{Environment.NewLine}"+
                $"Runtime: {Environment.Version}; processadores lógicos disponíveis: {Environment.ProcessorCount}{Environment.NewLine}"+
                $"Privilégios: {(IsAdministrator()?"elevados":"comuns")}; interface: WPF; tema: {currentTheme}; animações: {animate}{Environment.NewLine}"+
                monitor.Detail+Environment.NewLine+
                "Navegação: duração do controlador síncrono, não envio nativo nem apresentação física. Lacunas de cadência da UI não medidas neste host. Nenhum dado enviado pelo GF; revise o TXT antes de compartilhar."+Environment.NewLine;
            var apps=Get<ListBox>(1,"LocalInventory").Items.Count;
            var drivers=Get<ListBox>(2,"LocalInventory").Items.Count;
            header+=$"Linhas atualmente visíveis (não comprovam inventário completo): aplicativos={apps}; drivers={drivers}"+Environment.NewLine;
            PortableDiagnosticSession.Sample(snapshot,WindowState==WindowState.Minimized||!IsVisible,false);
            State(7,"Salvando relatório local em Documentos…");
            await PortableDiagnosticSession.FlushAsync();
            string result=await Task.Run(()=>{
                string detail=header+$"SHA-256 do executável do processo: {PortableDiagnosticQuality.ProcessExecutableSha256()}{Environment.NewLine}"+
                    $"SHA-256 do assembly GF: {PortableDiagnosticQuality.ProductAssemblySha256()}{Environment.NewLine}"+
            $"MVID do assembly GF: {typeof(Product).Assembly.ManifestModule.ModuleVersionId:D}{Environment.NewLine}"+
                    "O executável host pode ser idêntico em compilações diferentes. O SHA-256 e MVID do assembly GF identificam a composição efetiva."+Environment.NewLine+
                    LocalDiagnosticReport.FormatWindowsConfiguration()+
                    PortableDiagnosticQuality.Coverage(snapshot,acquisition.Fresh,monitor.Confirmed,acquisition.State)+
                    PortableDiagnosticQuality.Volumes(acquisition.Volumes)+
                    (snapshot is null?"Hardware: nenhuma fotografia disponível nesta sessão."+Environment.NewLine:
                    LocalDiagnosticReport.FormatHardware(snapshot)+Environment.NewLine+
                    HardwareMonitoringDiagnosticReport.Format(snapshot)+Environment.NewLine)+
                    $"Fila de diagnóstico WPF: omitidos={PortableDiagnosticSession.Omitted}; falhas={PortableDiagnosticSession.Failed}."+Environment.NewLine;
                detail+=Environment.NewLine+reliability.TryReport()+Environment.NewLine;
                using var capture=LocalDiagnosticReport.Session.CaptureForExport();
                return LocalDiagnosticReport.SaveToDocuments(detail,capture,code);
            });
            DiagnosticTrace.Write("DIAGNOSTICO.EXPORTACAO_OK");
            if(!hardwareStop.IsCancellationRequested)
            {
                State(7,confirmed?"Relatório criado em Documentos. Revise antes de compartilhar.":"Relatório parcial criado em Documentos. Revise ou tente gerar novamente.");
                if(current==7)
                {
                    PresentAction("Diagnóstico local");
                    ExplainAction("Relatório salvo em: "+result);
                    ExplainAction("Código desta exportação (para o questionário): "+code);
                    if(!confirmed)ExplainAction("A coleta principal ficou parcial ou inconclusiva. O relatório indica as fontes; você pode tentar novamente.");
                    ExplainAction("Nenhum envio automático. Revise o arquivo e compartilhe apenas se desejar.");
                }
            }
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            DiagnosticTrace.Failure("DIAGNOSTICO.EXPORTACAO_FALHA",ex);
            if(!hardwareStop.IsCancellationRequested)State(7,"Não foi possível gerar o relatório local. Nenhum envio realizado.");
        }
        finally {exportingDiagnostic=false;maintaining=false;if(!hardwareStop.IsCancellationRequested)button.IsEnabled=true;}
    }
}
