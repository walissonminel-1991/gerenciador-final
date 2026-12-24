namespace GerenciadorAplicativos;
internal static class PortableUpdateHistory
{
    // No invented exit: pending covers uncertain post-dispatch state, including reboot.
    internal static UpdateAttemptResult? FromReviewed(bool started,bool confirmed,bool restored,int? exit)=>
        !started?null:new(confirmed?UpdateAttemptState.Confirmed:restored?UpdateAttemptState.Failed:UpdateAttemptState.Indeterminate,exit);
    // Terminal deploy uses zero solely as the UpdateLaunchGate protocol sentinel.
    // A failed final audit is explicitly not a confirmed result.
    internal static UpdateAttemptResult FromTerminal(UpdateAttemptResult outcome,bool audited)=>
        outcome with{ExitCode=null,State=audited?outcome.State:UpdateAttemptState.Indeterminate};
}
internal static class PortableRemovalHistory
{
    internal static UninstallStage? FromMsiExit(int exitCode,bool stableAbsent,bool consultationConclusive)=>exitCode switch
    {
        1602=>UninstallStage.Cancelled,
        1604 or 1618 or 1641 or 3010=>UninstallStage.Pending,
        0=>!stableAbsent?UninstallStage.Pending:consultationConclusive?UninstallStage.Finished:UninstallStage.Partial,
        _=>UninstallStage.Failed
    };
    internal static UninstallStage? FromRegistered(UninstallState state,bool dispatched,bool audited,bool consultationConclusive)=>
        !Enum.IsDefined(state)?null:!audited?UninstallStage.Pending:state switch{
            UninstallState.RegistrationAbsent=>!dispatched?UninstallStage.Pending:consultationConclusive?UninstallStage.Finished:UninstallStage.Partial,
            UninstallState.Cancelled or UninstallState.Refused=>dispatched?UninstallStage.Pending:UninstallStage.Cancelled,
            UninstallState.Pending=>UninstallStage.Pending,
            _=>UninstallStage.Failed
        };
    internal static UninstallStage? FromMsix(MsixRemovalState state,bool audited)=>
        !Enum.IsDefined(state)?null:!audited?UninstallStage.Pending:state switch{
            MsixRemovalState.Confirmed=>UninstallStage.Finished,
            MsixRemovalState.Pending=>UninstallStage.Pending,
            _=>UninstallStage.Failed
        };
}

