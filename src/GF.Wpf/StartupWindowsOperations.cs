using Microsoft.Win32;
using System.Runtime.InteropServices;
namespace GerenciadorAplicativos;
internal sealed record StartupItem(string Name, string Details, string Kind, string Locator, bool Enabled, bool Editable);

internal sealed record StartupInventoryRead(IReadOnlyList<StartupItem> Items,bool Partial,bool RegistryComplete,bool FolderComplete);

internal static class StartupManager
{
    private const string RunKey=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string DisabledKey=@"SOFTWARE\Microsoft\Windows\CurrentVersion\RunDisabledByGerenciador";
    private const string RegistryPrefix="Meu usuário · Registro Run · ";
    private const string FilePrefix="Meu usuário · Pasta Inicializar · ";
    private static readonly StringComparer Identity=StringComparer.OrdinalIgnoreCase;

    // The GF's own registrations are managed by its existing Settings flows.
    internal static bool CanManageRegistryName(string? name)=>!string.IsNullOrWhiteSpace(name)&&!name.Any(char.IsControl)&&
        !new[]{StartupTrayRegistration.ValueName,StartupTrayRegistration.MonitorValueName,StartupTrayRegistration.RecoveryValueName}
            .Contains(name,Identity);
    internal static bool RegistryPayloadMatches(string expectedKind,string expectedValue,RegistryValueKind observedKind,object? observed)
        =>observedKind is RegistryValueKind.String or RegistryValueKind.ExpandString&&
          observed is string text&&!string.IsNullOrWhiteSpace(text)&&!text.Any(char.IsControl)&&
          expectedKind.Equals(observedKind.ToString(),StringComparison.Ordinal)&&expectedValue.Equals(text,StringComparison.Ordinal);

