using System.Globalization;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace GerenciadorAplicativos;

internal sealed record DriverHardwareIdentity(string Vendor, string Model, string Subsystem, bool UsbInterface)
{
    internal static readonly DriverHardwareIdentity Unknown = new("", "", "", false);
    internal bool FromUsbParent { get; init; }
}

internal readonly record struct DriverPciIdentity(uint Product, uint? Subsystem)
{
    internal uint Vendor => Product >> 16;
    // Windows representa SUBSYS como dispositivo nos 16 bits altos e fabricante nos baixos.
    internal uint? SubsystemVendor => Subsystem & 0xffff;
}

internal readonly record struct DriverUsbIdentity(uint Product, uint? Interface);

// Metadados consultivos para a tela. Os IDs, nomes WMI e vínculos de INF
// do inventário continuam sendo a evidência usada pelo Windows e pelo WUA.
internal static partial class DriverHardwareCatalog
{
    internal const string UnknownName = "Dispositivo não identificado";

    private static readonly Lazy<Catalog> Pci = new(() => Catalog.Load("pci", true));
    private static readonly Lazy<Catalog> Usb = new(() => Catalog.Load("usb", false));
    private static readonly Lazy<Catalog> HdAudio = new(() => Catalog.Load("hda", false, compressed: false));
    private enum HardwareBus { Pci, Usb, HdAudio }