internal sealed class PortableReliabilitySession(string? storageFolder=null) : IDisposable
{
    readonly object gate=new();
    LocalReliabilityHistory? history;
    ProgramEntry[] latest=[];
    InventoryDelta? last;
    bool reading,disposed,complete;
    string coverage="Nenhuma fotografia de Aplicativos observada nesta sessão.";
    LocalReliabilityHistory Open()
    {
        if(history is not null)return history;
        try
        {
            return history=new LocalReliabilityHistory(storageFolder??
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GF-WPF","Historico",GfTesterProfile.Enabled?"Testadores":"Completo"));
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or
            ArgumentException or NotSupportedException or InvalidOperationException)
        {
            // A missing/denied folder must not block the application inventory.
            // The original constructor returns with storage unavailable for a relative path.
            return history=new LocalReliabilityHistory("GF-MemoryOnly");
        }
    }
    internal void ReadStarted()
    {
        lock(gate)if(!disposed)reading=true;
    }
    internal void Observe(IReadOnlyList<PortableApp> registry,IReadOnlyList<LocalMsixApp> msix,
        bool sourcesComplete,IReadOnlySet<string> reviewableMsix) => ObserveReviewed(registry,msix,sourcesComplete,reviewableMsix,new HashSet<string>(StringComparer.OrdinalIgnoreCase));
    internal void ObserveReviewed(IReadOnlyList<PortableApp> registry,IReadOnlyList<LocalMsixApp> msix,
        bool sourcesComplete,IReadOnlySet<string> reviewableMsix,IReadOnlySet<string> removable)
    {
        lock(gate)
        {
            if(disposed)return;
            latest=registry.Where(x=>!x.Hidden).Select(x=>new ProgramEntry {
                Name=x.Name,Version=x.Version,Publisher=x.Publisher,InventoryId=x.InventoryId,
                InventoryOnly=x.Restricted,CanUninstall=removable.Contains(x.InventoryId)
            }).Concat(msix.Select(x=>new ProgramEntry {
                Name=x.Name,Version=x.Version,Publisher=x.Publisher,
                InventoryId=LocalMsixInventory.InventoryId(x),
                InventoryOnly=!reviewableMsix.Contains(LocalMsixInventory.InventoryId(x)),CanUninstall=removable.Contains(LocalMsixInventory.InventoryId(x))
            })).ToArray();
            complete=sourcesComplete&&!msix.Any(x=>x.Stale);
            // No launch/removal authorization recorded. The original motor
            // compares the full snapshot and refuses ambiguous/empty/partial input.
            last=Open().Observe(latest,complete);
            reading=false;
            coverage=complete?"Fontes Registro/MSIX informadas como completas.":"Fontes Registro/MSIX parciais; ausências inconclusivas.";
        }
    }
    internal void ReadFailed()
    {
        lock(gate)
        {
            if(disposed)return;
            reading=false;complete=false;latest=[];
            coverage="Última consulta falhou; nenhuma ausência ou remoção confirmada.";
            last=Open().Observe(latest,false);
        }
    }
    internal void RecordUpdateAttempt(UpdateAttemptResult result,bool diagnosticFailed)
    {
        lock(gate)
        {
            if(disposed||!Enum.IsDefined(result.State)||result.State==UpdateAttemptState.AlreadyAttempted)return;
            // Original Complete maps the typed result, not presentation text.
            // Empty identity/reason inputs; no new diagnostic stream or operation.
            try
            {
                var operation=new UpdateOperation("","",diagnosticFailed?_=>false:null,
                    snapshot=>Open().RecordUpdate(snapshot));
                operation.Complete(result);
            }
            catch(Exception ex) when(ex is not OutOfMemoryException){ /* History cannot change the operation. */ }
        }
    }
    internal void RecordUninstallStage(UninstallStage stage)
    {
        lock(gate)
        {
            if(disposed||!Enum.IsDefined(stage)||stage<UninstallStage.Finished)return;
            try{Open().RecordUninstall(new(stage,"",""));}
            catch(Exception ex) when(ex is not OutOfMemoryException){ /* Optional history. */ }
        }
    }
    internal string TryReport(){try{return Report();}catch(Exception ex) when(ex is not OutOfMemoryException){return "Histórico de confiabilidade indisponível; nenhuma ausência ou operação presumida.";}}
    internal string Report()
    {
        lock(gate)
        {
            string prefix="Cobertura: registros visíveis do Windows e MSIX do usuário atual (sem duplicação por Registro); não inclui jogos ou provedores gerenciados. Atualizações não consultadas nesta fotografia não são consideradas indisponíveis. "+
                "Códigos de atualização/desinstalação: somente resultados terminais tipados das rotas GF elegíveis. Bloqueios anteriores ao executor ou erros sem desfecho tipado podem não gerar evento; ausência de código não comprova ausência de execução. Para MSIX não há código de saída de processo; indicador de falha de diagnóstico registra apenas falha observada, não atesta auditoria completa.\n"+
                (reading?"Consulta em andamento; comparação atual não confirmada.\n":"")+coverage+"\n"+
                (reading?"Última comparação concluída: ":"")+(last?.Explanation??"Sem base anterior.")+"\n";
            if(history is null)return "GERENCIADOR FINAL — RELATÓRIO LOCAL DE CONFIABILIDADE\n"+prefix+
                "Nenhum evento local observado; não autoriza manutenção. Nenhum envio pelo GF.";
            return prefix+history.Report(latest,reading||!complete||last?.Comparable!=true);
        }
    }
    public void Dispose()
    {
        lock(gate)
        {
            if(disposed)return;
            disposed=true;history?.Dispose();
        }
    }
}