    internal static bool TryFileTarget(StartupItem item,string startupRoot,out string? target)
    {
        target=null;
        if(!item.Editable||item.Kind!="file"||string.IsNullOrWhiteSpace(item.Locator)||item.Locator.Any(char.IsControl)||
           !Path.IsPathFullyQualified(startupRoot)||!Path.IsPathFullyQualified(item.Locator))return false;
        string root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(startupRoot));
        string from=Path.GetFullPath(item.Locator);
        if(!Identity.Equals(from,item.Locator)||!Identity.Equals(Path.GetDirectoryName(from),root)||
           !string.Equals(item.Details,FilePrefix+item.Locator,StringComparison.Ordinal))return false;
        bool disabled=from.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase);
        if(item.Enabled==disabled)return false;
        string ordinary=disabled?from[..^9]:from;
        if(Path.GetExtension(ordinary).ToLowerInvariant() is not (".lnk" or ".url" or ".exe" or ".bat" or ".cmd")||
           !Identity.Equals(Path.GetFileNameWithoutExtension(ordinary),item.Name))return false;
        string destination=item.Enabled?from+".disabled":ordinary;
        if(!Identity.Equals(Path.GetDirectoryName(destination),root)||Identity.Equals(destination,from))return false;
        target=destination;return true;
    }
    internal static bool SafeFileAttributes(FileAttributes attrs)=>
        (attrs&(FileAttributes.ReparsePoint|FileAttributes.Directory|FileAttributes.Device|FileAttributes.System|FileAttributes.ReadOnly))==0;
    static bool SafeFolder(string path)
    {
        if(!Path.IsPathFullyQualified(path))return false;
        for(DirectoryInfo? d=new(path);d!=null;d=d.Parent)
            if(!d.Exists||(d.Attributes&FileAttributes.ReparsePoint)!=0)return false;
        return true;
    }
    public static IReadOnlyList<StartupItem> Read()=>ReadDetailed().Items;
    internal static IReadOnlyList<StartupItem> ReadForReview(StartupItem item)
    {
        var read=ReadDetailed();
        if(item.Kind=="registry"?!read.RegistryComplete:item.Kind=="file"?!read.FolderComplete:true)
            throw new IOException("Inventário da origem incompleto.");
        return read.Items;
    }
    internal static StartupInventoryRead ReadDetailed()
    {
        if(!OperatingSystem.IsWindows())return new([],true,false,false);
        var list=new List<StartupItem>();bool registryComplete=true,folderComplete=true,machineComplete=true;
        try
        {
            using var current=RegistryKey.OpenBaseKey(RegistryHive.CurrentUser,RegistryView.Default);
            void Load(string keyPath,bool enabled)
            {
                try
                {
                    using var key=current.OpenSubKey(keyPath);if(key is null)return;
                    foreach(string name in key.GetValueNames())
                    {
                        try
                        {
                            var raw=key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                            if(raw is null){registryComplete=false;continue;}
                            var kind=key.GetValueKind(name);
                            bool valid=raw is string text&&!string.IsNullOrWhiteSpace(text)&&!text.Any(char.IsControl)&&
                                kind is RegistryValueKind.String or RegistryValueKind.ExpandString;
                            string display=valid?(string)raw:"valor não textual ou inválido";
                            list.Add(new(name,RegistryPrefix+display,"registry",name,enabled,valid&&CanManageRegistryName(name)));
                        }
                        catch(Exception ex) when(ex is not OutOfMemoryException){registryComplete=false;}
                    }
                }
                catch(Exception ex) when(ex is not OutOfMemoryException){registryComplete=false;}
            }
            Load(RunKey,true);Load(DisabledKey,false);
        }
        catch(Exception ex) when(ex is not OutOfMemoryException){registryComplete=false;}
        try
        {
            string user=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            if(!SafeFolder(user))folderComplete=false;
            else foreach(string path in Directory.EnumerateFiles(user))
            {
                bool disabled=path.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase);
                string ordinary=disabled?path[..^9]:path;
                if(Path.GetExtension(ordinary).ToLowerInvariant() is not (".lnk" or ".url" or ".exe" or ".bat" or ".cmd"))continue;
                bool editable=false;
                try{editable=SafeFileAttributes(File.GetAttributes(path));}
                catch(Exception ex) when(ex is not OutOfMemoryException){folderComplete=false;}
                list.Add(new(Path.GetFileNameWithoutExtension(ordinary),FilePrefix+path,"file",path,!disabled,editable));
            }
        }
        catch(Exception ex) when(ex is not OutOfMemoryException){folderComplete=false;}
        void Machine(RegistryView view,string label)
        {
            try
            {
                using var root=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view);
                using var key=root.OpenSubKey(RunKey);if(key is null)return;
                foreach(string name in key.GetValueNames())
                {
                    object? raw=key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if(raw is null){machineComplete=false;continue;}
                    string value=raw is string text&&!text.Any(char.IsControl)?text:"valor não textual ou inválido";
                    list.Add(new(name,label+" · "+value,"machine",name,true,false));
                }
            }
            catch(Exception ex) when(ex is not OutOfMemoryException){machineComplete=false;}
        }
        const string all="Todos os usuários · Registro ";
        Machine(Environment.Is64BitOperatingSystem?RegistryView.Registry64:RegistryView.Registry32,
            all+(Environment.Is64BitOperatingSystem?"64":"32")+" bits · somente leitura");
        if(Environment.Is64BitOperatingSystem)Machine(RegistryView.Registry32,all+"32 bits · somente leitura");
        try
        {
            string common=Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);
            if(!SafeFolder(common))machineComplete=false;
            else foreach(string path in Directory.EnumerateFiles(common))
            {
                // Explorer's folder metadata is not a startup command or an active entry.
                if(Identity.Equals(Path.GetFileName(path),"desktop.ini"))continue;
                list.Add(new(Path.GetFileName(path),"Todos os usuários · Pasta Inicializar · somente leitura","machine",path,true,false));
            }
        }
        catch(Exception ex) when(ex is not OutOfMemoryException){machineComplete=false;}
        return new(list.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList(),
            !registryComplete||!folderComplete||!machineComplete,registryComplete,folderComplete);
    }

    public static void Toggle(StartupItem item)=>ToggleCore(item,null,null);
    internal static void ToggleReviewed(StartupItem item,string expectedKind,string expectedValue)=>ToggleCore(item,expectedKind,expectedValue);
    private static void ToggleCore(StartupItem item,string? expectedKind,string? expectedValue)
    {
        if(!item.Editable)throw new InvalidOperationException("Entrada somente leitura.");
        if(item.Kind=="file")
        {
            string root=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            if(!TryFileTarget(item,root,out var target)||target is null||!SafeFolder(root)||
               !SafeFileAttributes(File.GetAttributes(item.Locator)))throw new IOException("Escopo ou arquivo de inicialização não comprovado.");
            if(expectedKind is not null)
            {
                using var stream=new FileStream(item.Locator,FileMode.Open,FileAccess.Read,FileShare.Read);
                string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
                if(expectedKind!="file"||hash!=expectedValue)throw new IOException("Arquivo mudou após a revisão.");
            }
            if(File.Exists(target)||Directory.Exists(target))throw new IOException("Destino ocupado; nenhuma alteração.");
            File.Move(item.Locator,target); // no overwrite; exact scope revalidated
            return;
        }
        if(item.Kind!="registry"||!CanManageRegistryName(item.Locator)||!Identity.Equals(item.Locator,item.Name)||
           !item.Details.StartsWith(RegistryPrefix,StringComparison.Ordinal))throw new InvalidOperationException("Entrada do Registro fora do escopo.");
        using var rootKey=RegistryKey.OpenBaseKey(RegistryHive.CurrentUser,RegistryView.Default);
        string origin=item.Enabled?RunKey:DisabledKey,destination=item.Enabled?DisabledKey:RunKey;
        using var source=rootKey.OpenSubKey(origin,true)??throw new IOException("Origem indisponível.");
        object? value=source.GetValue(item.Locator,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        var kind=source.GetValueKind(item.Locator);
        string reviewed=expectedValue??item.Details[RegistryPrefix.Length..];
        string reviewedKind=expectedKind??kind.ToString();
        if(!RegistryPayloadMatches(reviewedKind,reviewed,kind,value)||item.Details!=RegistryPrefix+reviewed)
            throw new IOException("Valor ou tipo do Registro mudou após revisão.");
        using var dest=rootKey.CreateSubKey(destination,true)??throw new UnauthorizedAccessException("Destino indisponível.");
        if(dest.GetValueNames().Contains(item.Locator,Identity))throw new IOException("Destino ocupado.");
        bool Matches(RegistryKey key)=>RegistryPayloadMatches(reviewedKind,reviewed,key.GetValueKind(item.Locator),
            key.GetValue(item.Locator,null,RegistryValueOptions.DoNotExpandEnvironmentNames));
        if(!Matches(source))throw new IOException("Origem alterada antes da cópia.");
        dest.SetValue(item.Locator,value!,kind);
        // Do not remove an origin that changed after the copy. Preserve a
        // recoverable state and let the existing post-verification report it.
        if(!Matches(dest)||!Matches(source))throw new IOException("Origem ou destino mudou; preservar e reavaliar.");
        source.DeleteValue(item.Locator,true);
        // Empty disabled key is intentional; never delete the key concurrently
        // with another program creating a new value.
    }
}

