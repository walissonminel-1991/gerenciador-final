using System.Windows.Controls;
namespace GerenciadorAplicativos;

internal sealed record FullMaintenanceResult(MaintenanceReport Report,int Steam,int Epic,bool GamesPartial,
    string MsixStatus,IReadOnlyList<string> ManagedStatus,IReadOnlyList<SecurityHealthResult> Security)
{
    internal bool Complete=>!Report.Incomplete&&!GamesPartial&&Report.Devices.Supported&&
        MsixStatus=="ok"&&ManagedStatus.Count==3&&
        new[]{"scoop","scoop-global","chocolatey"}.All(provider=>ManagedStatus.Count(x=>x==provider+": ok"||x==provider+": absent")==1)&&
        Security.Count==2&&new[]{"Protecao antivirus","Protecao de firewall"}.All(category=>
            Security.Count(x=>x.Category==category&&(x.Level is SecurityHealthLevel.Ok or SecurityHealthLevel.Attention))==1);
    internal string Summary=>Complete?"Diagn\u00f3stico consultivo conclu\u00eddo.":"Diagn\u00f3stico consultivo parcial; existem leituras n\u00e3o confirmadas.";
    internal string Details()
    {
        var r=Report;
        var lines=new List<string>{
            $"Aplicativos registrados: {r.Installed}; associados ao cat\u00e1logo: {r.Recognized}; fabricantes: {r.WithPublisher}; vers\u00f5es: {r.WithVersion}.",
            $"Desinstaladores localizados: {r.UsableUninstallers}; ausentes: {r.MissingUninstallers}; n\u00e3o verific\u00e1veis: {r.UnverifiableUninstallers}.",
            r.InventoryIncomplete?"Invent\u00e1rio parcial: aus\u00eancia n\u00e3o comprovada.":"Invent\u00e1rio consultado sem falhas reportadas.",
            $"MSIX: {MsixStatus}. Fontes gerenciadas: {string.Join("; ",ManagedStatus)}.",
            r.Devices.Supported?$"Dispositivos: {r.Devices.Queried} examinados; {r.Devices.Disconnected} desconectados (n\u00e3o significa driver in\u00fatil); {r.Devices.WithProblems} presentes com c\u00f3digo de problema.":"Consulta PnP indispon\u00edvel ou parcial.",
            r.HistoricalPnP is {} h?$"Registro PnP: {h.Registered} inst\u00e2ncias PCI/USB/USBSTOR; {h.NotPresent} sem correspond\u00eancia observada. Isso n\u00e3o indica drivers remov\u00edveis.": "Compara\u00e7\u00e3o hist\u00f3rica PnP indispon\u00edvel.",
            $"Bibliotecas: Steam {Steam}, Epic {Epic}."+(GamesPartial?" Consulta parcial.":"")
        };
        if(r.Devices.Partial)lines.Add("A leitura dos dispositivos \u00e9 parcial; as contagens n\u00e3o representam toda a m\u00e1quina.");
        lines.AddRange(r.Devices.Categories.Select(x=>"Classe PnP: "+x));
        if(r.HistoricalPnP is {} h2)
        {
            lines.AddRange(h2.Buses.Select(x=>"Origem hist\u00f3rica: "+x));
            if(h2.Partial)lines.Add("Registro PnP parcial; erros de leitura: "+h2.ReadErrors);
        }
        lines.AddRange(Security.Select(x=>x.Category+" ["+x.Level+"]: "+x.Description));
        lines.AddRange(r.Concerns.Select(x=>"Revisar: "+x.Category+" - "+x.Name+": "+x.Description));
        lines.Add("Nenhum driver, arquivo ou chave do Registro foi removido. A leitura do Centro de Seguran\u00e7a n\u00e3o substitui o antiv\u00edrus.");
        return string.Join(Environment.NewLine+Environment.NewLine,lines);
    }
}

internal static class PortableFullMaintenance
{
    internal static async Task<FullMaintenanceResult> CaptureAsync()
    {
        var inventory=await Task.Run(MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety);
        var report=Task.Run(()=>MaintenanceAudit.Inspect(inventory.Items,inventoryIncomplete:inventory.Incomplete));
        var security=Task.Run(SecurityCenterHealth.Capture);
        await Task.WhenAll(report,security);
        return new(await report,inventory.Games.Steam,inventory.Games.Epic,inventory.Games.Partial,
            inventory.Msix.Status,inventory.Managed.Select(x=>x.Provider+": "+x.Status).ToArray(),await security);
    }
}

sealed partial class Product
{
    async Task RunCompleteMaintenanceAudit()
    {
        if(maintaining||reviewing||current!=3)return;
        maintaining=true;
        const string title="Diagn\u00f3stico completo";
        const string detail="Conferir instala\u00e7\u00f5es, dispositivos, bibliotecas locais e seguran\u00e7a do Windows. Nenhuma altera\u00e7\u00e3o.";
        var id=Guid.NewGuid();
        runningPage=3;runningTitle=title;runningDetail=detail;
        phaseText="Conferindo fontes locais do Windows.";phasePercent=null;
        ShowRunning();runningStamp=actionView;
        Log($"operation {id:N} GFFullMaintenance 3 start");
        string result,summary;
        try
        {
            var observed=await PortableFullMaintenance.CaptureAsync();
            summary=observed.Summary;
            result=summary+Environment.NewLine+Environment.NewLine+observed.Details();
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            summary="Diagnóstico não confirmado.";
            result=summary+" ("+ex.GetType().Name+"). Nenhuma alteração executada.";
        }
        finally{maintaining=false;}
        if(hardwareStop.IsCancellationRequested)return;
        CompletePanelOperation(id,3,"GFFullMaintenance",title,detail,result,summary,
            showIfCurrent:actionPage==3&&actionPane?.Visibility==System.Windows.Visibility.Visible);
    }
}
