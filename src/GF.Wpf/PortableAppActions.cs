using Microsoft.Win32;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;

namespace GerenciadorAplicativos;

internal sealed record PortableApp(string Name,string Version,string Publisher,string InventoryId,
    string InstallLocation,string UninstallString,bool RegisteredMsi,bool Restricted,bool Hidden)
{
    internal bool ReviewedMsiAlias {get;init;}
    internal string DisplayIcon {get;init;}="";
    internal string QuietUninstallString {get;init;}="";
    public DateOnly? DeclaredDate {get;init;}
    public long? DeclaredSizeBytes {get;init;}
    internal string DateLabel=>DeclaredDate?.ToString("dd/MM/yyyy",System.Globalization.CultureInfo.InvariantCulture)??"Não informado";
}

internal static class PortableAppActions
{
    internal sealed record ScanResult(IReadOnlyList<PortableApp> Items,bool Complete);
    private const string Arp=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private static readonly InstallerFileGuard.SessionProtection Locks=new();
    private static readonly HashSet<string> Pending=new(StringComparer.OrdinalIgnoreCase);
    internal static bool HasPending(string id){lock(Pending)return PortableAutomaticExecution.GatePending||Pending.Contains(id);}
    internal static bool TryClaimPending(string id){lock(Pending)return !PortableAutomaticExecution.RefreshGate()&&Pending.Add(id);}
    internal static void ResolvePending(string id){lock(Pending)Pending.Remove(id);}
    internal static ScanResult Scan()
    {
        var items=new List<PortableApp>();
        bool complete=true;
        foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
        {
            // WOW64: HKCU Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall is shared; retain canonical first view.
            // HKLM views remain distinct. Real duplicates still block authorization.
            if (hive == RegistryHive.CurrentUser && Environment.Is64BitOperatingSystem && view == RegistryView.Registry32) continue;
            try
            {
                using var root=RegistryKey.OpenBaseKey(hive,view);
                using var list=root.OpenSubKey(Arp);
                if(list is null)continue;
                foreach(string key in list.GetSubKeyNames())
                {
                    try
                    {
                        using var entry=list.OpenSubKey(key);
                        if(entry is null){complete=false;continue;}
                        string Get(string n)=>entry.GetValue(n,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string??"";
                        var name=Get("DisplayName");
                        if(name.Length==0)continue;
                        var hidden=entry.GetValue("SystemComponent") is 1;
                        bool related=new[]{"ParentKeyName","BundleProviderKey","BundleUpgradeCode","BundleCachePath","ReleaseType","ParentDisplayName"}
                            .Any(x=>entry.GetValue(x) is not null);
                        items.Add(new(name,Get("DisplayVersion"),Get("Publisher"),$"{hive}|{view}|{key}",
                            Get("InstallLocation"),Get("UninstallString"),entry.GetValue("WindowsInstaller") is 1,
                            ProtectedApplications.IsInventoryOnly(name,hidden)||related,hidden)
                            {DisplayIcon=Get("DisplayIcon"),QuietUninstallString=Get("QuietUninstallString"),
                             DeclaredDate=V269AppOrdering.ParseRegistryDate(entry.GetValue("InstallDate",null,RegistryValueOptions.DoNotExpandEnvironmentNames))??
                                 (entry.GetValue("WindowsInstaller") is 1&&Guid.TryParseExact(key,"B",out var product)&&product!=Guid.Empty&&MsiQueryProductState(key)==5?
                                     V269AppOrdering.ParseRegistryDate(MsiInfo(key,"InstallDate")):null),
                             DeclaredSizeBytes=AppInventoryMetadata.RegistrySizeBytes(entry.GetValue("EstimatedSize",null,RegistryValueOptions.DoNotExpandEnvironmentNames))});
                    }
                    catch(Exception ex) when(ex is UnauthorizedAccessException or IOException or System.Security.SecurityException){complete=false;}
                }
            }
            catch(Exception ex) when(ex is UnauthorizedAccessException or IOException or System.Security.SecurityException){complete=false;}
        }
        var snapshot=new ScanResult(complete?PortableReviewedMsi.ReconcileMariaDb(items):items,complete);
        PortableReviewedMsi.ReconcilePending(snapshot);PortableAutomaticExecution.RefreshGate();return snapshot;
    }
    internal static PortableApp? Resolve(ScanResult scan,string id) =>
        scan.Complete&&scan.Items.Where(a=>a.InventoryId.Equals(id,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray()
            is [var app]?app:null;

    internal static bool CanUpdate(PortableApp app,ScanResult scan)=>
        scan.Complete&&!app.Restricted&&!app.RegisteredMsi&&Resolve(scan,app.InventoryId)==app&&
        PortableSevenZipPolicy.SingleSevenZipRegistration(app,scan.Items)&&
        PortableSevenZipPolicy.TryVersion(app.Version,out var v)&&v<PortableSevenZipPolicy.Target;

    static string? MsiCode(PortableApp app)
    {
        if(app.Restricted||!app.RegisteredMsi||
            !UninstallCommand.TryParse(app.UninstallString,out var cmd)||cmd.ProductCode is not { } code||
            !Guid.TryParseExact(cmd.ProductCode,"B",out var product)||product==Guid.Empty)return null;
        if(PortableReviewedMsi.MariaDbRegistration(app) is {} recipe&&
            recipe.ProductCode.Equals(code,StringComparison.OrdinalIgnoreCase))return code;
        if(!Guid.TryParseExact(app.InventoryId.Split('|').Last(),"B",out var key)||
            key!=product)return null;
        return code;
    }
    // Preserve the original WinForms UninstallBatch shared_editions guard:
    // EXE and MSI variants of 7-Zip may share the same installation files.
    internal static bool SharedSevenZipEditions(PortableApp app,IReadOnlyList<PortableApp> items) =>
        app.Name.StartsWith("7-Zip",StringComparison.OrdinalIgnoreCase)&&
        items.Count(a=>a.Name.StartsWith("7-Zip",StringComparison.OrdinalIgnoreCase))>1;
    internal static bool CanRemoveRegistration(PortableApp app,ScanResult scan) =>
        scan.Complete&&Resolve(scan,app.InventoryId)==app&&MsiCode(app) is { } id&&
        !SharedSevenZipEditions(app,scan.Items)&&
        (!PortableReviewedMsi.MariaDbSensitive(app)||PortableReviewedMsi.MariaDbRegistration(app)!=null)&&
        scan.Items.Count(a=>a.InventoryId.EndsWith("|"+id,StringComparison.OrdinalIgnoreCase)||
              (PortableReviewedMsi.MariaDbRegistration(a) is {} recipe&&recipe.ProductCode.Equals(id,StringComparison.OrdinalIgnoreCase)))==1;
    internal static bool CanRemove(PortableApp app,ScanResult scan) =>
        !HasPending(app.InventoryId)&&!PortableReviewedMsi.PendingFor(app)&&CanRemoveIdentity(app,scan);
    internal static bool CanRemoveIdentity(PortableApp app,ScanResult scan) =>
        CanRemoveRegistration(app,scan)&&MsiCode(app) is { } id&&
        MsiQueryProductState(id)==5&&
        string.Equals(MsiInfo(id,"InstalledProductName"),app.Name,StringComparison.OrdinalIgnoreCase)&&
        string.Equals(MsiInfo(id,"VersionString"),app.Version,StringComparison.OrdinalIgnoreCase);

    [DllImport("msi.dll",EntryPoint="MsiQueryProductStateW",ExactSpelling=true,CharSet=CharSet.Unicode)]
    static extern int MsiQueryProductState(string product);
    [DllImport("msi.dll",EntryPoint="MsiGetProductInfoW",ExactSpelling=true,CharSet=CharSet.Unicode)]
    static extern uint MsiGetProductInfo(string product,string property,System.Text.StringBuilder value,ref uint length);
    static string? MsiInfo(string id,string property)
    {
        uint length=1024;
        var buffer=new System.Text.StringBuilder((int)length);
        return MsiGetProductInfo(id,property,buffer,ref length)==0?buffer.ToString():null;
    }


    internal static async Task<string> RemoveAsync(PortableApp app,Action<string>? phase=null,Action<IntegratedResidualPlan>? offer=null,Action<UninstallStage>? recordRemoval=null)
    {
        var before=Scan();
        string executor=Path.Combine(Environment.SystemDirectory,"msiexec.exe");
        var safe=CanRemove(app,before);
        if(!RemovalSafetyContract.CanStart(true,before.Complete,Resolve(before,app.InventoryId)==app,safe,File.Exists(executor)))
            return "Bloqueado: identidade MSI, inventário ou executor não verificado.";
        using var pinnedSystem=InstallerFileGuard.OpenWindowsMsiExecutor();
        string id=MsiCode(app)!;
        string? removalArgs=PortableReviewedMsi.SafeRemoveArguments(app,id);
        if(removalArgs is null)return "Bloqueado: contrato de preservação de dados não verificado.";
        bool maria=PortableReviewedMsi.MariaDbSensitive(app);
        if(maria){
            var recipe=PortableReviewedMsi.MariaDbRegistration(app);
            string? cached=MsiInfo(id,"LocalPackage");
            try{
                if(recipe is null||cached is null||
                    !string.Equals(Path.GetDirectoryName(InstallerFileGuard.ValidateLocalPath(cached)),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Installer"),StringComparison.OrdinalIgnoreCase))
                    return "Bloqueado: pacote MSI local não confirmado.";
                using var cachePin=InstallerFileGuard.OpenRead(cached,true);
                if(!PortableReviewedMsi.MatchesPackage(recipe,cached)||!PortableReviewedMsi.MariaDbBinarySet(recipe,app.Version))
                    return "Bloqueado: identidade e regra de preservação MariaDB não confirmadas.";
            }catch(Exception ex) when(IntegratedResidualCleanup.Expected(ex)){return "Bloqueado: não foi possível confirmar o contrato de preservação MariaDB.";}
        }
        MsiResidualPreflight? residue=null;
        phase?.Invoke("Preparando consulta de resíduos (somente leitura)…");
        try { if(!maria)residue=PortableMsiResidualInspection.Prepare(app,id); }
        catch(Exception ex) when(IntegratedResidualCleanup.Expected(ex)) { /* Consulta opcional inconclusiva. */ }
        // Recheck after acquiring the executable lease and consultation preflight, before claiming the operation.
        if(!CanRemove(app,Scan()))return "Bloqueado: a identidade ou as edições instaladas mudaram; revise novamente.";
        lock(Pending)if(!Pending.Add(app.InventoryId))return "A operação anterior precisa ser reconciliada; não repetir.";
        var start=new ProcessStartInfo(executor){WorkingDirectory=Environment.SystemDirectory,UseShellExecute=false};
        start.Arguments=removalArgs;
        phase?.Invoke("Aguardando o Windows Installer…");
        using var process=Process.Start(start)??throw new IOException("O Windows não confirmou a abertura do instalador.");
        using var wait=new CancellationTokenSource(TimeSpan.FromMinutes(15));
        try{await process.WaitForExitAsync(wait.Token);}catch(Exception ex) when(ex is not OutOfMemoryException){recordRemoval?.Invoke(UninstallStage.Pending);throw;}
        void Record(bool stable,bool conclusive){if(PortableRemovalHistory.FromMsiExit(process.ExitCode,stable,conclusive) is {} stage)recordRemoval?.Invoke(stage);}
        if(process.ExitCode==1602){Record(false,false);return "Remoção cancelada pelo usuário no Windows Installer."; }
        if(process.ExitCode is 1604 or 1618 or 1641 or 3010)
        {Record(false,false);return process.ExitCode is 1641 or 3010
                ?"Resultado pendente: o instalador informou reinício. O GF não o solicitou; confira o estado depois."
                :$"Resultado pendente (MSI {process.ExitCode}); confira o estado antes de repetir.";
        }
        if(process.ExitCode!=0){Record(false,false);return $"Desinstalação não confirmada (MSI {process.ExitCode}).";}
        phase?.Invoke("Conferindo ausência estável do registro MSI…");
        bool stable;try{stable=await ConfirmMsiRemovalAsync(app,id,Scan,MsiQueryProductState,()=>Task.Delay(500));}catch(Exception ex) when(ex is not OutOfMemoryException){Record(false,false);throw;}
        if(!stable){Record(false,false);return "Resultado pendente: o instalador saiu, mas a ausência estável do registro MSI não foi confirmada.";}
        ResolvePending(app.InventoryId);
        string text="Registro MSI removido, confirmado no inventário e no Windows Installer.";
        bool consultationConclusive=false;
        try
        {
            phase?.Invoke("Consultando resíduos, sem excluir arquivos ou chaves…");
            if(maria)text+="\nPreservação do diretório de dados solicitada ao instalador; consulte o backup. Nenhuma limpeza automática do banco foi executada.";
            else{var consultation=PortableMsiResidualInspection.DescribeWithEvidence(app,id,true,residue,PortableRegisteredUninstall.Capture,MsiQueryProductState,offer);text+="\n"+consultation.Text;consultationConclusive=consultation.Conclusive;}
        }
        catch(Exception ex) when(IntegratedResidualCleanup.Expected(ex))
        { text+="\n"+PortableMsiResidualInspection.Inconclusive; }
        Record(true,consultationConclusive);return text+"\nNenhuma limpeza de resíduos foi executada pelo GF.";
    }

    // Like UninstallBatch, observe the entire window; a temporary absence
    // during installer maintenance is not a terminal result. No residual deletion.
    internal static async Task<bool> ConfirmMsiRemovalAsync(PortableApp app,string id,
        Func<ScanResult> scan,Func<string,int> productState,Func<Task> betweenChecks)
    {
        int absent=0;
        for(int attempt=0;attempt<7;attempt++)
        {
            var after=scan();
            if(!after.Complete)return false;
            bool missing=!after.Items.Any(x=>x.InventoryId.Equals(app.InventoryId,StringComparison.OrdinalIgnoreCase)||
                x.InventoryId.EndsWith("|"+id,StringComparison.OrdinalIgnoreCase))&&productState(id)==-1;
            absent=missing?absent+1:0;
            if(attempt<6)await betweenChecks();
        }
        return RemovalSafetyContract.Confirmed(true,true,absent>=3,true);
    }

    static bool Closed()
    {
        foreach(var name in new[]{"7z","7zFM","7zG"})
        {
            var processes=Process.GetProcessesByName(name);
            try {if(processes.Length!=0)return false;}
            finally {foreach(var p in processes)p.Dispose();}
        }
        return true;
    }

    static async Task DownloadAsync(string file,CancellationToken token,Action<string,double?>? phase)
    {
        using var handler=new HttpClientHandler{AllowAutoRedirect=false};
        using var client=new HttpClient(handler){Timeout=TimeSpan.FromMinutes(4)};
        var uri=PortableSevenZipPolicy.Url;
        for(int i=0;i<5;i++)
        {
            if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo.Length!=0||
                uri.IdnHost is not ("github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                throw new InvalidDataException("Origem do pacote fora da lista oficial.");
            using var resp=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,token);
            if((int)resp.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                uri=new Uri(uri,resp.Headers.Location??throw new InvalidDataException("Redirecionamento sem destino."));
                continue;
            }
            resp.EnsureSuccessStatusCode();
            const int limit=32*1024*1024;
            if(resp.Content.Headers.ContentLength is >limit or 0)throw new InvalidDataException("Tamanho do pacote não aceito.");
            await using var source=await resp.Content.ReadAsStreamAsync(token);
            await using var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            int total=0;byte[] buffer=new byte[65536];
            while(await source.ReadAsync(buffer.AsMemory(),token) is int count&&count!=0)
            {
                total+=count;if(total>limit)throw new InvalidDataException("Pacote excedeu o limite.");
                await output.WriteAsync(buffer.AsMemory(0,count),token);
                if(resp.Content.Headers.ContentLength is long length && length>=total)
                    phase?.Invoke($"Download • {total*100/length}%",total*100d/length);
            }
            if(total==0)throw new InvalidDataException("Pacote vazio.");
            return;
        }
        throw new InvalidDataException("Redirecionamentos excessivos.");
    }

    internal static async Task<string> UpdateAsync(PortableApp app,Action<string,double?>? phase=null,Action<UpdateAttemptResult,bool>? recordOutcome=null)
    {
        if(!CanUpdate(app,Scan())||!Closed())return "Atualização bloqueada. Feche o 7-Zip e confira a instalação única elegível.";
        using var sourceTimeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        if(!await PortableAppOfficial.IsCurrentSevenZipAsync(app,Scan(),sourceTimeout.Token))
            return "Fonte oficial não confirmou a versão da receita revisada; nenhum instalador baixado.";
        lock(Pending)if(!Pending.Add(app.InventoryId))return "A tentativa anterior precisa ser reconciliada; não repetir.";
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(!Path.IsPathFullyQualified(local))throw new IOException("Perfil local indisponível.");
        string folder=Path.Combine(local,"GerenciadorFinal.Work2","installers",Guid.NewGuid().ToString("N"));
        string file=InstallerFileGuard.ValidateLocalPath(Path.Combine(folder,Path.GetFileName(PortableSevenZipPolicy.Url.AbsolutePath)));
        Directory.CreateDirectory(folder);
        using var directoryLease=InstallerFileGuard.PinDirectory(folder,allowLeafWrites:true);
        using var timer=new CancellationTokenSource(TimeSpan.FromMinutes(18));
        FileStream? locked=null;
        bool retained=false,started=false;
        try
        {
            phase?.Invoke("Baixando 7-Zip…",null);
            await DownloadAsync(file,timer.Token,phase);
            phase?.Invoke("Verificando integridade do instalador…",null);
            locked=InstallerFileGuard.OpenRead(file);
            await InstallerFileGuard.RequireDigestAsync(locked,PortableSevenZipPolicy.Digest);
            var result=await new UpdateLaunchGate().RunAsync(
                async ()=>await PortableAppOfficial.IsCurrentSevenZipAsync(app,Scan(),timer.Token)&&
                    CanUpdate(app,Scan())&&Closed()&&Directory.GetFileSystemEntries(folder).SequenceEqual(new[]{file},StringComparer.OrdinalIgnoreCase),
                async ()=>{
                    phase?.Invoke("Instalando 7-Zip…",null);
                    Locks.Retain(locked);retained=true;
                    using var process=Process.Start(new ProcessStartInfo(file){
                        WorkingDirectory=Environment.SystemDirectory,UseShellExecute=true,Verb="runas",Arguments="/S"
                    })??throw new TimeoutException("A instalação não pôde ser observada.");
                    started=true;
                    await process.WaitForExitAsync(timer.Token);return process.ExitCode;
                },
                async ()=>{
                    for(int i=0;i<4;i++)
                    {
                        var scan=Scan();
                        if(Resolve(scan,app.InventoryId) is { } live&&PortableSevenZipPolicy.SingleSevenZipRegistration(live,scan.Items)&&
                            PortableSevenZipPolicy.TryVersion(live.Version,out var version)&&version==PortableSevenZipPolicy.Target)return true;
                        await Task.Delay(500,timer.Token);
                    }
                    return false;
                },timer.Token,hasConfirmedInstallerStart:()=>started);
            // A verified exit 0 has no pending installer or restart requirement. Keep the claim for every other outcome.
            if(result.State==UpdateAttemptState.Confirmed&&result.ExitCode==0)ResolvePending(app.InventoryId);
            recordOutcome?.Invoke(result,false);
            return result.State==UpdateAttemptState.Confirmed
                ? (result.ExitCode==3010?"7-Zip "+PortableSevenZipPolicy.TargetLabel+" confirmado; o Windows solicitou reinício.":"7-Zip "+PortableSevenZipPolicy.TargetLabel+" confirmado no registro e no executável.")
                : $"Atualização {result.State}; confira o inventário. Sem repetição automática.";
        }
        finally {if(!retained)locked?.Dispose();}
    }
}




