namespace GerenciadorAplicativos;
internal sealed record V269MsixIconSource(string Family,string FullName)
{
    internal static V269MsixIconSource? From(LocalMsixApp entry,bool complete)
    {
        if(!(complete && !entry.Stale))return null;
        string family=entry.PackageFamilyName,full=entry.PackageFullName;
        if(family.Length is < 3 or > 255||full.Length is < 5 or > 255||
            !family.All(c=>char.IsAsciiLetterOrDigit(c)||c is '.' or '-' or '_')||
            !full.All(c=>char.IsAsciiLetterOrDigit(c)||c is '.' or '-' or '_'))return null;
        var f=family.Split('_');var p=full.Split('_');
        if(f.Length!=2||p.Length!=5||f.Any(string.IsNullOrEmpty)||
            !Version.TryParse(p[1],out _)||p[2].Length==0||
            !string.Equals(f[0],p[0],StringComparison.OrdinalIgnoreCase)||
            !string.Equals(f[1],p[4],StringComparison.OrdinalIgnoreCase)||
            !string.Equals(f[0],entry.PackageName,StringComparison.OrdinalIgnoreCase)||
            !string.Equals(f[1],entry.PublisherId,StringComparison.OrdinalIgnoreCase)||
            !string.Equals(LocalMsixInventory.InventoryId(entry),"MSIX|"+family,StringComparison.OrdinalIgnoreCase))return null;
        return new(family,full);
    }
}
internal static class PackageIcons {
internal static async Task<byte[]?> ReadMsixAsync(V269MsixIconSource source)
    {
        try
        {
            var manager=new Windows.Management.Deployment.PackageManager();
            var package=manager.FindPackageForUser(string.Empty,source.FullName);
            if(package is null||package.IsFramework||package.IsResourcePackage||
                !string.Equals(package.Id.FullName,source.FullName,StringComparison.OrdinalIgnoreCase)||
                !string.Equals(package.Id.FamilyName,source.Family,StringComparison.OrdinalIgnoreCase))return null;
            var entries=package.GetAppListEntries().Take(2).ToArray();
            if(entries.Length!=1)return null;
            using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(3));
            using var stream=await entries[0].DisplayInfo.GetLogo(new Windows.Foundation.Size(48,48))
                .OpenReadAsync().AsTask(deadline.Token);
            if(stream.Size is < 33 or > 524288)return null;
            uint count=(uint)stream.Size;
            using var input=stream.GetInputStreamAt(0);
            using var reader=new Windows.Storage.Streams.DataReader(input);
            if(await reader.LoadAsync(count).AsTask(deadline.Token)!=count)return null;
            byte[] bytes=new byte[(int)count];reader.ReadBytes(bytes);
            return IsBoundedPng(bytes)?bytes:null;
        }
        catch(Exception){return null;} // somente apresentação; não alterar inventário
    }
    internal static bool IsBoundedPng(ReadOnlySpan<byte> bytes)
    {
        if(bytes.Length is < 33 or > 524288||
            !bytes[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})||
            !bytes.Slice(8,8).SequenceEqual(new byte[]{0,0,0,13,73,72,68,82}))return false;
        uint w=System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(16,4));
        uint h=System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(20,4));
        return w is >0 and <=512 && h is >0 and <=512;
    }
    }
