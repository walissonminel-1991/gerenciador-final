using System.Windows.Controls;
namespace GerenciadorAplicativos;

sealed partial class Product
{
    readonly HashSet<string> msixPending=new(StringComparer.OrdinalIgnoreCase);
    static LocalMsixResult ReadMsixFamily(string family)
    {
        return LocalMsixInventory.ReadCurrentUserFamilyFresh(family);
    }
    static Task<MsixNativeRemoval> RemoveMsixFamily(string fullName)
    {
        return MsixUninstall.RemoveCurrentUserAsync(fullName);
    }
    static bool WriteMsixAudit(string text)
    {
        if(DiagnosticTrace.LogFilePath=="(indisponivel)"&&(GfTesterProfile.Enabled||!DiagnosticTrace.Start()))return false;
        return DiagnosticTrace.Write(text);
    }
    async Task ShowMsixRemoval(GfNativeData.Row row,MsixRemovalRequest request,bool? removeOnly)
    {
        if(removeOnly==false){ExplainAction("Atualiza\u00e7\u00e3o MSIX: gerencie na Microsoft Store. Nenhuma instala\u00e7\u00e3o iniciada.");return;}
        if(!row.CanAppRemoveReview||!MsixUninstall.CanOffer(request)||msixPending.Contains(request.InventoryId))
        {ExplainAction("Remo\u00e7\u00e3o indispon\u00edvel ou opera\u00e7\u00e3o anterior pendente de reconcilia\u00e7\u00e3o.");return;}
        int stamp=actionView;
        ExplainAction("Conferindo identidade MSIX do usu\u00e1rio atual.");
        try
        {
            var fresh=await Task.Run(()=>ReadMsixFamily(request.PackageFamilyName));
            if(!InView(1,stamp)||!ReferenceEquals(Get<ListBox>(1,"LocalInventory").SelectedItem,row))return;
            if(!MsixUninstall.CanStart(request,fresh))
            {ExplainAction("Pacote alterado ou invent\u00e1rio parcial. Atualize a lista; nenhuma remo\u00e7\u00e3o iniciada.");return;}
            void Review()
            {
                if(!row.CanAppRemoveReview)return;
                if(!InView(1,stamp)||!ReferenceEquals(Get<ListBox>(1,"LocalInventory").SelectedItem,row)||msixPending.Contains(request.InventoryId))return;
                string text="Remover o aplicativo MSIX da sua conta do Windows?"+Environment.NewLine+Environment.NewLine+
                    request.DisplayName+Environment.NewLine+"Vers\u00e3o: "+request.Version+Environment.NewLine+
                    "Fam\u00edlia do pacote: "+request.PackageFamilyName+Environment.NewLine+Environment.NewLine+
                    "O Windows pode remover dados do aplicativo e depend\u00eancias sem uso. N\u00e3o h\u00e1 desfazer autom\u00e1tico e n\u00e3o \u00e9 seguro interromper depois de iniciar.";
                bool refresh=false;
                ReviewAction("GFRemoveMsix","Confirmar desinstala\u00e7\u00e3o MSIX",request.InventoryId,text,
                    run=>RunMsixRemoval(request,run,confirmed=>refresh=confirmed),
                    expectedRow:row,refreshAfter:()=>refresh);
            }
            if(removeOnly==true)Review();
            else ButtonAction("Revisar desinstala\u00e7\u00e3o MSIX","GFMsixReview",Review);
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {if(InView(1,stamp))ExplainAction("Identidade MSIX n\u00e3o confirmada: "+ex.GetType().Name);}
    }
    async Task<string> RunMsixRemoval(MsixRemovalRequest request,int run,Action<bool> refresh)
    {
        if(msixPending.Contains(request.InventoryId))return "Opera\u00e7\u00e3o anterior pendente; n\u00e3o repetir.";
        OperationPhase(1,run,"Registrando consentimento e revalidando fam\u00edlia.");
        if(!await Task.Run(()=>WriteMsixAudit("MSIX.REMOCAO etapa=consentimento estado=confirmado")))
            return "Di\u00e1rio indispon\u00edvel. Nenhuma remo\u00e7\u00e3o iniciada.";
        msixPending.Add(request.InventoryId);
        OperationPhase(1,run,"Aguardando o Windows remover somente o pacote confirmado.");
        var outcome=await Task.Run(()=>MsixUninstall.ExecuteAsync(request,()=>ReadMsixFamily(request.PackageFamilyName),RemoveMsixFamily));
        bool audited=await Task.Run(()=>WriteMsixAudit("MSIX.REMOCAO etapa=resultado estado="+outcome.State.ToString().ToLowerInvariant()+
            " motivo="+outcome.Reason+(outcome.ErrorCode is int code?" codigo="+code:"")));
        if(audited&&(outcome.State==MsixRemovalState.Confirmed||
            outcome.State==MsixRemovalState.Blocked&&outcome.Reason is "preflight_unavailable" or "identity_or_inventory_changed"))
            msixPending.Remove(request.InventoryId);
        if(PortableRemovalHistory.FromMsix(outcome.State,audited) is {} stage)reliability.RecordUninstallStage(stage);
        var feedback=MsixUninstall.DescribeForUi(outcome,audited);
        refresh(feedback.RefreshInventory);
        return feedback.Explanation+Environment.NewLine+"Nenhuma limpeza residual ou remo\u00e7\u00e3o de outros usu\u00e1rios foi executada pelo GF.";
    }
}
