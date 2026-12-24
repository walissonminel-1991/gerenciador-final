namespace GerenciadorAplicativos;

internal enum HomeSource { Unverified, Inventory, NativeCounters, Gpu }
internal readonly record struct HomeField(string Text,string Detail)
{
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
        bool cpuComplete=snapshot.CpuSocketsState==HardwareDiscoveryState.Complete&&cpu.Count>0;
        var nominal=cpuComplete&&cpu.Count==1?V269CpuSpecCatalog.Resolve(cpu[0]):null;
        Set("Model0",Uniform(cpu.Select(c=>c.ReportedName)));
        Set("0_0",nominal is not null?nominal.Microarchitecture+" (AMD)":Uniform(cpu.Select(c=>c.ReportedArchitecture)));
        Set("0_1",cpuComplete&&cpu.All(c=>c.PhysicalCores is >0&&c.LogicalProcessors>=c.PhysicalCores)
            ?$"{cpu.Sum(c=>(long)c.PhysicalCores!.Value)} / {cpu.Sum(c=>(long)c.LogicalProcessors!.Value)}":null);
        Set("0_2",nominal is not null?$"{nominal.BaseMhz/1000d:0.00} GHz (AMD)":
            cpuComplete&&cpu.Count==1&&snapshot.IntelNominalBaseMhz is int mhz&&mhz>0&&mhz<=20000?$"{mhz/1000d:0.00} GHz (CPUID)":null);
        Set("0_3",nominal is not null?$"Até {nominal.BoostMhz/1000d:0.00} GHz (AMD)":null);
        var cache=Uniform(cpu.Select(c=>c.ReportedL3KiB is uint kib&&kib>0?$"{kib/1024d:0.##} MiB":null));
        Set("0_4",cache is not null?cache+(cpu.Count>1?" por CPU":""):
            nominal?.L3MiB is int l3?$"{l3} MiB (AMD)":null);
        Set("4_6",cpuComplete&&cpu.All(c=>c.FirmwareVirtualizationEnabled.HasValue)
            ?Firmware(cpu.Select(c=>c.FirmwareVirtualizationEnabled!.Value.ToString())):null);
        var ram=snapshot.RamModules;
        bool ramComplete=snapshot.RamModulesState==HardwareDiscoveryState.Complete&&ram.Count>0;
        Set("2_1",ramComplete?Uniform(ram.Select(r=>r.SmbiosMemoryType switch {
            18=>"DDR",19=>"DDR2",20=>"DDR2 FB-DIMM",24=>"DDR3",26=>"DDR4",30=>"LPDDR4",34=>"DDR5",35=>"LPDDR5",_=>null})):null);
        Set("2_2",ramComplete?Uniform(ram.Select(r=>r.ConfiguredMhz is
            {Availability:MonitorAvailability.Available,Value:double frequency}&&double.IsFinite(frequency)&&frequency>0
            ?$"{frequency:0.#} MHz":null)):null);
        // Explicit bank labels identify populated channels, never infer from DIMM count.
        string? channelLabel=ramComplete&&snapshot.ReportedPopulatedMemoryChannels is int channels&&channels>0&&channels<=ram.Count?channels+" (SMBIOS)":null;
        if(channelLabel is null&&ramComplete&&ram.All(r=>System.Text.RegularExpressions.Regex.IsMatch(r.BankLabel??"",@"^P[0-9]+ CHANNEL [A-Z0-9]+$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))&&
           ram.Select(r=>r.BankLabel+"/"+r.DeviceLocator).Distinct(StringComparer.OrdinalIgnoreCase).Count()==ram.Count)
            channelLabel=ram.Select(r=>r.BankLabel).Distinct(StringComparer.OrdinalIgnoreCase).Count()+" (SMBIOS)";
        Set("2_3",channelLabel);
        var boards=snapshot.Motherboards;
        var board=snapshot.MotherboardsState==HardwareDiscoveryState.Complete&&boards.Count==1
            ?V269BoardSpecCatalog.Resolve(boards[0]):null;
        Set("3_0",Uniform(boards.Select(b=>b.Manufacturer)));
        Set("3_1",Uniform(boards.Select(b=>b.Product)));
        Set("3_2",board is not null?board.Chipset+(board.Source.Contains("msi.com",StringComparison.OrdinalIgnoreCase)?" (MSI)":" (ASUS)"):null);
        Set("3_3",snapshot.ReportedBiosVersion);
        string? designation=Uniform(cpu.Select(c=>c.ReportedSocketDesignation));
        Set("3_4",board is not null?board.Socket+(board.Source.Contains("msi.com",StringComparison.OrdinalIgnoreCase)?" (MSI)":" (ASUS)"):nominal?.Socket is { } socket?socket+" (CPU, AMD)":
            designation is not null?"Designação: "+designation:null);
        return fields;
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
