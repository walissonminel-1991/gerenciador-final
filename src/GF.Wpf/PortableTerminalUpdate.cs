using System.Diagnostics;
using System.Windows.Controls;
namespace GerenciadorAplicativos;

internal static class PortableTerminalUpdate
{
    internal const string Family="Microsoft.WindowsTerminal_8wekyb3d8bbwe";
    const string Name="Microsoft.WindowsTerminal", Publisher="Microsoft Corporation", PublisherId="8wekyb3d8bbwe";
    static readonly Version Target=new(1,25,2733,0);
    static int pending;
    internal sealed record Plan(LocalMsixApp Selected,TerminalUpdateRecipe Recipe);
    static bool Identity(LocalMsixApp app)=>!app.Stale&&app.RecipeEligible&&app.PackageName==Name&&
        app.PackageFamilyName==Family&&app.PublisherId==PublisherId&&app.Publisher==Publisher&&
        app.Name=="Windows Terminal"&&app.ObservedArchitecture.Equals("X64",StringComparison.OrdinalIgnoreCase)&&
        Version.TryParse(app.Version,out var version)&&version.ToString()==app.Version&&
        app.PackageFullName==Name+"_"+app.Version+"_x64__"+PublisherId;
    internal static bool CanOffer(LocalMsixApp app)=>Identity(app)&&Version.Parse(app.Version)<Target;
    internal static bool Exact(LocalMsixApp selected,LocalMsixResult fresh)=>CanOffer(selected)&&
        fresh.Status=="ok"&&fresh.Failures==0&&fresh.Items is [var app]&&Identity(app)&&
        app.PackageFullName==selected.PackageFullName&&fresh.ObservedMainPackageFullNames is [var full]&&full==selected.PackageFullName;
    internal static bool Confirmed(LocalMsixResult fresh)=>fresh.Status=="ok"&&fresh.Failures==0&&
        fresh.Items is [var app]&&Identity(app)&&Version.Parse(app.Version)>=Target&&
        fresh.ObservedMainPackageFullNames is [var full]&&full==app.PackageFullName;

    internal static InstalledApp Project(LocalMsixApp app)=>new(app.Name,app.Version,app.Publisher,
        EligibleForUpdates:CanOffer(app),Architecture:"x64",Channel:"stable",Scope:"user",InstallType:"msix",
        InventoryId:LocalMsixInventory.InventoryId(app));

    internal static TerminalUpdateRecipe? ResolveEvidence(LocalMsixApp app,UpdateMatch match,ProviderScan scan,DateTimeOffset now)
    {
        if(!CanOffer(app)||match.Installed!=Project(app)||match.State!=MatchState.Candidate||
            match.RequiresReview||match.HasSourceConflict||match.IsStale||
            match.Observations is not [{SourceId:"windows-terminal",CanonicalId:"windows-terminal",
                Provider:"GitHub oficial",Channel:"stable",EvidenceKind:"vendor-release"} observation]||
            observation.ObservedAt==default||observation.ObservedAt>now||now-observation.ObservedAt>TimeSpan.FromMinutes(2)||
            scan.Diagnostics is not [{Provider:"windows-terminal",Status:"ok",UsedMemoryCache:false}])return null;
        return WindowsTerminalUpdater.Resolve(new ProgramEntry {Name=app.Name,Version=app.Version,Publisher=app.Publisher,
            InventoryOnly=true,IsUpdate=true,Source=observation.Provider,AvailableVersion=observation.Version});
    }

    static LocalMsixResult ReadFresh()=>LocalMsixInventory.ReadCurrentUserFamilyFresh(Family);
    internal static async Task<Plan?> Prepare(LocalMsixApp selected,CancellationToken token)
    {
        if(Volatile.Read(ref pending)!=0||!Exact(selected,ReadFresh()))return null;
        var app=Project(selected);
        using var source=new OfficialReleaseSources();
        var scan=await source.QueryAsync([app],token,forceRefresh:true);
        var evidence=MultiSourceMatcher.Merge([app],null,scan.Findings).Single();
        var recipe=ResolveEvidence(selected,evidence,scan,DateTimeOffset.UtcNow);
        return recipe!=null&&Exact(selected,ReadFresh())?new(selected,recipe):null;
    }

