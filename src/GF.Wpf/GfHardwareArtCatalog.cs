using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
namespace GerenciadorAplicativos;

// Layout-agnostic hardware identity and reference-art catalog.
// No WPF control, geometry, elevation, data read, or device modification.
internal static class StudioHardwareFamilyCatalog
{
    internal sealed record Identity(string Vendor,string Family,string ArtKey);
    internal static readonly Identity Unknown=new("N/D","N/D","");
    sealed record Rule(int Slot,string Vendor,string Family,string ArtKey,Regex Pattern);
    static Rule R(int slot,string vendor,string family,string art,string regex)=>new(slot,vendor,family,art,new Regex(regex,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100)));
    static readonly Rule[] Rules=[
        R(0,"AMD","Ryzen Threadripper","amd-generic",@"\b(?:AMD\s+)?Ryzen\s+Threadripper\b"),
        R(0,"AMD","Ryzen AI 5","amd-generic",@"\bRyzen\s+AI\s+5\b"),R(0,"AMD","Ryzen AI 7","amd-generic",@"\bRyzen\s+AI\s+7\b"),R(0,"AMD","Ryzen AI 9","amd-generic",@"\bRyzen\s+AI\s+9\b"),
        R(0,"AMD","Ryzen 3","amd-generic",@"\bRyzen\s+3\b"),R(0,"AMD","Ryzen 5","ryzen-5",@"\bRyzen\s+5\b"),R(0,"AMD","Ryzen 7","ryzen-7",@"\bRyzen\s+7\b"),R(0,"AMD","Ryzen 9","amd-generic",@"\bRyzen\s+9\b"),
        R(0,"AMD","EPYC","amd-generic",@"\bEPYC\b"),R(0,"AMD","Athlon","amd-generic",@"\bAthlon\b"),R(0,"AMD","Phenom","amd-generic",@"\bPhenom\b"),R(0,"AMD","FX","amd-generic",@"\bAMD\s+FX[-\s]\d"),R(0,"AMD","Sempron","amd-generic",@"\bSempron\b"),
        R(0,"AMD","A-Series","amd-generic",@"\bAMD\s+A(?:4|6|8|10|12)[-\s]\d"),
        R(0,"Intel","Core Ultra 3","intel-generic",@"\bCore\s+Ultra\s+3\b"),R(0,"Intel","Core Ultra 5","intel-generic",@"\bCore\s+Ultra\s+5\b"),R(0,"Intel","Core Ultra 7","intel-generic",@"\bCore\s+Ultra\s+7\b"),R(0,"Intel","Core Ultra 9","intel-generic",@"\bCore\s+Ultra\s+9\b"),
        R(0,"Intel","Core i3","intel-generic",@"\bCore\s+i3\b"),R(0,"Intel","Core i5","intel-generic",@"\bCore\s+i5\b"),R(0,"Intel","Core i7","intel-generic",@"\bCore\s+i7\b"),R(0,"Intel","Core i9","intel-generic",@"\bCore\s+i9\b"),
        R(0,"Intel","Core 3","intel-generic",@"\bCore\s+3\b"),R(0,"Intel","Core 5","intel-generic",@"\bCore\s+5\b"),R(0,"Intel","Core 7","intel-generic",@"\bCore\s+7\b"),R(0,"Intel","Core 2","intel-classic",@"\bCore\s*2\b"),
        R(0,"Intel","Xeon","intel-generic",@"\bXeon\b"),R(0,"Intel","Pentium","intel-classic",@"\bPentium\b"),R(0,"Intel","Celeron","intel-classic",@"\bCeleron\b"),R(0,"Intel","Atom","intel-classic",@"\bAtom\b"),R(0,"Intel","Intel Processor","intel-generic",@"\bIntel\s+Processor\b"),
        R(0,"Qualcomm","Snapdragon","",@"\bSnapdragon\b"),
        R(1,"NVIDIA","GeForce RTX","geforce-rtx",@"\bGeForce\s+RTX\b|^(?:NVIDIA\s+)?RTX\s+\d{4}\s+Ti\b"),R(1,"NVIDIA","GeForce GTX","geforce-gtx",@"\bGeForce\s+GTX\b|^(?:NVIDIA\s+)?GTX\s+\d{3,5}\b|\bGeForce\s+\d{3,4}\s+GTX\b"),
        R(1,"NVIDIA","GeForce GT","",@"\bGeForce\s+GT\b"),R(1,"NVIDIA","GeForce MX","",@"\bGeForce\s+MX\s*\d"),R(1,"NVIDIA","GeForce GTS","",@"\bGeForce\s+GTS\b"),R(1,"NVIDIA","Quadro","",@"\bQuadro\b"),R(1,"NVIDIA","Tesla","",@"\bTesla\b"),R(1,"NVIDIA","TITAN","",@"\bTITAN\b"),R(1,"NVIDIA","NVS","",@"\bNVS\b"),
        R(1,"NVIDIA","RTX profissional","",@"\bNVIDIA\s+RTX\s+(?:A|PRO\b)"),
        R(1,"AMD","Radeon PRO","",@"\bRadeon\s+PRO\b"),R(1,"AMD","FirePro","",@"\bFirePro\b"),R(1,"AMD","Instinct","",@"\bInstinct\b"),
        R(1,"AMD","Radeon RX","radeon",@"\bRadeon\s+RX(?=\b|[0-9])"),R(1,"AMD","Radeon Vega","radeon",@"\bRadeon\s+(?:RX\s+)?Vega\b"),R(1,"AMD","Radeon HD","radeon",@"\bRadeon\s+HD\b"),R(1,"AMD","Radeon R-series","radeon",@"\bRadeon\s+R[235679]\b"),
        R(1,"Intel","Arc Pro","",@"\bArc\s+Pro\b"),R(1,"Intel","Arc B-series","intel-arc-blue",@"\bArc\s+B\d{3}[ME]?\b"),R(1,"Intel","Arc A-series","intel-arc-blue",@"\bArc\s+A\d{3}[ME]?\b"),R(1,"Intel","Arc integrado","intel-arc-blue",@"\bArc\s+Graphics\b"),
        R(1,"Intel","UHD Graphics","intel-uhd",@"\bUHD\s+Graphics\b"),R(1,"Intel","HD Graphics","intel-hd",@"\bHD\s+Graphics\b"),R(1,"Intel","Iris Xe","",@"\bIris\s+Xe\b"),R(1,"Intel","Iris Pro","",@"\bIris\s+Pro\b"),R(1,"Intel","Iris","",@"\bIris\b"),R(1,"Qualcomm","Adreno","",@"\bAdreno\b"),
        R(0,"Intel","Xeon E3","intel-generic",@"\bXeon\s+E3[-\s]"),R(0,"Intel","Xeon E5","intel-generic",@"\bXeon\s+E5[-\s]"),R(0,"Intel","Xeon E7","intel-generic",@"\bXeon\s+E7[-\s]"),
        R(0,"Intel","Xeon E","intel-generic",@"\bXeon\s+E[-\s]\d"),R(0,"Intel","Xeon W","intel-generic",@"\bXeon\s+W(?:[-\s]\d|[3579]-)"),R(0,"Intel","Xeon D","intel-generic",@"\bXeon\s+D[-\s]\d"),
        R(0,"Intel","Xeon Gold","intel-generic",@"\bXeon\s+Gold\b"),R(0,"Intel","Xeon Silver","intel-generic",@"\bXeon\s+Silver\b"),R(0,"Intel","Xeon Platinum","intel-generic",@"\bXeon\s+Platinum\b"),R(0,"Intel","Xeon Bronze","intel-generic",@"\bXeon\s+Bronze\b"),
        R(0,"Intel","Xeon Phi","intel-generic",@"\bXeon\s+Phi\b"),R(0,"Intel","Xeon Max","intel-generic",@"\bXeon\s+Max\b"),R(0,"Intel","Xeon 6","intel-generic",@"\bXeon\s+6\b"),
        R(0,"AMD","Turion","amd-generic",@"\bTurion\b"),R(0,"AMD","Opteron","amd-generic",@"\bOpteron\b"),R(0,"AMD","Duron","amd-generic",@"\bDuron\b"),
        R(0,"AMD","K6","amd-generic",@"\bAMD\s+K6(?:-2|-III)?\b"),R(0,"AMD","K5","amd-generic",@"\bAMD\s+K5\b"),
        R(0,"AMD","E-Series","amd-generic",@"\bAMD\s+E[12]?[-\s]\d"),R(0,"AMD","C-Series","amd-generic",@"\bAMD\s+C[-\s]\d"),
        R(0,"AMD","Ryzen Embedded","amd-generic",@"\bRyzen\s+Embedded\b"),R(0,"AMD","Ryzen AI Max","amd-generic",@"\bRyzen\s+AI\s+Max\b"),
        R(0,"Intel","Core m","intel-generic",@"\bCore\s+m[357]?\b"),
        R(0,"Intel","Core Duo","intel-classic",@"\bCore\s+Duo\b"),R(0,"Intel","Core Solo","intel-classic",@"\bCore\s+Solo\b"),R(0,"Intel","Itanium","intel-classic",@"\bItanium\b"),
        R(0,"Intel","Intel Core","intel-generic",@"\bIntel\s+Core\s+[N]\d+\b"),R(0,"Intel","Intel Processor","intel-generic",@"\bIntel\s+N\d{2,4}\b"),
        R(0,"VIA","C3","",@"\bVIA\s+C3\b"),R(0,"VIA","C7","",@"\bVIA\s+C7\b"),R(0,"VIA","Nano","",@"\bVIA\s+Nano\b"),R(0,"VIA","Eden","",@"\bVIA\s+Eden\b"),
        R(0,"Transmeta","Crusoe","",@"\bCrusoe\b"),R(0,"Transmeta","Efficeon","",@"\bEfficeon\b"),
        R(0,"Cyrix","6x86","",@"\bCyrix\s+6x86\b"),R(0,"Cyrix","MediaGX","",@"\bMediaGX\b"),R(0,"Zhaoxin","KaiXian","",@"\bKaiXian\b"),R(0,"Zhaoxin","KaiSheng","",@"\bKaiSheng\b"),
        R(0,"AMD","Geode","amd-generic",@"\bGeode\b"),R(0,"Intel","Intel 486","intel-classic",@"\bIntel\s+(?:i)?486\b"),
        R(1,"NVIDIA","RIVA","",@"\bRIVA\b"),R(1,"NVIDIA","GeForce FX","",@"\bGeForce\s+FX\b"),R(1,"NVIDIA","GeForce Go","",@"\bGeForce\s+Go\b"),
        R(1,"NVIDIA","ION","",@"\b(?:NVIDIA\s+)?ION(?:\s+LE)?\b"),R(1,"NVIDIA","GRID","",@"\bGRID\s+(?:[KMA]\d+[A-Z]?|IceCube)\b"),
        R(1,"AMD","FireGL","",@"\bFireGL\b"),R(1,"AMD","ATI Rage","",@"\b(?:ATI\s+)?(?:3D\s+)?Rage\b"),R(1,"AMD","Mach64","",@"\bMach64\b"),
        R(1,"AMD","Radeon X-series","radeon",@"\bRadeon\s+X\d{2,4}\b"),R(1,"AMD","Radeon legacy","radeon",@"\bRadeon\s+\d{4}\b"),
        R(1,"Intel","GMA","",@"\bGMA\b|\bGraphics\s+Media\s+Accelerator\b"),R(1,"Intel","Intel 740","",@"\bIntel\s+740\b|\bi740\b"),
        R(1,"Matrox","Matrox MGA","",@"\b(?:Matrox\s+)?MGA\b"),R(1,"Matrox","Millennium","",@"\bMillennium\b"),R(1,"Matrox","Mystique","",@"\bMystique\b"),
        R(1,"Matrox","Parhelia","",@"\bParhelia\b"),R(1,"3dfx","Voodoo","",@"\bVoodoo(?:[2345]|\s*[2345])?\b"),
        R(1,"S3","Savage","",@"\bSavage(?:3D|4|2000|IX|MX)?\b"),R(1,"S3","ViRGE","",@"\bViRGE\b"),R(1,"S3","Trio","",@"\bTrio(?:32|64)?\b"),
        R(1,"VIA","Chrome","",@"\b(?:UniChrome|Chrome9|Chrome\s+9|Chrome\s+S\d+)\b"),R(1,"SiS","Mirage","",@"\bMirage\s+(?:Graphics|[123])\b"),
        R(1,"ASPEED","ASPEED Graphics","",@"\bASPEED\s+(?:Graphics|AST\d{4})\b|\bAST\d{4}\s+(?:VGA|Graphics)\b"),
    ];
    static string Canonical(string? value)=>string.IsNullOrWhiteSpace(value)?"":Regex.Replace(value.Replace("(R)","",StringComparison.OrdinalIgnoreCase).Replace("(TM)","",StringComparison.OrdinalIgnoreCase).Replace("®","").Replace("™",""),@"\s+"," ").Trim();
    internal static Identity Resolve(int slot,string? value,uint? pciVendor=null)
    {
        string name=Canonical(value);if(name.Length is 0 or >256||name.Any(char.IsControl)||name.Contains("Microsoft Basic",StringComparison.OrdinalIgnoreCase)||name.Contains("Virtual",StringComparison.OrdinalIgnoreCase))return Unknown;
        if(slot is not (0 or 1))return Unknown;
        if(slot==1&&StudioPciVisualIndex.IsNonGraphicsLabel(name))return Unknown;
        // A PCI descriptor listing different marketed families is not one model.
        if(slot==1&&name.Contains('/')&&Regex.IsMatch(name,@"\bQuadro\s+NVS\b",RegexOptions.IgnoreCase)&&Regex.IsMatch(name,@"\bGeForce\b",RegexOptions.IgnoreCase))return Unknown;
        if(slot==1&&Regex.IsMatch(name,@"\bGTX\b",RegexOptions.IgnoreCase)&&Regex.IsMatch(name,@"\bRTX\b",RegexOptions.IgnoreCase))return Unknown;
        string? expected=pciVendor switch{0x10de=>"NVIDIA",0x1002 or 0x1022=>"AMD",0x8086=>"Intel",0x17cb or 0x5143=>"Qualcomm",0x102b=>"Matrox",0x121a=>"3dfx",0x5333=>"S3",0x1106=>"VIA",0x1039=>"SiS",0x1a03=>"ASPEED",null=>null,_=>"unknown"};
        // Do not confuse integrated Radeon capability mentioned in a CPU name with the CPU family.
        if(slot==0)name=Regex.Replace(name,@"\bXeon\s+CPU\s+","Xeon ",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(slot==0)name=Regex.Replace(name,@"\s+with\s+.*Graphics.*$","",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        // Fixed catalog, normalized input capped at 256 chars. Never infer a family on timeout.
        Rule[] matches;
        try{matches=Rules.Where(r=>r.Slot==slot&&r.Pattern.IsMatch(name)).ToArray();}
        catch(RegexMatchTimeoutException){return Unknown;}
        // Specific nested families win, but unrelated conflicting families stay unknown.
        if(matches.Any(r=>r.Family.StartsWith("Xeon ",StringComparison.Ordinal)))matches=matches.Where(r=>r.Family!="Xeon").ToArray();
        if(matches.Any(r=>r.Family=="Radeon Vega"))matches=matches.Where(r=>r.Family!="Radeon RX").ToArray();
        if(matches.Any(r=>r.Family.StartsWith("Iris ",StringComparison.Ordinal)))matches=matches.Where(r=>r.Family!="Iris").ToArray();
        if(matches.Any(r=>r.Family=="UHD Graphics"))matches=matches.Where(r=>r.Family!="HD Graphics").ToArray();
                // PCI labels may include old product aliases. Only declared nested aliases
        // may collapse; different marketed families retain the ambiguous result.
                if(Regex.IsMatch(name,@"\bQuadro\s+NVS\b",RegexOptions.IgnoreCase))matches=matches.Where(r=>r.Family!="Quadro").ToArray();
        if(Regex.IsMatch(name,@"\bGeForce\s+GTX\s+TITAN\b",RegexOptions.IgnoreCase))matches=matches.Where(r=>r.Family!="GeForce GTX").ToArray();
        if(Regex.IsMatch(name,@"\bGRID\s+K[12]\s+(?:NVS|Tesla)\s+USM\b",RegexOptions.IgnoreCase))matches=matches.Where(r=>r.Family is not ("NVS" or "Tesla")).ToArray();
        if(matches.Any(r=>r.Family=="FirePro"))matches=matches.Where(r=>r.Family!="FireGL").ToArray();
        if(matches.Any(r=>r.Family=="ATI Rage"))matches=matches.Where(r=>r.Family!="Mach64").ToArray();
        if(matches.Any(r=>r.Family is "Millennium" or "Mystique"))matches=matches.Where(r=>r.Family!="Matrox MGA").ToArray();
        matches=matches.DistinctBy(r=>(r.Vendor,r.Family)).ToArray();
        if(matches.Length>1)return Unknown;
        if(matches is [var match]){
            if(expected is not null&&match.Vendor!=expected)return Unknown;
            if((name.StartsWith("AMD ",StringComparison.OrdinalIgnoreCase)&&match.Vendor!="AMD")||(name.StartsWith("Intel ",StringComparison.OrdinalIgnoreCase)&&match.Vendor!="Intel")||(name.StartsWith("NVIDIA ",StringComparison.OrdinalIgnoreCase)&&match.Vendor!="NVIDIA"))return Unknown;
            return new(match.Vendor,match.Family,match.ArtKey);
        }
        bool Has(string expression)=>Regex.IsMatch(name,expression,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        Identity fallback=slot==0?Has(@"^AMD\b")?new("AMD","AMD","amd-generic"):Has(@"^Intel\b")?new("Intel","Intel","intel-generic"):Unknown:
            Has(@"\bRadeon\b")?new("AMD","Radeon","radeon"):Has(@"\bGeForce\s+(?:[234]|\d{3,4})(?:\b|[A-Z])")?new("NVIDIA","GeForce legacy",""):Has(@"\bGeForce\b")?new("NVIDIA","GeForce",""):Has(@"\bArc\b")&&(expected=="Intel"||Has(@"^Intel\b"))?new("Intel","Arc","intel-arc-blue"):Unknown;
        if(expected is not null&&fallback.Vendor!=expected)return Unknown;
        if((name.StartsWith("AMD ",StringComparison.OrdinalIgnoreCase)&&fallback.Vendor!="AMD")||(name.StartsWith("Intel ",StringComparison.OrdinalIgnoreCase)&&fallback.Vendor!="Intel")||(name.StartsWith("NVIDIA ",StringComparison.OrdinalIgnoreCase)&&fallback.Vendor!="NVIDIA"))return Unknown;
        return fallback;
    }
    internal static string? Memory(string? value)=>Canonical(value).ToUpperInvariant() switch {"DDR3"=>"DDR3","DDR4"=>"DDR4","DDR5"=>"DDR5",_=>null};
}


// Indexes the existing GF PCI database; no network call and no heuristic model invention.
// A caller must already know this is a display/compute adapter (e.g. DXGI/PnP).
internal sealed class StudioPciVisualIndex
{
    readonly Dictionary<uint,string> devices = new();
    internal int Count=>devices.Count;
    internal IEnumerable<(uint Vendor,uint Device,string ReportedName)> Entries=>devices.Select(p=>(p.Key>>16,p.Key&0xffff,p.Value));
    internal StudioPciVisualIndex(string path)
    {
        using var file=File.OpenRead(path);using var gz=new GZipStream(file,CompressionMode.Decompress);using var reader=new StreamReader(gz);
        uint? vendor=null;string? line;
        while((line=reader.ReadLine()) is not null)
        {
            if(line.StartsWith("C ",StringComparison.Ordinal))break;
            if(line.Length>=6&&line[0]!='\t'&&line[4]==' '&&line[5]==' '&&uint.TryParse(line.AsSpan(0,4),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out uint v)){vendor=v;continue;}
            if(vendor is not uint vid||line.Length<8||line[0]!='\t'||line[1]=='\t'||line[5]!=' '||line[6]!=' '||!uint.TryParse(line.AsSpan(1,4),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out uint id))continue;
            string name=line[7..].Trim();if(name.Length is 0 or >256||name.Any(char.IsControl))continue;
            uint key=(vid<<16)|id;
            if(devices.TryGetValue(key,out string? previous)&&previous!=name){devices[key]="";continue;}devices.TryAdd(key,name);
        }
    }
    internal string? Lookup(uint vendor,uint device)=>vendor<=0xffff&&device<=0xffff&&devices.TryGetValue((vendor<<16)|device,out var value)&&value.Length>0?value:null;
    internal static bool TryParse(string? input,out uint vendor,out uint device)
    {
        vendor=device=0;
        var m=Regex.Match(input?.Trim()??"",@"^(?:PCI\\VEN_)?([0-9a-f]{4})(?::|&DEV_)([0-9a-f]{4})(?:&[A-Z0-9_&]+)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        return m.Success&&uint.TryParse(m.Groups[1].Value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out vendor)&&uint.TryParse(m.Groups[2].Value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out device)&&vendor is not (0 or 0xffff)&&device is not (0 or 0xffff);
    }
    internal static bool IsNonGraphicsLabel(string name)=>Regex.IsMatch(name,@"\b(?:PCIe\s+(?:[0-9.]+\s+)?switch|(?:HDMI(?:/DP)?|High Definition)\s+Audio|Audio controller|USB(?:\s+[0-9.]+)?\s+Controller|(?:Host|PCI(?:\s+Express)?|LPC)\s+Bridge|Ethernet controller|Memory controller|SATA(?:\s+Controller)?|AHCI controller|SMBus|IDE)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal sealed record Result(string Model,StudioHardwareFamilyCatalog.Identity Identity,bool Conflict,string Source);
    internal Result ResolveGpu(string? reported,uint vendor,uint device)=>ResolveGpuWithLabel(reported,vendor,Lookup(vendor,device));
    internal static Result ResolveGpuWithLabel(string? reported,uint vendor,string? indexed)
    {
        // Preserve an actual exact model returned by the OS. A PCI label may
        // describe multiple marketed boards, so it never replaces a usable model.
        var name=reported?.Trim()??"";
        bool usable=name.Length is >0 and <=256&&!name.Any(char.IsControl)&&!Regex.IsMatch(name,@"^(?:N/D|Lendo\.?|Unknown device|Microsoft Basic Display Adapter|Adaptador de V[ií]deo B[aá]sico da Microsoft|Video Controller|PCI Device|GPU)$",RegexOptions.IgnoreCase);

        if(indexed is not null&&IsNonGraphicsLabel(indexed))
            return new(usable?name:"N/D",StudioHardwareFamilyCatalog.Unknown,true,"PCI corresponde a outro tipo de dispositivo");
        var fromPci=StudioHardwareFamilyCatalog.Resolve(1,indexed,vendor);
        var byName=StudioHardwareFamilyCatalog.Resolve(1,usable?name:null,vendor);
        var uncheckedName=StudioHardwareFamilyCatalog.Resolve(1,usable?name:null);
        if(usable&&uncheckedName!=StudioHardwareFamilyCatalog.Unknown&&byName==StudioHardwareFamilyCatalog.Unknown)
            return new(name,StudioHardwareFamilyCatalog.Unknown,true,"Conflito de fabricante");
        if(usable&&byName!=StudioHardwareFamilyCatalog.Unknown&&fromPci!=StudioHardwareFamilyCatalog.Unknown&&byName.Family!=fromPci.Family)
            return new(name,StudioHardwareFamilyCatalog.Unknown,true,"Conflito entre nome e PCI");
        if(usable)return new(name,byName!=StudioHardwareFamilyCatalog.Unknown?byName:fromPci,false,"Nome informado; PCI conferido");
                bool displayLabel=fromPci!=StudioHardwareFamilyCatalog.Unknown||indexed is not null&&Regex.IsMatch(indexed,@"\b(?:GeForce|Quadro|Tesla|TITAN|NVS|Radeon|FireGL|FirePro|Instinct|Rage|VGA|Graphics|Display|Video|Iris|Arc|GMA|Voodoo|MGA)\b",RegexOptions.IgnoreCase);
        return displayLabel?new(indexed??"N/D",fromPci,false,fromPci==StudioHardwareFamilyCatalog.Unknown?"PCI ambiguo; variantes nao identificadas":"Descricao da base PCI, pode incluir variantes"):new("N/D",StudioHardwareFamilyCatalog.Unknown,false,"PCI sem correspondencia grafica confirmada");
    }
}


internal static class GfHardwareArtCatalog
{
    internal static string? FamilyKey(int index,StudioHardwareFamilyCatalog.Identity identity)
    {
        return (index,identity.Vendor,identity.Family) switch{
            (0,"AMD","Ryzen 3")=>"e07-hardware-ryzen-3",
            (0,"AMD","Ryzen 5")=>"e07-hardware-ryzen-5",
            (0,"AMD","Ryzen 7")=>"e07-hardware-ryzen-7",
            (0,"AMD","Ryzen 9")=>"e07-hardware-ryzen-9",
            (0,"Intel","Atom")=>"e07-hardware-cpu-intel-atom",
            (0,"Intel","Celeron")=>"e07-hardware-cpu-intel-celeron",
            (0,"Intel","Core 3")=>"e07-hardware-cpu-intel-core-3",
            (0,"Intel","Core 5")=>"e07-hardware-cpu-intel-core-5",
            (0,"Intel","Core 7")=>"e07-hardware-cpu-intel-core-7",
            (0,"Intel","Core Ultra 3")=>"e07-hardware-cpu-intel-core-ultra-3",
            (0,"Intel","Core Ultra 5")=>"e07-hardware-cpu-intel-core-ultra-5",
            (0,"Intel","Core Ultra 7")=>"e07-hardware-cpu-intel-core-ultra-7",
            (0,"Intel","Core Ultra 9")=>"e07-hardware-cpu-intel-core-ultra-9",
            (0,"Intel","Core i3")=>"e07-hardware-cpu-intel-core-i3",
            (0,"Intel","Core i5")=>"e07-hardware-cpu-intel-core-i5",
            (0,"Intel","Core i7")=>"e07-hardware-cpu-intel-core-i7",
            (0,"Intel","Core i9")=>"e07-hardware-cpu-intel-core-i9",
            (0,"Intel","Intel Core")=>"e07-hardware-cpu-intel-intel-core",
            (0,"Intel","Pentium")=>"e07-hardware-cpu-intel-pentium",
            (0,"Intel","Xeon")=>"e07-hardware-cpu-intel-xeon",
            (0,"Intel","Xeon Bronze")=>"e07-hardware-cpu-intel-xeon-bronze",
            (0,"Intel","Xeon D")=>"e07-hardware-cpu-intel-xeon-d",
            (0,"Intel","Xeon Gold")=>"e07-hardware-cpu-intel-xeon-gold",
            (0,"Intel","Xeon Max")=>"e07-hardware-cpu-intel-xeon-max",
            (0,"Intel","Xeon Platinum")=>"e07-hardware-cpu-intel-xeon-platinum",
            (0,"Intel","Xeon Silver")=>"e07-hardware-cpu-intel-xeon-silver",
            (0,"Intel","Xeon W")=>"e07-hardware-cpu-intel-xeon-w",
            (1,"AMD","Radeon PRO")=>"e07-hardware-gpu-amd-radeon-pro",
            (1,"AMD","Radeon RX")=>"e07-hardware-gpu-amd-radeon-rx",
            (1,"Intel","Arc A-series")=>"e07-hardware-gpu-intel-arc",
            (1,"Intel","Arc B-series")=>"e07-hardware-gpu-intel-arc",
            (1,"Intel","Arc integrado")=>"e07-hardware-gpu-intel-arc",
            (1,"Intel","HD Graphics")=>"e07-hardware-gpu-intel-hd-graphics",
            (1,"Intel","Iris Xe")=>"e07-hardware-gpu-intel-iris-xe",
            (1,"Intel","UHD Graphics")=>"e07-hardware-gpu-intel-uhd-graphics",
            (1,"NVIDIA","GeForce GTX")=>"e07-hardware-gpu-nvidia-geforce-gtx",
            (1,"NVIDIA","GeForce RTX")=>"e07-hardware-gpu-nvidia-geforce-rtx",
            _=>null};
    }
    internal static string WindowsKey(string? caption)
    {
        var match=Regex.Match(caption?.Trim()??"",@"^(?:Microsoft\s+)?Windows\s+(10|11)\s+(Home|Pro|Enterprise|IoT\s+Enterprise)(?:\s+(?:N|Single Language|China|for Workstations|LTSC|LTSB|Evaluation|Eval))*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(!match.Success)return "e07-hardware-windows-symbol";
        string edition=match.Groups[2].Value.Contains("Enterprise",StringComparison.OrdinalIgnoreCase)?"enterprise":match.Groups[2].Value.ToLowerInvariant();
        return "e07-hardware-windows-"+match.Groups[1].Value+"-"+edition;
    }
}
