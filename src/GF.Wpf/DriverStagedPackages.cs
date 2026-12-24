using System.Text.Json;
using System.Security.Cryptography;

namespace GerenciadorAplicativos;

// Isolated lifecycle for a locally reviewed, signed INF. Never binds a device,
// never forces removal, and never treats existing unowned packages as residues.
internal sealed record DriverOwnedInf(string OriginalInf,string Sha256,string PublishedInf,string StorePath,string BackupPath="",string BackupSha256="");
internal sealed record DriverStagedReceipt(Guid Id, string State, string OriginalInf,
    string InfSha256, string Signer, string PublishedInf, string StorePath, string BackupSha256, string BackupPath,
    DateTimeOffset AtUtc)
{
    public DriverLocalInf[] Reviewed { get; init; } = [];
    public DriverOwnedInf[] Owned { get; init; } = [];
    public string[] Baseline { get; init; } = [];
}
internal sealed record DriverStagedOutcome(bool Verified, string Message, DriverStagedReceipt? Receipt = null);

internal static class DriverStagedPackages
{
    private static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GerenciadorFinal", "Drivers", "StagedPackages");
    private static bool Elevated => OperatingSystem.IsWindows() && GfTesterProfile.DriverInterventionsAllowed &&
        DriverSilentUninstall.IsElevated();
    private static bool Oem(string name) => DriverPackageLinks.IsValidInf(name) &&
        name.StartsWith("oem", StringComparison.OrdinalIgnoreCase) &&
        name[3..^4].Length > 0 && name[3..^4].All(char.IsAsciiDigit);
    private static HashSet<string> Published() => DriverPublishedPackages.Enumerate()
        .Where(Oem).ToHashSet(StringComparer.OrdinalIgnoreCase);
    private static bool SameBindings(IReadOnlyDictionary<string,string> a, IReadOnlyDictionary<string,string> b) =>
        a.Count == b.Count && a.All(x => b.TryGetValue(x.Key, out var inf) &&
            inf.Equals(x.Value, StringComparison.OrdinalIgnoreCase));
    private static bool Bound(IReadOnlyDictionary<string,string> bindings, string inf) =>
        bindings.Values.Any(binding=>DriverPackageLinks.MayBindPackage(binding,inf));
    private static bool Ordinary(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") || path.Length < 3 ||
            path[1] != ':' || path.Split('\\','/').Any(x => x is "." or "..") || path[2..].Contains(':')) return false;
        for (DirectoryInfo? d = new(path); d is not null; d = d.Parent)
            if (d.Exists && d.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
        return true;
    }
    private static FileStream Lock()
    {
        if (!Ordinary(Root)) throw new IOException("Cofre redirecionado");
        Directory.CreateDirectory(Root);
        if (!Ordinary(Root)) throw new IOException("Cofre redirecionado");
        string path = Path.Combine(Root, "exclusive.lock");
        if (File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Cofre redirecionado");
        return new(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }
    private static string ReceiptPath(Guid id) => Path.Combine(Root,id.ToString("N")+".json");
    private static void Write(DriverStagedReceipt receipt)
    {
        string path = ReceiptPath(receipt.Id), tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var output = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            output.Write(JsonSerializer.SerializeToUtf8Bytes(receipt));
            output.Flush(true);
        }
        File.Move(tmp, path, true);
    }
    private static DriverStagedReceipt Read(string path)
    {
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint) || new FileInfo(path).Length > 262_144)
            throw new IOException("Recibo inválido");
        var receipt = JsonSerializer.Deserialize<DriverStagedReceipt>(File.ReadAllBytes(path)) ?? throw new IOException("Recibo inválido");
        if (!string.Equals(path, ReceiptPath(receipt.Id), StringComparison.OrdinalIgnoreCase) ||
            receipt.InfSha256.Length != 64 || !receipt.InfSha256.All(Uri.IsHexDigit) ||
            !DriverPackageLinks.IsValidInf(receipt.OriginalInf)) throw new IOException("Recibo inválido");
        return receipt;
    }
    private static DriverStagedReceipt[] ReadAll() => Directory.EnumerateFiles(Root,"*.json")
        .Take(1001).Select(Read).ToArray();
    private static void CheckPrior()
    {
        var entries = ReadAll();
        if (entries.Length > 1000 || entries.Any(x => x.State is not ("STAGED" or "REMOVED" or "NOT_STARTED")))
            throw new IOException("Operação anterior requer conciliação; não repetir.");
        if (!DriverUpdatePilotFileJournal.MayBeginReadOnly(DriverUpdatePilotFileJournal.SuggestedPath))
            throw new IOException("Diário WUA pendente.");
    }
    internal static DriverStagedReceipt[] Browse()
    {
        if (!Elevated) return [];
        using var gate = Lock();
        CheckPrior();
        return ReadAll().Where(x => x.State == "STAGED").OrderByDescending(x=>x.AtUtc).ToArray();
    }
    private static DriverStagedOutcome Failure(string message) => new(false,message);
    private static string Hash(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(file));
    }
    internal static async Task<DriverStagedOutcome> StageAsync(string path, string reviewedSha256, bool confirmed,
        Func<bool> stillCurrent, CancellationToken token)
    {
        if (!confirmed || !Elevated || !DriverG32RecoveryTicket.TryBeginOperation(DriverG32OperationKind.Stage))
            return Failure("Operação não autorizada ou outra manutenção em andamento.");
        try
        {
            using var gate = Lock();
            CheckPrior();
            var graph = DriverCopyInfGraph.Inspect(path,token);
            if (DriverCopyInfGraph.Digest(graph)!=reviewedSha256)
                return Failure("INF ou dependências mudaram desde a revisão.");
            var root = graph[0];
            var before = Published();
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (before.Any(x => Hash(Path.Combine(windows,"INF",x)) == root.Sha256))
                return Failure("INF principal já publicado: não assumir propriedade de pacote existente.");
            var bindings = NativeHardwareDiscovery.CapturePackageBindings(token);
            if (!stillCurrent() || token.IsCancellationRequested ||
                DriverCopyInfGraph.Digest(DriverCopyInfGraph.Inspect(path,token))!=reviewedSha256)
                return Failure("Seleção alterada antes da inclusão.");
            var intent = new DriverStagedReceipt(Guid.NewGuid(),"STAGE_PENDING",root.Name,
                root.Sha256,root.Signer,"","","","",DateTimeOffset.UtcNow)
                { Reviewed=graph,Baseline=before.Order(StringComparer.OrdinalIgnoreCase).ToArray() };
            Write(intent);
            int exit = await DriverSilentUninstall.RunPnPUtil(["/add-driver",path],TimeSpan.FromMinutes(8));
            var after = Published();
            var added = after.Except(before,StringComparer.OrdinalIgnoreCase).ToArray();
            if (exit != 0 || added.Length==0 || added.Length>graph.Length || !before.IsSubsetOf(after) ||
                !SameBindings(bindings,NativeHardwareDiscovery.CapturePackageBindings(CancellationToken.None)))
                return Failure($"Resultado não confirmado (código {exit}; {added.Length} novos OEMs); recibo pendente preservado.");
            var owned = new List<DriverOwnedInf>();
            foreach(string name in added)
            {
                var mapped = DriverStoreAudit.Resolve(name);
                var verified = DriverInfVerification.Verify(mapped,CancellationToken.None);
                var matches=graph.Where(x=>x.Sha256==verified.Sha256 &&
                    Path.GetFileName(x.Name).Equals(Path.GetFileName(mapped.StorePath),StringComparison.OrdinalIgnoreCase)).ToArray();
                if(verified.Trust!=DriverInfTrust.VerifiedInf || matches.Length!=1)
                    return Failure("Novo OEM fora do grafo assinado; recibo pendente preservado.");
                if(Bound(bindings,name))
                    return Failure("Novo OEM com vínculo PnP existente ou ambíguo; recibo pendente preservado.");
                owned.Add(new(Path.GetFileName(matches[0].Name),matches[0].Sha256,name,mapped.StorePath));
            }
            var roots=owned.Where(x=>x.Sha256==root.Sha256).ToArray();
            if(roots.Length!=1)return Failure("INF principal não confirmado.");
            var primary=roots[0];
            var receipt = intent with { State="STAGED", PublishedInf=primary.PublishedInf, StorePath=primary.StorePath, Owned=owned.ToArray() };
            Write(receipt);
            return new(true,$"Pacote assinado incluído no Driver Store: {owned.Count} OEMs novos verificados; nenhum dispositivo reassociado.",receipt);
        }
        catch(Exception ex) when(ex is not OutOfMemoryException) { return Failure("Inclusão não confirmada: "+ex.GetType().Name+": "+ex.Message); }
        finally { DriverG32RecoveryTicket.EndOperation(); }
    }
    internal static Task<DriverStagedOutcome> RemoveAsync(Guid id, bool confirmed,
        Func<bool> stillCurrent, CancellationToken token) =>
        RemoveGroupAsync([id],confirmed,stillCurrent,token);

    internal static async Task<DriverStagedOutcome> RemoveGroupAsync(Guid[] ids,bool confirmed,
        Func<bool> stillCurrent,CancellationToken token)
    {
        if (!confirmed || !Elevated || ids.Length is <1 or >32 || ids.Distinct().Count()!=ids.Length ||
            !DriverG32RecoveryTicket.TryBeginOperation(DriverG32OperationKind.Uninstall))
            return Failure("Operação não autorizada ou outra manutenção em andamento.");
        try
        {
            using var gate = Lock();
            CheckPrior();
            var items=ids.Select(id=>Read(ReceiptPath(id))).ToArray();
            if(items.Any(item=>item.State!="STAGED"||!Oem(item.PublishedInf)||item.Owned.Length==0||
                item.Owned.Length>64||item.Owned.Any(x=>!Oem(x.PublishedInf))))
                return Failure("Grupo sem recibo elegível.");
            var union=items.SelectMany(x=>x.Owned).ToArray();
            if(union.Length>128||union.Select(x=>x.PublishedInf).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=union.Length)
                return Failure("Propriedade de OEM ambígua.");
            // An individually reviewed group may be blocked by another staged
            // group's potential CopyINF dependencies. Review both together;
            // no package outside the explicit union may be removed.
            if(ReadAll().Any(other=>!ids.Contains(other.Id)&&other.State=="STAGED"&&
                other.Reviewed.Any(dep=>union.Any(x=>x.Sha256==dep.Sha256))))
                return Failure("Dependência compartilhada com outro grupo do GF; revise a remoção conjunta.");
            var before=Published();
            var bindings=NativeHardwareDiscovery.CapturePackageBindings(token);
            var backupItems=new Dictionary<string,DriverOwnedInf>(StringComparer.OrdinalIgnoreCase);
            foreach(var item in items)
            foreach(var owned in item.Owned)
            {
                if(!before.Contains(owned.PublishedInf)||Bound(bindings,owned.PublishedInf))
                    return Failure("Pacote ausente ou com vínculo PnP existente/ambíguo; preservar grupo.");
                var mapped=DriverStoreAudit.Resolve(owned.PublishedInf);
                var trust=DriverInfVerification.Verify(mapped,token);
                if(trust.Trust!=DriverInfTrust.VerifiedInf||trust.Sha256!=owned.Sha256||
                    !mapped.StorePath.Equals(owned.StorePath,StringComparison.OrdinalIgnoreCase))
                    return Failure("Identidade de um pacote do grupo mudou.");
                string backup=Path.Combine(Root,item.Id.ToString("N")+"-backup-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(backup);
                if(!DriverSilentUninstall.SafeBackupLocation(Root,backup))return Failure("Destino de backup inválido.");
                int exported=await DriverSilentUninstall.RunPnPUtil(["/export-driver",owned.PublishedInf,backup],TimeSpan.FromMinutes(8));
                if(exported!=0||!DriverSilentUninstall.SafeBackupLocation(Root,backup)||
                    !DriverSilentUninstall.VerifyBackupBounded(backup,owned.OriginalInf,owned.Sha256,out string digest,4096,8_000_000_000))
                    return Failure("Backup do pacote não verificado; preservar grupo.");
                backupItems.Add(owned.PublishedInf,owned with {BackupPath=backup,BackupSha256=digest});
            }
            if(!stillCurrent()||token.IsCancellationRequested||!before.SetEquals(Published())||
                !SameBindings(bindings,NativeHardwareDiscovery.CapturePackageBindings(token)))
                return Failure("Identidade ou vínculos mudaram; preservar grupo.");
            var intents=items.Select(item=>item with {State="REMOVE_PENDING",
                Owned=item.Owned.Select(x=>backupItems[x.PublishedInf]).ToArray()}).ToArray();
            // Persist every intent before invoking native removal.
            foreach(var intent in intents)Write(intent);
            var roots=items.Select(x=>x.PublishedInf).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // Every root first, then the exact owned dependent packages.
            foreach(var owned in backupItems.Values.OrderBy(x=>roots.Contains(x.PublishedInf)?0:1))
            {
                if(!SameBindings(bindings,NativeHardwareDiscovery.CapturePackageBindings(CancellationToken.None))||
                    DriverInfVerification.Verify(DriverStoreAudit.Resolve(owned.PublishedInf),CancellationToken.None).Sha256!=owned.Sha256)
                    return Failure("Identidade ou vínculos mudaram durante a remoção; conciliar.");
                int exit=await DriverSilentUninstall.RunPnPUtil(["/delete-driver",owned.PublishedInf],TimeSpan.FromMinutes(8));
                before.Remove(owned.PublishedInf);
                if(exit!=0||!before.SetEquals(Published())||
                    !SameBindings(bindings,NativeHardwareDiscovery.CapturePackageBindings(CancellationToken.None))||
                    File.Exists(owned.StorePath)||Directory.Exists(Path.GetDirectoryName(owned.StorePath)))
                    return Failure($"Remoção de {owned.PublishedInf} não confirmada (código {exit}); preservar recibos.");
            }
            var results=intents.Select(intent=>intent with {State="REMOVED"}).ToArray();
            foreach(var result in results)Write(result);
            return new(true,$"{union.Length} pacotes OEM removidos sem reassociação; pastas técnicas ausentes, backups verificados preservados.",results[0]);
        }
        catch(Exception ex) when(ex is not OutOfMemoryException) { return Failure("Remoção não confirmada: "+ex.GetType().Name+": "+ex.Message); }
        finally { DriverG32RecoveryTicket.EndOperation(); }
    }
}