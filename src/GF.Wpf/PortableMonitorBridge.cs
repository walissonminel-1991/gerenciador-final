namespace GerenciadorAplicativos;

sealed partial class Product
{
    private WddmGpuKey? monitorGpu;
    private HardwareSensorPortfolio? monitorPortfolio;
    private bool gpuReadInFlight,gpuReadFault,gpuReadFinished;
    private long nextGpuAt;
    private Action? syncMonitorSettings;
    private const int GpuIntervalMs=8_000;
    private System.Windows.Threading.DispatcherTimer? monitorLaunchWatcher;
    private bool monitorLaunchPending;
    private long monitorLaunchAt,monitorPrefsStamp;
    private GfResourceMonitorPreferences monitorPreferences=GfResourceMonitorPreferences.Default;
    private MonitorRegistrationState monitorStartupState=MonitorRegistrationState.Unavailable;

    private void ReloadMonitorPreferences()
    {
        string path=PortableMonitorStartup.PreferencesPath();
        long stamp=File.Exists(path)?File.GetLastWriteTimeUtc(path).Ticks:0;
        if(stamp==monitorPrefsStamp&&stamp!=0)return;
        if(GfResourceMonitorPreferencesStore.TryLoad(path,out var p))
        {monitorPreferences=p;monitorPrefsStamp=stamp;}
    }
    private bool StoreMonitorPreferences(GfResourceMonitorPreferences p)
    {
        if(!PortableMonitorWindow.SavePreferences(PortableMonitorStartup.PreferencesPath(),p))return false;
        monitorPreferences=p;monitorPrefsStamp=0;return true;
    }
    private void SetupMonitorLaunchListener()
    {
        if(!GfTesterProfile.MonitorAllowed)return;
        monitorLaunchWatcher=new(System.Windows.Threading.DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(500)};
        monitorLaunchWatcher.Tick+=(_,_)=>{
            if(hardwareStop.IsCancellationRequested)return;
            if(current==7||monitorLaunchPending){ReloadMonitorPreferences();syncMonitorSettings?.Invoke();}
            if(monitorLaunchPending)TryOpenPortableMonitor();
        };
        monitorLaunchWatcher.Start();
    }
    private void TogglePortableMonitor()
    {
        if(!GfTesterProfile.MonitorAllowed||hardwareStop.IsCancellationRequested)return;
        ReloadMonitorPreferences();
        bool enable=!monitorPreferences.Enabled;
        if(!StoreMonitorPreferences(monitorPreferences with {Enabled=enable}))return;
        monitorLaunchPending=enable;
        if(enable)TryOpenPortableMonitor();
        syncMonitorSettings?.Invoke();
    }
    private void TryOpenPortableMonitor()
    {
        if(!GfTesterProfile.MonitorAllowed||hardwareStop.IsCancellationRequested||!monitorPreferences.Enabled){monitorLaunchPending=false;return;}
        if(GfMonitorSessionLease.IsPresent(GfMonitorSessionLease.Autonomous)){monitorLaunchPending=false;return;}
        if(Environment.TickCount64<monitorLaunchAt)return;
        monitorLaunchAt=Environment.TickCount64+5000;
        try
        {
            string exe=Environment.ProcessPath??throw new InvalidOperationException("Executable unavailable");
            if(!V269AdminSessionLauncher.IsEligible(exe))throw new InvalidOperationException("Unrecognized GF executable");
            var start=new System.Diagnostics.ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe)!};
            start.ArgumentList.Add("--monitor-request");
            using var launched=System.Diagnostics.Process.Start(start);
            if(launched is null)throw new InvalidOperationException("Monitor did not launch");
        }
        catch(Exception ex) when(ex is not OutOfMemoryException){Log("monitor-open-error "+ex.GetType().Name);monitorLaunchPending=false;StoreMonitorPreferences(monitorPreferences with {Enabled=false});}
    }

    private void SetupPortableMonitorSettings()
    {
        if(!GfTesterProfile.MonitorAllowed)return;
        const int page=7;
        T? Pick<T>(string id) where T:System.Windows.FrameworkElement =>
            layouts[page].Controls.OfType<T>().FirstOrDefault(c=>c.Name==id);
        var enabled=Pick<System.Windows.Controls.CheckBox>("V269MonitorEnabled");
        var pinned=Pick<System.Windows.Controls.CheckBox>("V269MonitorFixed");
        var overlay=Pick<System.Windows.Controls.CheckBox>("V269MonitorOverlay");
        var start=Pick<System.Windows.Controls.CheckBox>("V269MonitorStartup");
        var opacity=Pick<System.Windows.Controls.Slider>("V269MonitorTransparency");
        var scale=Pick<System.Windows.Controls.Slider>("V269MonitorScale");
        var theme=Pick<System.Windows.Controls.ComboBox>("V269MonitorTheme");
        V269Theme[] themes=[V269Theme.AzulGf,V269Theme.Claro,V269Theme.Dark];
        string[] labels=["Azul GF","Claro","Escuro"];
        string? path;
        try{path=PortableMonitorStartup.PreferencesPath();}
        catch(IOException){path=null;}
        var stored=GfResourceMonitorPreferences.Default;
        bool edited=false;
        ContentRendered+=LoadSaved;
        async void LoadSaved(object? sender,EventArgs args)
        {
            ContentRendered-=LoadSaved;
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            if(hardwareStop.IsCancellationRequested)return;
            var loaded=await Task.Run(()=>(Prefs:path is null?GfResourceMonitorPreferences.Default:PortableMonitorWindow.ReadPreferences(path),
                Startup:PortableMonitorStartup.Read()));
            if(hardwareStop.IsCancellationRequested)return;
            monitorStartupState=loaded.Startup;
            if(!edited)
            {
                stored=monitorPreferences=loaded.Prefs;monitorPrefsStamp=0;
                if(stored.Enabled){monitorLaunchPending=true;TryOpenPortableMonitor();}
            }
            syncMonitorSettings?.Invoke();
        }
        bool syncing=false;
        var debounce=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background)
            {Interval=TimeSpan.FromMilliseconds(220)};
        var pending=new Dictionary<string,Func<GfResourceMonitorPreferences,GfResourceMonitorPreferences>>();
        void Apply(Func<GfResourceMonitorPreferences,GfResourceMonitorPreferences> change)
        {
            edited=true;
            ReloadMonitorPreferences();
            var currentPrefs=monitorPreferences;
            var next=change(currentPrefs).Normalize();
            if(next==currentPrefs)return;
            stored=next;
            bool saved=StoreMonitorPreferences(next);
            if(!saved)State(page,"Preferência do Monitor não foi gravada.");
        }
        void Flush()
        {
            debounce.Stop();
            if(pending.Count==0)return;
            var changes=pending.Values.ToArray();pending.Clear();
            Apply(p=>changes.Aggregate(p,(prefs,next)=>next(prefs)));
        }
        void Queue(string property,Func<GfResourceMonitorPreferences,GfResourceMonitorPreferences> change)
        {
            edited=true;pending[property]=change;
            debounce.Stop();debounce.Start();
        }
        debounce.Tick+=(_,_)=>Flush();
        Closing+=(_,_)=>Flush();
        void Option<T>(T? c,string name,string help) where T:System.Windows.Controls.Control
        {
            if(c is null)return;
            c.IsEnabled=true;c.ToolTip=null;
            System.Windows.Automation.AutomationProperties.SetName(c,name);
            System.Windows.Automation.AutomationProperties.SetHelpText(c,help);
        }
        void BindCheck(System.Windows.Controls.CheckBox? c,string label,Action<bool> changed)
        {
            Option(c,label,label);
            if(c is not null)c.Click+=(_,_)=>{if(!syncing){bool value=c.IsChecked==true;Flush();changed(value);}};
        }
        BindCheck(enabled,"Ativar Monitor GF",value=>{edited=true;if(value!=monitorPreferences.Enabled)TogglePortableMonitor();});
        BindCheck(pinned,"Fixar posição",value=>Apply(p=>p with {Fixed=value}));
        BindCheck(overlay,"Sobreposição do Monitor",value=>Apply(p=>p with {AlwaysOnTop=value}));
        if(start is not null)
        {
            start.IsChecked=null;start.IsThreeState=true;start.IsEnabled=false;
            start.Click+=(_,_)=>{
                if(syncing)return;
                bool desired=start.IsChecked==true;
                var expected=monitorStartupState;
                syncMonitorSettings?.Invoke();
                if(maintaining||reviewing||expected is not (MonitorRegistrationState.Enabled or MonitorRegistrationState.Disabled))return;
                ReviewAction("GFMonitorStartup",desired?"Iniciar Monitor com o Windows":"Desativar inicialização do Monitor",
                    "monitor-current-user-startup",
                    desired?"Iniciar somente o Monitor GF ao entrar no Windows com esta conta? Nenhum serviço ou elevação será criado.":
                    "Remover somente a entrada de inicialização do Monitor GF desta versão?",
                    async run=>{
                        var result=await Task.Run(()=>PortableMonitorStartup.Apply(expected,desired));
                        monitorStartupState=result.State;syncMonitorSettings?.Invoke();
                        return result.Message;
                    });
            };
        }
        if(opacity is not null)
        {
            Option(opacity,"Transparência","De 0% a 60% de transparência.");
            opacity.Minimum=0;opacity.Maximum=60;opacity.TickFrequency=1;opacity.IsSnapToTickEnabled=true;
            opacity.ValueChanged+=(_,e)=>{if(!syncing)Queue("opacity",p=>p with {OpacityPercent=100-(int)e.NewValue});};
        }
        if(scale is not null)
        {
            Option(scale,"Escala do Monitor","De 100% a 150%. Também disponível no menu da janela.");
            scale.Minimum=100;scale.Maximum=150;scale.TickFrequency=10;scale.IsSnapToTickEnabled=true;
            scale.ValueChanged+=(_,e)=>{if(!syncing)Queue("scale",p=>p with {ScalePercent=(int)e.NewValue});};
        }
        if(theme is not null)
        {
            Option(theme,"Tema do Monitor","Não altera o tema do GF.");
            if(theme.ItemsSource is null)theme.Items.Clear();
            theme.ItemsSource=labels;
            theme.SelectionChanged+=(_,_)=>{
                if(!syncing&&theme.SelectedIndex>=0&&theme.SelectedIndex<themes.Length)
                {
                    var value=themes[theme.SelectedIndex];
                    Flush();Apply(p=>p with {MonitorTheme=value});
                }
            };
        }
        syncMonitorSettings=()=>{
            syncing=true;
            try
            {
                stored=monitorPreferences;
                if(enabled is not null)enabled.IsChecked=stored.Enabled;
                if(start is not null)
                {
                    start.IsThreeState=monitorStartupState is MonitorRegistrationState.Conflict or MonitorRegistrationState.Unavailable;
                    start.IsChecked=monitorStartupState switch{MonitorRegistrationState.Enabled=>true,MonitorRegistrationState.Disabled=>false,_=>null};
                    start.IsEnabled=monitorStartupState is MonitorRegistrationState.Enabled or MonitorRegistrationState.Disabled;
                    string help=monitorStartupState switch{
                        MonitorRegistrationState.Conflict=>"Entrada de outra versão ou identidade não reconhecida; nenhuma substituição automática.",
                        MonitorRegistrationState.Unavailable=>"Não foi possível confirmar a entrada de inicialização.",
                        _=>"Preferência do usuário atual; o Windows pode impedir o início."};
                    start.ToolTip=help;System.Windows.Automation.AutomationProperties.SetHelpText(start,help);
                }
                if(pinned is not null)pinned.IsChecked=stored.Fixed;
                if(overlay is not null)overlay.IsChecked=stored.AlwaysOnTop;
                if(opacity is not null)opacity.Value=100-stored.OpacityPercent;
                if(scale is not null)scale.Value=stored.ScalePercent;
                if(theme is not null)theme.SelectedIndex=Array.IndexOf(themes,stored.MonitorTheme);
            }
            finally{syncing=false;}
        };
        syncMonitorSettings();
    }

    private bool WantsPortableMonitor()=>false; // Independent process owns its own sampling; shell reads for its own pages only.

    private void PublishPortableMonitor()
    {
        if (hardwareStop.IsCancellationRequested || LatestHardware is not { } cpu) return;
        var now = DateTimeOffset.UtcNow;
        var snapshot = monitorPortfolio is { } cached
            ? cached with { WindowsCounters = cpu }
            : GfMonitorSampling.CountersOnly(cpu);
        var selected = GfMonitorSampling.SelectGpu(snapshot, monitorGpu, now);
        // Both surfaces use one projection; Monitor receives it through the existing relay.
        var view=GfResourceMonitorAdapter.FromPortfolio(snapshot,selected,now);
        monitorGpu=selected??monitorGpu;
        if(snapshot.DxgiAdapters is {State:HardwareDiscoveryState.Complete} dxgi&&GfResourceMonitorAdapter.IsFresh(dxgi.CapturedAtUtc,now))
        {
            var topology=string.Join(";",dxgi.Adapters.Where(a=>!a.IsSoftware)
                .Select(a=>$"{a.LuidHigh:X8}/{a.LuidLow:X8}/{a.VendorId:X8}/{a.DeviceId:X8}/{a.SubSystemId:X8}").OrderBy(x=>x,StringComparer.Ordinal));
            homeRetention.ObserveGpu(topology,selected is {} k?$"{k.LuidHigh:X8}/{k.LuidLow:X8}/{k.Physical}":null,
                HomeGpuMetadata.IsConfirmedSelectionAmbiguous(snapshot,selected,now),
                HomeGpuMetadata.IsPhysicalCapacityAmbiguous(snapshot,selected,now));
        }
        var noGpu=gpuReadFault?HomeField.Failed:gpuReadFinished?HomeField.Absent:HomeField.Pending;
        void Gpu(int slot,double? value,string unit)
        {
            SetHome("Metric1_"+slot,value is double x&&double.IsFinite(x)?
                HomeField.Value($"{x:0.#}{unit}"):noGpu);
        }
        foreach(var (id,field) in HomeGpuMetadata.Project(snapshot,selected,now,noGpu))
            SetHome(id,field);
        Gpu(5,view.GpuTemperature," °C");
        Gpu(6,view.GpuPercent,"%");
        Gpu(7,view.VramPercent,"%");
        double? rpm=null;
        if(selected is { } key && snapshot.D3dKmtGpuSensors is { } thermal &&
            GfResourceMonitorAdapter.IsFresh(thermal.CapturedAtUtc,now))
        {
            var matches=thermal.Adapters.Where(g=>g.Key==key).Take(2).ToArray();
            if(matches is [{ FanRpm.Availability: MonitorAvailability.Available, FanRpm.Value: double value }])
                rpm=value;
        }
        if(rpm is not null)Gpu(8,rpm," RPM");
        else if(selected is {} selectedGpu&&GfResourceMonitorAdapter.MatchNvml(snapshot,selectedGpu,now) is {FanPercent:{Availability:MonitorAvailability.Available,Value:double percent}}&&percent>=0&&percent<=100)
            SetHome("Metric1_8",new HomeField($"{percent:0.#}%","NVML: percent of maximum fan speed; not RPM."));
        else Gpu(8,null," RPM");
    }

    private async Task RefreshPortfolioGpu(CancellationToken stop)
    {
        // WDDM/COM belongs to the slower STA path, never to the CPU timer or Switch.
        if (exportingDiagnostic||DiagnosticReadInFlight||stop.IsCancellationRequested || gpuReadInFlight || Environment.TickCount64 < nextGpuAt ||
            LatestHardware is not { } cpu) return;
        gpuReadInFlight = true;
        nextGpuAt = Environment.TickCount64 + GpuIntervalMs;
        var baseline = monitorPortfolio is { } cached
            ? cached with { WindowsCounters = cpu }
            : GfMonitorSampling.CountersOnly(cpu);
        try
        {
            var data = await StaWorker.Run(() =>GfMonitorSessionLease.Capture(()=>{
                var refreshed=GfMonitorSampling.RefreshGpu(baseline,stop);
                stop.ThrowIfCancellationRequested();
                if(HomeGpuMetadata.NeedsInventory(baseline,refreshed,DateTimeOffset.UtcNow))
                {
                    try{refreshed=refreshed with {DeviceInventory=NativeHardwareDiscovery.Capture()};}
                    catch(Exception ex) when(ex is not OutOfMemoryException)
                    {
                        refreshed=refreshed with {DeviceInventory=new(DateTimeOffset.UtcNow,
                            HardwareDiscoveryState.Unavailable,[],"Windows SetupAPI",ex.GetType().Name)};
                    }
                }
                stop.ThrowIfCancellationRequested();
                return refreshed;
            },stop));
            if(!stop.IsCancellationRequested)
            {
                monitorPortfolio=data;
                gpuReadFinished=true;
                gpuReadFault=false;
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!stop.IsCancellationRequested)
            {
                gpuReadFinished=true;
                gpuReadFault=true;
                monitorPortfolio = GfMonitorSampling.WithoutGpuReadings(baseline, DateTimeOffset.UtcNow);
                Log("gpu-read-error "+ex.GetType().Name);
            }
        }
        finally { gpuReadInFlight = false; }
        if (!stop.IsCancellationRequested) PublishPortableMonitor();
    }

    private void ClosePortableMonitor()
    {
        // Closing the GF must not close, hide or cancel the autonomous Monitor.
        monitorLaunchWatcher?.Stop();monitorLaunchPending=false;
    }
}
