using System.Security.Cryptography;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace GerenciadorAplicativos;

// Arquivo e ancestrais permanecem abertos; falha fechada se o Windows negar a trava.
internal sealed class ResidualFileDeleteException(string step, int nativeError)
    : IOException("Exclusao residual recusada na etapa " + step + ".",
        unchecked((int)(0x80070000u | (uint)nativeError)))
{
    internal string Step { get; } = step;
}

internal static class InstallerFileGuard
{
    // Instancia de producao vive ate o encerramento do GF; testes podem liberar explicitamente.
    internal sealed class SessionProtection : IDisposable
    {
        private readonly List<FileStream> held = new();
        internal void Retain(FileStream stream)
        {
            lock (held)
            {
                if (held.Count >= 32)
                    throw new InvalidOperationException("Limite de instaladores protegidos nesta sessao. Conclua as instalacoes e reinicie o GF.");
                held.Add(stream);
            }
        }
        public void Dispose()
        {
            lock (held)
            {
                foreach (var stream in held) stream.Dispose();
                held.Clear();
            }
        }
    }

    internal static FileStream OpenRead(string path, bool allowDirectoryWrites = false)
        => OpenReadCore(path, allowDirectoryWrites, allowEmpty: false, deleteAccess: false);

    // Large MSI tables can exceed the historical 300 MiB generic file cap.
    // This bounded read is used for MSI metadata and reviewed packages only.
    // The ordinary EXE, residual and OS executor guards keep their old limit.
    internal const long MsiMaxBytes = 1024L * 1024 * 1024;
    internal static FileStream OpenMsiRead(string path)
    {
        if(!Path.GetExtension(path).Equals(".msi",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Extensao MSI invalida.");
        return OpenReadCore(path,true,false,false,maxBytes:MsiMaxBytes);
    }
    // Only the owned installer-cache transaction invokes this, after locking
    // the exact folder. It still checks the original file ID and (for complete
    // downloads) the expected SHA before marking deletion.
    internal static FileStream OpenOwnedMsiCache(string path)
    {
        if(!Path.GetExtension(path).Equals(".msi",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Extensao de cache MSI invalida.");
        return OpenReadCore(path,true,true,true,maxBytes:MsiMaxBytes);
    }

    // Exclusivo de residuos. Um marcador vazio e valido; instaladores continuam
    // proibindo tamanho zero. DELETE nao altera ACL nem contorna permissoes.
    internal static FileStream OpenResidual(string path, bool deleteAccess = false)
        => OpenReadCore(path, allowDirectoryWrites: true, allowEmpty: true, deleteAccess);

    // Windows servicing uses legitimate hardlinks between System32 and WinSxS.
    // ONLY this fixed OS executor may have multiple links. No caller-supplied path,
    // no relaxation for downloaded packages, untrusted uninstallers or residues.
    internal static FileStream OpenWindowsMsiExecutor()
    {
        var path=WindowsSystemTools.ResolveRegisteredUninstaller("msiexec.exe");
        if(!path.Equals(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Executor MSI fora do diretório de sistema.");
        var stream=OpenReadCore(path,true,false,false,true);
        try
        {
            var info=System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
            bool name=string.Equals(info.OriginalFilename,"msiexec.exe",StringComparison.OrdinalIgnoreCase)||
                string.Equals(info.OriginalFilename,"msiexec.exe.mui",StringComparison.OrdinalIgnoreCase);
            using(var pe=new System.Reflection.PortableExecutable.PEReader(stream,System.Reflection.PortableExecutable.PEStreamOptions.LeaveOpen))
                if(pe.PEHeaders.PEHeader is null||(pe.PEHeaders.CoffHeader.Characteristics&System.Reflection.PortableExecutable.Characteristics.ExecutableImage)==0||
                    (pe.PEHeaders.CoffHeader.Characteristics&System.Reflection.PortableExecutable.Characteristics.Dll)!=0)
                    throw new InvalidDataException("Executor MSI não é uma imagem executável.");
            if(!name||!SfcIsFileProtected(IntPtr.Zero,path)||
                !(TrustedFileSignature.TryGetSigner(path,out var signer,out _)||TrustedFileSignature.TryGetSystemCatalogSigner(path,stream,out signer))||
                !signer.Equals("Microsoft Windows",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Identidade/assinatura Microsoft do executor MSI não confirmada.");
            return stream;
        } catch {stream.Dispose();throw;}
    }

    [DllImport("sfc.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool SfcIsFileProtected(IntPtr reserved,string path);
    private static FileStream OpenReadCore(string path, bool allowDirectoryWrites, bool allowEmpty, bool deleteAccess, bool fixedOsExecutor=false,long maxBytes=300L * 1024 * 1024)
    {
        string full = ValidateLocalPath(path);
        var parents = PinDirectory(Path.GetDirectoryName(full)!, allowDirectoryWrites);
        SafeFileHandle? handle = null;
        try
        {
            handle = CreateFileW(full, 0x80000000u | (deleteAccess ? 0x00010000u : 0u), 1, IntPtr.Zero, 3, 0x00200000, IntPtr.Zero);
            if (deleteAccess && handle.IsInvalid)
                throw new ResidualFileDeleteException("open_delete_handle", Marshal.GetLastWin32Error());
            CheckHandle(handle, directory: false, fixedOsExecutor);
            var stream = new PinnedStream(handle, parents);
            handle = null;
            try
            {
                if ((!allowEmpty && stream.Length == 0) || stream.Length > maxBytes)
                    throw new InvalidDataException("Tamanho do pacote fora do limite.");
                return stream;
            }
            catch { stream.Dispose(); throw; }
        }
        catch { handle?.Dispose(); parents.Dispose(); throw; }
    }

    // Lock vazio, fixo e local: nenhum identificador de pessoa ou sessao.
    // Share=0 arbitra inclusive processos diferentes; o SO libera apos crash.
    // OPEN_REPARSE_POINT + ancestrais presos recusam links, sem alterar ACL.
    internal static FileStream OpenCoordinationLock(string path)
    {
        string full = ValidateLocalPath(path);
        var parents = PinDirectory(Path.GetDirectoryName(full)!, allowLeafWrites: true);
        SafeFileHandle? handle = null;
        try
        {
            handle = CreateFileW(full, 0x80000000, 0, IntPtr.Zero, 4, 0x00200000, IntPtr.Zero);
            CheckHandle(handle, directory: false);
            var stream = new PinnedStream(handle, parents);
            handle = null;
            if (stream.Length == 0) return stream;
            stream.Dispose();
            throw new InvalidDataException("Lock de privacidade invalido.");
        }
        catch { handle?.Dispose(); parents.Dispose(); throw; }
    }

    internal static void MarkResidualForDeletion(FileStream held)
        => MarkResidualForDeletion(held.SafeFileHandle);

    private static void MarkResidualForDeletion(SafeFileHandle handle)
    {
        // Windows 10 1809+: excluir residuos ReadOnly sem modificar atributos,
        // ACLs ou proprietario. POSIX remove o nome ao fechar o handle;
        // outro processo pode continuar lendo por um handle ja aberto.
        // O chamador ja validou raiz, identidade e SHA-256 no MESMO handle.
        const uint deletePosixIgnoreReadonly = 0x00000001u | 0x00000002u | 0x00000010u;
        uint flags = deletePosixIgnoreReadonly;
        if (SetFileInformationByHandleEx(handle, 21, ref flags, sizeof(uint))) return;
        int error = Marshal.GetLastWin32Error();
        // Fallback apenas quando o Windows/FS nao suporta a classe estendida.
        // Negativa real de acesso ou compartilhamento continua sendo falha.
        if (error is not (1 or 50 or 87))
            throw new ResidualFileDeleteException("disposition_ex", error);
        byte legacy = 1;
        if (!SetFileInformationByHandle(handle, 4, ref legacy, 1))
            throw new ResidualFileDeleteException("disposition_legacy", Marshal.GetLastWin32Error());
    }

    internal static void DeleteEmptyResidualDirectory(string path,
        IReadOnlyList<DirectoryIdentity> expected, CancellationToken token)
    {
        string full = ValidateLocalPath(path);
        using var parents = PinDirectory(Path.GetDirectoryName(full)!, allowLeafWrites: true);
        using var handle = CreateFileW(full, 0x80010000, 1, IntPtr.Zero, 3,
            0x02000000 | 0x00200000, IntPtr.Zero);
        CheckHandle(handle, directory: true);
        if (!GetFileInformationByHandle(handle, out var info))
            throw new IOException("directory_identity_unavailable");
        var chain = parents.Identities().Append(new DirectoryIdentity(full, info.Volume,
            ((ulong)info.IndexHigh << 32) | info.IndexLow));
        if (!chain.SequenceEqual(expected)) throw new InvalidDataException("directory_changed");
        if (Directory.EnumerateFileSystemEntries(full).Any()) throw new InvalidDataException("directory_not_empty");
        token.ThrowIfCancellationRequested();
        byte disposition = 1;
        if (!SetFileInformationByHandle(handle, 4, ref disposition, 1))
            throw new ResidualFileDeleteException("directory_disposition", Marshal.GetLastWin32Error());
        // Somente a pasta vazia, validada por identidade, usa o modo legado.
    }

    internal static string ValidateLocalPath(string path)
    {
        // Recusa UNC, namespaces de dispositivo, ADS e nomes relativos antes de normalizar.
        if (!OperatingSystem.IsWindows() || !Path.IsPathFullyQualified(path) ||
            path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1] != ':' ||
            (path[2] != '\\' && path[2] != '/') || path.AsSpan(2).Contains(':'))
            throw new InvalidDataException("Pacote exige caminho absoluto em unidade local.");
        string full = Path.GetFullPath(path);
        if (new DriveInfo(Path.GetPathRoot(full)!).DriveType != DriveType.Fixed)
            throw new InvalidDataException("Pacote exige unidade local fixa.");
        return full;
    }

    internal static DirectoryLease PinDirectory(string directory, bool allowLeafWrites = false)
    {
        string full = ValidateLocalPath(directory);
        var chain = new Stack<string>();
        for (var current = new DirectoryInfo(full); current is not null; current = current.Parent)
            chain.Push(current.FullName);
        var lease = new DirectoryLease();
        try
        {
            while (chain.TryPop(out string? part))
            {
                // OPEN_REPARSE_POINT impede seguir o componente final; os anteriores ja estao presos.
                // Nao bloquear escrita em TEMP/perfil/raiz usados por outros aplicativos.
                // Todos os ancestrais negam DELETE; somente a pasta privada de leitura nega WRITE.
                uint sharing = chain.Count == 0 && !allowLeafWrites ? 1u : 3u;
                var handle = CreateFileW(part, 0x80000000, sharing, IntPtr.Zero, 3,
                    0x02000000 | 0x00200000, IntPtr.Zero);
                lease.Handles.Add(handle);
                lease.Paths.Add(part);
                CheckHandle(handle, directory: true);
            }
            return lease;
        }
        catch { lease.Dispose(); throw; }
    }

    private static void CheckHandle(SafeFileHandle handle, bool directory, bool fixedOsExecutor=false,long maxBytes=300L * 1024 * 1024)
    {
        if (handle.IsInvalid || !GetFileInformationByHandle(handle, out var info))
            throw new IOException("Nao foi possivel proteger o caminho do pacote.",
                new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
        const uint reparse = 0x400, dir = 0x10;
        if ((info.Attributes & reparse) != 0 || ((info.Attributes & dir) != 0) != directory ||
            (!directory && (info.Links == 0 || (!fixedOsExecutor && info.Links != 1))))
            throw new InvalidDataException("Caminho redirecionado ou tipo de arquivo nao autorizado.");
    }

    // Mesma identidade por handle reutilizada pela prévia de resíduos. Não
    // altera os critérios de instalação nem autoriza exclusão de arquivo.
    internal sealed record FileIdentity(uint Volume, ulong Index, uint Links, ulong Size, long Written);
    internal static FileIdentity ReadIdentity(FileStream stream)
    {
        if (!GetFileInformationByHandle(stream.SafeFileHandle, out var info))
            throw new IOException("Identidade do arquivo indisponível.");
        return new(info.Volume, ((ulong)info.IndexHigh << 32) | info.IndexLow, info.Links,
            ((ulong)info.SizeHigh << 32) | info.SizeLow,
            ((long)info.Written.dwHighDateTime << 32) | (uint)info.Written.dwLowDateTime);
    }

    internal sealed record DirectoryIdentity(string Path, uint Volume, ulong Index);
    internal sealed class DirectoryLease : IDisposable
    {
        internal readonly List<SafeFileHandle> Handles = new();
        internal readonly List<string> Paths = new();
        internal IReadOnlyList<DirectoryIdentity> Identities()
        {
            var identities = new List<DirectoryIdentity>();
            for (int i = 0; i < Handles.Count; i++)
            {
                if (!GetFileInformationByHandle(Handles[i], out var info))
                    throw new IOException("Identidade do diretório indisponível.");
                identities.Add(new(Paths[i], info.Volume, ((ulong)info.IndexHigh << 32) | info.IndexLow));
            }
            return identities.AsReadOnly();
        }
        public void Dispose()
        {
            for (int i = Handles.Count - 1; i >= 0; i--) Handles[i].Dispose();
            Handles.Clear();
            Paths.Clear();
        }
    }

    private sealed class PinnedStream(SafeFileHandle handle, IDisposable parents)
        : FileStream(handle, FileAccess.Read)
    {
        protected override void Dispose(bool disposing)
        {
            try { base.Dispose(disposing); }
            finally { if (disposing) parents.Dispose(); }
        }
        public override ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInformation
    {
        public uint Attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
        public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share,
        IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out FileInformation info);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle handle, int infoClass,
        ref byte disposition, uint size);

    [DllImport("kernel32.dll", EntryPoint = "SetFileInformationByHandle", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandleEx(SafeFileHandle handle, int infoClass,
        ref uint dispositionFlags, uint size);

    internal static async Task<string> DigestAsync(FileStream stream, CancellationToken token = default)
    {
        stream.Position = 0;
        string digest = Convert.ToHexString(await SHA256.HashDataAsync(stream, token));
        stream.Position = 0;
        return digest;
    }

    internal static async Task RequireDigestAsync(FileStream stream, string expected,
        CancellationToken token = default)
    {
        string actual = await DigestAsync(stream, token);
        if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new CryptographicException("Pacote alterado desde a verificacao.");
    }
}
