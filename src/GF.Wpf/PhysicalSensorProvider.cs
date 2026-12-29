using LibreHardwareMonitor.Hardware;
using System.Security.Principal;
using System.Runtime.InteropServices;
namespace GerenciadorAplicativos;

// Optional, read-only source. No auto-elevation, no driver installation/start,
// no fan controls, no settings writes. A missing source never invents readings.
internal sealed class PhysicalSensorProvider : IDisposable
{
    private readonly object gate=new();
    private readonly bool admin=OperatingSystem.IsWindows()&&new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    private Computer? computer;
    private LiveHardwareSensors cache=LiveHardwareSensors.Unavailable;
    private long nextCapture;
    private int running,disposed;
    [StructLayout(LayoutKind.Sequential)] private struct ServiceStatus { public uint Type,State,Accepted,Win32Exit,ServiceExit,Checkpoint,WaitHint; }
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)] private static extern IntPtr OpenSCManager(string? machine,string? database,uint access);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)] private static extern IntPtr OpenService(IntPtr scm,string name,uint access);
    [DllImport("advapi32.dll",SetLastError=true)] private static extern bool QueryServiceStatus(IntPtr service,out ServiceStatus status);
    [DllImport("advapi32.dll")] private static extern bool CloseServiceHandle(IntPtr service);
    internal static bool PawnIoRunning(){var scm=OpenSCManager(null,null,1);if(scm==0)return false;try{var svc=OpenService(scm,"PawnIO",4);if(svc==0)return false;try{return QueryServiceStatus(svc,out var s)&&s.State==4;}finally{CloseServiceHandle(svc);}}finally{CloseServiceHandle(scm);}}
    private static LiveHardwareSensors Missing(string detail){var m=MonitorReading<double>.Unavailable(detail);return LiveHardwareSensors.Unavailable with {CpuTemperatureC=m,CpuPowerWatts=m,CpuFanRpm=m,BoardTemperatureC=m,ChipsetTemperatureC=m,VrmTemperatureC=m};}
    internal LiveHardwareSensors Cached()
    {
        if(!admin)return Missing("Sensores físicos: sessão sem elevação; nenhuma instalação automática.");
        if(Volatile.Read(ref disposed)!=0)return Missing("Coleta de sensores encerrada.");
        long now=Environment.TickCount64;
        if(now>=Interlocked.Read(ref nextCapture)&&Interlocked.CompareExchange(ref running,1,0)==0)
        {
            Interlocked.Exchange(ref nextCapture,now+4000);
            _=Task.Run(()=>{try{GfMonitorSessionLease.Capture(()=>CaptureSync(false),CancellationToken.None);}catch(Exception ex) when(ex is not OutOfMemoryException){Volatile.Write(ref cache,Missing("Fonte física indisponível: "+ex.GetType().Name));}finally{Volatile.Write(ref running,0);}});
        }
        var data=Volatile.Read(ref cache);
        if(data.PhysicalCapturedAtUtc is DateTimeOffset t&&DateTimeOffset.UtcNow-t>TimeSpan.FromSeconds(10))return Missing("Amostra física expirada.");
        return data;
    }
    // Caller already owns the capture lease; diagnostics must read fresh instead of cached.
    internal LiveHardwareSensors CaptureForDiagnostic(){if(!admin)return Missing("Sensores físicos: sessão sem elevação; nenhuma instalação automática.");try{return CaptureSync(true);}catch(Exception ex) when(ex is not OutOfMemoryException){return Publish(Missing("Fonte física indisponível: "+ex.GetType().Name));}}
    private LiveHardwareSensors CaptureSync(bool force)
    {
        lock(gate)
        {
            if(Volatile.Read(ref disposed)!=0)return Missing("Coleta de sensores encerrada.");
            if(!force&&cache.PhysicalCapturedAtUtc is DateTimeOffset at&&DateTimeOffset.UtcNow-at<TimeSpan.FromSeconds(3))return cache;
            try
            {
                if(!PawnIoRunning()){CloseComputer();Interlocked.Exchange(ref nextCapture,Environment.TickCount64+30000);return Publish(Missing("PawnIO não está em execução; nenhuma instalação ou inicialização automática."));}
                if(computer is null){computer=new Computer{IsCpuEnabled=true,IsMotherboardEnabled=true};computer.Open();foreach(var h in computer.Hardware)Update(h);Thread.Sleep(500);}
                foreach(var h in computer.Hardware)Update(h);
                var rows=new List<RawSensor>();foreach(var h in computer.Hardware)Report(h,rows);
                var p=SensorMapping.Map(rows);var time=DateTimeOffset.UtcNow;
                MonitorReading<double> Value(PhysicalReading? r)=>r is null?MonitorReading<double>.Unavailable("LibreHardwareMonitor/PawnIO: sensor ausente, inválido ou ambíguo"):MonitorReading<double>.Available(r.Value,"LibreHardwareMonitor/PawnIO: "+r.Label+" ["+r.SensorId+"]");
                return Publish(LiveHardwareSensors.Unavailable with {CpuTemperatureC=Value(p.CpuTemperature),CpuPowerWatts=Value(p.CpuPackagePower),CpuFanRpm=Value(p.CpuFan),BoardTemperatureC=Value(p.BoardTemperature),ChipsetTemperatureC=Value(p.Chipset),VrmTemperatureC=Value(p.Vrm),PhysicalCapturedAtUtc=time});
            }
            catch(Exception ex) when(ex is not OutOfMemoryException){CloseComputer();Interlocked.Exchange(ref nextCapture,Environment.TickCount64+30000);return Publish(Missing("Fonte física indisponível: "+ex.GetType().Name));}
        }
    }
    private LiveHardwareSensors Publish(LiveHardwareSensors value){Volatile.Write(ref cache,value);return value;}
    private static void Update(IHardware h){h.Update();foreach(var sub in h.SubHardware)Update(sub);}
    private static void Report(IHardware h,List<RawSensor> rows){foreach(var s in h.Sensors)if(s.SensorType is SensorType.Temperature or SensorType.Power or SensorType.Fan)rows.Add(new(h.Identifier.ToString(),h.HardwareType.ToString(),s.Name,s.Identifier.ToString(),s.SensorType.ToString(),s.Value is float v&&float.IsFinite(v)?v:null));foreach(var sub in h.SubHardware)Report(sub,rows);}
    private void CloseComputer(){var old=computer;computer=null;if(old is not null)try{old.Close();}catch(Exception ex) when(ex is not OutOfMemoryException){}}
    public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;_=Task.Run(()=>{try{GfMonitorSessionLease.Capture(()=>{lock(gate)CloseComputer();return true;},CancellationToken.None);}catch(Exception ex) when(ex is not OutOfMemoryException){}});}
}

