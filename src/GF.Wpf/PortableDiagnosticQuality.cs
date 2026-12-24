using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace GerenciadorAplicativos;

// Pure evidence rules, not inferred values. A report code identifies a single
// voluntary export, never an installation, machine, account or tester.
internal static class PortableDiagnosticQuality
{
    // Never read a full-edition or WinForms checkpoint as tester usage.
    internal static string[] TesterTraceFolders(string local,string temp)
    {
        var folders=new List<string>(2);
        if(Path.IsPathFullyQualified(local))folders.Add(Path.Combine(local,"GerenciadorFinal","Diagnosticos","Testadores"));
        if(Path.IsPathFullyQualified(temp))folders.Add(Path.Combine(temp,"GerenciadorFinal-Testadores-Diagnosticos"));
        return folders.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static string ReportCode()=>Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
    internal static string ReportFileName(DateTime timestamp,string code)
    {
        if(code.Length!=12||code.Any(c=>!(c is >= '0' and <= '9' or >= 'A' and <= 'F')))
            throw new ArgumentException("Código de exportação inválido.",nameof(code));
        return "GF-Diagnostico-"+timestamp.ToString("yyyy-MM-dd_HH-mm-ss",CultureInfo.InvariantCulture)+"-"+code+".txt";
    }
    internal static string ContentSha256(Stream input)=>Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant();
    internal static string ProcessExecutableSha256()=>FileSha256(Environment.ProcessPath);
    internal static string ProductAssemblySha256()=>FileSha256(typeof(PortableDiagnosticQuality).Assembly.Location);
    private static string FileSha256(string? path)
    {
        try
        {
            if(string.IsNullOrWhiteSpace(path))return "N/D";
            using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            return ContentSha256(file);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException)
        {return "N/D";}
    }

    internal const uint DisplayFrequencyField=0x00400000;
    internal static uint? NominalFrequency(bool querySucceeded,uint fields,uint hz)=>
        querySucceeded&&(fields&DisplayFrequencyField)!=0&&hz>1&&hz<=2000?hz:null;
    internal static (int Width,int Height)? Bounds(int left,int top,int right,int bottom)
    {
        long width=(long)right-left,height=(long)bottom-top;
        return width is >0 and <=65536&&height is >0 and <=65536?((int)width,(int)height):null;
    }
    internal static string Metric<T>(T? value) where T:struct=>
        value.HasValue?Convert.ToString(value.Value,CultureInfo.InvariantCulture)??"N/D":"N/D";
    internal static string Status(HardwareDiscoveryState state)=>state switch
    {HardwareDiscoveryState.Complete=>"COMPLETA",HardwareDiscoveryState.Partial=>"PARCIAL",_=>"INDISPONÍVEL"};
    internal static bool CoreConfirmed(HardwareSensorPortfolio? s,bool fresh,bool display)
    {
        if(!fresh||!display||s?.PlatformHardware is not { } p)return false;
        return p.CpuSocketsState==HardwareDiscoveryState.Complete&&p.CpuSockets.Count>0&&
            p.CpuSockets.All(c=>LocalDiagnosticReport.ModelText(c.ReportedName)!="N/D"&&c.PhysicalCores is >0&&c.LogicalProcessors is >0)&&
            p.RamModulesState==HardwareDiscoveryState.Complete&&p.RamModules.Count>0&&
            p.RamModules.All(m=>m.CapacityBytes.Availability==MonitorAvailability.Available&&m.CapacityBytes.Value is >0)&&s.WindowsCounters.Memory is {TotalBytes:>0}&&
            p.MotherboardsState==HardwareDiscoveryState.Complete&&p.Motherboards.Count>0&&
            p.Motherboards.All(b=>LocalDiagnosticReport.ModelText(b.Manufacturer)!="N/D"&&LocalDiagnosticReport.ModelText(b.Product)!="N/D")&&
            s.DxgiAdapters is {State:HardwareDiscoveryState.Complete} dxgi&&dxgi.Adapters.Any(a=>!a.IsSoftware)&&
            dxgi.Adapters.Where(a=>!a.IsSoftware).All(a=>LocalDiagnosticReport.ModelText(a.Name)!="N/D")&&
            s.Storage.State==HardwareDiscoveryState.Complete&&s.Storage.Disks.Count>0&&
            s.Storage.Disks.All(d=>LocalDiagnosticReport.ModelText(d.ReportedModel)!="N/D");
    }
    internal static string Coverage(HardwareSensorPortfolio? s,bool fresh,bool display,string acquisition)
    {
        var output=new StringBuilder();
        output.AppendLine("=== QUALIDADE DA COLETA GF ===");
        output.AppendLine($"Aquisição de hardware: {acquisition}; configuração principal de hardware: {(CoreConfirmed(s,fresh,display)?"CONFIRMADA NAS FONTES LISTADAS":"PARCIAL OU INCONCLUSIVA")}");
        output.AppendLine("A ausência de resposta não significa zero, falha do dispositivo ou inexistência de sensor. Uma fonte completa não garante todos os campos.");
        if(s is null){output.AppendLine("Hardware: indisponível. Nenhuma fotografia utilizável.");return output.ToString();}
        void Source(string name,HardwareDiscoveryState state,DateTimeOffset at)=>
            output.AppendLine($"{name}: {Status(state)} • fotografia UTC {at:O}");
        if(s.PlatformHardware is { } p)
        {
            Source("CPU / WMI",p.CpuSocketsState,p.CapturedAtUtc);
            Source("RAM módulos / SMBIOS",p.RamModulesState,p.CapturedAtUtc);
            Source("Placa-mãe / WMI",p.MotherboardsState,p.CapturedAtUtc);
            Source("CPU lógica / WMI",p.LogicalCpuState,p.CapturedAtUtc);
            foreach(var c in p.CpuSockets)
                output.AppendLine($"CPU: modelo={LocalDiagnosticReport.ModelText(c.ReportedName)}; núcleos={Metric(c.PhysicalCores)}; threads={Metric(c.LogicalProcessors)}");
            output.AppendLine($"RAM canais populados reportados: {Metric(p.ReportedPopulatedMemoryChannels)}; não inferidos por módulos.");
        }
        else output.AppendLine("CPU/RAM/placa-mãe WMI: N/D.");
        Source("PnP / SetupAPI",s.DeviceInventory.State,s.DeviceInventory.CapturedAtUtc);
        Source("Armazenamento",s.Storage.State,s.Storage.CapturedAtUtc);
        Source("Zonas ACPI",s.AcpiPlatform.State,s.AcpiPlatform.CapturedAtUtc);
        if(s.DxgiAdapters is { } dxgi)Source("DXGI",dxgi.State,dxgi.CapturedAtUtc);
        else output.AppendLine("DXGI: N/D.");
        if(s.WindowsGpuCounters is { } wddm)Source("WDDM",wddm.State,wddm.CapturedAtUtc);
        else output.AppendLine("WDDM: N/D.");
        if(s.D3dKmtGpuSensors is { } d3d)Source("D3DKMT",d3d.State,d3d.CapturedAtUtc);
        else output.AppendLine("D3DKMT: N/D.");
        output.AppendLine($"NVML: {(s.NvidiaGpus.ProviderAvailable?"provedor disponível":"provedor indisponível")} • fotografia UTC {s.NvidiaGpus.CapturedAtUtc:O}");
        output.AppendLine($"RAM física bytes: {Metric(s.WindowsCounters.Memory?.TotalBytes)}; contadores Windows UTC {s.WindowsCounters.CapturedAtUtc:O}");
        string tpm=s.TpmDescription switch
        {"Não detectado (TBS)"=>"Não detectado (TBS)","Presente (1.2)"=>"Presente (1.2)","Presente (2.0)"=>"Presente (2.0)",_=>"N/D"};
        output.AppendLine($"TPM: {tpm}");
        return output.ToString();
    }
    internal static string Volumes(PortableDiskInfo[]? volumes)
    {
        var text=new StringBuilder("=== VOLUMES LOCAIS — SOMENTE TAMANHO E ESPAÇO ==="+Environment.NewLine);
        if(volumes is null){text.AppendLine("Consulta indisponível; quantidade N/D.");return text.ToString();}
        text.AppendLine("Volumes fixos elegíveis retornados; a API original pode omitir volumes não acessíveis. Não equivale à quantidade de discos físicos.");
        text.AppendLine($"Volumes observados: {volumes.Length}.");
        int i=0;
        foreach(var v in volumes)
        {
            bool valid=v.TotalSize>0&&v.AvailableFreeSpace>=0&&v.AvailableFreeSpace<=v.TotalSize;
            text.AppendLine($"Volume {++i}: capacidade bytes={(valid?v.TotalSize.ToString(CultureInfo.InvariantCulture):"N/D")}; "+
                $"livres bytes={(valid?v.AvailableFreeSpace.ToString(CultureInfo.InvariantCulture):"N/D")}; estado={(valid?"observado":"inconsistente")}");
        }
        return text.ToString();
    }
}