    // Never close or terminate a terminal session; require it to be closed before
    // preparing and immediately before deployment. Other sessions also block.
    static bool Closed()
    {
        var processes=Process.GetProcessesByName("WindowsTerminal");
        try{return processes.Length==0;}
        finally{foreach(var p in processes)p.Dispose();}
    }
    internal static async Task<string> Update(Plan plan,Action<string,double?> phase,Action<UpdateAttemptResult,bool>? recordOutcome=null)
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(20));
        var token=timeout.Token;
        if(!Closed()||await Prepare(plan.Selected,token)!=plan)return "Terminal aberto, identidade ou versão oficial alterada. Nenhuma atualização iniciada.";
        if(Interlocked.CompareExchange(ref pending,1,0)!=0)return "Tentativa anterior pendente; nenhuma repetição automática.";
        bool handedOff=false,confirmed=false;
        string folder="";
        try
        {
            if(DiagnosticTrace.LogFilePath=="(indisponivel)"&&(GfTesterProfile.Enabled||!DiagnosticTrace.Start())||
                !DiagnosticTrace.Write("TERMINAL_GITHUB.INICIO"))return "Diário indisponível. Nenhuma atualização iniciada.";
            string root=InstallerFileGuard.ValidateLocalPath(Path.GetTempPath());
            using var lease=InstallerFileGuard.PinDirectory(root,allowLeafWrites:true);
            folder=Path.Combine(root,"GerenciadorFinal-Terminal-"+Guid.NewGuid().ToString("N"));
            void Report(string message)=>phase(message,null);
            void Progress(UpdateProgress p)=>phase(p.Stage switch {
                UpdateStage.Downloading=>"Baixando pacote Microsoft…",UpdateStage.VerifyingIntegrity=>"Conferindo SHA-256…",
                UpdateStage.ValidatingIdentity=>"Conferindo manifesto MSIX…",UpdateStage.Revalidating=>"Revalidando família e versão…",
                UpdateStage.Installing=>"Aguardando Windows…",UpdateStage.Confirming=>"Conferindo versão instalada…",_=>"Preparando…"},
                p.Stage==UpdateStage.Downloading?p.Percent:null);
            string bundle=await WindowsTerminalUpdater.DownloadAndVerifyAsync(plan.Recipe,folder,Report,token,Progress);
            // Allow the operation's own prepare check while reserving all other offers.
            async Task<bool> Revalidate()
            {
                if(!Closed()||!Exact(plan.Selected,ReadFresh()))return false;
                var app=Project(plan.Selected);
                using var source=new OfficialReleaseSources();
                var scan=await source.QueryAsync([app],token,forceRefresh:true);
                return ResolveEvidence(plan.Selected,MultiSourceMatcher.Merge([app],null,scan.Findings).Single(),scan,DateTimeOffset.UtcNow)==plan.Recipe&&
                    Exact(plan.Selected,ReadFresh())&&Closed();
            }
            var outcome=await new UpdateLaunchGate().RunAsync(Revalidate,async ()=>{
                handedOff=true;
                await WindowsTerminalUpdater.DeployAsync(bundle,Report,token);
                return 0;
            },()=>UpdateInstallationContract.ConfirmAfterAsync(()=>Task.FromResult(Confirmed(ReadFresh())),token),token,Progress);
            bool audit=DiagnosticTrace.Write("TERMINAL_GITHUB.RESULTADO estado="+outcome.State);
            confirmed=outcome.State==UpdateAttemptState.Confirmed&&audit;
            recordOutcome?.Invoke(PortableUpdateHistory.FromTerminal(outcome,audit),!audit);
            return confirmed?"Windows Terminal atualizado; família e nova versão confirmadas no usuário atual.":
                "Atualização "+outcome.State+"; versão não confirmada ou diário indisponível. Nenhuma repetição automática.";
        }
        finally
        {
            // Original deployment retains package/file lease after timeout. Do not
            // remove its source or allow another dispatch until reconciled.
            if(!handedOff||confirmed)Volatile.Write(ref pending,0);
            if(confirmed&&folder.Length>0&&!WindowsTerminalUpdater.IsFolderProtected(folder))
            {
                // Delete only the original verified asset via the same held handle.
                // Never recursively delete a folder or a replacement at that path.
                try
                {
                    string file=Path.Combine(folder,"Microsoft.WindowsTerminal-"+Target+".msixbundle");
                    using var held=InstallerFileGuard.OpenResidual(file,deleteAccess:true);
                    await InstallerFileGuard.RequireDigestAsync(held,plan.Recipe.Sha256,CancellationToken.None);
                    InstallerFileGuard.MarkResidualForDeletion(held);
                }
                catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or
                    System.Security.Cryptography.CryptographicException or System.Security.SecurityException)
                {DiagnosticTrace.Write("TERMINAL_GITHUB.PACOTE_TEMPORARIO_PRESERVADO");}
            }
        }
    }
}

sealed partial class Product
{
    async Task ShowTerminalUpdate(GfNativeData.Row row,LocalMsixApp terminal)
    {
        if(maintaining||!row.CanAppUpdateReview||!ReferenceEquals(Get<ListBox>(1,"LocalInventory").SelectedItem,row))return;
        PresentAction("Windows Terminal • fonte oficial");
        int stamp=actionView;
        bool Current()=>InView(1,stamp)&&ReferenceEquals(Get<ListBox>(1,"LocalInventory").SelectedItem,row);
        ExplainAction("Conferindo identidade MSIX e versão estável publicada pela Microsoft. Nenhum pacote será baixado nesta consulta.");
        try
        {
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(25));
            var plan=await Task.Run(()=>PortableTerminalUpdate.Prepare(terminal,timeout.Token));
            if(!Current())return;
            if(plan is null){ExplainAction("Nenhuma receita direta atual confirmada. Consulte a Microsoft Store.");return;}
            ButtonAction("Atualizar para "+plan.Recipe.Version,"GFReviewTerminal",()=> {
                if(!Current())return;
                ReviewAction("GFUpdateWindowsTerminal","Atualizar Windows Terminal",row.Identity!,
                    "Atualizar apenas o pacote Microsoft.WindowsTerminal do usuário atual para "+plan.Recipe.Version+
                    "? Salve seu trabalho e feche o Terminal antes de confirmar. Nenhum processo será encerrado pelo GF.",
                    run=>Task.Run(()=>PortableTerminalUpdate.Update(plan,(message,pct)=>OperationPhase(1,run,message,pct),reliability.RecordUpdateAttempt)),expectedRow:row);
            });
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {if(Current())ExplainAction("Consulta não confirmada: "+ex.GetType().Name);}
    }
}
