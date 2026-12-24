using System.Security.Cryptography;
namespace GerenciadorAplicativos;

// Reviewed MSI family interlock. Local receipt is a DENIAL signal, never an
// authorization to run an installer. No polling, service or UI-thread work.
internal static class ReviewedMsiPending
{
    internal enum State { Clear, Pending, ReconcileAfterBoot, Invalid }
    internal sealed record Record(Guid Family,Guid Product,Guid Folder,Guid Nonce,long UtcTicks,long UptimeMs,
       InstallerFileGuard.FileIdentity File,uint FolderVolume,ulong FolderIndex);
    internal sealed record Observation(State Status,Record? Receipt);
    const ulong Magic=0x3149534D46474F4CUL;
    const int Size=132;
    internal static string Parent=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GerenciadorFinal.Work2","installers");
    static bool Expected(Exception e)=>IntegratedResidualCleanup.Expected(e)||e is EndOfStreamException;
    static string PathOf(string parent,Guid family,bool reboot)
        =>Path.Combine(parent,"GF-MSI-"+family.ToString("N")+(reboot?".reboot":".pending"));
    internal static byte[] Encode(Record r){
        using var m=new MemoryStream(Size);using var w=new BinaryWriter(m);
        w.Write(Magic);w.Write(r.Family.ToByteArray());w.Write(r.Product.ToByteArray());w.Write(r.Folder.ToByteArray());w.Write(r.Nonce.ToByteArray());
        w.Write(r.UtcTicks);w.Write(r.UptimeMs);w.Write(r.File.Volume);w.Write(r.File.Index);w.Write(r.File.Links);w.Write(r.File.Size);w.Write(r.File.Written);w.Write(r.FolderVolume);w.Write(r.FolderIndex);
        return m.ToArray();
    }
    // Large receipts are allowed only for the exact reviewed release and
    // byte length. Unknown families retain the original 260 MiB budget.
    internal static bool ValidSize(Guid family,Guid product,ulong size)
    {
        var match=ReviewedMsiRemovalFirst.Families.SelectMany(f=>new[]{f.Previous,f.Target})
            .SingleOrDefault(r=>Guid.Parse(r.UpgradeCode)==family&&Guid.Parse(r.ProductCode)==product);
        long expected=match is null?0:ReviewedMsiRemovalFirst.ExpectedBytes(match);
        return ReviewedSquirrelProfiles.ExactReceipt(family,product,size)||size>0&&(expected>0?size==(ulong)expected:size<=260*1024*1024UL);
    }
    internal static Record? Decode(byte[] bytes,Guid family){
        if(bytes.Length!=132)return null;
        try{
            using var rd=new BinaryReader(new MemoryStream(bytes,false));if(rd.ReadUInt64()!=Magic)return null;
            Guid f=new(rd.ReadBytes(16)),product=new(rd.ReadBytes(16)),folder=new(rd.ReadBytes(16)),nonce=new(rd.ReadBytes(16));
            long utc=rd.ReadInt64(),up=rd.ReadInt64();var file=new InstallerFileGuard.FileIdentity(rd.ReadUInt32(),rd.ReadUInt64(),rd.ReadUInt32(),rd.ReadUInt64(),rd.ReadInt64());
            uint vol=rd.ReadUInt32();ulong index=rd.ReadUInt64();
            if(f!=family||f==Guid.Empty||product==Guid.Empty||folder==Guid.Empty||nonce==Guid.Empty||utc<DateTime.UnixEpoch.Ticks||utc>DateTime.MaxValue.Ticks||up<0||up>TimeSpan.FromDays(3650).TotalMilliseconds||file.Links!=1||!ValidSize(f,product,file.Size)||file.Index==0||index==0)return null;
            return new(f,product,folder,nonce,utc,up,file,vol,index);
        }catch(Exception ex) when(ex is IOException or ArgumentException){return null;}
    }
    internal static bool BootChanged(long beforeTicks,long beforeUptime,long nowTicks,long nowUptime)
        =>beforeUptime>=0&&nowUptime>=0&&nowUptime+5000<beforeUptime&&nowTicks>=beforeTicks&&
           nowTicks-nowUptime*TimeSpan.TicksPerMillisecond>beforeTicks-beforeUptime*TimeSpan.TicksPerMillisecond+TimeSpan.TicksPerSecond*5;
    static string RollbackPath(string parent,Guid family)=>Path.Combine(parent,"GF-MSI-"+family.ToString("N")+".rollback");
    static bool Exists(string path){
        try{_ = File.GetAttributes(path);return true;}
        catch(FileNotFoundException){return false;}catch(DirectoryNotFoundException){return false;}
    }
    static byte[] Read(string path){
        using var held=InstallerFileGuard.OpenResidual(path);
        if(held.Length!=132)throw new InvalidDataException("invalid MSI receipt length");
        byte[] bytes=new byte[132];held.ReadExactly(bytes);return bytes;
    }
    internal static Observation Observe(string parent,Guid family,long nowTicks,long nowUptime){
        try{
            if(!Exists(parent))return new(State.Clear,null);
            using var pin=InstallerFileGuard.PinDirectory(parent,true);
            string pending=PathOf(parent,family,false),reboot=PathOf(parent,family,true);
            bool p=Exists(pending),r=Exists(reboot);
            if(!p&&!r)return new(Exists(RollbackPath(parent,family))?State.Invalid:State.Clear,null);
            if(!p)return new(State.Invalid,null);
            var bytes=Read(pending);var receipt=Decode(bytes,family);
            if(receipt is null)return new(State.Invalid,null);
            if(!r)return new(State.Pending,receipt);
            if(!bytes.SequenceEqual(Read(reboot)))return new(State.Invalid,null);
            return new(BootChanged(receipt.UtcTicks,receipt.UptimeMs,nowTicks,nowUptime)?State.ReconcileAfterBoot:State.Pending,receipt);
        }catch(Exception ex) when(Expected(ex)){return new(State.Invalid,null);}
    }
    internal static Observation Observe(string parent,Guid family)=>Observe(parent,family,DateTime.UtcNow.Ticks,Environment.TickCount64);
    static void Create(string path,byte[] content)
    {using var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read,4096,FileOptions.WriteThrough);f.Write(content);f.Flush(true);}
    internal static bool Begin(string parent,Record r){
        try{
            using var pin=InstallerFileGuard.PinDirectory(parent,true);
            if(Decode(Encode(r),r.Family)!=r||Observe(parent,r.Family).Status!=State.Clear)return false;
            Create(PathOf(parent,r.Family,false),Encode(r));return true;
        }catch(Exception ex) when(Expected(ex)){return false;}
    }
    internal static bool BeginRollback(string parent,Record target,Record old){
        try{
            if(target.Family!=old.Family||target.Product==old.Product||Decode(Encode(old),old.Family)!=old)return false;
            using var pin=InstallerFileGuard.PinDirectory(parent,true);
            if(!Read(PathOf(parent,target.Family,false)).SequenceEqual(Encode(target)))return false;
            Create(RollbackPath(parent,target.Family),Encode(old));return true;
        }catch(Exception ex) when(Expected(ex)){return false;}
    }
    internal static bool CompleteRollback(string parent,Record old){
        try{using var pin=InstallerFileGuard.PinDirectory(parent,true);return RemoveReceipt(RollbackPath(parent,old.Family),Encode(old));}
        catch(Exception ex)when(Expected(ex)){return false;}
    }
    internal static bool MarkReboot(string parent,Record r){
        try{
            using var pin=InstallerFileGuard.PinDirectory(parent,true);
            if(!Read(PathOf(parent,r.Family,false)).SequenceEqual(Encode(r)))return false;
            Create(PathOf(parent,r.Family,true),Encode(r));return true;
        }catch(Exception ex) when(Expected(ex)){return false;}
    }
    static bool RemoveReceipt(string path,byte[] expected){
        if(!Exists(path))return false;
        using(var held=InstallerFileGuard.OpenResidual(path,true)){
            if(held.Length!=expected.Length)return false;
            byte[] content=new byte[expected.Length];held.ReadExactly(content);
            if(!expected.SequenceEqual(content))return false;
            InstallerFileGuard.MarkResidualForDeletion(held);
        }
        return !Exists(path);
    }
    internal static bool Complete(string parent,Record r){
        try{
            using var pin=InstallerFileGuard.PinDirectory(parent,true);
            var bytes=Encode(r);var p=PathOf(parent,r.Family,false);var q=PathOf(parent,r.Family,true);
            if(Exists(RollbackPath(parent,r.Family))||!Read(p).SequenceEqual(bytes))return false;
            if(Exists(q)&&!RemoveReceipt(q,bytes))return false;
            return RemoveReceipt(p,bytes);
        }catch(Exception ex) when(Expected(ex)){return false;}
    }
    internal static bool CleanAbandoned(string folder,string file,IReadOnlyList<InstallerFileGuard.DirectoryIdentity> chain,InstallerFileGuard.FileIdentity? original){
        try{
            using(var pin=InstallerFileGuard.PinDirectory(folder,true)){
                if(!pin.Identities().SequenceEqual(chain)||!string.Equals(Path.GetDirectoryName(file),folder,StringComparison.OrdinalIgnoreCase))return false;
                if(Exists(file)){
                    if(original is null)return false;
                    using var held=Path.GetExtension(file).Equals(".msi",StringComparison.OrdinalIgnoreCase)?InstallerFileGuard.OpenOwnedMsiCache(file):InstallerFileGuard.OpenResidual(file,true);
                    var id=InstallerFileGuard.ReadIdentity(held);
                    if(id.Volume!=original.Volume||id.Index!=original.Index||id.Links!=1)return false;
                    InstallerFileGuard.MarkResidualForDeletion(held);
                }
            }
            if(Exists(file))return false;
            if(!Directory.EnumerateFileSystemEntries(folder).Any())InstallerFileGuard.DeleteEmptyResidualDirectory(folder,chain,CancellationToken.None);
            return true;
        }catch(Exception ex) when(Expected(ex)){return false;}
    }
    // Used only after verified operation completion; never scan unrelated old files.
    internal static bool CleanCache(string parent,Record r,string recipeId,string expectedSha)=>CleanCacheCore(parent,r,recipeId,expectedSha,".msi");
    internal static bool CleanExeCache(string parent,Record r,string recipeId,string expectedSha)=>CleanCacheCore(parent,r,recipeId,expectedSha,".exe");
    static bool CleanCacheCore(string parent,Record r,string recipeId,string expectedSha,string extension){
        if(recipeId.Length is <1 or >100||recipeId.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c!='-'&&c!='.'))return false;
        string folder=Path.Combine(parent,r.Folder.ToString("N")),path=Path.Combine(folder,recipeId+extension);
        try{
            if(!Exists(folder))return true;
            IReadOnlyList<InstallerFileGuard.DirectoryIdentity> chain;
            using(var pinned=InstallerFileGuard.PinDirectory(folder,true)){
                chain=pinned.Identities();
                if(chain.Last().Volume!=r.FolderVolume||chain.Last().Index!=r.FolderIndex)return false;
                if(Exists(path)){
                    using var held=extension==".msi"?InstallerFileGuard.OpenOwnedMsiCache(path):InstallerFileGuard.OpenResidual(path,true);
                    if(InstallerFileGuard.ReadIdentity(held)!=r.File||!Convert.ToHexString(SHA256.HashData(held)).Equals(expectedSha,StringComparison.OrdinalIgnoreCase))return false;
                    InstallerFileGuard.MarkResidualForDeletion(held);
                }
            }
            if(Exists(path))return false;
            // Foreign files prevent deleting the folder, but never cause their removal.
            if(!Directory.EnumerateFileSystemEntries(folder).Any())InstallerFileGuard.DeleteEmptyResidualDirectory(folder,chain,CancellationToken.None);
            return true;
        }catch(Exception ex) when(Expected(ex)){return false;}
    }
}


