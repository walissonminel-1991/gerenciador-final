using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace GerenciadorAplicativos;

// A catalog observation alone does not authorize execution. Only vendor families
// with a reviewed noninteractive operation policy enter this bridge.
internal static class PortableAutomaticExecution
{
    static readonly Guid Family=Guid.Parse("BD3E870D-1D27-42F1-866B-8214DB56413A");
    static string Parent=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GerenciadorFinal.Work2","automatic-installers");
    static int gate;
    static readonly InstallerFileGuard.SessionProtection UncertainLocks=new();
    internal static bool GatePending=>Volatile.Read(ref gate)!=0;
    internal static bool RefreshGate()
    {
        bool pending;
        try { pending=ReviewedMsiPending.Observe(Parent,Family).Status!=ReviewedMsiPending.State.Clear; }
        catch {pending=true;}
        Volatile.Write(ref gate,pending?1:0);return pending;
    }
    internal static bool CanOffer(PortableAutomaticDiscovery.Evidence? e)
    {
        var now=DateTimeOffset.UtcNow;
        return e is {SilentCandidate:true,Status:"ok",Sha256.Length:64}&&
            (e.PackageId=="KDE.Krita"||e.PackageId==ReviewedUnsignedInstalledExe.GimpId&&e.Version==ReviewedUnsignedInstalledExe.GimpVersion&&e.Sha256.Equals(ReviewedUnsignedInstalledExe.GimpDigest,StringComparison.OrdinalIgnoreCase)||ReviewedInnoProfiles.IsOffer(e)||ReviewedSquirrelProfiles.IsOffer(e))&&
            e.Sha256.All(char.IsAsciiHexDigit)&&VerifiedUpdaters.TryVersion(e.Version,out _)&&
            e.ObservedAt<=now&&now-e.ObservedAt<=TimeSpan.FromMinutes(2)&&!GatePending;
    }
    internal static bool Policy(AutomaticInstaller i,AutomaticAppInstallation local)
        =>i.PackageId=="KDE.Krita"&&i.Name=="Krita"&&i.Type=="nullsoft"&&i.Architecture=="x64"&&i.Scope=="machine"&&
            i.ProductCode=="Krita_x64"&&i.Arguments=="/S"&&!i.Interactive&&local.HasRegisteredIdentity&&
            local.Kind=="nullsoft"&&local.Scope=="machine"&&local.Architecture=="x64"&&local.RegisteredCodeIdentity=="Krita_x64"&&
            AutomaticAppInstallation.ExpectedRegisteredSigner(local.Publisher,local.RegisteredSigner,local.RegisteredCodeIdentity,local.ProductName);
    sealed record Plan(ProgramEntry Entry,AutomaticAppInstallation Local,VerifiedUpdateRecipe Recipe);
    static async Task<Plan?> Prepare(PortableApp app,PortableAutomaticDiscovery.Evidence evidence,CancellationToken token)
    {
        var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
        var chosen=PortableAutomaticDiscovery.Exact(app,scan);
        if(chosen is null||PortableAutomaticDiscovery.IsSecuritySensitive(chosen))return null;
        var all=scan.Items.ToArray();
        var result=await AutomaticUpdateDiscovery.QueryAsync(all,all.Select(p=>PortableAutomaticDiscovery.Project(p,chosen)).ToArray(),token);
        var plans=result.Plans.Where(p=>ReferenceEquals(p.App,chosen)).ToArray();
        if(result.Diagnostic.Status!="ok"||plans is not [var plan]||!Policy(plan.Installer,plan.Installation)||
            plan.Installer.PackageId!=evidence.PackageId||plan.Installer.Version!=evidence.Version||
            !plan.Installer.Sha256.Equals(evidence.Sha256,StringComparison.OrdinalIgnoreCase))return null;
        chosen.AvailableVersion=plan.Installer.Version;chosen.IsUpdate=true;chosen.UpdateRequiresReview=false;
        AutomaticUpdateDiscovery.Attach(result);
        var recipe=AutomaticUpdateDiscovery.Resolve(chosen);
        return recipe!=null&&AutomaticUpdateDiscovery.IsAutomatic(recipe)&&!recipe.Interactive&&recipe.Arguments=="/S"&&
            AutomaticUpdateDiscovery.Safe(recipe,chosen,all)?new(chosen,plan.Installation,recipe):null;
    }
    static bool Preflight(Plan p,PortableApp app)
    {
        var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
        var chosen=PortableAutomaticDiscovery.Exact(app,scan);
        if(chosen is null||!AutomaticUpdateDiscovery.Safe(p.Recipe,chosen,scan.Items))return false;
        AutomaticUpdateDiscovery.RequireClosed(p.Recipe);
        var locks=InstallerLockScanner.Inspect([p.Local.Binary,p.Local.Uninstaller]);
        return locks.Success&&locks.Processes.Count==0;
    }
    internal sealed record Execution(VerifiedUpdateRecipe Recipe,string AuditId,string InventoryId,string Publisher,string Signer,string PackageId,string Version,
        Func<bool> Preflight,Func<bool> Confirm,Action Reserve,Action Release){internal bool UserScope{get;init;}}
    internal static Task<string> ExecuteAsync(PortableApp app,PortableAutomaticDiscovery.Evidence evidence,Action<string,double?>? phase=null,Action<UpdateAttemptResult,bool>? recordOutcome=null)
    {
        if(!CanOffer(evidence))return Task.FromResult("Consulta vencida ou pendência anterior.");
        if(ReviewedSquirrelProfiles.IsOffer(evidence))return ReviewedSquirrelProfiles.ExecuteUpdate(app,evidence,phase,recordOutcome);
        if(ReviewedInnoProfiles.ByPackage(evidence.PackageId) is {} profileFamily)
            return ReviewedInnoProfiles.ExecuteUpdate(profileFamily,app,evidence,phase,recordOutcome);
        if(evidence.PackageId==ReviewedUnsignedInstalledExe.GimpId)return ExecuteReviewedUnsignedAsync(app,evidence,phase,recordOutcome);
        return ExecuteCoreAsync(app.InventoryId,async ct=>{
            var p=await Prepare(app,evidence,ct);
            if(p is null)return null;
            bool Confirm(){var a=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();return !a.Incomplete&&AutomaticUpdateDiscovery.Confirm(p.Recipe,a.Items);}
            return new(p.Recipe,ResidualAppIdentity.From(p.Entry).TechnicalId,app.InventoryId,p.Local.Publisher,p.Local.RegisteredSigner,evidence.PackageId,evidence.Version,
                ()=>Preflight(p,app),Confirm,()=>AutomaticUpdateDiscovery.Reserve(p.Recipe),()=>AutomaticUpdateDiscovery.ReleaseBeforeStart(p.Recipe));
        },phase,recordOutcome);
    }
    static Task<string> ExecuteReviewedUnsignedAsync(PortableApp app,PortableAutomaticDiscovery.Evidence evidence,Action<string,double?>? phase,Action<UpdateAttemptResult,bool>? recordOutcome)
    {
        return ExecuteCoreAsync(app.InventoryId,async ct=>{
            bool Preflight()
            {
                var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();var row=PortableAutomaticDiscovery.Exact(app,scan);
                if(row is null||ReviewedUnsignedInstalledExe.MatchRegistration(row)!=ReviewedUnsignedInstalledExe.Old||
                    !ReviewedUnsignedInstalledExe.MatchInstalled(row,scan.Items))return false;
                foreach(var name in new[]{"gimp","gimp-3","gimp-3.2","gimp-console","gimp-console-3","gimp-console-3.2"}){var processes=Process.GetProcessesByName(name);try{if(processes.Length>0)return false;}finally{foreach(var process in processes)process.Dispose();}}
                var locks=InstallerLockScanner.Inspect([ReviewedUnsignedInstalledExe.Binary,ReviewedUnsignedInstalledExe.Uninstaller]);return locks.Success&&locks.Processes.Count==0;
            }
            bool Confirm()
            {
                var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
                var rows=scan.Items.Where(x=>x.InventoryId==ReviewedUnsignedInstalledExe.GimpInventory).ToArray();
                return !scan.Incomplete&&rows is [var row]&&ReviewedUnsignedInstalledExe.MatchInstalled(row,scan.Items,requireTarget:true);
            }
            if(!Preflight())return null;
            var m=await PortableFreshExe.ReadManifestFor(PortableFreshExe.Gimp,ct);
            if(m is null||m.Version!=evidence.Version||!m.Sha256.Equals(evidence.Sha256,StringComparison.OrdinalIgnoreCase)||!Preflight())return null;
            var recipe=ReviewedUnsignedInstalledExe.GimpRecipe();
            return new(recipe,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(app.InventoryId+"|"+app.Name+"|"+app.Publisher)))[..16],app.InventoryId,"The GIMP Team",recipe.RequiredSigner,evidence.PackageId,recipe.Version,Preflight,Confirm,()=>{},()=>{});
        },phase,recordOutcome);
    }
    internal static async Task<string> ExecuteCoreAsync(string claim,Func<CancellationToken,Task<Execution?>> prepare,Action<string,double?>? phase=null,Action<UpdateAttemptResult,bool>? recordOutcome=null)
    {
        if(!PortableAppActions.TryClaimPending(claim))return "Operação bloqueada: pendência anterior.";
        using var cts=new CancellationTokenSource(TimeSpan.FromMinutes(30));var ct=cts.Token;
        string? folder=null,path=null,parent=null,descriptor=null,recipeId=null,sha=null;
        byte[]? descriptorBytes=null;
        InstallerFileGuard.FileIdentity? initial=null,descriptorIdentity=null;
        IReadOnlyList<InstallerFileGuard.DirectoryIdentity>? chain=null;
        ReviewedMsiPending.Record? receipt=null;
        FileStream? package=null,configuration=null;
        string? configurationPath=null;
        byte[]? configurationBytes=null;
        InstallerFileGuard.FileIdentity? configurationIdentity=null;
        int? nativeExit=null;bool auditFailed=false;
        bool attempted=false,confirmed=false,clean=true;
        string outcome="Nenhuma instalação iniciada.";
        try
        {
            var plan=await prepare(ct)??throw new InvalidDataException("Identidade, política ou oferta mudou.");
            if(!plan.Preflight())throw new InvalidDataException("Instalação mudou ou arquivos estão em uso.");
            var recipe=plan.Recipe;recipeId=recipe.Identifier;sha=recipe.Sha256;
            if(sha is null)throw new InvalidDataException("Digest ausente.");
            string audit=plan.AuditId;
            if((DiagnosticTrace.LogFilePath=="(indisponivel)"&&(GfTesterProfile.Enabled||!DiagnosticTrace.Start()))||
                !DiagnosticTrace.Write("AUTO.EXE etapa=consentimento id="+audit))throw new IOException("Diário indisponível.");
            string local=InstallerFileGuard.ValidateLocalPath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            using var localLock=InstallerFileGuard.PinDirectory(local,true);
            string cache=Path.Combine(local,"GerenciadorFinal.Work2");
            Directory.CreateDirectory(cache);using var cacheLock=InstallerFileGuard.PinDirectory(cache,true);
            parent=Parent;Directory.CreateDirectory(parent);using var parentLock=InstallerFileGuard.PinDirectory(parent,true);
            var folderId=Guid.NewGuid();folder=Path.Combine(parent,folderId.ToString("N"));
            Directory.CreateDirectory(folder);using var folderLock=InstallerFileGuard.PinDirectory(folder,true);
            chain=folderLock.Identities();path=Path.Combine(folder,recipeId+".exe");
            string verified=await VerifiedUpdaters.DownloadTrackedAsync(recipe,folder,t=>phase?.Invoke(t,null),ct,
                p=>phase?.Invoke(p.Stage==UpdateStage.Downloading?"Baixando instalador oficial.":"Validando pacote.",p.Stage==UpdateStage.Downloading?p.Percent:null),
                f=>initial=InstallerFileGuard.ReadIdentity(f));
            if(verified!=path||!plan.Preflight())throw new InvalidDataException("Instalação mudou antes do despacho.");
            package=await VerifiedUpdaters.OpenVerifiedForLaunchAsync(recipe,path);
            VerifiedUpdaters.ValidateInstallerDirectory(recipe,path);
            if(!plan.Preflight())throw new InvalidDataException("Arquivos em uso.");
            string launchArguments=recipe.Arguments;
            if(ReviewedInnoProfiles.IsFresh(recipe))
            {
                configurationBytes=ReviewedInnoProfiles.FreshConfiguration(recipe)??throw new InvalidDataException("Perfil ausente.");
                configurationPath=Path.Combine(folder,"reviewed-profile.ini");
                using(var output=new FileStream(configurationPath,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough))
                {output.Write(configurationBytes);output.Flush(true);configurationIdentity=InstallerFileGuard.ReadIdentity(output);}
                configuration=InstallerFileGuard.OpenRead(configurationPath,true);
                if(InstallerFileGuard.ReadIdentity(configuration)!=configurationIdentity||!SHA256.HashData(configuration).SequenceEqual(SHA256.HashData(configurationBytes))||
                    Directory.EnumerateFileSystemEntries(folder).Any(p=>p!=path&&p!=configurationPath))
                    throw new InvalidDataException("Perfil alterado.");
                launchArguments=ReviewedInnoProfiles.FreshArguments(recipe,configurationPath);
            }
            var dir=chain.Last();var nonce=Guid.NewGuid();
            var record=new ReviewedMsiPending.Record(Family,new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(plan.PackageId+"|"+plan.Version)).AsSpan(0,16)),
                folderId,nonce,DateTime.UtcNow.Ticks,Environment.TickCount64,InstallerFileGuard.ReadIdentity(package),dir.Volume,dir.Index);
            if(!ReviewedMsiPending.Begin(parent,record))throw new IOException("Recibo pendente indisponível.");
            receipt=record;Volatile.Write(ref gate,1);
            descriptor=Path.Combine(parent,"operation-"+nonce.ToString("N")+".json");
            descriptorBytes=JsonSerializer.SerializeToUtf8Bytes(new{nonce,plan.InventoryId,plan.Publisher,plan.Signer,plan.PackageId,plan.Version,sha,recipeId,folderId,configurationSha=configurationBytes is null?null:Convert.ToHexString(SHA256.HashData(configurationBytes))});
            using(var f=new FileStream(descriptor,FileMode.CreateNew,FileAccess.Write,FileShare.Read,4096,FileOptions.WriteThrough))
            {f.Write(descriptorBytes);f.Flush(true);descriptorIdentity=InstallerFileGuard.ReadIdentity(f);}
            if(!DiagnosticTrace.Write("AUTO.EXE etapa=despacho id="+audit))throw new IOException("Diário indisponível.");
            if(plan.UserScope&&(!ReviewedSquirrelProfiles.IsApproved(recipe)||!ReviewedSquirrelProfiles.NormalUser()))throw new InvalidDataException("Sessao do usuario alterada.");
            plan.Reserve();
            phase?.Invoke((PortableFreshExe.IsFresh(recipe)||ReviewedInnoProfiles.IsFresh(recipe)||ReviewedSquirrelProfiles.IsFresh(recipe))?"Executando instalação silenciosa.":"Executando atualização silenciosa.",null);
            attempted=true;
            Process? process;
            try {process=Process.Start(new ProcessStartInfo(path){Arguments=launchArguments,UseShellExecute=!plan.UserScope,Verb=plan.UserScope?"":"runas",WorkingDirectory=Environment.SystemDirectory,WindowStyle=ProcessWindowStyle.Hidden});}
            catch(System.ComponentModel.Win32Exception ex)when(ex.NativeErrorCode==1223){attempted=false;plan.Release();throw;}
            using var proc=process??throw new IOException("Sem confirmação de início.");
            int exit=await VerifiedUpdaters.WaitForInstallerExitAsync(proc,TimeSpan.FromMinutes(15),ct);nativeExit=exit;
            if(exit is 3010 or 1641){ReviewedMsiPending.MarkReboot(parent,record);outcome="Reinício necessário; confirmação pendente, sem repetição automática.";}
            else if(exit!=0)outcome="Instalador retornou "+exit+"; resultado pendente, sem repetição automática.";
            else
            {
                phase?.Invoke("Confirmando registro e executável.",null);
                async Task<bool> Read()
                {
                    if(!plan.Confirm())return false;
                    await Task.Delay(400,ct);
                    return plan.Confirm();
                }
                bool observed=await UpdateInstallationContract.ConfirmAfterAsync(Read,ct);
                confirmed=observed&&DiagnosticTrace.Write("AUTO.EXE etapa=resultado estado=confirmado id="+audit);auditFailed=observed&&!confirmed;
                outcome=confirmed?recipe.ProductName+" "+recipe.Version+" confirmado no registro e executável.":"Instalação não confirmada; operação pendente.";
            }
        }
        catch(Exception ex)when(ex is not OutOfMemoryException){outcome=(attempted?"Operação pendente: ":"Bloqueado antes da execução: ")+ex.GetType().Name+"; sem repetição automática.";}
        finally
        {
            if(PortableUpdateHistory.FromReviewed(attempted,confirmed,false,nativeExit) is {} typed)recordOutcome?.Invoke(typed,auditFailed);
            if(attempted&&!confirmed&&package!=null){UncertainLocks.Retain(package);package=null;}
            package?.Dispose();
            if(attempted&&!confirmed&&configuration!=null){UncertainLocks.Retain(configuration);configuration=null;}
            configuration?.Dispose();
            if((!attempted||confirmed)&&configurationPath!=null)
            {
                try{
                    using var held=InstallerFileGuard.OpenResidual(configurationPath,true);
                    if(configurationIdentity is null||InstallerFileGuard.ReadIdentity(held)!=configurationIdentity||
                        configurationBytes is null||!SHA256.HashData(held).SequenceEqual(SHA256.HashData(configurationBytes)))clean=false;
                    else InstallerFileGuard.MarkResidualForDeletion(held);
                }catch{clean=false;}
            }
            if(!attempted||confirmed)
            {
                if(receipt is {} done&&parent!=null&&recipeId!=null&&sha!=null)
                {
                    clean=clean&&ReviewedMsiPending.CleanExeCache(parent,done,recipeId,sha);
                    if(clean&&descriptor!=null)
                    {
                        try {using var held=InstallerFileGuard.OpenResidual(descriptor,true);
                            if(descriptorIdentity is null||InstallerFileGuard.ReadIdentity(held)!=descriptorIdentity||descriptorBytes is null||
                                held.Length!=descriptorBytes.Length)clean=false;
                            else {byte[] read=new byte[descriptorBytes.Length];held.ReadExactly(read);if(!read.SequenceEqual(descriptorBytes))clean=false;else InstallerFileGuard.MarkResidualForDeletion(held);}}
                        catch {clean=false;}
                    }
                    if(clean)clean=ReviewedMsiPending.Complete(parent,done);
                }
                else if(folder!=null&&path!=null&&chain!=null)clean=clean&&ReviewedMsiPending.CleanAbandoned(folder,path,chain,initial);
                if(clean)PortableAppActions.ResolvePending(claim);
            }
            RefreshGate();
        }
        return !clean?outcome+" Cache ou recibo pendente preservado para revisão.":outcome;
    }
}
