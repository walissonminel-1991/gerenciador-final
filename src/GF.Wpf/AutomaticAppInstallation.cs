using System.Diagnostics;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;

namespace GerenciadorAplicativos;

internal sealed record AutomaticAppInstallation(string Key, string Name, string Publisher, string Version, string Scope,
    string Architecture, string Root, string Binary, string Uninstaller, string Kind, string ProductCode, string InventoryId="",
    string ProductName="", string IdentityUpgradeCode="",string RegisteredCodeIdentity="",string RegisteredSigner="",string RegisteredCommit="")
{
#if GF_PROGRESSIVE
    internal static string? SyntheticBaseRoot;
    internal static Func<string,string?>? SyntheticSigner=null;
#endif
    internal static bool Eligible(ProgramEntry app) => !app.InventoryOnly && !ProtectedApplications.IsProtectedName(app.Name) &&
        !Regex.IsMatch(app.Name,@"(?i)\b(runtime|redistributable|sdk|driver|framework|server|service|hotfix|windows|update)\b") &&
        app.Publisher.Length>0 && app.InventoryId.Length>0;
    internal static string Binding(ProgramEntry app) => string.Concat(new[]{app.InventoryId,app.Name,app.Publisher,app.Version,
        app.InstallLocation,app.UninstallString,app.MsiProductCode,app.DisplayIcon,app.InventoryOnly.ToString()}.Select(p=>p.Length+":"+p));
    internal static AutomaticAppInstallation? Read(ProgramEntry app) => Read(app, out _);
    internal static AutomaticAppInstallation? Read(ProgramEntry app, out string reason)=>ReadCore(app,out reason,null);
    static AutomaticAppInstallation? ReadCore(ProgramEntry app,out string reason,string? reviewedCommit)
    {
        reason = "policy_or_registered_command";
        if (!Eligible(app) || !UninstallCommand.TryParse(app.UninstallString,out var uninstall)) return null;
        reason = "msi_product_mismatch";
        if (uninstall.ProductCode is not null && (!Guid.TryParse(app.MsiProductCode,out var registeredCode) ||
            registeredCode==Guid.Empty || !Guid.TryParse(uninstall.ProductCode,out var commandCode) || registeredCode!=commandCode)) return null;
        try
        {
            string scope=app.InventoryId.StartsWith("LocalMachine|",StringComparison.Ordinal)?"machine":
                app.InventoryId.StartsWith("CurrentUser|",StringComparison.Ordinal)?"user":"";
            reason = "scope_unknown";
            if(scope.Length==0) return null;
            reason = "dedicated_root_unproven";
            string root=app.InstallLocation.Trim().Trim('"').TrimEnd('\\');
            if(root.Length==0 && uninstall.ProductCode is null)root=Path.GetDirectoryName(uninstall.FileName)??"";
            // MSI/WiX may omit InstallLocation. Only the registered executable
            // icon may corroborate a root, never a Windows Installer cache icon.
            // Base, scope, PE, product, version and uniqueness gates below remain.
            if(root.Length==0 && uninstall.ProductCode is not null)
            {
                string candidate=Regex.Replace(app.DisplayIcon.Trim(),@",\s*-?\d+$", "").Trim().Trim('"');
                if(!candidate.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return null;
                root=Path.GetDirectoryName(InstallerFileGuard.ValidateLocalPath(candidate))??"";
            }
            root=InstallerFileGuard.ValidateLocalPath(root);
            string[] bases=scope=="machine"?[Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)]:
                [Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)];
#if GF_PROGRESSIVE
            if(SyntheticBaseRoot is not null)bases=[SyntheticBaseRoot];
#endif
            if (!bases.Any(b=>b.Length>0 && root.StartsWith(b.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)) ||
                root.Contains("\\Common Files",StringComparison.OrdinalIgnoreCase) || root.Contains("\\WindowsApps",StringComparison.OrdinalIgnoreCase)) return null;
            using var pinned=InstallerFileGuard.PinDirectory(root,allowLeafWrites:true);
            string icon=Regex.Replace(app.DisplayIcon.Trim(),@",\s*-?\d+$","").Trim().Trim('"');
            var paths=new List<string>();
            if(icon.Length>0 && Path.IsPathFullyQualified(icon) && icon.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) &&
                icon.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase) && !icon.Equals(uninstall.FileName,StringComparison.OrdinalIgnoreCase))paths.Add(icon);
            else
            {
                var options=new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=false,AttributesToSkip=FileAttributes.ReparsePoint,MaxRecursionDepth=3};
                var files=Directory.EnumerateFiles(root,"*.exe",options).Take(201).ToArray();
                if(files.Length>200)return null;
                foreach(string file in files)
                {
                    if(file.Equals(uninstall.FileName,StringComparison.OrdinalIgnoreCase))continue;
                    var info=FileVersionInfo.GetVersionInfo(file);
                    if(InstallerEngineEvidence.SameProduct(info.ProductName??"",app.Name))paths.Add(file);
                }
            }
            reason = "binary_identity_or_version";
            var verified=paths.Distinct(StringComparer.OrdinalIgnoreCase).Where(p=>BinaryMatchesCore(p,app.Version,app.Name,exact:true,reviewedCommit)).ToArray();
            if(verified.Length!=1)return null;
            reason = "architecture_mismatch";
            ushort machine = VerifiedUpdaters.GetPortableExecutableMachine(verified[0]);
            string architecture = ArchitectureFor(machine);
            if (architecture == "arm64" && System.Runtime.InteropServices.RuntimeInformation.OSArchitecture != System.Runtime.InteropServices.Architecture.Arm64)
                return null;
            if(architecture.Length==0 || !InstallerEngineEvidence.MatchesArchitecture(app.Name,
                machine))return null;
            reason = "engine_unrecognized";
            string kind=InstallerEngineEvidence.InstalledKind(uninstall);
            if(kind is not ("msi" or "nullsoft" or "inno"))return null;
            reason = "installation_corroborated";
            return new(Binding(app),app.Name,app.Publisher,app.Version,scope,architecture,root,verified[0],uninstall.FileName,kind,app.MsiProductCode,app.InventoryId);
        }
        catch(Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or
            BadImageFormatException or System.ComponentModel.Win32Exception or NotSupportedException or System.Security.SecurityException)
        { reason = ex is UnauthorizedAccessException or System.Security.SecurityException or System.ComponentModel.Win32Exception { NativeErrorCode: 5 }
            ? "installation_access_denied" : "installation_unreadable"; return null; }
    }
    // A localized ARP label is never an execution identity. The authenticated
    // catalog name must agree independently with the installed MSI and signed PE.
    internal string BinaryProduct => ProductName.Length > 0 ? ProductName : Name;
    internal bool HasCatalogIdentity => Kind=="msi" && ProductName.Length > 0;
    internal bool HasRegisteredIdentity => Kind!="msi" && RegisteredCodeIdentity.Length>0 && RegisteredSigner.Length>0 && ProductName.Length>0;
    internal static string? GitCommit(string arpName,string version)
    {
        var m=Regex.Match(arpName,@"^.+?\s+(?<version>\d+(?:\.\d+){1,3})\s+\(git (?<commit>[0-9a-fA-F]{7,40})\)$",RegexOptions.CultureInvariant);
        return m.Success&&InstallerEngineEvidence.SameVersion(m.Groups["version"].Value,version)?m.Groups["commit"].Value.ToLowerInvariant():null;
    }
    internal static bool RegisteredVersionMatches(string? fileVersion,string? productVersion,string declared,string? commit)
    {
        if(commit is null)return fileVersion is not null&&productVersion is not null&&InstallerEngineEvidence.SameVersion(fileVersion,declared)&&InstallerEngineEvidence.SameVersion(productVersion,declared);
        if(!Regex.IsMatch(commit,@"^[a-f0-9]{7,40}$",RegexOptions.CultureInvariant))return false;
        bool Match(string? value){
            if(value is null)return false;
            var m=Regex.Match(value,@"^(?<version>\d+(?:\.\d+){1,3})\s+\(git (?<commit>[0-9a-fA-F]{7,40})\)$",RegexOptions.CultureInvariant);
            return m.Success&&m.Groups["commit"].Value.Equals(commit,StringComparison.OrdinalIgnoreCase)&&InstallerEngineEvidence.SameVersion(m.Groups["version"].Value,declared);
        }
        return Match(fileVersion)&&Match(productVersion);
    }
    internal static bool ExpectedRegisteredSigner(string publisher,string signer,string code,string canonicalName)
    {
        string p=Matching.NormalizePublisher(publisher),s=Matching.NormalizePublisher(signer);
        if(p.Length==0||s.Length==0)return false;
        if(p==s)return true;
        // Verified KDE release signer differs from ARP marketing publisher.
        // No other signer mismatch receives automatic authority.
        return p=="krita foundation"&&s=="k desktop environment e v"&&code.Equals("Krita_x64",StringComparison.OrdinalIgnoreCase)&&canonicalName=="Krita";
    }
    internal static bool RegisteredInstallerMetadata(string? product,string? fileVersion,string? productVersion,string expectedName,string expectedVersion)
    {
        if(string.IsNullOrWhiteSpace(product)||fileVersion is null||productVersion is null||!InstallerEngineEvidence.SameVersion(fileVersion,expectedVersion)||!InstallerEngineEvidence.SameVersion(productVersion,expectedVersion))return false;
        string name=product.Trim();
        if(name.EndsWith(" Setup",StringComparison.OrdinalIgnoreCase))name=name[..^6].TrimEnd();
        return SignedAutomaticCatalog.RegisteredNameMatches(name,expectedVersion,expectedName);
    }
    internal static AutomaticAppInstallation? ReadByRegisteredCode(ProgramEntry app,string catalogName,out string reason)
    {
        reason="registered_code_unproven";
        var code=SignedAutomaticCatalog.RegisteredArpCode(app);
        if(code is null||!Eligible(app)||!SignedAutomaticCatalog.RegisteredNameMatches(app.Name,app.Version,catalogName))return null;
        try
        {
            var commit=GitCommit(app.Name,app.Version);
            var canonical=new ProgramEntry{Name=catalogName,Publisher=app.Publisher,Version=app.Version,InventoryId=app.InventoryId,InstallLocation=app.InstallLocation,DisplayIcon=app.DisplayIcon,UninstallString=app.UninstallString,QuietUninstallString=app.QuietUninstallString,MsiProductCode=""};
            var local=ReadCore(canonical,out reason,commit);
            if(local is null||local.Kind is not ("nullsoft" or "inno")||!InstallerEngineEvidence.MatchesArchitecture(app.Name,VerifiedUpdaters.GetPortableExecutableMachine(local.Binary)))return null;
            using var held=InstallerFileGuard.OpenRead(local.Binary,allowDirectoryWrites:true);
            var meta=FileVersionInfo.GetVersionInfo(local.Binary);
            if(!RegisteredVersionMatches(meta.FileVersion,meta.ProductVersion,app.Version,commit)||!TrustedFileSignature.TryGetSigner(local.Binary,out var signer,out _)||!ExpectedRegisteredSigner(app.Publisher,signer,code,catalogName))
            {reason="registered_signer_or_metadata_unproven";return null;}
            reason="registered_code_signed_binary";
            return local with{Key=Binding(app),Name=app.Name,ProductName=catalogName,RegisteredCodeIdentity=code,RegisteredSigner=signer,RegisteredCommit=commit??""};
        }
        catch(Exception ex)when(AutomaticDiscoveryPipeline.IsItemFailure(ex)){reason="registered_identity_unreadable";return null;}
    }
    internal static AutomaticAppInstallation? ReadByCatalogIdentity(ProgramEntry app, string catalogName, out string reason)
    {
        reason="msi_identity_unproven";
        if(!Eligible(app) || !UninstallCommand.TryParse(app.UninstallString,out var command) || command.ProductCode is null ||
            !Guid.TryParse(command.ProductCode,out var commandCode) || !Guid.TryParse(app.MsiProductCode,out var registered) ||
            registered==Guid.Empty || commandCode!=registered || catalogName.Length==0 || !CompatibleVariant(app.Name,catalogName))return null;
        try
        {
            string scope=app.InventoryId.StartsWith("LocalMachine|",StringComparison.Ordinal)?"machine":
                app.InventoryId.StartsWith("CurrentUser|",StringComparison.Ordinal)?"user":"unknown";
            var metadata=MsiPackageEvidence.Installed(app.MsiProductCode,scope);
            if(!Guid.TryParse(metadata.ProductCode,out var installedCode) || installedCode!=registered || metadata.Services ||
                !Guid.TryParse(metadata.UpgradeCode,out var upgrade) || upgrade==Guid.Empty || metadata.Scope!=scope ||
                !InstallerEngineEvidence.SameProduct(metadata.Name,catalogName) ||
                Matching.NormalizePublisher(metadata.Publisher)!=Matching.NormalizePublisher(app.Publisher) ||
                !VerifiedUpdaters.TryVersion(metadata.Version,out var actual) || !VerifiedUpdaters.TryVersion(app.Version,out var expected) || actual!=expected)return null;
            var canonical=new ProgramEntry{Name=metadata.Name,Publisher=app.Publisher,Version=app.Version,InventoryId=app.InventoryId,
                InstallLocation=app.InstallLocation,DisplayIcon=app.DisplayIcon,UninstallString=app.UninstallString,MsiProductCode=app.MsiProductCode};
            var local=Read(canonical,out reason);
            if(local is null || local.Kind!="msi" || local.Architecture!=metadata.Architecture ||
                !InstallerEngineEvidence.MatchesArchitecture(app.Name,VerifiedUpdaters.GetPortableExecutableMachine(local.Binary)) ||
                !PublisherSignature(local.Binary,app.Publisher))return null;
            reason="msi_catalog_cache_signed_binary";
            return local with {Key=Binding(app),Name=app.Name,ProductName=metadata.Name,IdentityUpgradeCode=upgrade.ToString("B")};
        }
        catch(Exception ex) when(AutomaticDiscoveryPipeline.IsItemFailure(ex)) { reason="msi_identity_unreadable";return null; }
    }
    private static bool CompatibleVariant(string registered,string canonical)
    {
        const string variants=@"(?i)\b(preview|beta|alpha|nightly|dev|canary|insider|portable|enterprise|professional|pro|ultimate|business|community|education|lts|esr)\b";
        return Regex.Matches(registered,variants).Select(m=>m.Value.ToLowerInvariant()).Distinct().Order().SequenceEqual(
            Regex.Matches(canonical,variants).Select(m=>m.Value.ToLowerInvariant()).Distinct().Order());
    }
    private static bool PublisherSignature(string binary,string publisher)
    {
#if GF_PROGRESSIVE
        if(SyntheticSigner is not null)return Matching.NormalizePublisher(SyntheticSigner(binary)??"")==Matching.NormalizePublisher(publisher);
#endif
        using var held=InstallerFileGuard.OpenRead(binary,allowDirectoryWrites:true);
        return TrustedFileSignature.TryGetSigner(binary,out var signer,out _) &&
            Matching.NormalizePublisher(signer)==Matching.NormalizePublisher(publisher);
    }
    private bool CatalogIdentityCurrent(ProgramEntry app)
    {
        if(!HasCatalogIdentity)return true;
        var fresh=ReadByCatalogIdentity(app,BinaryProduct,out _);
        return fresh is not null && fresh.Binary==Binary && fresh.Root==Root && fresh.Scope==Scope && fresh.Architecture==Architecture &&
            fresh.IdentityUpgradeCode.Equals(IdentityUpgradeCode,StringComparison.OrdinalIgnoreCase);
    }
    private bool CatalogFamilyUnique(IEnumerable<ProgramEntry> inventory)
    {
        if(!HasCatalogIdentity)return true;
        foreach(var other in inventory.Where(a=>Binding(a)!=Key && a.MsiProductCode.Length>0 &&
            Matching.NormalizePublisher(a.Publisher)==Matching.NormalizePublisher(Publisher)))
        {
            string scope=other.InventoryId.StartsWith("LocalMachine|",StringComparison.Ordinal)?"machine":
                other.InventoryId.StartsWith("CurrentUser|",StringComparison.Ordinal)?"user":"unknown";
            try
            {
                var cached=MsiPackageEvidence.Installed(other.MsiProductCode,scope);
                if(cached.UpgradeCode.Equals(IdentityUpgradeCode,StringComparison.OrdinalIgnoreCase))return false;
            }
            catch(Exception ex)when(AutomaticDiscoveryPipeline.IsItemFailure(ex)){return false;}
        }
        return true;
    }
    internal static string ArchitectureFor(ushort machine) => machine switch { 0x8664 => "x64", 0x14c => "x86", 0xaa64 => "arm64", _ => "" };
    internal static bool BinaryMatches(string file,string version,string name,bool exact)=>BinaryMatchesCore(file,version,name,exact,null);
    static bool BinaryMatchesCore(string file,string version,string name,bool exact,string? reviewedCommit)
    {
        try
        {
            using var held=InstallerFileGuard.OpenRead(file,allowDirectoryWrites:true);
            using(var image=new PEReader(held,PEStreamOptions.LeaveOpen))
                if(image.PEHeaders.PEHeader is null || (image.PEHeaders.CoffHeader.Characteristics & Characteristics.ExecutableImage)==0 ||
                    (image.PEHeaders.CoffHeader.Characteristics & Characteristics.Dll)!=0)return false;
            var info=FileVersionInfo.GetVersionInfo(file);
            if(reviewedCommit is not null)return InstallerEngineEvidence.SameProduct(info.ProductName??"",name)&&RegisteredVersionMatches(info.FileVersion,info.ProductVersion,version,reviewedCommit);
            return InstallerEngineEvidence.SameProduct(info.ProductName??"",name) &&
                VerifiedUpdaters.TryVersion(info.FileVersion,out var actual) && VerifiedUpdaters.TryVersion(version,out var expected) &&
                (exact?actual==expected:actual>=expected);
        }
        catch(Exception ex)when(ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception or BadImageFormatException){return false;}
    }
    internal bool SameSigner(string file)
    {
        using var installed=InstallerFileGuard.OpenRead(Binary,allowDirectoryWrites:true);
        return TrustedFileSignature.TryGetSigner(Binary,out var previous,out _) &&
            TrustedFileSignature.TryGetSigner(file,out var next,out _) && previous.Equals(next,StringComparison.OrdinalIgnoreCase) &&
            (HasRegisteredIdentity?previous.Equals(RegisteredSigner,StringComparison.OrdinalIgnoreCase)&&ExpectedRegisteredSigner(Publisher,previous,RegisteredCodeIdentity,BinaryProduct):Matching.NormalizePublisher(previous)==Matching.NormalizePublisher(Publisher));
    }
    internal bool Current(IEnumerable<ProgramEntry> inventory)
    {
        try
        {
        var items=inventory.ToArray();
        if(items.Any(p=>Binding(p)!=Key && InstallerEngineEvidence.RegistrationOverlaps(Root,p)))return false;
        if(HasRegisteredIdentity)
        {
            var exact=items.Where(p=>Binding(p)==Key).Take(2).ToArray();
            if(exact is not [var matched]||items.Count(p=>SignedAutomaticCatalog.RegisteredNameMatches(p.Name,p.Version,BinaryProduct)&&Matching.NormalizePublisher(p.Publisher)==Matching.NormalizePublisher(Publisher))!=1)return false;
            return ReadByRegisteredCode(matched,BinaryProduct,out _)==this;
        }
        if(ArchitectureFor(VerifiedUpdaters.GetPortableExecutableMachine(Binary))!=Architecture ||
            Kind!="msi" && InstallerEngineEvidence.InstalledKind(new(Uninstaller,"",null))!=Kind)return false;
        return items.Count(p=>Binding(p)==Key)==1 && items.Count(p=>(InstallerEngineEvidence.SameProduct(p.Name,Name) || InstallerEngineEvidence.SameProduct(p.Name,BinaryProduct)) &&
            Matching.NormalizePublisher(p.Publisher)==Matching.NormalizePublisher(Publisher))==1 && BinaryMatches(Binary,Version,BinaryProduct,true) &&
            CatalogIdentityCurrent(items.Single(p=>Binding(p)==Key)) && CatalogFamilyUnique(items);
        }
        catch(Exception ex)when(ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or BadImageFormatException or System.ComponentModel.Win32Exception){return false;}
    }
    internal bool Confirm(AutomaticInstaller installer,IEnumerable<ProgramEntry> inventory)
    {
        var items=inventory.ToArray();
        var matches=ConfirmationCandidates(items);
        if(HasRegisteredIdentity)
        {
            if(matches is not [var matched]||!InstallerEngineEvidence.SameVersion(matched.Version,installer.Version)||!installer.ProductCode.Equals(RegisteredCodeIdentity,StringComparison.OrdinalIgnoreCase))return false;
            var refreshed=ReadByRegisteredCode(matched,BinaryProduct,out _);
            return refreshed is not null&&refreshed.Current(items)&&refreshed.Root.Equals(Root,StringComparison.OrdinalIgnoreCase)&&refreshed.Binary.Equals(Binary,StringComparison.OrdinalIgnoreCase)&&refreshed.Scope==Scope&&refreshed.Architecture==Architecture&&refreshed.Kind==Kind&&refreshed.RegisteredSigner.Equals(RegisteredSigner,StringComparison.OrdinalIgnoreCase);
        }
        if(matches.Length!=1 || !Eligible(matches[0]) || !VerifiedUpdaters.TryVersion(matches[0].Version,out var current) ||
            !VerifiedUpdaters.TryVersion(installer.Version,out var target) || current<target)return false;
        var after=HasCatalogIdentity?ReadByCatalogIdentity(matches[0],BinaryProduct,out _):Read(matches[0]);
        return after is not null && after.Current(items) && after.Root.Equals(Root,StringComparison.OrdinalIgnoreCase) && after.Binary.Equals(Binary,StringComparison.OrdinalIgnoreCase) &&
            after.Scope==Scope && after.Architecture==Architecture && after.Kind==Kind &&
            (!HasCatalogIdentity || after.IdentityUpgradeCode.Equals(IdentityUpgradeCode,StringComparison.OrdinalIgnoreCase)) &&
            (Kind=="msi"? after.ProductCode.Equals(installer.ProductCode,StringComparison.OrdinalIgnoreCase):
                matches[0].InventoryId==InventoryId) && BinaryMatches(Binary,installer.Version,BinaryProduct,false);
    }
    internal ProgramEntry[] ConfirmationCandidates(IEnumerable<ProgramEntry> inventory) => inventory.Where(p=>
        (HasRegisteredIdentity?p.InventoryId==InventoryId&&SignedAutomaticCatalog.RegisteredNameMatches(p.Name,p.Version,BinaryProduct):(InstallerEngineEvidence.SameProduct(p.Name,Name) || HasCatalogIdentity && InstallerEngineEvidence.SameProduct(p.Name,BinaryProduct))) &&
        Matching.NormalizePublisher(p.Publisher)==Matching.NormalizePublisher(Publisher)).ToArray();
    internal void RequireClosed()
    {
        var processes=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Binary));
        try
        {
            foreach(var process in processes)
                if(!process.HasExited && process.MainModule?.FileName?.Equals(Binary,StringComparison.OrdinalIgnoreCase)==true)
                    throw new InvalidOperationException("Feche o aplicativo antes de atualizar.");
        }
        finally{foreach(var process in processes)process.Dispose();}
    }
}
