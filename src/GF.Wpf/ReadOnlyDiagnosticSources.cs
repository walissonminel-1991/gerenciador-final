using System.Globalization;using System.Runtime.InteropServices;using Wmi=System.Management;namespace GerenciadorAplicativos;
internal static class DetailedHardware
{
    internal static List<Dictionary<string,string>>? ReadLocalWmi(string query,params string[] columns)
    {
        if(!OperatingSystem.IsWindows())return null;
        var result=new List<Dictionary<string,string>>();
        try
        {
            var service=new Wmi.ManagementScope(@"\\.\root\cimv2");service.Connect();if(!service.IsConnected)return null;
            using var searcher=new Wmi.ManagementObjectSearcher(service,new Wmi.ObjectQuery(query),new Wmi.EnumerationOptions{ReturnImmediately=true,Rewindable=false,BlockSize=16,Timeout=TimeSpan.FromSeconds(12)});
            using var rows=searcher.Get();foreach(Wmi.ManagementObject item in rows)
            using(item)
            {
                var dict=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                foreach(string col in columns)
                try{object? value=item.GetPropertyValue(col);dict[col]=value is null?"":Convert.ToString(value,CultureInfo.CurrentCulture)??"";}
                catch(Exception ex) when(ex is Wmi.ManagementException or COMException or InvalidComObjectException or InvalidCastException){dict[col]="";}
                result.Add(dict);if(result.Count>=16)break;
            }
            return result;
        }
        catch(Exception ex) when(ex is Wmi.ManagementException or COMException or InvalidComObjectException or UnauthorizedAccessException or InvalidCastException){return null;}
    }
}
