using Microsoft.Win32;
using System.Windows;
using System.Windows.Threading;

namespace GerenciadorAplicativos;

internal enum MonitorRegistrationState { Disabled, Enabled, Conflict, Unavailable }
internal sealed record MonitorRegistrationResult(MonitorRegistrationState State,string Message);
internal sealed record StartupEntryObservation(MonitorRegistrationState State,string? PreviousGfCommand=null)
{
    internal bool? Checked=>State switch
    {
        MonitorRegistrationState.Enabled=>true,
        MonitorRegistrationState.Disabled=>false,
        MonitorRegistrationState.Conflict when PreviousGfCommand is not null=>false,
        _=>null
    };
}

internal static class PortableMonitorStartup
{
    internal static string PreferencesPath()
    {
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(!Path.IsPathFullyQualified(local))throw new IOException("Perfil local indisponível.");
        return Path.Combine(local,"GerenciadorFinal.Work2","portable-monitor-wpf.json");
    }

    internal static MonitorRegistrationState Classify(object? value,RegistryValueKind? kind,string expected)=>
        value is null?MonitorRegistrationState.Disabled:
        value is string command&&kind==RegistryValueKind.String&&string.Equals(command,expected,StringComparison.OrdinalIgnoreCase)?
        MonitorRegistrationState.Enabled:MonitorRegistrationState.Conflict;

    // A relocated portable GF is not an arbitrary conflicting Run value.
    // Recognize only a direct quoted local GerenciadorFinal.exe command, with
    // exactly the canonical argument for this particular value. Never execute it.
    internal static bool IsPreviousGfCommand(string command,string argument)
    {
        if(argument is not (StartupTrayRegistration.TrayArgument or StartupTrayRegistration.MonitorArgument)||
            command.Length>260||command.Length<8||command[0]!='"'||!command.EndsWith("\" "+argument,StringComparison.Ordinal))return false;
        int closing=command.Length-argument.Length-2;
        string path=command.Substring(1,closing-1);
        if(path.Length<4||!char.IsAsciiLetter(path[0])||path[1]!=':'||path[2]!='\\'||
            path.AsSpan(2).IndexOfAny(':','/')>=0||path.Any(c=>c<32||c is '"' or '<' or '>' or '|' or '?' or '*'))return false;
        // Parse the canonical Windows drive path even in portable policy tests.
        // Do not normalize relative components or accept device/UNC commands.
        var parts=path[3..].Split('\\');
        return parts.All(p=>p.Length>0&&p!="."&&p!="..")&&
            string.Equals(parts[^1],"GerenciadorFinal.exe",StringComparison.OrdinalIgnoreCase);
    }

