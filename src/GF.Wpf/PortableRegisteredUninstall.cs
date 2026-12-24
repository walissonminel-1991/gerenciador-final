using System.IO;
using System.Threading;
namespace GerenciadorAplicativos;

// WPF adapter only. Original WinForms engines own selection, command validation,
// PE/signature checks, single launch, bundle relations and terminal observation.
internal sealed class PortableRegisteredUninstall : IDisposable
{
    internal PreparedUninstaller Prepared { get; }
    internal UninstallSnapshot Before { get; }
    internal UninstallRequest Request => Prepared.Request;
    internal string Review { get; }
    private readonly ResidualUninstallContext? residualContext;
    private int used;
    private PortableRegisteredUninstall(PreparedUninstaller prepared,UninstallSnapshot before,string review,ResidualUninstallContext? residual)
    {Prepared=prepared;Before=before;Review=review;residualContext=residual;}

    internal static bool CanOffer(PortableApp app) =>
        !app.RegisteredMsi&&!app.Restricted&&!PortableAppActions.HasPending(app.InventoryId)&&
        new[]{app.UninstallString,app.QuietUninstallString}.Any(command=>
            UninstallCommand.TryParse(command,out var parsed)&&parsed.ProductCode is null);

    // A row is not an authorization: it must still match the fresh original
    // full inventory, including the exact registered commands and scope.
    internal static bool Matches(PortableApp app,ProgramEntry entry) =>
        app.InventoryId.Equals(entry.InventoryId,StringComparison.OrdinalIgnoreCase)&&
        app.Name.Trim()==entry.Name&&app.Version.Trim()==entry.Version&&app.Publisher.Trim()==entry.Publisher&&
        app.InstallLocation.Trim()==entry.InstallLocation&&app.UninstallString==entry.UninstallString&&
        app.QuietUninstallString==entry.QuietUninstallString&&entry.InventorySource.StartsWith("Registro:",StringComparison.OrdinalIgnoreCase);

    internal static bool Complete(UnifiedInventoryScan scan) =>
        !scan.Incomplete&&scan.Registry.IncludesHiddenEntries&&scan.Registry.Duplicates==0&&
        scan.Msix.Items.All(x=>!x.Stale);

    internal static UninstallSnapshot Capture()
    {
        var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
        return new(scan.Items,Complete(scan));
    }

