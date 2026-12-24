using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;

namespace GerenciadorAplicativos;

// Reuses read-only engines from GF 01d79086; no shell command, no background
// startup query, and no duplicate WMI request while a cancelled wait finishes.
internal sealed record RepairDiagnosticResult(string Summary,string Report,bool Complete,NetworkScan? Network=null)
{
    internal string Display => Report.StartsWith(Summary,StringComparison.Ordinal)?Report:Summary+Environment.NewLine+Environment.NewLine+Report;
}
internal sealed class PortableRepairDiagnostics
{
    readonly Dictionary<int,Task<RepairDiagnosticResult>> pending=new();
    internal async Task<RepairDiagnosticResult> ReadAsync(int command,CancellationToken token)
    {
        if(command is not (2 or 4 or 5 or 6 or 7 or 8))throw new ArgumentOutOfRangeException(nameof(command));
        if(!pending.TryGetValue(command,out var task)||task.IsCompleted)
        {
            task=Task.Run(()=>ReadCore(command));
            pending[command]=task;
            // Observe fault if the caller cancels the wait before WMI returns.
            _=task.ContinueWith(t=>{_ = t.Exception;},CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
        }
        try{return await task.WaitAsync(TimeSpan.FromSeconds(command==2?30:10),token);}
        catch(TimeoutException){return new("Consulta inconclusiva",
            "O Windows ainda está respondendo. Nenhuma conclusão ou correção foi inferida; uma consulta já iniciada não será duplicada.",false);}
    }
    internal static RepairDiagnosticResult FromNetwork(NetworkScan result)
    {
        string summary=NetworkDiagnostics.SuggestTargetedRepair(result) switch
        {
            "flush-dns"=>"Os dois nomes de teste não resolveram. Limpeza do cache DNS pode ser revisada; não comprova cache corrompido.",
            "network-repair-winsock"=>"DNS respondeu, mas os dois testes TCP falharam. Redefinição orientada pode ser revisada; não comprova falha do Winsock.",
            _ when result.HasWarnings=>"Há alertas; nenhuma correção automática segura foi identificada.",
            _ when result.Checks.Count==0||result.Checks.Any(check=>check.State=="Info")=>"Consulta parcial ou inconclusiva; não há diagnóstico definitivo.",
            _=>"Rede sem falhas nos testes disponíveis. Nenhum reparo indicado."
        };
        return new(summary,string.Join(Environment.NewLine,result.Checks.Select(check=>$"{check.Name} [{check.State}]: {check.Detail}")),
            result.Checks.Count>0&&result.Checks.All(check=>check.State!="Info"),result);
    }
    internal static async Task<RepairDiagnosticResult> ReadCore(int command)
    {
        switch(command)
        {
            case 2:return FromNetwork(await NetworkDiagnostics.AnalyzeAsync().ConfigureAwait(false));
            case 4:var audio=AudioOutputDiagnostic.Read();return new(audio.Summary,audio.Describe(),audio.State!=AudioOutputState.Inconclusive);
            case 5:var printer=ReadDefaultPrinter();return new(printer.Summary,printer.Describe(),printer.State!=PrinterQueueState.Inconclusive);
            case 6:var usb=ReadUsbDiagnosis();return new(usb.Summary,usb.Describe(),!usb.Partial);
            case 7:var chipset=ChipsetPnpDiagnostic.Evaluate(DriverInventory.Capture(CancellationToken.None));return new(chipset.Summary,chipset.Describe(),!chipset.Partial);
            case 8:var blue=BlueScreenEventLog.Read();return new(blue.Summary,blue.Describe(),!blue.Partial);
            default:throw new ArgumentOutOfRangeException(nameof(command));
        }
    }
    internal static bool ReviewDisconnectedDevice(bool? present, string? deviceClass,
        string? hardwareId, string? name)
    => MaintenanceAudit.ReviewDisconnectedDevice(present,deviceClass,hardwareId,name);

    internal static DeviceAudit ReadPnpDevices(Action<string, bool?, int?>? observe = null)
    => MaintenanceAudit.ReadPnpDevices(observe);

    internal static List<Dictionary<string, string>>? ReadLocalWmi(string query, params string[] columns)
    {
        if (!OperatingSystem.IsWindows()) return null;
        var result = new List<Dictionary<string, string>>();
        Type? type = Type.GetTypeFromProgID("WbemScripting.SWbemLocator");
        if (type is null) return null;
        object? locator = null, services = null, rows = null;
        try
        {
            locator = Activator.CreateInstance(type);
            dynamic connection = locator!;
            services = connection.ConnectServer(".", @"root\cimv2");
            dynamic scope = services;
            rows = scope.ExecQuery(query);
            if (rows is null) return null;
            foreach (object item in (System.Collections.IEnumerable)rows)
            {
                try
                {
                    dynamic entry = item;
                    var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string col in columns)
                    {
                        try
                        {
                            object? val = entry.Properties_.Item(col).Value;
                            dict[col] = val is null ? "" : Convert.ToString(val, CultureInfo.CurrentCulture) ?? "";
                        }
                        catch { dict[col] = ""; }
                    }
                    result.Add(dict);
                    if (result.Count >= 16) break;
                }
                finally { if (Marshal.IsComObject(item)) Marshal.FinalReleaseComObject(item); }
            }
        }
        finally
        {
            if (rows is not null && Marshal.IsComObject(rows)) Marshal.FinalReleaseComObject(rows);
            if (services is not null && Marshal.IsComObject(services)) Marshal.FinalReleaseComObject(services);
            if (locator is not null && Marshal.IsComObject(locator)) Marshal.FinalReleaseComObject(locator);
        }
        return result;
    }

