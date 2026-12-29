using System.Diagnostics;
using System.Windows.Controls;
namespace GerenciadorAplicativos;

// Keep the GF's original CleanupTarget/SafeTemporaryCleanup and RecycleBinCleanup.
// Adapter supplies exactly the existing five categories; no arbitrary path or service change.
internal sealed record CleanupPreviewInfo(CleanupTarget Target,CleanupState State,long Items,long Bytes,bool Partial,string Scope,RecycleBinSnapshot? Bin=null)
{
    internal bool Eligible => CleanupTarget.All.Contains(Target)&&!string.IsNullOrWhiteSpace(Scope)&&
        (State is CleanupState.Complete or CleanupState.Partial) && Items>0 && Bytes>=0 &&
        (Target!=CleanupTarget.RecycleBin || Bin is {Known:true} bin && bin.Items==Items && bin.Bytes==Bytes);
    internal string Caption=>State switch
    {
        CleanupState.Complete or CleanupState.Partial => $"{Items} item(ns) · {Bytes/1048576d:F1} MiB"+(Partial||State==CleanupState.Partial?" (parcial)":""),
        CleanupState.Missing=>"Pasta inexistente", CleanupState.Busy=>"Serviços em uso",CleanupState.Cancelled=>"Cancelado",
        CleanupState.Unavailable=>"Indisponível",_=>"Inconclusivo"
    };
}
internal static class PortableCleanupCategories
{
    internal static string FixedScope(CleanupTarget target)
    {
        if(target==CleanupTarget.RecycleBin)return "Lixeira do usuário atual";
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string parent=target==CleanupTarget.UserTemp||target==CleanupTarget.DirectX?local:windows;
        if(!Path.IsPathFullyQualified(parent))throw new InvalidDataException("Raiz indisponível.");
        string root=target==CleanupTarget.UserTemp?Path.Combine(local,"Temp"):
            target==CleanupTarget.DirectX?Path.Combine(local,"D3DSCache"):
            target==CleanupTarget.WindowsTemp?Path.Combine(windows,"Temp"):
            target==CleanupTarget.UpdateCache?Path.Combine(windows,@"SoftwareDistribution\Download"):
            throw new InvalidOperationException("Categoria desconhecida.");
        if(!Path.IsPathFullyQualified(root))throw new InvalidDataException("Raiz indisponível.");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
    }
    internal static bool ScopeStillSafe(CleanupTarget target,string confirmed,bool requireExisting=true)
    {
        try
        {
            if(!CleanupTarget.All.Contains(target)||string.IsNullOrWhiteSpace(confirmed)||
               !string.Equals(FixedScope(target),confirmed,StringComparison.OrdinalIgnoreCase))return false;
            if(target==CleanupTarget.RecycleBin)return true;
            if(target==CleanupTarget.UserTemp&&!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())),confirmed,StringComparison.OrdinalIgnoreCase))return false;
            if(!Directory.Exists(confirmed))return !requireExisting;
            return !File.GetAttributes(confirmed).HasFlag(FileAttributes.ReparsePoint);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException){return false;}
    }
    internal static CleanupPreviewInfo Estimate(CleanupTarget target,CancellationToken token)
    {
        if(token.IsCancellationRequested)return new(target,CleanupState.Cancelled,0,0,true,"");
        string scope;
        try{scope=FixedScope(target);}catch(Exception ex) when(ex is not OutOfMemoryException){return new(target,CleanupState.Unavailable,0,0,true,"");}
        if(target==CleanupTarget.RecycleBin)
        {
            var bin=RecycleBinCleanup.Query();
            return new(target,bin.Known?CleanupState.Complete:CleanupState.Unavailable,bin.Known?bin.Items:0,bin.Known?bin.Bytes:0,!bin.Known,scope,bin);
        }
        // The handle-based estimator distinguishes missing from inaccessible.
        if(!ScopeStillSafe(target,scope,requireExisting:false))return new(target,CleanupState.Unavailable,0,0,true,scope);
        var estimate=target.Estimate(token,null,scope);
        return new(target,estimate.State,estimate.EligibleFiles,estimate.EligibleBytes,estimate.Partial,scope);
    }
    internal static bool SameBin(RecycleBinSnapshot previous,RecycleBinSnapshot fresh)
        => RecycleBinCleanup.SameSnapshot(previous,fresh);
    internal static string Execute(CleanupPreviewInfo preview,CancellationToken token,Action<CleanupProgress> progress)
    {
        if(token.IsCancellationRequested||!preview.Eligible||!ScopeStillSafe(preview.Target,preview.Scope))return "Escopo ou autorização indisponível. Nenhuma limpeza iniciada.";
        if(preview.Target==CleanupTarget.RecycleBin)
        {
            if(preview.Bin is not {Known:true} previous)return "Prévia da Lixeira indisponível. Nada foi excluído.";
            var result=RecycleBinCleanup.EmptyReviewed(previous,token);
            if(result.PreviewChanged)return "A Lixeira mudou após a prévia. Analise e confirme novamente; nada foi excluído.";
            return result.State==CleanupState.Complete?"Lixeira consultada após a operação: vazia.":$"Lixeira: {result.State}; resultado não confirmado (0x{result.Error:X8}).";
        }
        var cleaned=preview.Target.Clean(token,progress,null,preview.Scope);
        return $"{cleaned.State} · {cleaned.Summary} · {cleaned.BytesRemoved/1048576d:F1} MiB confirmados.";
    }
    internal static string OpenDiskCleanup()
    {
        if(!GfTesterProfile.AdvancedCleanupAllowed)return GfTesterProfile.RestrictedMessage;
        string system=Environment.SystemDirectory;
        if(!Path.IsPathFullyQualified(system))throw new InvalidOperationException("Diretório Windows indisponível.");
        string path=Path.Combine(system,"cleanmgr.exe");
        if(!File.Exists(path))return "Ferramenta de Limpeza de Disco indisponível.";
        using var app=Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
        return app is null?"A abertura da ferramenta oficial não foi confirmada. Nenhuma exclusão executada pelo GF.":
            "Ferramenta oficial solicitada ao Windows. Escolha as categorias nela; o GF não executou nenhuma exclusão.";
    }
}
sealed partial class Product
{
    CancellationTokenSource? runningCleanupCancellation;
    static string EstimateField(CleanupTarget target)=>target==CleanupTarget.UserTemp?"Itemgfn0067":
        target==CleanupTarget.WindowsTemp?"Itemgfn0069":target==CleanupTarget.UpdateCache?"Itemgfn0071":
        target==CleanupTarget.RecycleBin?"Itemgfn0073":"Itemgfn0075";
    void BindCleanupCategories()
    {
        foreach(var (index,target) in new[]{(0,CleanupTarget.UserTemp),(1,CleanupTarget.WindowsTemp),(2,CleanupTarget.UpdateCache),(3,CleanupTarget.RecycleBin),(5,CleanupTarget.DirectX)})
        {
            var id="V269CleanupCommand"+index;
            Bind(3,id,()=>_=PreviewCleanup(target,id),"Revisar elegibilidade e confirmar limpeza de "+target.Title);
            Get<Button>(3,id).ToolTip=null;
        }
        Bind(3,"V269CleanupCommand4",()=>{
            if(maintaining||reviewing||current!=3)return;
            ReviewAction("V269CleanupCommand4","Limpeza avançada","cleanmgr-auto","Abrir a ferramenta oficial do Windows para escolher categorias? Nenhuma exclusão será executada pelo GF.",
                _=>Task.FromResult(OpenCleanupAssistant()));
        },"Abrir a ferramenta oficial, sem excluir.");
        if(GfTesterProfile.AdvancedCleanupAllowed)Get<Button>(3,"V269CleanupCommand4").ToolTip=null;
        Bind(3,"Itemgfn0060",()=>_=PreviewCleanup(null,"Itemgfn0060"),"Análise real das cinco categorias, sem apagar arquivos.");
        Get<Button>(3,"Itemgfn0060").Content="Analisar limpeza";
        Get<Button>(3,"Itemgfn0060").ToolTip=null;
        Bind(3,"Itemgfn0061",()=>_=RunCompleteMaintenanceAudit(),"Diagnosticar aplicativos, PnP, bibliotecas e segurança, somente leitura.");
    }
    string OpenCleanupAssistant()=>GfTesterProfile.AdvancedCleanupAllowed?PortableCleanupCategories.OpenDiskCleanup():GfTesterProfile.RestrictedMessage;
    async Task PreviewCleanup(CleanupTarget? single,string actionId)
    {
        if(maintaining||reviewing||current!=3)return;
        maintaining=true;
        var button=Get<Button>(3,actionId);button.IsEnabled=false;
        using var cancel=CancellationTokenSource.CreateLinkedTokenSource(hardwareStop.Token);
        runningCleanupCancellation=cancel;
        runningPage=3;runningTitle=single is null?"Analisar limpeza":"Analisar "+single.Title;
        runningDetail="Prévia de itens elegíveis, nenhuma exclusão executada.";phaseText="Consultando categorias.";phasePercent=null;
        var op=Guid.NewGuid();ShowRunning();runningStamp=actionView;
        Log($"operation {op:N} {actionId} 3 start");
        var previews=new List<CleanupPreviewInfo>();
        var targets=single is null?CleanupTarget.All:new[]{single};
        try
        {
            // Revoke old estimates as soon as a fresh consultation starts.
            foreach(var target in targets)Text(3,EstimateField(target),"Consultando…");
            foreach(var target in targets)
            {
                cancel.Token.ThrowIfCancellationRequested();
                OperationPhase(3,runningStamp,"Analisando "+target.Title);
                CleanupPreviewInfo item=await Task.Run(()=>PortableCleanupCategories.Estimate(target,cancel.Token),cancel.Token);
                previews.Add(item);Text(3,EstimateField(target),item.Caption);
            }
        }
        catch(OperationCanceledException){}
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            // No false zero; unreturned categories stay as not consulted.
            Log("cleanup preview inconclusive "+ex.GetType().Name);
        }
        finally{maintaining=false;runningCleanupCancellation=null;if(!hardwareStop.IsCancellationRequested)button.IsEnabled=true;}
        if(hardwareStop.IsCancellationRequested)return;
        bool wasCancelled=cancel.IsCancellationRequested;
        foreach(var pending in targets.Where(t=>!previews.Any(p=>p.Target==t)))
            Text(3,EstimateField(pending),wasCancelled?"Cancelado":"Não consultado");
        bool canReview=single is not null&&!wasCancelled&&previews.Count==1&&previews[0].Eligible&&current==3&&actionPage==3&&actionView==runningStamp;
        string summary=string.Join(Environment.NewLine,previews.Select(x=>x.Target.Title+": "+x.Caption));
        if(wasCancelled)summary+=Environment.NewLine+"Consulta cancelada; nenhuma exclusão executada.";
        else if(previews.Count!=(single is null?CleanupTarget.All.Count:1))summary+=Environment.NewLine+"Consulta parcial.";
        else summary+=Environment.NewLine+"Estimativa consultiva, nenhuma exclusão executada.";
        CompletePanelOperation(op,3,actionId,runningTitle,runningDetail,summary,
            showIfCurrent:actionPage==3&&actionPane?.Visibility==System.Windows.Visibility.Visible);
        if(!canReview)return;
        var preview=previews[0];
        if(preview.Target.Elevated&&!IsAdministrator())
        {
            ExplainAction("Para executar esta categoria, reabra o GF como administrador. Nenhuma exclusão executada.");
            return;
        }
        string detail=preview.Target==CleanupTarget.RecycleBin?"Esvaziar a Lixeira do usuário atual? Itens descartados serão excluídos permanentemente.":preview.Target==CleanupTarget.DirectX?
            "Excluir cache de shaders DirectX elegível? Jogos poderão recompilar shaders.":"Excluir permanentemente apenas temporários elegíveis com mais de 24 horas, no escopo da categoria?";
        if(preview.Target==CleanupTarget.UpdateCache)detail+=" Os serviços BITS e Windows Update devem estar parados; o GF não os interrompe.";
        ReviewAction(actionId,"Limpar "+preview.Target.Title,preview.Scope,detail+Environment.NewLine+"Prévia: "+preview.Caption+". A elegibilidade será reavaliada.",run=>ExecuteCleanup(preview,run));
    }
    async Task<string> ExecuteCleanup(CleanupPreviewInfo preview,int run)
    {
        if(preview.Target.Elevated&&!IsAdministrator())return "Requer sessão administrativa. Nenhuma exclusão executada.";
        using var cancel=CancellationTokenSource.CreateLinkedTokenSource(hardwareStop.Token);
        // SHEmptyRecycleBin is an indivisible native call; do not pretend it can be cancelled.
        bool cancellable=preview.Target!=CleanupTarget.RecycleBin;
        if(cancellable)
        {
            runningCleanupCancellation=cancel;
            if(current==3&&actionPage==3)ButtonAction("Cancelar limpeza","GFCancelCleanup",()=>{if(ReferenceEquals(runningCleanupCancellation,cancel))cancel.Cancel();});
        }
        try
        {
            string result=await Task.Run(()=>PortableCleanupCategories.Execute(preview,cancel.Token,
                p=>OperationPhase(3,run,$"Examinados: {p.Examined} · removidos: {p.Removed}")));
            Text(3,"Itemgfn0102",result);
            Text(3,EstimateField(preview.Target),"Reanalisar após operação");
            return result;
        }
        finally{runningCleanupCancellation=null;}
    }
}
