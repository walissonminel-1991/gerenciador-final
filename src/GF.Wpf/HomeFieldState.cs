namespace GerenciadorAplicativos;

internal enum HomeSource { Unverified, Inventory, NativeCounters, Gpu }
internal readonly record struct HomeField(string Text,string Detail)
{
    internal StudioHardwareFamilyCatalog.Identity? ArtworkIdentity {get;init;}
    internal static readonly IReadOnlyDictionary<string,HomeSource> All = Build();
    static Dictionary<string,HomeSource> Build()
    {
        int[] sizes=[9,9,7,7,7];
        var fields=new Dictionary<string,HomeSource>();
        for(int i=0;i<sizes.Length;i++)
            for(int n=0;n<sizes[i];n++)fields.Add($"Metric{i}_{n}",HomeSource.Unverified);
        void Mark(HomeSource source,string ids)
        {
            foreach(string id in ids.Split(' '))fields["Metric"+id]=source;
        }
        Mark(HomeSource.Inventory,"0_0 0_1 0_2 0_3 0_4 2_1 2_2 2_3 3_0 3_1 3_2 3_3 3_4 4_0 4_1 4_2 4_4 4_5 4_6");
        fields["Model0"]=HomeSource.Inventory;fields["Model1"]=HomeSource.Gpu;
        Mark(HomeSource.NativeCounters,"0_5 0_6 0_7 0_8 2_0 2_5 2_6 3_5 3_6 4_3");
        Mark(HomeSource.Gpu,"1_0 1_1 1_2 1_3 1_4 1_5 1_6 1_7 1_8");
        return fields;
    }
    // Projection only: topology/identity and nominal specifications come from
    // the pinned WinForms platform engine and catalogs, not a second WMI reader.
    internal static Dictionary<string,HomeField> Platform(WindowsPlatformHardwareSnapshot snapshot)
    {
        var fields=new Dictionary<string,HomeField>();
        void Set(string id,string? value)=>fields[id.StartsWith("Model")?id:"Metric"+id]=Value(value);
        var cpu=snapshot.CpuSockets;
        bool cpuComplete=(snapshot.CpuSocketsState==HardwareDiscoveryState.Complete||snapshot.CpuTopologyComplete)&&cpu.Count>0;
        var nominal=cpuComplete&&cpu.Count==1?V269CpuSpecCatalog.Resolve(cpu[0]):null;
        Set("Model0",cpuComplete?Uniform(cpu.Select(c=>c.ReportedName)):null);
        Set("0_0",nominal is not null?nominal.Microarchitecture+" (AMD)":
            cpuComplete?Uniform(cpu.Select(c=>c.ReportedArchitecture)):null);
        Set("0_1",cpuComplete&&cpu.All(c=>c.PhysicalCores is >0&&c.LogicalProcessors>=c.PhysicalCores)
            ?$"{cpu.Sum(c=>(long)c.PhysicalCores!.Value)} / {cpu.Sum(c=>(long)c.LogicalProcessors!.Value)}":null);
        Set("0_2",nominal is not null?$"{nominal.BaseMhz/1000d:0.00} GHz (AMD)":
            cpuComplete&&cpu.Count==1&&snapshot.IntelNominalBaseMhz is int mhz&&mhz>0&&mhz<=20000?$"{mhz/1000d:0.00} GHz (CPUID)":null);
        Set("0_3",nominal is not null?$"Até {nominal.BoostMhz/1000d:0.00} GHz (AMD)":null);
        // CPUID leaf 16H maximum is not proof of turbo boost. Preserve it as
        // diagnostic evidence in the tooltip without relabelling as Turbo.
        if(nominal is null&&cpuComplete&&cpu.Count==1&&snapshot.IntelNominalBaseMhz is >=100 and <=20000&&
           snapshot.IntelReportedMaximumMhz is int maximum&&maximum>=snapshot.IntelNominalBaseMhz&&maximum<=20000)
            fields["Metric0_3"]=new HomeField(Absent.Text,$"CPUID informa máximo de {maximum/1000d:0.00} GHz; não confirma a frequência Turbo.");
        var cache=cpuComplete?Uniform(cpu.Select(c=>c.ReportedL3KiB is uint kib&&kib>0?$"{kib/1024d:0.##} MiB":null)):null;
        Set("0_4",cache is not null?cache+(cpu.Count>1?" por CPU":""):
            nominal?.L3MiB is int l3?$"{l3} MiB (AMD)":null);
        Set("4_6",cpuComplete&&cpu.All(c=>c.FirmwareVirtualizationEnabled.HasValue)
            ?Firmware(cpu.Select(c=>c.FirmwareVirtualizationEnabled!.Value.ToString())):null);
        var capacity=MemoryCapacity(null,snapshot);if(capacity.Text!=Absent.Text)fields["Metric2_0"]=capacity;
        var ram=snapshot.RamModules;
        bool ramComplete=(snapshot.RamModulesState==HardwareDiscoveryState.Complete||snapshot.RamTopologyComplete)&&ram.Count>0;
        Set("2_1",ramComplete?Uniform(ram.Select(r=>r.SmbiosMemoryType switch {
            // SMBIOS DSP0134 3.9, table 77. Reserved/unknown never become a guessed DDR generation.
            3=>"DRAM",4=>"EDRAM",7=>"RAM",15=>"SDRAM",16=>"SGRAM",17=>"RDRAM",
            18=>"DDR",19=>"DDR2",20=>"DDR2 FB-DIMM",24=>"DDR3",25=>"FBD2",26=>"DDR4",
            27=>"LPDDR",28=>"LPDDR2",29=>"LPDDR3",30=>"LPDDR4",32=>"HBM",33=>"HBM2",
            34=>"DDR5",35=>"LPDDR5",36=>"HBM3",37=>"MRDIMM",_=>null})):null);
        Set("2_2",ramComplete?Uniform(ram.Select(r=>r.ConfiguredMhz is
            {Availability:MonitorAvailability.Available,Value:double frequency}&&double.IsFinite(frequency)&&frequency>0
            ?$"{frequency:0.#} MHz":null)):null);
        if(ramComplete&&snapshot.ReportedConfiguredMemoryMtps is >=100 and <=20000)
            fields["Metric2_2"]=new HomeField($"{snapshot.ReportedConfiguredMemoryMtps} MT/s","SMBIOS Type 17: taxa configurada, todos os módulos de memória do sistema concordam; não é a frequência física medida.");
        else if(fields["Metric2_2"] is {Text:var rate}&&rate!=Absent.Text)
            fields["Metric2_2"]=new HomeField(rate,"Windows WMI: velocidade configurada reportada. Não é possível confirmar a taxa de transferência pelo SMBIOS.");
        // Explicit bank labels identify populated channels, never infer from DIMM count.
        string? channelLabel=ramComplete&&snapshot.ReportedPopulatedMemoryChannels is int channels&&channels>0&&channels<=ram.Count?channels+" (SMBIOS)":null;
        if(channelLabel is null&&ramComplete&&ram.All(r=>System.Text.RegularExpressions.Regex.IsMatch(r.BankLabel??"",@"^P[0-9]+ CHANNEL [A-Z0-9]+$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))&&
           ram.Select(r=>r.BankLabel+"/"+r.DeviceLocator).Distinct(StringComparer.OrdinalIgnoreCase).Count()==ram.Count)
            channelLabel=ram.Select(r=>r.BankLabel).Distinct(StringComparer.OrdinalIgnoreCase).Count()+" (SMBIOS)";
        Set("2_3",channelLabel);
        var boards=snapshot.Motherboards;
        var board=(snapshot.MotherboardsState==HardwareDiscoveryState.Complete||snapshot.MotherboardTopologyComplete)&&boards.Count==1
            ?V269BoardSpecCatalog.Resolve(boards[0]):null;
        bool boardComplete=(snapshot.MotherboardsState==HardwareDiscoveryState.Complete||snapshot.MotherboardTopologyComplete)&&boards.Count>0;
        Set("3_0",boardComplete?Uniform(boards.Select(b=>b.Manufacturer)):null);
        Set("3_1",boardComplete?Uniform(boards.Select(b=>b.Product)):null);
        Set("3_2",board is not null?board.Chipset+(board.Source.Contains("msi.com",StringComparison.OrdinalIgnoreCase)?" (MSI)":" (ASUS)"):null);
        Set("3_3",snapshot.ReportedBiosVersion);
        string? designation=cpuComplete?Uniform(cpu.Select(c=>c.ReportedSocketDesignation)):null;
        Set("3_4",board is not null?board.Socket+(board.Source.Contains("msi.com",StringComparison.OrdinalIgnoreCase)?" (MSI)":" (ASUS)"):nominal?.Socket is { } socket?socket+" (CPU, AMD)":
            designation is not null?"Designação: "+designation:null);
        return fields;
    }
    internal static HomeField MemoryCapacity(ulong? usable,WindowsPlatformHardwareSnapshot? snapshot)
    {
        bool complete=snapshot is not null&&(snapshot.RamModulesState==HardwareDiscoveryState.Complete||snapshot.RamTopologyComplete);
        ulong?[] modules=snapshot?.RamModules.Select(r=>r.CapacityBytes.Availability==MonitorAvailability.Available?r.CapacityBytes.Value:null).ToArray()??[];
        return HomeRamCapacity.Project(usable,complete,modules) is { } result?new HomeField(result.Text,result.Detail):Absent;
    }
    internal static HomeField Pending=>new("Lendo…","Primeira leitura ainda não concluída.");
    internal static HomeField Absent=>new("N/D","Sem leitura confiável para este equipamento, ou fonte ainda não integrada.");
    internal static HomeField Failed=>new("Falha","A consulta deste campo falhou; outras fontes continuam disponíveis.");
    internal static HomeField Value(string? s)=>string.IsNullOrWhiteSpace(s)?Absent:new(s,s);
    internal static int? SumPositive(IEnumerable<string> values)
    {
        long sum=0;
        foreach(string s in values)
        {
            if(!int.TryParse(s,out int x)||x<=0)return null;
            sum+=x;
            if(sum>int.MaxValue)return null;
        }
        return sum==0?null:(int)sum;
    }
    internal static string? Uniform(IEnumerable<string?> values)
    {
        var data=values.Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
        return data.Length==1&&!string.IsNullOrWhiteSpace(data[0])?data[0]:null;
    }
    internal static string? Firmware(IEnumerable<string> values)
    {
        var data=new HashSet<bool>();
        foreach(string value in values)
        {
            if(!bool.TryParse(value,out bool parsed))return null;
            data.Add(parsed);
        }
        return data.Count switch {0=>null,2=>"Mista (firmware)",_=>data.Contains(true)?"Ativa (firmware)":"Não ativa (firmware)"};
    }
}