    private static UsbPnpDiagnosis ReadUsbDiagnosis()
    {
        var observations = new List<UsbPnpObservation>();
        var snapshot = ReadPnpDevices((id, present, code) =>
        {
            if (UsbPnpDiagnostic.IsUsbInstance(id)) observations.Add(new(id, present, code));
        });
        return UsbPnpDiagnostic.Evaluate(observations, snapshot.Partial || !snapshot.Supported);
    }

    private static PrinterQueueDiagnosis ReadDefaultPrinter()
    {
        try
        {
            return PrinterQueueDiagnostic.Evaluate(ReadLocalWmi(
                "SELECT PrinterStatus, ExtendedPrinterStatus, DetectedErrorState FROM Win32_Printer WHERE Default = TRUE",
                "PrinterStatus", "ExtendedPrinterStatus", "DetectedErrorState"));
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or
            InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            return new(PrinterQueueState.Inconclusive);
        }
    }


}

internal sealed partial class Product
{
    PortableRepairDiagnostics? repairDiagnosticEngine;
    CancellationTokenSource? runningDiagnosticCancellation;
    void BindRepairDiagnostics()
    {
        foreach(var (command,title,detail) in new (int,string,string)[]{
            (2,"Analisar rede","Consulta adaptadores, gateway, dois nomes DNS e dois destinos TCP/443. Não altera a rede."),
            (4,"Diagnosticar áudio","Consulta saídas de áudio ativas e a saída padrão."),
            (5,"Diagnosticar impressora","Consulta somente o estado da fila padrão; não realiza impressão."),
            (6,"Diagnosticar USB","Consulta presença e códigos PnP de dispositivos USB."),
            (7,"Diagnosticar chipset","Consulta PnP de SMBus e ponte PCI-ISA; não instala drivers."),
            (8,"Diagnosticar tela azul","Consulta eventos de desligamento inesperado e registros de códigos de parada.")})
        {
            string id="V269RepairCommand"+command;
            Bind(4,id,()=>_=RunRepairDiagnostic(command,id,title,detail),detail);
            var button=Get<Button>(4,id);
            button.ToolTip=null;
            System.Windows.Automation.AutomationProperties.SetHelpText(button,detail);
        }
    }
    async Task RunRepairDiagnostic(int command,string actionId,string title,string detail)
    {
        if(maintaining||reviewing||current!=4)return;
        maintaining=true;
        if(command==2)InvalidateRepairNetwork();
        var button=Get<Button>(4,actionId);button.IsEnabled=false;
        var id=Guid.NewGuid();
        using var cancellation=CancellationTokenSource.CreateLinkedTokenSource(hardwareStop.Token);
        runningDiagnosticCancellation=cancellation;
        runningPage=4;runningMeterKind=GfMeterKind.Progress;
        runningTitle=title;runningDetail=detail;
        phaseText="Consultando fontes existentes do Windows.";phasePercent=null;
        ShowRunning();runningStamp=actionView;
        Log($"operation {id:N} {actionId} 4 start");
        RepairDiagnosticResult result;
        try
        {
            repairDiagnosticEngine??=new();
            result=await repairDiagnosticEngine.ReadAsync(command,cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
        }
        catch(OperationCanceledException){result=new("Consulta cancelada","A espera foi cancelada. Uma leitura já iniciada pode continuar; nenhuma manutenção foi executada.",false);}
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {result=new("Consulta inconclusiva",$"Falha na consulta ({ex.GetType().Name}). Nenhuma manutenção foi executada.",false);}
        finally{runningDiagnosticCancellation=null;maintaining=false;if(!hardwareStop.IsCancellationRequested)button.IsEnabled=true;}
        if(hardwareStop.IsCancellationRequested)return;
        if(command==2)StoreRepairNetwork(result.Network);
        string display=result.Display+(result.Complete?"":Environment.NewLine+Environment.NewLine+"Resultado parcial, cancelado ou inconclusivo.");
        CompletePanelOperation(id,4,actionId,title,detail,display);
    }
}