    private static readonly ConditionalWeakTable<DriverInventoryEntry, DriverHardwareIdentity> Identities = new();
    private static readonly HashSet<string> GenericNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Dispositivo desconhecido", UnknownName, "Outro dispositivo",
        "Dispositivo PCI", "Dispositivo de sistema básico", "Controlador de rede", "Controlador Ethernet",
        "Controlador de barramento SM", "Controlador de comunicações PCI simples",
        "Controlador de áudio multimídia", "Dispositivo de áudio de alta definição",
        "Controlador de vídeo", "Controlador de vídeo (compatível com VGA)",
        "Adaptador de Vídeo Básico da Microsoft", "Dispositivo USB", "Dispositivo USB composto",
        "Dispositivo de entrada USB", "Unknown device", "Other device", "PCI Device",
        "Base System Device", "Network Controller", "Ethernet Controller",
        "SM Bus Controller", "PCI Simple Communications Controller",
        "Multimedia Audio Controller", "High Definition Audio Device", "Video Controller",
        "Video Controller (VGA Compatible)", "Microsoft Basic Display Adapter",
        "USB Device", "USB Composite Device", "USB Input Device",
        "USB Printing Support", "Generic USB Printer", "Suporte de impressão USB", "Impressora USB genérica",
        "High Definition Audio", "HD Audio", "Dispositivo de áudio HD",
        "USB Audio Device", "Dispositivo de áudio USB",
        "HID-compliant device", "Dispositivo compatível com HID"
    };

    internal static bool IsGenericName(string name) =>
        string.IsNullOrWhiteSpace(name) || GenericNames.Contains(name.Trim());

    internal static bool ReadableReportedName(string? value) =>
        !IsGenericName(value ?? "") && !value!.StartsWith('@') &&
        !value.StartsWith('%') && value.Length <= 256 && !value.Any(char.IsControl);

    internal static DriverHardwareIdentity Identify(DriverInventoryEntry item) =>
        Identities.GetValue(item, Resolve);

    internal static DriverPciIdentity? ReportedPciIdentity(DriverInventoryEntry item)
    {
        const string prefix = @"PCI\VEN_";
        if (ReportedProduct(item, prefix, PciId()) is not uint product)
            return null;

        uint? subsystem = null;
        var identifiers = item.HardwareIds.Prepend(DriverDeviceMetadata.HardwarePart(item.DeviceId))
            .Where(id => id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        foreach (string qualifier in identifiers.SelectMany(id => id.Split('&').Skip(2))
                     .Where(part => part.StartsWith("SUBSYS", StringComparison.OrdinalIgnoreCase)))
        {
            if (!qualifier.StartsWith("SUBSYS_", StringComparison.OrdinalIgnoreCase) ||
                !Hex(qualifier.AsSpan(7), 8, out uint value))
                return null;
            if (value == 0) continue; // SUBSYS_00000000 significa subsistema não informado.
            if ((value & 0xffff) is 0 or 0xffff || (subsystem.HasValue && subsystem != value))
                return null;
            subsystem = value;
        }
        return new(product, subsystem);
    }

    private static string UsbPrefix(DriverInventoryEntry item) =>
        item.DeviceId.StartsWith(@"HID\", StringComparison.OrdinalIgnoreCase)
            ? @"HID\VID_" : @"USB\VID_";

    internal static uint? InstanceUsbProduct(DriverInventoryEntry item) =>
        ReadProduct(DriverDeviceMetadata.HardwarePart(item.DeviceId), UsbPrefix(item), UsbId());

    internal static uint? ReportedUsbProduct(DriverInventoryEntry item) =>
        ReportedProduct(item, UsbPrefix(item), UsbId());

    internal static DriverUsbIdentity? ReportedUsbIdentity(DriverInventoryEntry item)
    {
        if (ReportedUsbProduct(item) is not uint product ||
            !TryUsbInterface(DriverDeviceMetadata.HardwarePart(item.DeviceId), out uint? expected))
            return null;

        string prefix = UsbPrefix(item);
        return item.HardwareIds.Where(id => id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .All(id => TryUsbInterface(id, out uint? number) && number == expected)
            ? new(product, expected) : null;
    }

    private static bool TryUsbInterface(string id, out uint? number)
    {
        number = null;
        foreach (string part in id.Split('&').Skip(2).Where(part =>
                     part.StartsWith("MI", StringComparison.OrdinalIgnoreCase)))
        {
            if (number.HasValue || !part.StartsWith("MI_", StringComparison.OrdinalIgnoreCase) ||
                !Hex(part.AsSpan(3), 2, out uint parsed))
                return false;
            number = parsed;
        }
        return true;
    }

    private static uint? ReportedProduct(DriverInventoryEntry item, string prefix, Regex pattern)
    {
        uint? instance = ReadProduct(DriverDeviceMetadata.HardwarePart(item.DeviceId), prefix, pattern);
        var reported = item.HardwareIds
            .Where(id => id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray();
        return instance.HasValue && reported.Length > 0 && reported.All(id => ReadProduct(id, prefix, pattern) == instance)
            ? instance : null;
    }

    private static uint? ReadProduct(string id, string prefix, Regex pattern)
    {
        if (id.Length > 256 || !id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return null;
        var match = pattern.Match(id);
        return match.Success && Hex(match.Groups[1].ValueSpan, 4, out uint vendor) &&
            vendor is not (0 or 0xffff) && Hex(match.Groups[2].ValueSpan, 4, out uint device)
                ? (vendor << 16) | device : null;
    }

    internal static string DisplayName(DriverInventoryEntry item)
    {
        string name = item.DeviceName.Trim();
        if (!IsGenericName(name)) return name;
        if (item.DeviceMetadata is { } metadata)
        {
            // Sem identidade inferida por ROOT/MEDIA, classe, INF ou versão.
            // Valores são do MESMO nó PnP e não autorizam instalar drivers.
            if (ReadableReportedName(metadata.FriendlyName)) return metadata.FriendlyName;
            if (ReadableReportedName(metadata.BusDescription)) return metadata.BusDescription;
            if (ReadableReportedName(metadata.DeviceDescription)) return metadata.DeviceDescription;
        }
        var identity = Identify(item);
        string model = identity.Subsystem.Length > 0 ? identity.Subsystem : identity.Model;
        if (!IsGenericName(model))
            return identity.UsbInterface && !identity.FromUsbParent
                ? (name.Length > 0 ? name : "Interface USB") + " · " + model
                : model;
        return name.Length > 0 ? name : UnknownName;
    }

    private static DriverHardwareIdentity Resolve(DriverInventoryEntry item)
    {
        if (DriverDeviceMetadata.IsUsbPrinter(item.DeviceId))
        {
            if (item.DeviceMetadata is not { UsbParentHardwareId: { Length: > 0 } parent } ||
                !parent.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase) || !UsbId().IsMatch(parent))
                return DriverHardwareIdentity.Unknown;
            return ResolveIds([parent]) with { FromUsbParent = true };
        }
        // O segmento anterior ao identificador de instância também serve
        // quando o Windows não informou uma lista HardwareID.
        var identity = ResolveIds(item.HardwareIds.Prepend(DriverDeviceMetadata.HardwarePart(item.DeviceId)));
        // Na linha e no relatório, vale a mesma evidência exigida pela fonte oficial.
        return DriverGamingUsbCatalog.Find(item) is { } gaming
            ? identity with { Model = gaming.Model ?? "" }
            : identity;
    }

    // Consultative lookup on the existing shared PCI index. DXGI must establish
    // the adapter identity before this label may be used.
    internal static string? VisualPciLabel(uint vendor,uint device)
        =>vendor is >0 and <0xffff&&device is >0 and <0xffff
            ?Pci.Value.Product((vendor<<16)|device):null;
    private static DriverHardwareIdentity ResolveIds(IEnumerable<string> ids)
    {
        HardwareBus? bus = null;
        uint product = 0;
        uint? subsystem = null;
        bool conflictingSubsystem = false, usbInterface = false;
        foreach (string id in ids)
        {
            int separator = id.IndexOf('\\');
            if (separator <= 0 || id.Length > 256) continue;
            var (candidateBus, match) = id[..separator].ToUpperInvariant() switch
            {
                "PCI" => (HardwareBus.Pci, PciId().Match(id)),
                "USB" or "HID" => (HardwareBus.Usb, UsbId().Match(id)),
                "HDAUDIO" => (HardwareBus.HdAudio, HdAudioId().Match(id)),
                _ => (default, Match.Empty)
            };
            if (!match.Success || !Hex(match.Groups[1].ValueSpan, 4, out uint vendor) ||
                vendor is 0 or 0xffff || !Hex(match.Groups[2].ValueSpan, 4, out uint model))
                continue;

            uint key = (vendor << 16) | model;
            if (bus.HasValue && (bus.Value != candidateBus || product != key))
                return DriverHardwareIdentity.Unknown;
            bus = candidateBus;
            product = key;
            foreach (var qualifier in id.Split('&').Skip(2))
            {
                if (bus == HardwareBus.Pci && qualifier.StartsWith("SUBSYS_", StringComparison.OrdinalIgnoreCase) &&
                    Hex(qualifier.AsSpan(7), 8, out uint value) && value != 0)
                {
                    conflictingSubsystem |= subsystem.HasValue && subsystem.Value != value;
                    subsystem = value;
                }
                if (bus == HardwareBus.Usb && qualifier.StartsWith("MI_", StringComparison.OrdinalIgnoreCase) &&
                    Hex(qualifier.AsSpan(3), 2, out _))
                    usbInterface = true;
            }
        }
        var catalog = bus switch
        {
            HardwareBus.Pci => Pci.Value,
            HardwareBus.Usb => Usb.Value,
            HardwareBus.HdAudio => HdAudio.Value,
            _ => null
        };
        if (catalog is null) return DriverHardwareIdentity.Unknown;
        return new(catalog.Vendor(product >> 16) ?? "",
            catalog.Product(product) ?? "",
            !conflictingSubsystem && subsystem is uint sub
                ? catalog.Subsystem(product, sub) ?? "" : "", usbInterface);
    }

    [GeneratedRegex(@"\APCI\\VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})(?:&[0-9A-Z_]+)*\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PciId();

    [GeneratedRegex(@"\A(?:USB|HID)\\VID_([0-9A-F]{4})&PID_([0-9A-F]{4})(?:&[0-9A-Z_]+)*\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UsbId();

    [GeneratedRegex(@"\AHDAUDIO\\FUNC_01&VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})(?:&[0-9A-Z_]+)*\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HdAudioId();

    private static bool Hex(ReadOnlySpan<char> value, int length, out uint result)
    {
        result = 0;
        return value.Length == length &&
            uint.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out result);
    }

    // Retain the entire catalog, but keep labels in one immutable UTF-8 pool
    // instead of tens of thousands of separate strings and dictionary buckets.
    // Identity resolution, PnP checks, source files and returned text stay exact.
    private sealed class Catalog
    {
        private readonly record struct NameEntry<TKey>(TKey Key,int Offset,int Length)
            where TKey:unmanaged,IComparable<TKey>;
        private readonly byte[] names;
        private readonly CompiledIndex? compiled;
        private readonly NameEntry<uint>[] vendors,products;
        private readonly NameEntry<ulong>[] subsystems;
        private Catalog(byte[] names,NameEntry<uint>[] vendors,NameEntry<uint>[] products,NameEntry<ulong>[] subsystems)
        {
            this.names=names;this.vendors=vendors;this.products=products;this.subsystems=subsystems;
        }
        private Catalog(CompiledIndex compiled):this([],[],[],[]){this.compiled=compiled;}
        internal string? Vendor(uint key)=>compiled is {} index?index.Find32(index.VendorStart,index.VendorCount,key):Find(vendors,key);
        internal string? Product(uint key)=>compiled is {} index?index.Find32(index.ProductStart,index.ProductCount,key):Find(products,key);
        internal string? Subsystem(uint parent,uint sub)=>compiled is {} index?index.Find64(((ulong)parent<<32)|sub):Find(subsystems,((ulong)parent<<32)|sub);
        // Versioned, immutable generated index. Source SHA protects against stale
        // authored catalog updates; content SHA and bounded index validation
        // reject damaged resources. Any unavailable or invalid index falls back
        // to the previous verified textual resource parser.
        private sealed class CompiledIndex
        {
            const int Header=96;
            readonly Stream image;
            readonly object gate=new();
            internal int VendorCount {get;}
            internal int ProductCount {get;}
            internal int SubsystemCount {get;}
            internal int VendorStart=>Header;
            internal int ProductStart=>Header+VendorCount*12;
            int SubsystemStart=>ProductStart+ProductCount*12;
            int PoolStart=>SubsystemStart+SubsystemCount*16;
            private CompiledIndex(Stream image,int vendors,int products,int subsystems)
            {this.image=image;VendorCount=vendors;ProductCount=products;SubsystemCount=subsystems;}
            private static int I32(ReadOnlySpan<byte> b,int at)=>System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(b.Slice(at,4));
            private static uint U32(ReadOnlySpan<byte> b,int at)=>System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(b.Slice(at,4));
            private static ulong U64(ReadOnlySpan<byte> b,int at)=>System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(b.Slice(at,8));
            private string Label(int offset,int length)
            {
                Span<byte> text=length<=512?stackalloc byte[length]:new byte[length];
                image.Position=PoolStart+offset;image.ReadExactly(text);
                return System.Text.Encoding.UTF8.GetString(text);
            }
            internal string? Find32(int start,int count,uint key)
            {
                lock(gate){
                    Span<byte> entry=stackalloc byte[12];int lo=0,hi=count-1;
                    while(lo<=hi){int mid=lo+((hi-lo)>>1);image.Position=start+mid*12;image.ReadExactly(entry);uint k=U32(entry,0);
                        if(k==key)return Label(I32(entry,4),I32(entry,8));
                        if(k<key)lo=mid+1;else hi=mid-1;}
                    return null;
                }
            }
            internal string? Find64(ulong key)
            {
                lock(gate){
                    Span<byte> entry=stackalloc byte[16];int lo=0,hi=SubsystemCount-1;
                    while(lo<=hi){int mid=lo+((hi-lo)>>1);image.Position=SubsystemStart+mid*16;image.ReadExactly(entry);ulong k=U64(entry,0);
                        if(k==key)return Label(I32(entry,8),I32(entry,12));
                        if(k<key)lo=mid+1;else hi=mid-1;}
                    return null;
                }
            }
            private static bool Validate(Stream image,int count,bool wide,int poolBytes,Span<byte> buffer)
            {
                ulong previous=0;int entrySize=wide?16:12,keySize=wide?8:4,done=0;
                int capacity=buffer.Length/entrySize;
                while(done<count)
                {
                    int n=Math.Min(count-done,capacity);var data=buffer[..(n*entrySize)];image.ReadExactly(data);
                    for(int i=0;i<n;i++)
                    {
                        int at=i*entrySize;ulong key=wide?U64(data,at):U32(data,at);
                        int offset=I32(data,at+keySize),length=I32(data,at+keySize+4);
                        if((done+i>0&&key<=previous)||offset<0||length<=0||offset>poolBytes||length>poolBytes-offset)return false;
                        previous=key;
                    }
                    done+=n;
                }
                return true;
            }
            private static bool HashMatches(Stream stream,Span<byte> buffer,ReadOnlySpan<byte> expected)
            {
                using var hash=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
                int n;while((n=stream.Read(buffer))>0)hash.AppendData(buffer[..n]);
                Span<byte> digest=stackalloc byte[32];
                return hash.TryGetHashAndReset(digest,out int written)&&written==32&&digest.SequenceEqual(expected);
            }
            internal static CompiledIndex? TryLoad(Stream original,Stream packed,bool pci)
            {
                if(!original.CanSeek||!packed.CanSeek||packed.CanWrite||packed.Length<Header||packed.Length>64L*1024*1024)return null;
                long initial=original.Position;
                try
                {
                    Span<byte> header=stackalloc byte[Header];packed.ReadExactly(header);
                    if(!header[..8].SequenceEqual("GFHCIDX1"u8))return null;
                    int v=I32(header,8),p=I32(header,12),s=I32(header,16),pool=I32(header,20);
                    if(v<0||p<0||s<0||pool<0||(!pci&&s!=0)||Header+(long)v*12+(long)p*12+(long)s*16+pool!=packed.Length)return null;
                    Span<byte> buffer=stackalloc byte[16384];
                    if(!HashMatches(packed,buffer,header.Slice(56,32))||!HashMatches(original,buffer,header.Slice(24,32)))return null;
                    packed.Position=Header;
                    if(!Validate(packed,v,false,pool,buffer)||!Validate(packed,p,false,pool,buffer)||!Validate(packed,s,true,pool,buffer))return null;
                    // The resource is read-only and owned by the immutable Catalog.
                    // Retain the assembly resource view, not a duplicate heap byte[].
                    return new(packed,v,p,s);
                }
                catch(Exception ex) when(ex is IOException or ArgumentException or System.Security.Cryptography.CryptographicException){return null;}
                finally{original.Position=initial;}
            }
        }
        private string? Find<TKey>(NameEntry<TKey>[] index,TKey key) where TKey:unmanaged,IComparable<TKey>
        {
            int first=0,last=index.Length-1;
            while(first<=last)
            {
                int mid=first+((last-first)>>1);
                var entry=index[mid];
                int compare=entry.Key.CompareTo(key);
                if(compare==0)return System.Text.Encoding.UTF8.GetString(names,entry.Offset,entry.Length);
                if(compare<0)first=mid+1;else last=mid-1;
            }
            return null;
        }
        private static NameEntry<TKey>[] Seal<TKey>(List<NameEntry<TKey>> entries) where TKey:unmanaged,IComparable<TKey>
        {
            var sorted=entries.ToArray();
            bool ordered=true;
            for(int i=1;i<sorted.Length;i++)
                if(sorted[i-1].Key.CompareTo(sorted[i].Key)>=0){ordered=false;break;}
            if(!ordered)Array.Sort(sorted,(a,b)=>a.Key.CompareTo(b.Key));
            for(int i=1;i<sorted.Length;i++)
                if(sorted[i-1].Key.CompareTo(sorted[i].Key)==0)
                    throw new ArgumentException("Duplicate hardware catalog key.");
            return sorted;
        }
        private static void Add<TKey>(List<NameEntry<TKey>> list,TKey key,ReadOnlySpan<char> name,System.Buffers.ArrayBufferWriter<byte> pool)
            where TKey:unmanaged,IComparable<TKey>
        {
            int start=pool.WrittenCount;
            int count=System.Text.Encoding.UTF8.GetBytes(name,pool.GetSpan(System.Text.Encoding.UTF8.GetMaxByteCount(name.Length)));
            pool.Advance(count);
            list.Add(new(key,start,count));
        }
        internal static Catalog Load(string bus, bool pci, bool compressed = true)
        {
            using var resource = typeof(DriverHardwareCatalog).Assembly.GetManifestResourceStream($"GerenciadorFinal.DriverIds.{bus}");
            if (resource is null) return new([],[],[],[]);
            Stream? packed=typeof(DriverHardwareCatalog).Assembly.GetManifestResourceStream($"GerenciadorFinal.DriverIds.{bus}.compiled");
            try
            {
                if(packed is not null&&CompiledIndex.TryLoad(resource,packed,pci) is {} index)
                {packed=null;return new(index);}
            }
            finally{packed?.Dispose();}
            using var stream = compressed ? new GZipStream(resource, CompressionMode.Decompress) : resource;
            using var bytes=new MemoryStream();
            // Avoid retaining a large rented CopyTo buffer in the shared
            // pool after these small, embedded catalog resources are loaded.
            Span<byte> buffer=stackalloc byte[16384];
            int read;
            while((read=stream.Read(buffer))>0)bytes.Write(buffer[..read]);
            var data=bytes.GetBuffer();
            int length=checked((int)bytes.Length);
            if(TryUtf8(data.AsSpan(0,length),out int start))
                return ParseUtf8(data,length,start,pci);
            // Preserve StreamReader's BOM/replacement behaviour for any
            // non-UTF-8 or malformed future resource instead of guessing IDs.
            bytes.Position=0;
            using var reader=new StreamReader(bytes);
            return ParseText(reader,pci);
        }
        private static readonly System.Text.UTF8Encoding StrictUtf8=new(false,true);
        private static bool TryUtf8(ReadOnlySpan<byte> data,out int start)
        {
            start=data.StartsWith(new byte[]{0xef,0xbb,0xbf})?3:0;
            if(data.StartsWith(new byte[]{0xff,0xfe})||data.StartsWith(new byte[]{0xfe,0xff})||
               data.StartsWith(new byte[]{0,0,0xfe,0xff}))return false;
            try{_ = StrictUtf8.GetCharCount(data[start..]);return true;}
            catch(System.Text.DecoderFallbackException){return false;}
        }
        private static bool HexBytes(ReadOnlySpan<byte> code,out uint value)
        {
            value=0;if(code.Length!=4)return false;
            foreach(byte c in code)
            {
                int n=c is >= (byte)'0' and <= (byte)'9'?c-(byte)'0':(c|32)-(byte)'a'+10;
                if(c is not (>= (byte)'0' and <= (byte)'9')&&((c|32)<(byte)'a'||(c|32)>(byte)'f'))return false;
                value=(value<<4)|(uint)n;
            }
            return true;
        }
        private static void TrimUtf8(ReadOnlySpan<byte> input,out int skip,out int length)
        {
            skip=0;length=input.Length;
            while(length>0)
            {
                var remaining=input.Slice(skip,length);
                if(remaining[0]<128)
                {
                    if(!char.IsWhiteSpace((char)remaining[0]))break;
                    skip++;length--;continue;
                }
                var status=System.Text.Rune.DecodeFromUtf8(remaining,out var rune,out int consumed);
                if(status!=System.Buffers.OperationStatus.Done)throw new InvalidDataException("Invalid validated UTF-8.");
                if(!System.Text.Rune.IsWhiteSpace(rune))break;
                skip+=consumed;length-=consumed;
            }
            while(length>0)
            {
                var remaining=input.Slice(skip,length);
                if(remaining[^1]<128)
                {
                    if(!char.IsWhiteSpace((char)remaining[^1]))break;
                    length--;continue;
                }
                var status=System.Text.Rune.DecodeLastFromUtf8(remaining,out var rune,out int consumed);
                if(status!=System.Buffers.OperationStatus.Done)throw new InvalidDataException("Invalid validated UTF-8.");
                if(!System.Text.Rune.IsWhiteSpace(rune))break;
                length-=consumed;
            }
        }
        private static void AddRaw<TKey>(List<NameEntry<TKey>> list,TKey key,byte[] data,int nameStart,int nameLength,ref int written)
            where TKey:unmanaged,IComparable<TKey>
        {
            // The output cursor never passes the bytes already parsed. Span
            // copy handles overlap; future lines remain untouched.
            data.AsSpan(nameStart,nameLength).CopyTo(data.AsSpan(written,nameLength));
            list.Add(new(key,written,nameLength));written+=nameLength;
        }
        private static Catalog ParseUtf8(byte[] data,int length,int position,bool pci)
        {
            var vendors=new List<NameEntry<uint>>();var products=new List<NameEntry<uint>>();
            var subsystems=new List<NameEntry<ulong>>();
            uint? vendor=null,product=null;
            int written=0;
            while(position<length)
            {
                int lineBegin=position;
                var remaining=data.AsSpan(position,length-position);
                int lineLength=remaining.IndexOfAny((byte)'\r',(byte)'\n');
                if(lineLength<0)lineLength=remaining.Length;
                var line=remaining[..lineLength];
                position+=lineLength;
                if(position<length)
                {
                    byte newline=data[position++];
                    if(newline==(byte)'\r'&&position<length&&data[position]==(byte)'\n')position++;
                }
                if(line.StartsWith("C "u8))break;
                if(line.IsEmpty||line[0]==(byte)'#')continue;
                int offset=0;
                while(offset<line.Length&&line[offset]==(byte)'\t')offset++;
                int relative=line[offset..].IndexOf("  "u8);
                if(relative<0)continue;
                int delimiter=offset+relative;
                var code=line.Slice(offset,relative);
                TrimUtf8(line[(delimiter+2)..],out int skip,out int nameLength);
                if(nameLength==0)continue;
                int nameStart=lineBegin+delimiter+2+skip;
                switch(offset)
                {
                    case 0 when HexBytes(code,out uint vendorId):
                        vendor=vendorId;product=null;
                        AddRaw(vendors,vendorId,data,nameStart,nameLength,ref written);break;
                    case 1 when vendor is uint current&&HexBytes(code,out uint productId):
                        uint productKey=(current<<16)|productId;product=productKey;
                        AddRaw(products,productKey,data,nameStart,nameLength,ref written);break;
                    case 2 when pci&&product is uint parent&&code.Length==9&&code[4]==(byte)' '&&
                        HexBytes(code[..4],out uint subVendor)&&HexBytes(code[5..],out uint subDevice):
                        AddRaw(subsystems,((ulong)parent<<32)|((subDevice<<16)|subVendor),data,nameStart,nameLength,ref written);break;
                }
            }
            return new(data.AsSpan(0,written).ToArray(),Seal(vendors),Seal(products),Seal(subsystems));
        }
        private static Catalog ParseText(StreamReader reader,bool pci)
        {
            var pool=new System.Buffers.ArrayBufferWriter<byte>();
            var vendors=new List<NameEntry<uint>>();var products=new List<NameEntry<uint>>();
            var subsystems=new List<NameEntry<ulong>>();
            uint? vendor = null, product = null;
            while (reader.ReadLine() is { } line && !line.StartsWith("C ", StringComparison.Ordinal))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                int offset = 0;
                while (offset < line.Length && line[offset] == '	') offset++;
                int delimiter = line.IndexOf("  ", offset, StringComparison.Ordinal);
                if (delimiter < 0) continue;
                var code = line.AsSpan(offset, delimiter - offset);
                var name = line.AsSpan(delimiter + 2).Trim();
                if (name.Length == 0) continue;
                switch (offset)
                {
                    case 0 when Hex(code, 4, out uint vendorId):
                        vendor = vendorId;
                        product = null;
                        Add(vendors,vendorId,name,pool);
                        break;
                    case 1 when vendor is uint current && Hex(code, 4, out uint productId):
                        uint productKey = (current << 16) | productId;
                        product = productKey;
                        Add(products,productKey,name,pool);
                        break;
                    case 2 when pci && product is uint parent && code.Length == 9 && code[4] == ' ' &&
                        Hex(code[..4], 4, out uint subVendor) && Hex(code[5..], 4, out uint subDevice):
                        // Em SUBSYS do Windows, o dispositivo vem antes do fornecedor.
                        Add(subsystems,((ulong)parent<<32)|((subDevice<<16)|subVendor),name,pool);
                        break;
                }
            }
            return new(pool.WrittenSpan.ToArray(),Seal(vendors),Seal(products),Seal(subsystems));
        }
    }
}