    internal static StartupEntryObservation ObserveEntry(RegistryKey? key,string valueName,string argument,string expected)
    {
        if(key is null||!key.GetValueNames().Contains(valueName,StringComparer.OrdinalIgnoreCase))
            return new(MonitorRegistrationState.Disabled);
        object? raw=key.GetValue(valueName,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        if(raw is null)return new(MonitorRegistrationState.Conflict);
        var kind=key.GetValueKind(valueName);
        var state=Classify(raw,kind,expected);
        return new(state,state==MonitorRegistrationState.Conflict&&kind==RegistryValueKind.String&&raw is string command&&IsPreviousGfCommand(command,argument)?command:null);
    }

    internal static MonitorRegistrationResult ReplacePrevious(StartupEntryObservation reviewed,string valueName,string argument,string path,
        Func<StartupEntryObservation> observe)
    {
        if(!((valueName==StartupTrayRegistration.ValueName&&argument==StartupTrayRegistration.TrayArgument)||
            (valueName==StartupTrayRegistration.MonitorValueName&&argument==StartupTrayRegistration.MonitorArgument))||
            reviewed is not {State:MonitorRegistrationState.Conflict,PreviousGfCommand:string previous}||
            !IsPreviousGfCommand(previous,argument)||observe()!=reviewed||
            !string.Equals(path,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase)||
            !V269AdminSessionLauncher.IsEligible(path))
            return new(observe().State,"Entrada anterior não confirmada; nenhuma alteração solicitada.");
        try
        {
            string wanted=argument==StartupTrayRegistration.MonitorArgument?StartupTrayRegistration.MonitorCommand(path):StartupTrayRegistration.Command(path);
            var identity=V269AdminSessionLauncher.Prepare(path);
            if(!V269AdminSessionLauncher.Verify(identity))throw new InvalidOperationException("Executável alterado.");
            using var key=Registry.CurrentUser.OpenSubKey(StartupTrayRegistration.RunPath,true);
            // Revalidate the exact old command and type immediately before the
            // explicit user's opt-in. No deleting entries or changing other names.
            if(key is null||ObserveEntry(key,valueName,argument,wanted)!=reviewed)
                return new(observe().State,"Entrada anterior mudou; nenhuma alteração solicitada.");
            key.SetValue(valueName,wanted,RegistryValueKind.String);
            var after=observe();
            return new(after.State,after.State==MonitorRegistrationState.Enabled?"Inicialização transferida para esta versão do GF.":"Alteração não confirmada; confira o estado.");
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException or ArgumentException)
        {return new(observe().State,"Não foi possível transferir a entrada de inicialização.");}
    }

    // Pure policy: changes only a previously reviewed, exact command, with readback.
    internal static MonitorRegistrationResult ApplyChecked(MonitorRegistrationState reviewed,bool enable,
        Func<MonitorRegistrationState> read,Action<bool> write)
    {
        MonitorRegistrationState wanted=enable?MonitorRegistrationState.Enabled:MonitorRegistrationState.Disabled;
        var observed=read();
        if(reviewed is not (MonitorRegistrationState.Enabled or MonitorRegistrationState.Disabled)||observed!=reviewed)
            return new(observed,"A entrada de inicialização mudou ou não foi confirmada. Nenhuma alteração solicitada.");
        if(observed==wanted)return new(observed,"Entrada já está no estado solicitado.");
        try{write(enable);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException)
        {
            return new(read(),"Não foi possível confirmar a alteração da entrada de inicialização.");
        }
        var after=read();
        return new(after,after!=wanted?"Alteração da entrada não confirmada.":
            enable?"Entrada do Monitor registrada para esta conta. Confira a permissão nos Aplicativos de inicialização do Windows.":
            "Entrada de inicialização deste Monitor removida.");
    }

    static string Expected()=>StartupTrayRegistration.MonitorCommand(Environment.ProcessPath??
        throw new InvalidOperationException("Executável não identificado."));
    static MonitorRegistrationState ReadKey(RegistryKey? key,string expected)
    {
        if(key is null)return MonitorRegistrationState.Disabled;
        if(!key.GetValueNames().Contains(StartupTrayRegistration.MonitorValueName,StringComparer.OrdinalIgnoreCase))
            return MonitorRegistrationState.Disabled;
        object? value=key.GetValue(StartupTrayRegistration.MonitorValueName,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        return value is null?MonitorRegistrationState.Conflict:
            Classify(value,key.GetValueKind(StartupTrayRegistration.MonitorValueName),expected);
    }
    internal static StartupEntryObservation Observe()
    {
        try
        {
            string expected=Expected();
            using var key=Registry.CurrentUser.OpenSubKey(StartupTrayRegistration.RunPath,false);
            return ObserveEntry(key,StartupTrayRegistration.MonitorValueName,StartupTrayRegistration.MonitorArgument,expected);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException or ArgumentException)
        {return new(MonitorRegistrationState.Unavailable);}
    }
    internal static MonitorRegistrationResult ReplacePrevious(StartupEntryObservation reviewed,string path)
    {
        if(!GfTesterProfile.MonitorAllowed)return new(MonitorRegistrationState.Unavailable,GfTesterProfile.RestrictedMessage);
        return ReplacePrevious(reviewed,StartupTrayRegistration.MonitorValueName,StartupTrayRegistration.MonitorArgument,path,Observe);
    }

    internal static MonitorRegistrationState Read()
    {
        try
        {
            var expected=Expected();
            using var key=Registry.CurrentUser.OpenSubKey(StartupTrayRegistration.RunPath,false);
            return ReadKey(key,expected);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException)
        {return MonitorRegistrationState.Unavailable;}
    }
    internal static MonitorRegistrationResult Apply(MonitorRegistrationState reviewed,bool enable)
    {
        if(!GfTesterProfile.MonitorAllowed)return new(MonitorRegistrationState.Unavailable,GfTesterProfile.RestrictedMessage);
        return ApplyChecked(reviewed,enable,Read,desired=>{
            string expected=Expected();
            using var key=desired?Registry.CurrentUser.CreateSubKey(StartupTrayRegistration.RunPath,true):
                Registry.CurrentUser.OpenSubKey(StartupTrayRegistration.RunPath,true);
            if(ReadKey(key,expected)!=reviewed)throw new InvalidOperationException("Identidade da entrada alterada.");
            if(desired)
            {
                if(key is null)throw new IOException("Entrada indisponível.");
                key.SetValue(StartupTrayRegistration.MonitorValueName,expected,RegistryValueKind.String);
            }
            else key?.DeleteValue(StartupTrayRegistration.MonitorValueName,false);
        });
    }
}

// WPF autonomous monitor using the original per-user/session lease and
// sampler arbitration. No main window and no second collector when shell owns it.
internal sealed class PortableMonitorStandalone : IDisposable
{
    readonly Application app;
    readonly DispatcherTimer timer;
    GfMonitorSessionLease? monitorLease;
    PortableMonitorWindow? window;
    LiveHardwareMonitor? collector;
    CancellationTokenSource? activeRead;
    long preferenceStamp;
    HardwareSensorPortfolio? snapshot;
    WddmGpuKey? selected;
    long nextCpu,nextGpu,generation;
    bool first=true,stopping,handoff,windowClosed;
    readonly bool explicitStart;
    bool cpuFault,gpuFault;

    PortableMonitorStandalone(Application application,bool explicitStart)
    {
        app=application;this.explicitStart=explicitStart;
        timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(250)};
        timer.Tick+=Tick;timer.Start();
    }
    internal static void Run(Application app,bool explicitStart)
    {
        if(!GfTesterProfile.MonitorAllowed)return;
        using var autonomous=GfMonitorSessionLease.TryTake(GfMonitorSessionLease.Autonomous);
        if(autonomous is null)return;
        app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        using var standalone=new PortableMonitorStandalone(app,explicitStart);
        app.Run();
    }
    async void Tick(object? sender,EventArgs e)
    {
        if(stopping)
        {
            if(activeRead is null)app.Shutdown();
            return;
        }
        // The independent window is never surrendered when GF opens or closes.
        // A valid preference update (not a transient read failure) controls enable/appearance.
        string preferencesPath=PortableMonitorStartup.PreferencesPath();
        long stamp=File.Exists(preferencesPath)?File.GetLastWriteTimeUtc(preferencesPath).Ticks:0;
        if(window is { } existing&&stamp!=preferenceStamp&&GfResourceMonitorPreferencesStore.TryLoad(preferencesPath,out var changed))
        {
            preferenceStamp=stamp;
            if(!changed.Enabled){stopping=true;activeRead?.Cancel();if(activeRead is null)ReleaseMonitor();return;}
            existing.ApplyFromSettings(changed,persist:false);
        }
        if(window is null)
        {
            monitorLease=GfMonitorSessionLease.TryTake(GfMonitorSessionLease.Monitor);
            if(monitorLease is null)return;
            try
            {
                string path=PortableMonitorStartup.PreferencesPath();
                if((!first||!explicitStart)&&!PortableMonitorWindow.ReadPreferences(path).Enabled)
                {stopping=true;ReleaseMonitor();return;}
                first=false;
                window=new PortableMonitorWindow(path);windowClosed=false;
                window.Closed+=(_,_)=>{
                    windowClosed=true;
                    if(!handoff){stopping=true;activeRead?.Cancel();}
                };
                window.Start();preferenceStamp=File.GetLastWriteTimeUtc(path).Ticks;collector=new LiveHardwareMonitor();
            }
            catch(Exception ex) when(ex is not OutOfMemoryException){stopping=true;ReleaseMonitor();return;}
        }
        long tick=Environment.TickCount64;
        if(activeRead is not null||tick<nextCpu||window?.WantsSamples!=true)return;
        var source=collector!;
        using var request=new CancellationTokenSource();
        activeRead=request;
        var token=request.Token;
        nextCpu=tick+2000;
        try
        {
            var sample=await Task.Run(()=>GfMonitorSessionLease.Capture(source.Capture,token),token);
            token.ThrowIfCancellationRequested();
            snapshot=snapshot is null?GfMonitorSampling.CountersOnly(sample):snapshot with {WindowsCounters=sample};
            cpuFault=false;
            if(tick>=nextGpu)
            {
                nextGpu=tick+8000;
                var baseline=snapshot;
                try
                {
                    snapshot=await StaWorker.Run(()=>GfMonitorSessionLease.Capture(()=>GfMonitorSampling.RefreshGpu(baseline,token),token));
                    gpuFault=false;
                }
                catch(Exception ex) when(!token.IsCancellationRequested&&ex is not OutOfMemoryException)
                {snapshot=GfMonitorSampling.WithoutGpuReadings(baseline,DateTimeOffset.UtcNow);gpuFault=true;}
            }
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested){}
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            cpuFault=true;
            var missing=GfMonitorSampling.UnavailableCounters(DateTimeOffset.UtcNow);
            snapshot=snapshot is null?GfMonitorSampling.CountersOnly(missing):snapshot with {WindowsCounters=missing};
        }
        finally
        {
            activeRead=null;
            if(stopping)ReleaseMonitor();
            else if(window is { } target&&snapshot is { } data&&!token.IsCancellationRequested)
            {
                var now=DateTimeOffset.UtcNow;
                var gpu=GfMonitorSampling.SelectGpu(data,selected,now);
                if(generation==0||gpu!=selected){generation++;selected=gpu;target.ResetSnapshot();}
                var view=GfResourceMonitorAdapter.FromPortfolio(data,gpu,now);
                if(gpu is { } key&&view.GpuTemperature.HasValue&&view.MetricTimes?.GpuTemperature is DateTimeOffset measured)
                {
                    var caps=GfThermalEvidence.FromPortfolio(data,key,generation,now);
                    if(caps is not null&&caps.Matches(key,generation,measured,now))view=view with {GpuThermalEvidence=caps};
                }
                target.SetSourceStatus(cpuFault,gpuFault);target.Receive(view);
            }
        }
    }
    void ReleaseMonitor()
    {
        handoff=true;
        try
        {
            if(!windowClosed&&window is { } w)
            {
                if(!stopping)w.ClosePreservingEnabled();else w.Close();
            }
        }
        finally
        {
            window=null;collector?.Dispose();collector=null;snapshot=null;nextCpu=nextGpu=generation=0;selected=null;
            monitorLease?.Dispose();monitorLease=null;handoff=false;
        }
    }
    public void Dispose()
    {
        timer.Stop();activeRead?.Cancel();ReleaseMonitor();
    }
}