internal static class WindowsUpdateClient
{
    internal static string? VerifiedIdentity(string? rawId, int revision) =>
        WindowsUpdateSearchPolicy.VerifiedIdentity(rawId, revision);
    internal static string? CanonicalSelectedIdentity(string? value) =>
        WindowsUpdateSearchPolicy.CanonicalSelectedIdentity(value);

    // Consulta exclusivamente o registro local do agente; não chama Search,
    // Download, Install, nem altera as opções do Windows Update.
    internal static Task<string> ReadHistoryAsync() =>
        StaWorker.Run(() => ReadHistory(() => (object)CreateSession()));

    internal static string ReadHistory(Func<object> createSession)
    {
        const int limit = 50;
        dynamic searcher = ((dynamic)createSession()).CreateUpdateSearcher();
        int total = (int)searcher.GetTotalHistoryCount();
        if (total < 0) throw new InvalidDataException("Contagem inválida de histórico WUA.");
        if (total == 0) return "Nenhum evento no histórico consultado do Windows Update.";
        int requested = Math.Min(total, limit);
        dynamic entries = searcher.QueryHistory(0, requested);
        int count = (int)entries.Count;
        if (count < 0 || count > requested) throw new InvalidDataException("Coleção inválida de histórico WUA.");
        var lines = new List<string>
        {
            $"Windows Update · {count} registro(s) retornado(s) de {total} informado(s).",
            "Eventos históricos não comprovam que a atualização permanece instalada."
        };
        if (total > count)
            lines.Add("Exibição parcial dos registros mais recentes.");
        for (int i = 0; i < count; i++)
        {
            dynamic entry = entries.Item(i);
            string title = ((string?)entry.Title ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (title.Length > 240) title = title[..240] + "…";
            if (title.Length == 0) title = "Título não informado";
            DateTime date = (DateTime)entry.Date;
            string operation = (int)entry.Operation switch
            {
                1 => "Instalação", 2 => "Desinstalação", _ => "Operação não identificada"
            };
            var outcome = new WindowsUpdateNativeResult((int)entry.ResultCode, (int)entry.HResult, null);
            lines.Add($"{date:dd/MM/yyyy HH:mm} · {operation} · {outcome.Description}" +
                WindowsUpdateOperation.ErrorText(outcome.Error) + Environment.NewLine + title);
        }
        return string.Join(Environment.NewLine + Environment.NewLine, lines);
    }

    public static Task<WindowsUpdateScan> ScanAsync() => StaWorker.Run(() =>
    {
        dynamic session = CreateSession();
        dynamic updates = SearchPendingSoftware((object)session);
        int count = (int)updates.Count;
        var choices = new List<WinUpdateChoice>();
        for (int i = 0; i < count; i++)
        {
            dynamic entry = updates.Item(i);
            string kb = "";
            try { foreach (object number in entry.KBArticleIDs) { kb += "KB" + number + " "; } } catch { }
            string id = ReadUpdateIdentity((object)entry);
            choices.Add(new WinUpdateChoice(id,
                (string)entry.Title, kb.Trim(), (bool)entry.IsDownloaded, (bool)entry.EulaAccepted));
        }
        return new WindowsUpdateScan(WindowsUpdateSearchPolicy.ValidateOffers(choices), ReadPendingRestart());
    });

    public static Task<WindowsUpdateOperation> InstallAsync(IReadOnlySet<string> ids,
        Action<WindowsUpdatePhase> reportPhase) => StaWorker.Run(() =>
    {
        reportPhase(WindowsUpdatePhase.Revalidate);
        try
        {
            using var gate = new Mutex(false, @"Global\GerenciadorFinal.WindowsUpdate.Software");
            bool entered;
            try { entered = gate.WaitOne(0); }
            catch (AbandonedMutexException) { entered = true; }
            if (!entered) return WindowsUpdateOperation.Blocked(WindowsUpdateOutcome.Busy);

            try { return InstallSelected(ids, reportPhase, () => (object)CreateSession(), CreateCollection); }
            finally { gate.ReleaseMutex(); }
        }
        catch (Exception ex)
        {
            return WindowsUpdateOperation.Blocked(WindowsUpdateOutcome.PreflightInconclusive, ex.HResult);
        }
    });

    internal static WindowsUpdateOperation InstallSelected(IReadOnlySet<string> ids,
        Action<WindowsUpdatePhase> reportPhase, Func<object> createSession, Func<object> createCollection)
    {
        WindowsUpdateOutcome failure = WindowsUpdateOutcome.PreflightInconclusive;
        try
        {
            dynamic session = createSession();
            dynamic updates = SearchPendingSoftware((object)session);
            var matched = new List<string>();
            var entries = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            var selectedUpdates = ids.Select(id => id[..36]).ToHashSet(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < (int)updates.Count; i++)
            {
                object entry = updates.Item(i);
                string id = ReadUpdateIdentity(entry);
                if (!selectedUpdates.Contains(id[..36])) continue;
                matched.Add(id);
                entries.TryAdd(id, entry);
            }
            if (!WindowsUpdateSearchPolicy.MatchesSelection(ids, matched))
                return WindowsUpdateOperation.Blocked(WindowsUpdateOutcome.SelectionChanged);

            dynamic selected = createCollection();
            var orderedEntries = ids.Order(StringComparer.Ordinal).Select(id => entries[id]).ToArray();
            foreach (dynamic entry in orderedEntries)
            {
                // Só o Windows Update pode obter o aceite de uma licença pendente.
                if (!(bool)entry.EulaAccepted)
                    return WindowsUpdateOperation.Blocked(WindowsUpdateOutcome.LicensePending);
                if (ids.Count > 1 && (int)entry.InstallationBehavior.Impact == 2) // iiRequiresExclusiveHandling
                    return WindowsUpdateOperation.Blocked(WindowsUpdateOutcome.ExclusiveUpdate);
                selected.Add(entry);
            }
            dynamic installer = session.CreateUpdateInstaller();
            if (CheckInstaller((object)installer) is { } beforeDownload) return beforeDownload;

            dynamic downloader = session.CreateUpdateDownloader();
            downloader.Updates = selected;
            reportPhase(WindowsUpdatePhase.Download);
            failure = WindowsUpdateOutcome.Download;
            var download = ReadOperationResult((object)downloader.Download(), ids.Count, isInstallation: false);
            var items = download.Items.ToArray();
            for (int i = 0; i < items.Length; i++)
            {
                if (!items[i].Succeeded) continue;
                try
                {
                    if (!(bool)((dynamic)orderedEntries[i]).IsDownloaded) items[i] = new(0, 0, null);
                }
                catch (Exception ex) { items[i] = new(-1, ex.HResult, null); }
            }
            download = download with { Items = items };
            if (!download.FullySucceeded) return download;

            failure = WindowsUpdateOutcome.PreflightInconclusive;
            installer.Updates = selected;
            if (CheckInstaller((object)installer) is { } beforeInstall) return beforeInstall;

            reportPhase(WindowsUpdatePhase.Install);
            failure = WindowsUpdateOutcome.Installation;
            return ReadOperationResult((object)installer.Install(), ids.Count, isInstallation: true);
        }
        catch (Exception ex)
        {
            return WindowsUpdateOperation.Blocked(failure, ex.HResult);
        }
    }

    private static object CreateCollection()
    {
        Type collectionType = Type.GetTypeFromProgID("Microsoft.Update.UpdateColl")
            ?? throw new NotSupportedException("A coleção do Windows Update não está disponível.");
        return Activator.CreateInstance(collectionType)!;
    }

    private static WindowsUpdateOperation? CheckInstaller(object value)
    {
        dynamic installer = value;
        if ((bool)installer.RebootRequiredBeforeInstallation)
            return WindowsUpdateOperation.Blocked(WindowsUpdateOutcome.RestartPending);
        if ((bool)installer.IsBusy)
            return WindowsUpdateOperation.Blocked(WindowsUpdateOutcome.Busy);
        return null;
    }

    private static WindowsUpdateOperation ReadOperationResult(object value, int count, bool isInstallation)
    {
        dynamic result = value;
        var overall = ReadNativeResult(value, isInstallation);
        var items = new WindowsUpdateNativeResult[count];
        for (int i = 0; i < count; i++)
        {
            try { items[i] = ReadNativeResult((object)result.GetUpdateResult(i), isInstallation); }
            catch (Exception ex) { items[i] = new(-1, ex.HResult, null); }
        }
        return new(isInstallation ? WindowsUpdateOutcome.Installation : WindowsUpdateOutcome.Download, overall, items);
    }

    private static WindowsUpdateNativeResult ReadNativeResult(object value, bool isInstallation)
    {
        dynamic result = value;
        bool? reboot = null;
        if (isInstallation)
        {
            try { reboot = (bool)result.RebootRequired; }
            catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
        }
        try
        {
            int code = (int)result.ResultCode;
            return new(code is >= 0 and <= 5 ? code : -1, (int)result.HResult, reboot);
        }
        catch (Exception ex) { return new(-1, ex.HResult, reboot); }
    }

    private static bool? ReadPendingRestart()
    {
        try
        {
            Type? type = Type.GetTypeFromProgID("Microsoft.Update.SystemInfo");
            if (type is null) return null;
            dynamic info = Activator.CreateInstance(type)!;
            return (bool)info.RebootRequired;
        }
        catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            return null;
        }
    }

    private static object SearchPendingSoftware(object session)
    {
        dynamic searcher = ((dynamic)session).CreateUpdateSearcher();
        searcher.Online = true;
        dynamic found = searcher.Search("IsInstalled=0 and IsHidden=0 and Type='Software'");
        WindowsUpdateSearchPolicy.RequireSuccessfulSearch((int)found.ResultCode);
        return found.Updates;
    }

    private static string ReadUpdateIdentity(object update)
    {
        dynamic identity = ((dynamic)update).Identity;
        return VerifiedIdentity((string)identity.UpdateID, (int)identity.RevisionNumber)
            ?? throw new InvalidDataException("Oferta do Windows Update sem identidade válida.");
    }

    private static dynamic CreateSession()
    {
        Type type = Type.GetTypeFromProgID("Microsoft.Update.Session")
            ?? throw new NotSupportedException("Windows Update Agent indisponível nesta versão do Windows.");
        return Activator.CreateInstance(type)!;
    }
}
