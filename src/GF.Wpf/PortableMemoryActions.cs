using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
namespace GerenciadorAplicativos;

// Reconciled Fred V12: original memory policy and original selective trim engine.
// Only in-session explicit review of a single identity can authorize its reuse.
sealed partial class Product
{
    readonly SafeMemoryOptimizationPolicy memoryPolicy=new();
    WindowsLowMemorySignal? memoryPressure;
    CancellationTokenSource? memoryAutomaticStop;
    MemoryTrimTarget? memoryAuthorized;
    int verifiedMemoryAdjustments;
    static DateTime MemoryNow()=>DateTime.UtcNow;
    static MemoryTrimTarget? FindMemoryCandidate()=>SelectiveMemoryTrim.ChooseCandidate();
    static (bool Success,string Message) TrimMemoryCandidate(MemoryTrimTarget selected)
    {
        bool changed=SelectiveMemoryTrim.TryTrimAuthorized(selected,out var message);
        return (changed,message);
    }
    void BindMemoryActions()
    {
        Bind(5,"GFRamRelieve",()=>_=ReviewMemoryCandidate(),"Escolher somente um aplicativo em segundo plano e revisar a redução temporária.");
        Bind(5,"GFRamAuto",ToggleMemoryAutomatic,"Automático somente sob pressão e para a identidade autorizada nesta sessão.");
        Get<Button>(5,"GFRamRelieve").ToolTip=null;
        Get<Button>(5,"GFRamAuto").ToolTip=null;
        UpdateMemoryToggle();
        Closed+=(_,_)=>{StopMemoryAutomatic();memoryAuthorized=null;};
    }
    void UpdateMemoryToggle()
    {
        var b=Get<Button>(5,"GFRamAuto");
        if(!GfTesterProfile.AutomaticMemoryAllowed)
        {
            b.IsEnabled=false;b.Content="Automático: indisponível";
            b.ToolTip=GfTesterProfile.RestrictedMessage;
            AutomationProperties.SetHelpText(b,GfTesterProfile.RestrictedMessage);
            return;
        }
        b.Content=memoryPolicy.AutomaticEnabled?"Automático: ligado":"Automático: desligado";
        string target=memoryAuthorized is {} selected?
            $"Ajustes automáticos restritos a {selected.Name} (PID {selected.Pid}), identidade autorizada nesta sessão.":
            "Nenhum processo autorizado. Automático pode apenas limitar amostras antigas do próprio GF.";
        AutomationProperties.SetHelpText(b,target+$" Ajustes aceitos pelo Windows nesta sessão: {verifiedMemoryAdjustments}.");
        b.ToolTip=target;
    }
    void StopMemoryAutomatic()
    {
        memoryPolicy.AutomaticEnabled=false;
        memoryPolicy.ShouldOptimize(new MemoryRamSample(MemoryNow(),0,0),false,MemoryNow());
        var stop=memoryAutomaticStop;memoryAutomaticStop=null;
        if(stop!=null){stop.Cancel();stop.Dispose();}
        memoryPressure?.Dispose();memoryPressure=null;
    }
    void ToggleMemoryAutomatic()
    {
        if(!GfTesterProfile.AutomaticMemoryAllowed)return;
        if(current!=5)return;
        // Disabling is always allowed, even if a previous indivisible request is finishing.
        if(memoryPolicy.AutomaticEnabled)
        {
            StopMemoryAutomatic();
            UpdateMemoryToggle();
            State(5,"Ajustes automáticos desativados. Nenhum novo ajuste será iniciado.");
            return;
        }
        if(maintaining||reviewing)return;
        // Explicit opt-in; no new processes are discovered here.
        memoryAutomaticStop=new CancellationTokenSource();
        memoryPressure=new WindowsLowMemorySignal();
        memoryPolicy.AutomaticEnabled=true;
        UpdateMemoryToggle();
        State(5,memoryAuthorized is {} selected?
            "Automático ligado; somente "+selected.Name+" autorizado nesta sessão, sob pressão de RAM.":
            "Automático ligado; somente amostras antigas do GF. Nenhum aplicativo autorizado.");
    }
    async Task ReviewMemoryCandidate()
    {
        if(maintaining||reviewing||current!=5)return;
        maintaining=true;
        const string title="Aliviar RAM";
        const string detail="Selecionar somente um processo local em segundo plano. Nenhuma alteração antes de confirmar.";
        var id=Guid.NewGuid();
        runningPage=5;runningTitle=title;runningDetail=detail;
        phaseText="Consultando aplicativos elegíveis.";phasePercent=null;
        ShowRunning();runningStamp=actionView;
        Log($"operation {id:N} GFRamInspect 5 start");
        MemoryTrimTarget? target=null;string? failure=null;
        try{target=await Task.Run(FindMemoryCandidate);}
        catch(Exception ex) when(ex is not OutOfMemoryException){failure="Consulta não confirmada ("+ex.GetType().Name+").";}
        finally{maintaining=false;}
        if(hardwareStop.IsCancellationRequested)return;
        bool canReview=target!=null&&InView(5,runningStamp)&&actionPane?.IsVisible==true;
        string result=failure??(target==null?"Nenhum aplicativo adequado para aliviar RAM agora.":
            canReview?"Identidade consultada para revisão; nenhuma memória alterada.":"Consulta terminada; solicite novamente para revisar a identidade atual.");
        CompletePanelOperation(id,5,"GFRamInspect",title,detail,result,
            showIfCurrent:actionPage==5&&actionPane?.Visibility==Visibility.Visible);
        if(!canReview||target is null)return;
        string identity=target.Pid+"|"+target.StartedUtc.Ticks+"|"+target.Executable;
        string review="Permitir que o Windows reduza temporariamente a RAM de "+target.Name+" (PID "+target.Pid+")?"+
            Environment.NewLine+Environment.NewLine+target.Executable+Environment.NewLine+
            "O programa não será encerrado e arquivos não serão apagados. Ele pode ficar mais lento ao reutilizar dados. "+
            "Automático, se ativado, ajusta apenas este mesmo processo nesta sessão.";
        ReviewAction("GFRamTrim",title,identity,review,async run=>{
            OperationPhase(5,run,"Revalidando PID, início e executável no mesmo handle.");
            var outcome=await Task.Run(()=>TrimMemoryCandidate(target));
            memoryAuthorized=outcome.Success?target:null;
            memoryPolicy.RecordRun(MemoryNow());
            if(outcome.Success)verifiedMemoryAdjustments++;
            UpdateMemoryToggle();
            Log("RAM.PROCESSO_ESCOLHIDO resultado="+(outcome.Success?"ok":"indisponivel"));
            return outcome.Message;
        });
    }
    void EvaluateMemoryPressure(MemoryRamSample? sample)
    {
        if(!GfTesterProfile.AutomaticMemoryAllowed)return;
        if(!memoryPolicy.AutomaticEnabled)return;
        // Missing, invalid or interrupted readings end the consecutive-pressure streak.
        if(maintaining||reviewing||sample==null||sample.TotalBytes==0||sample.AvailableBytes>sample.TotalBytes)
        {
            memoryPolicy.ShouldOptimize(new MemoryRamSample(MemoryNow(),0,0),false,MemoryNow());
            return;
        }
        bool low=memoryPressure?.IsLow()??false;
        if(!memoryPolicy.ShouldOptimize(sample,low,MemoryNow()))return;
        _=RunAutomaticMemory();
    }
    async Task RunAutomaticMemory()
    {
        if(!GfTesterProfile.AutomaticMemoryAllowed)return;
        if(!memoryPolicy.AutomaticEnabled||maintaining||reviewing||memoryAutomaticStop is not {} authority)return;
        var token=authority.Token;
        maintaining=true;
        memoryPolicy.RecordRun(MemoryNow());
        var target=memoryAuthorized;
        string? outcomeText=null;
        try
        {
            if(target!=null)
            {
                // Turning auto off before dispatch prevents a new native request.
                // Once EmptyWorkingSet is called, it is indivisible and must finish.
                var outcome=await Task.Run(()=>token.IsCancellationRequested?
                    (Success:false,Message:"Ajuste automático cancelado antes de iniciar."):TrimMemoryCandidate(target));
                if(outcome.Success)verifiedMemoryAdjustments++;
                else if(!token.IsCancellationRequested)memoryAuthorized=null;
                outcomeText=outcome.Message;
                Log("RAM.PROCESSO_AUTORIZADO resultado="+(outcome.Success?"ok":"indisponivel"));
            }
            if(!token.IsCancellationRequested)
            {
                // The GF's bounded chart history, not the Windows standby cache.
                int before=memorySamples.Count;
                while(memorySamples.Count>30)memorySamples.Dequeue();
                if(before!=memorySamples.Count)
                {
                    RefreshMemoryTrace();
                    outcomeText=(outcomeText==null?"":outcomeText+Environment.NewLine)+
                        $"{before-memorySamples.Count} amostra(s) antigas do gráfico GF descartadas. RAM física recuperada não medida.";
                }
            }
            if(!hardwareStop.IsCancellationRequested)UpdateMemoryToggle();
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            memoryAuthorized=null;outcomeText="Ajuste automático não confirmado ("+ex.GetType().Name+").";
            if(!hardwareStop.IsCancellationRequested)UpdateMemoryToggle();
        }
        finally{maintaining=false;}
        // Keep automatic records on Sistema without reopening the panel or replacing
        // any recent manual result; do not interrupt navigation or mix tab histories.
        if(outcomeText!=null&&!hardwareStop.IsCancellationRequested)
        {
            var record=new OperationRecord(Guid.NewGuid(),5,"GFRamAutomatic",DateTime.Now,"RAM • ajuste automático",
                "Política original de pressão, intervalo e identidade autorizada; nenhum alvo novo.",outcomeText);
            operationLog.Insert(0,record);
            if(operationLog.Count>100)operationLog.RemoveAt(100);
            if(current==5&&historyEntry!=null)historyEntry.Visibility=Visibility.Visible;
        }
    }
}