    internal static PortableRegisteredUninstall Prepare(PortableApp app)
    {
        if(!CanOffer(app))throw new InvalidDataException("Registro indisponível ou operação pendente.");
        var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
        if(!Complete(scan))throw new InvalidDataException("Inventário completo indisponível.");
        var selected=scan.Registry.Items.Where(x=>x.InventoryId.Equals(app.InventoryId,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(selected.Length!=1||!Matches(app,selected[0]))
            throw new InvalidDataException("Registro do aplicativo mudou.");
        var target=selected[0];
        if(ReviewedSquirrelProfiles.KnownInventory(target.InventoryId)&&(!ReviewedSquirrelProfiles.NormalUser()||ReviewedSquirrelProfiles.MatchInstalled(target,scan.Items) is null||!ReviewedSquirrelProfiles.Closed()))throw new InvalidDataException("Identidade Squirrel, sessao do usuario ou arquivos em uso.");
        if(ReviewedInnoProfiles.ByInventory(target.InventoryId) is {} profile&&
            (ReviewedInnoProfiles.MatchInstalled(profile,target,scan.Items) is null||!ReviewedInnoProfiles.Closed(profile)))
            throw new InvalidDataException("Identidade Inno, perfil ou arquivos em uso.");
        target.CanUninstall=BundlewareReview.CanLaunchIndividual(target)&&ActionableInventory.CanUninstall(target);
        var selection=BundlewareReview.PrepareUserSelection(scan.Registry,new[]{app.InventoryId});
        if(!selection.Eligible||selection.Requests.Count!=1||selection.Requests[0].Command.ProductCode is not null)
            throw new InvalidDataException("Desinstalador EXE registrado não verificável.");
        var request=selection.Requests[0];
        if(!SilentUninstallPolicy.UsesSilentMode(request))
            throw new InvalidDataException("Modo silencioso não comprovado; nenhuma execução iniciada.");
        var before=new UninstallSnapshot(scan.Items,true);
        if(!BundlewareReview.RelationsStillSafe(request,before,before)||
            (app.Name.StartsWith("7-Zip",StringComparison.OrdinalIgnoreCase)&&before.Items.Count(x=>x.Name.StartsWith("7-Zip",StringComparison.OrdinalIgnoreCase))>1))
            throw new InvalidDataException("Relação de pacote não segura.");
        ResidualUninstallContext? residual=null;
        try { residual=IntegratedResidualCleanup.Prepare(request.Original,before); }
        catch(Exception ex) when(IntegratedResidualCleanup.Expected(ex)) { /* Desinstalação continua; inspeção inconclusiva. */ }
        var proof=RegisteredUninstaller.Prepare(request,
            (path,signer)=>VerifiedUpdaters.VerifyAuthenticode(path,signer,out _),
            (path,signer)=>{VerifiedUpdaters.VerifyAuthenticode(path,signer,out var issue);return issue;});
        try
        {
            string detail=target.Name+" • "+target.Version+"\nEditor: "+target.Publisher+
                "\nDesinstalador: "+proof.StartInfo.FileName+"\n"+SilentUninstallPolicy.DescribeMode(request)+
                (proof.UnsignedWarning?"\nSem assinatura digital: confira o aplicativo antes de continuar.":
                 proof.PublisherWarning?"\nAssinatura válida com editor diferente do registro: confira o aplicativo.":
                 proof.TrustWarning?"\nConfiança da assinatura não confirmada pelo Windows: confira o aplicativo.":"")+
                "\n"+BundlewareReview.ExplainPotentialBundleImpact(target,before)+
                "\nO instalador pode remover dados. Depois da ausência confirmada, o GF poderá consultar resíduos, com confirmação separada para limpeza elegível." +
                (residual is null?"\nPreparação de consulta indisponível.":"");
            return new(proof,before,detail,residual);
        }
        catch{proof.Dispose();throw;}
    }

    static bool Audit(string text)
    {
        if(DiagnosticTrace.LogFilePath=="(indisponivel)"&&(GfTesterProfile.Enabled||!DiagnosticTrace.Start()))return false;
        return DiagnosticTrace.Write(text);
    }
    internal async Task<string> ExecuteAsync(Action<string> progress,Action<IntegratedResidualPlan>? offer=null,Action<UninstallStage>? recordRemoval=null)
    {
        if(Interlocked.Exchange(ref used,1)!=0)return "Revisão já utilizada; nenhuma nova execução.";
        var id=Request.Original.InventoryId;
        string identity=ResidualAppIdentity.From(Request.Original).TechnicalId;
        if(!Audit("EXE.REMOCAO etapa=consentimento estado=confirmado id="+identity))
            return "Diário indisponível. Nenhuma remoção iniciada.";
        if(!PortableAppActions.TryClaimPending(id))return "Operação anterior pendente; não repetir.";
        bool dispatched=false;
        try
        {
            var outcomes=await new UninstallBatch().RunAsync(new[]{Request},true,
                ()=>Task.FromResult(Capture()),
                (request,token)=>{
                    if(!Audit("EXE.REMOCAO etapa=despacho id="+identity))
                        throw new IOException("Diário indisponível antes do desinstalador.");
                    dispatched=true;
                    return Prepared.LaunchAsync(token);
                },token=>Task.Delay(500,token),progress:(request,stage)=>progress(stage switch{
                    "preparing"=>"Revalidando inventário e identidade…",
                    "working"=>"Aguardando o desinstalador registrado…",
                    "confirming"=>"Conferindo ausência estável no inventário…",
                    _=>"Conferindo operação…"}),
                preLaunchSafety:(request,current)=>BundlewareReview.RelationsStillSafe(request,Before,current)&&
                    (!ReviewedSquirrelProfiles.KnownInventory(request.Original.InventoryId)||ReviewedSquirrelProfiles.NormalUser()&&
                     current.Items.SingleOrDefault(x=>x.InventoryId==request.Original.InventoryId) is {} squirrel&&ReviewedSquirrelProfiles.MatchInstalled(squirrel,current.Items) is not null&&ReviewedSquirrelProfiles.Closed())&&
                    (!request.Original.InventoryId.Equals(ReviewedUnsignedInstalledExe.GimpInventory,StringComparison.OrdinalIgnoreCase)||
                     current.Items.SingleOrDefault(x=>x.InventoryId==request.Original.InventoryId) is {} actual&&
                                          ReviewedUnsignedInstalledExe.MatchInstalled(actual,current.Items))&&
                    (ReviewedInnoProfiles.ByInventory(request.Original.InventoryId) is not {} profile||
                     current.Items.SingleOrDefault(x=>x.InventoryId==request.Original.InventoryId) is {} entry&&
                     ReviewedInnoProfiles.MatchInstalled(profile,entry,current.Items) is not null&&ReviewedInnoProfiles.ClosedForRemoval(profile,Prepared.StartInfo.FileName)));
            var outcome=outcomes.SingleOrDefault();
            if(outcome is null){if(dispatched)recordRemoval?.Invoke(UninstallStage.Pending);return "Resultado indisponível; nenhuma confirmação, não repetir.";}
            bool audited=Audit("EXE.REMOCAO etapa=resultado id="+identity+" estado="+outcome.State+" motivo="+outcome.DiagnosticReason);
            if(audited&&(!dispatched||outcome.State==UninstallState.RegistrationAbsent))
                PortableAppActions.ResolvePending(id);
            if(!audited){if(PortableRemovalHistory.FromRegistered(outcome.State,dispatched,false,false) is {} pending)recordRemoval?.Invoke(pending);return "Resultado não confirmado: diário indisponível. Confira antes de repetir."; }
            var text=outcome.State switch {
                UninstallState.RegistrationAbsent=>"Registro ausente de forma estável, confirmado no inventário completo.",
                UninstallState.Refused or UninstallState.Cancelled=>dispatched?"Cancelamento após despacho; confira o resultado.":"Cancelamento antes do despacho.",
                UninstallState.Blocked=>"Remoção bloqueada: identidade, relação ou inventário alterado.",
                UninstallState.Pending=>"Resultado pendente. Não repita o desinstalador.",
                _=>"Remoção não confirmada ("+outcome.State+"). Confira o resultado antes de repetir."
            };
            if(outcome.Code is int code)text+=" Código: "+code+".";
            if(outcome.Reason.Length>0)text+=" "+outcome.Reason;
            bool consultationConclusive=false;
            if(outcome.State==UninstallState.RegistrationAbsent)
            {
                try
                {
                    progress("Consultando resíduos, sem excluir arquivos ou chaves…");
                    var after=Capture();
                    var relationship=BundlewareReview.ObserveAfterUninstall(outcome,Before,after);
                    if(relationship.RelatedBefore>0||relationship.MustShowPartialResult)
                        text+="\n"+relationship.Message;
                    var consultation=PortableResidualInspection.DescribeWithEvidence(outcome,residualContext,after,relationship,offer);
                    text+="\n"+consultation.Text;consultationConclusive=consultation.Conclusive;
                }
                catch(Exception ex) when(IntegratedResidualCleanup.Expected(ex))
                {text+="\nConsulta de resíduos inconclusiva. A remoção observada permanece registrada.";}
            }
            if(PortableRemovalHistory.FromRegistered(outcome.State,dispatched,audited,consultationConclusive) is {} stage)recordRemoval?.Invoke(stage);
            return text+"\nNenhuma limpeza de resíduos foi executada pelo GF.";
        }
        finally
        {
            Prepared.Dispose();
        }
    }

    public void Dispose()=>Prepared.Dispose();
}

// Presentation boundary: only the original read-only capture is reachable here.
// No plan is retained, returned to UI, or used as authorization to delete.
internal sealed record ResidualConsultation(string Text,bool Conclusive);
internal static class PortableResidualInspection
{
    internal static bool MayInspect(UninstallOutcome outcome,ResidualUninstallContext? context,
        UninstallSnapshot after,BundlePostRemovalReview relationship)
    {
        if(outcome.State!=UninstallState.RegistrationAbsent||context is null||!after.Complete||
            relationship.MustShowPartialResult||
            context.App!=ResidualAppIdentity.From(outcome.Request.Original))return false;
        return !UninstallResiduals.StillInstalled(context.App.Entry(),after.Items);
    }

    internal static string Describe(UninstallOutcome outcome,ResidualUninstallContext? context,
        UninstallSnapshot after,BundlePostRemovalReview relationship,Action<IntegratedResidualPlan>? offer=null)
        =>DescribeWithEvidence(outcome,context,after,relationship,offer).Text;
    internal static ResidualConsultation DescribeWithEvidence(UninstallOutcome outcome,ResidualUninstallContext? context,
        UninstallSnapshot after,BundlePostRemovalReview relationship,Action<IntegratedResidualPlan>? offer=null)
    {
        if(context is null||!MayInspect(outcome,context,after,relationship))
            return new("Resíduos: consulta inconclusiva ou bloqueada; identidade, inventário ou dependências não confirmados.",false);
        var plan=IntegratedResidualCleanup.Capture(context,after);
        if(plan.Assessment==ResidualAssessment.Removable&&IntegratedResidualCleanup.ValidPlan(plan))offer?.Invoke(plan);
        return new(Format(plan),plan.Assessment!=ResidualAssessment.Inconclusive);
    }

    internal static string Format(IntegratedResidualPlan plan)
    {
        string counts=$"Arquivos: {plan.Files.Count}; pastas: {plan.Directories.Count}; chaves: {plan.Keys.Count}; preservados: {plan.Preserved}.";
        return plan.Assessment switch {
            ResidualAssessment.Inconclusive=>"Resíduos: consulta inconclusiva. "+counts+" Contagens parciais; não comprovam ausência.",
            ResidualAssessment.Preserved=>"Resíduos: itens preservados por segurança. "+counts,
            ResidualAssessment.None=>"Resíduos: nenhum item identificado nos locais verificados. Não é prova de remoção total.",
            ResidualAssessment.Removable=>"Resíduos: itens identificados pela política original, para revisão; limpeza exige confirmação separada. "+counts,
            _=>"Resíduos: consulta inconclusiva."
        };
    }
}

// MSI uses the existing native product-state confirmation. This adapter binds
// the read-only inspection to the same registered product, not a new executor.
internal sealed record MsiResidualPreflight(UninstallRequest Request,UninstallSnapshot Before,ResidualUninstallContext Context);
internal static class PortableMsiResidualInspection
{
    internal static UninstallRequest? Bind(PortableApp app,string id,UninstallSnapshot before)
    {
        if(!before.Complete||app.Restricted||!app.RegisteredMsi||
            !UninstallCommand.TryParse(app.UninstallString,out var parsed)||
            parsed.ProductCode is not { } code||
            !Guid.TryParseExact(id,"B",out var product)||product==Guid.Empty||
            !Guid.TryParseExact(code,"B",out var commandProduct)||commandProduct!=product||
            !Guid.TryParseExact(app.InventoryId.Split('|').Last(),"B",out var registryProduct)||registryProduct!=product)
            return null;
        var matches=before.Items.Where(x=>x.InventoryId.Equals(app.InventoryId,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(matches.Length!=1||!PortableRegisteredUninstall.Matches(app,matches[0])||
            !UninstallBatch.SameRegistration(matches[0],matches[0])||
            !Guid.TryParseExact(matches[0].MsiProductCode,"B",out var inventoryProduct)||inventoryProduct!=product||
            before.Items.Count(x=>Guid.TryParseExact(x.MsiProductCode,"B",out var candidate)&&candidate==product)!=1||
            (app.Name.StartsWith("7-Zip",StringComparison.OrdinalIgnoreCase)&&
                before.Items.Count(x=>x.Name.StartsWith("7-Zip",StringComparison.OrdinalIgnoreCase))>1))
            return null;
        var request=new UninstallRequest(matches[0],parsed);
        return BundlewareReview.RelationsStillSafe(request,before,before)?request:null;
    }

    internal static MsiResidualPreflight? Prepare(PortableApp app,string id)
    {
        var before=PortableRegisteredUninstall.Capture();
        var request=Bind(app,id,before);
        if(request is null)return null;
        var context=IntegratedResidualCleanup.Prepare(request.Original,before);
        return new(request,before,context);
    }

    internal const string Inconclusive="Resíduos: consulta inconclusiva ou bloqueada; nenhuma limpeza foi executada.";

    internal static string Describe(PortableApp app,string id,bool stableAbsent,MsiResidualPreflight? preflight,
        Func<UninstallSnapshot> capture,Func<string,int> productState,Action<IntegratedResidualPlan>? offer=null)
        =>DescribeWithEvidence(app,id,stableAbsent,preflight,capture,productState,offer).Text;
    internal static ResidualConsultation DescribeWithEvidence(PortableApp app,string id,bool stableAbsent,MsiResidualPreflight? preflight,
        Func<UninstallSnapshot> capture,Func<string,int> productState,Action<IntegratedResidualPlan>? offer=null)
    {
        // The terminal proof and current Windows Installer state are separate
        // gates. A new registration or partial inventory cannot grant scope.
        if(!stableAbsent||preflight is null||
            !PortableRegisteredUninstall.Matches(app,preflight.Request.Original)||
            !string.Equals(preflight.Request.Command.ProductCode,id,StringComparison.OrdinalIgnoreCase)||
            productState(id)!=-1)return new(Inconclusive,false);
        var after=capture();
        if(!after.Complete||productState(id)!=-1||
            after.Items.Any(x=>x.InventoryId.EndsWith("|"+id,StringComparison.OrdinalIgnoreCase)||
                x.MsiProductCode.Equals(id,StringComparison.OrdinalIgnoreCase)))return new(Inconclusive,false);
        var outcome=new UninstallOutcome(preflight.Request,UninstallState.RegistrationAbsent);
        var relationship=BundlewareReview.ObserveAfterUninstall(outcome,preflight.Before,after);
        IntegratedResidualPlan? candidate=null;
        var message=PortableResidualInspection.DescribeWithEvidence(outcome,preflight.Context,after,relationship,x=>candidate=x);
        // Do not present a conclusive report if concurrent reinstall was observed.
        if(productState(id)!=-1)return new(Inconclusive,false);
        if(candidate is not null)offer?.Invoke(candidate);
        return message;
    }
}
