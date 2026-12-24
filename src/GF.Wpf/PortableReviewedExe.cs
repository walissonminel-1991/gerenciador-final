namespace GerenciadorAplicativos;

// Narrow bridge for original, locally reviewed signed EXE recipes only.
// Online version metadata is never an installer URL/argument authority.
internal static class PortableReviewedExe
{

    internal sealed record Plan(PortableApp App,ProgramEntry Original,VerifiedUpdateRecipe Recipe);

    internal static VerifiedUpdateRecipe? ResolveEvidence(ProgramEntry local,PortableAppOfficial.Evidence? evidence,DateTimeOffset now)
    {
        if(evidence is not { Match:{State:MatchState.Candidate,RequiresReview:false,HasSourceConflict:false,IsStale:false} match }
            ||match.Observations is not [{ Provider:"GitHub oficial",Channel:"stable",EvidenceKind:"vendor-release" } observation]
            ||observation.SourceId is not ("obs" or "notepadpp" or "sumatrapdf")||observation.CanonicalId!=observation.SourceId
            ||observation.ObservedAt==default||observation.ObservedAt>now||now-observation.ObservedAt>TimeSpan.FromMinutes(2)
            ||evidence.Scan.Diagnostics is not [{Status:"ok",UsedMemoryCache:false} provider]||provider.Provider!=observation.SourceId
            ||!match.Installed.EligibleForUpdates||!ApplicationIdentityCatalog.MatchesOfficialSource(local.Name,local.Publisher,observation.SourceId)
            ||match.Installed.InventoryId!=local.InventoryId||match.Installed.Name!=local.Name||
            match.Installed.Version!=local.Version||match.Installed.Publisher!=local.Publisher||local.InventoryOnly||
            !string.IsNullOrEmpty(local.MsiProductCode))return null;
        // Set only the original review-model fields from the verified version observation.
        local.AvailableVersion=observation.Version;local.Source=observation.Provider;local.IsUpdate=true;
        local.UpdateRequiresReview=false;
        var recipe=VerifiedUpdaters.ResolveReviewed(local);
        return recipe!=null&&VerifiedUpdaters.IsApprovedRecipe(recipe)&&
            (UpdateInstallationContract.For(recipe.Identifier)?.Family==observation.SourceId||
             observation.SourceId=="sumatrapdf"&&IsSumatra(recipe))?recipe:null;
    }

    static ProgramEntry? Exact(PortableApp app,UnifiedInventoryScan scan)
    {
        if(scan.Incomplete||app.Restricted||app.RegisteredMsi||app.Hidden)return null;
        var rows=scan.Items.Where(p=>p.InventoryId.Equals(app.InventoryId,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if(rows is not [var local]||local.InventoryOnly||local.HiddenFromNormalView||!local.BundleMetadataReliable||
            local.BundleProviderKey.Length!=0||local.BundleParentKeyName.Length!=0||local.Name!=app.Name||local.Version!=app.Version||
            local.Publisher!=app.Publisher||local.InstallLocation!=app.InstallLocation||local.UninstallString!=app.UninstallString||
            local.MsiProductCode.Length!=0)return null;
        return local;
    }

    static bool IsSumatra(VerifiedUpdateRecipe recipe)=>recipe.Identifier is "sumatrapdf-x64-3.6.1" or "sumatrapdf-x86-3.6.1";
    // Scope and architecture from actual standard-path PE discovery, never from name or registry view alone.
    internal static bool SumatraScopeMatches(VerifiedUpdateRecipe recipe,ProgramEntry chosen,bool x64,bool allUsers)
        =>IsSumatra(recipe)&&VerifiedUpdaters.IsApprovedRecipe(recipe)&&!chosen.InventoryOnly&&
            chosen.Name.Equals("SumatraPDF",StringComparison.OrdinalIgnoreCase)&&chosen.MsiProductCode.Length==0&&
            chosen.InventoryId.Split('|') is [var hive,("Registry32" or "Registry64"),{Length:>0}]&&
            hive==(allUsers?"LocalMachine":"CurrentUser")&&
            x64==(recipe.Identifier=="sumatrapdf-x64-3.6.1")&&allUsers==recipe.Arguments.Contains("-all-users",StringComparison.Ordinal)&&
            UninstallCommand.TryParse(chosen.UninstallString,out var command)&&command.ProductCode is null;

    static bool Safe(VerifiedUpdateRecipe recipe,ProgramEntry chosen,IReadOnlyList<ProgramEntry> rows)
    {
        if(!IsSumatra(recipe))return UpdateInstallationContract.IsSafe(recipe,chosen,rows);
        if(rows.Count(p=>p.Name.StartsWith("SumatraPDF",StringComparison.OrdinalIgnoreCase))!=1||
            rows.Count(p=>p.InventoryId.Equals(chosen.InventoryId,StringComparison.OrdinalIgnoreCase))!=1)return false;
        var detected=VerifiedUpdaters.DetectSumatraInstallation(chosen);
        if(detected is not {} layout||!SumatraScopeMatches(recipe,chosen,layout.IsX64,layout.AllUsers))return false;
        string? binary=VerifiedUpdaters.FindSumatraExecutable(chosen);
        return binary!=null&&UninstallCommand.TryParse(chosen.UninstallString,out var uninstall)&&
            UpdateInstallationContract.SamePath(Path.GetDirectoryName(binary)!,Path.GetDirectoryName(uninstall.FileName)??"")&&
            UpdateInstallationContract.BinaryMatches(binary,chosen.Version,layout.IsX64,exact:true);
    }

    static bool Confirm(VerifiedUpdateRecipe recipe,ProgramEntry original,IReadOnlyList<ProgramEntry> rows)
    {
        if(!IsSumatra(recipe))return UpdateInstallationContract.Confirm(recipe,original,rows);
        var entries=rows.Where(x=>x.InventoryId.Equals(original.InventoryId,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if(entries is not [var after]||!after.Publisher.Equals(original.Publisher,StringComparison.OrdinalIgnoreCase)||!Safe(recipe,after,rows))return false;
        string? executable=VerifiedUpdaters.FindSumatraExecutable(after);
        if(executable is null||!VerifiedUpdaters.VerifyAuthenticode(executable,recipe.RequiredSigner,out _))return false;
        if(VerifiedUpdaters.ConfirmInstallation(recipe,original,rows))return true;
        // Actual VM receipt 3.5.2 -> 3.6.1: vendor adds -all-users to the
        // registered command. Accept only this proved semantic transition;
        // original publisher, registration, location, scope and PE stay pinned.
        if(!SumatraReviewedCommandTransition(recipe,original,after,executable))return false;
        var expected=new ProgramEntry{Name=original.Name,Version=original.Version,Publisher=original.Publisher,
            InventoryId=original.InventoryId,InstallLocation=original.InstallLocation,MsiProductCode=original.MsiProductCode,
            InventoryOnly=original.InventoryOnly,UninstallString=after.UninstallString,QuietUninstallString=after.QuietUninstallString};
        return VerifiedUpdaters.ConfirmInstallation(recipe,expected,rows);
    }

    internal static bool SumatraReviewedCommandTransition(VerifiedUpdateRecipe recipe,ProgramEntry before,ProgramEntry after,string executable)
    {
        if(!IsSumatra(recipe)||!VerifiedUpdaters.IsApprovedRecipe(recipe)||!recipe.Arguments.Contains("-all-users",StringComparison.Ordinal)||
            before.InventoryOnly||after.InventoryOnly||before.Name!="SumatraPDF"||after.Name!=before.Name||
            before.Publisher!=after.Publisher||before.InventoryId!=after.InventoryId||!before.InventoryId.StartsWith("LocalMachine|",StringComparison.Ordinal)||
            !UpdateInstallationContract.SamePath(before.InstallLocation,after.InstallLocation)||
            !VerifiedUpdaters.TryVersion(before.Version,out var old)||!VerifiedUpdaters.TryVersion(recipe.Version,out var target)||old>=target||
            !VerifiedUpdaters.TryVersion(after.Version,out var actual)||actual!=target)return false;
        bool Command(string raw,string allowed)=>UninstallCommand.TryParse(raw,out var parsed)&&parsed.ProductCode is null&&
            UpdateInstallationContract.SamePath(parsed.FileName,executable)&&parsed.Arguments.Equals(allowed,StringComparison.OrdinalIgnoreCase);
        return Command(before.UninstallString,"-uninstall")&&Command(before.QuietUninstallString,"-uninstall -silent")&&
            Command(after.UninstallString,"-uninstall -all-users")&&Command(after.QuietUninstallString,"-uninstall -all-users -silent");
    }

    // Managed package receipts can have a different display name from ARP.
    // Fail closed for known provider IDs; only deny, never infer installation authority.
    internal static bool RelatedManaged(VerifiedUpdateRecipe recipe,ProgramEntry candidate)
    {
        var parts=candidate.InventoryId.Split('|');
        if(parts is not ["MANAGED",("scoop" or "scoop-global" or "chocolatey"),var package,_])return false;
        string family=IsSumatra(recipe)?"sumatrapdf":UpdateInstallationContract.For(recipe.Identifier)?.Family??"";
        string normalized=package.ToLowerInvariant();
        return UpdateInstallationContract.Family(candidate.Name,family)||(family switch {
            "obs"=>normalized is "obs" or "obs-studio" or "obs-studio.install" or "obs-studio.portable" or "obsstudio",
            "notepadpp"=>normalized is "notepadplusplus" or "notepadplusplus.install" or "notepadplusplus.portable" or
                "notepadplusplus.commandline" or "notepadplusplus-np" or "notepad-plus-plus" or "notepad++",
            "sumatrapdf"=>normalized is "sumatrapdf" or "sumatrapdf.install" or "sumatrapdf.portable" or "sumatra-pdf"||candidate.Name.StartsWith("SumatraPDF",StringComparison.OrdinalIgnoreCase),
            _=>false });
    }

    internal static Plan? Prepare(PortableApp app,PortableAppOfficial.Evidence? evidence)
    {
        // Only scan all relevant inventories for the three reviewed EXE recipes.
        if(evidence?.Match.Observations is not [{SourceId:"obs" or "notepadpp" or "sumatrapdf"}])return null;
        var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
        var local=Exact(app,scan);
        if(local is null)return null;
        var recipe=ResolveEvidence(local,evidence,DateTimeOffset.UtcNow);
        return recipe!=null&&!scan.Items.Any(candidate=>RelatedManaged(recipe,candidate))&&
            Safe(recipe,local,scan.Items)?new(app,local,recipe):null;
    }

    static async Task<bool> Revalidate(Plan plan,CancellationToken token)
    {
        var evidence=await PortableAppOfficial.QueryAsync(plan.App,PortableAppActions.Scan(),token);
        var fresh=Prepare(plan.App,evidence);
        return fresh!=null&&fresh.Recipe==plan.Recipe&&
            VerifiedUpdaters.SameInstallationForUpdate(plan.Original,[fresh.Original]);
    }
    static bool Preflight(VerifiedUpdateRecipe recipe)
    {
        VerifiedUpdaters.RequireProcessesClosed(recipe);
        string[] files=IsSumatra(recipe)?InstallerLockScanner.SumatraResources():recipe.Identifier=="obs-x64-33.0.3"?InstallerLockScanner.ObsResources():InstallerLockScanner.NotepadResources();
        if(files.Length==0)return false;
        var scan=InstallerLockScanner.Inspect(files);
        return scan.Success&&scan.Processes.Count==0;
    }

    internal static async Task<string> UpdateAsync(Plan plan,Action<string,double?>? phase=null,Action<UpdateAttemptResult,bool>? recordOutcome=null)
    {
        using var tokenSource=new CancellationTokenSource(TimeSpan.FromMinutes(30));
        var token=tokenSource.Token;
        if(plan.Recipe.Interactive||!await Revalidate(plan,token)||!Preflight(plan.Recipe))return "Instalação ou fonte oficial mudou, ou arquivos em uso. Nenhuma atualização iniciada.";
        string auditId=ResidualAppIdentity.From(plan.Original).TechnicalId;
        if((DiagnosticTrace.LogFilePath=="(indisponivel)"&&(GfTesterProfile.Enabled||!DiagnosticTrace.Start()))||
            !DiagnosticTrace.Write("EXE.ATUALIZACAO etapa=consentimento estado=confirmado id="+auditId))
            return "Diário indisponível. Nenhuma atualização iniciada.";
        if(!PortableAppActions.TryClaimPending(plan.App.InventoryId))return "Tentativa anterior requer reconciliação. Nenhuma repetição automática.";
        string local=InstallerFileGuard.ValidateLocalPath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        using var localLease=InstallerFileGuard.PinDirectory(local,allowLeafWrites:true);
        string cache=Path.Combine(local,"GerenciadorFinal.Work2");
        Directory.CreateDirectory(cache);
        using var cacheLease=InstallerFileGuard.PinDirectory(cache,allowLeafWrites:true);
        string parent=Path.Combine(cache,"installers");
        Directory.CreateDirectory(parent);
        using var parentLease=InstallerFileGuard.PinDirectory(parent,allowLeafWrites:true);
        string folder=Path.Combine(parent,Guid.NewGuid().ToString("N"));
        void Report(string text)=>phase?.Invoke(text,null);
        void Progress(UpdateProgress p)=>phase?.Invoke(p.Stage switch {
            UpdateStage.Downloading=>"Baixando instalador do fabricante…",UpdateStage.VerifyingIntegrity=>"Verificando SHA-256…",
            UpdateStage.ValidatingSignature=>"Validando assinatura…",UpdateStage.ValidatingIdentity=>"Validando identidade…",
            UpdateStage.Revalidating=>"Revalidando instalação…",UpdateStage.Installing=>"Aguardando instalador…",
            UpdateStage.Confirming=>"Conferindo nova versão…",_=>"Preparando…"},p.Stage==UpdateStage.Downloading?p.Percent:null);
        string verified;
        try { verified=await VerifiedUpdaters.DownloadAndVerifyAsync(plan.Recipe,folder,Report,token,Progress); }
        catch { PortableAppActions.ResolvePending(plan.App.InventoryId);DiagnosticTrace.Write("EXE.ATUALIZACAO etapa=preparacao estado=falha id="+auditId);throw; }
        bool started=false;
        var result=await new UpdateLaunchGate().RunAsync(
            async ()=>await Revalidate(plan,token)&&Preflight(plan.Recipe),
            ()=>{
                if(!DiagnosticTrace.Write("EXE.ATUALIZACAO etapa=despacho id="+auditId))throw new System.IO.IOException("Diário indisponível.");
                return VerifiedUpdaters.LaunchAsync(plan.Recipe,verified,Report,()=>started=true,token);
            },
            ()=>UpdateInstallationContract.ConfirmAfterAsync(()=>{
                var after=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
                return Task.FromResult(!after.Incomplete&&!after.Items.Any(candidate=>RelatedManaged(plan.Recipe,candidate))&&Confirm(plan.Recipe,plan.Original,after.Items));
            },token),token,Progress,()=>started);
        bool audited=DiagnosticTrace.Write("EXE.ATUALIZACAO etapa=resultado id="+auditId+" estado="+result.State+" codigo="+(result.ExitCode?.ToString(System.Globalization.CultureInfo.InvariantCulture)??"N/D"));
        if(audited&&((result.State==UpdateAttemptState.Confirmed&&result.ExitCode==0)||(!started&&result.State is UpdateAttemptState.Blocked or UpdateAttemptState.Cancelled)))
            PortableAppActions.ResolvePending(plan.App.InventoryId);
        recordOutcome?.Invoke(audited?result:result with{State=UpdateAttemptState.Indeterminate},!audited);
        if(!audited)return "Resultado não confirmado: diário indisponível. Confira antes de repetir.";
        return result.State==UpdateAttemptState.Confirmed
            ? plan.Recipe.ProductName+" "+plan.Recipe.Version+" confirmado no registro e executável."+(result.ExitCode==3010?" Windows solicitou reinício.":"")
            : "Atualização "+result.State+"; resultado não confirmado. Sem repetição automática.";
    }
}
