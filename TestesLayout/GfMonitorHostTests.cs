using System.Windows.Forms;
using GerenciadorAplicativos;

internal static class GfMonitorHostTests
{
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Host Monitor GF: " + message);
    }

    private static HardwareSensorPortfolio Fixture(DateTimeOffset now, WddmGpuKey key)
    {
        var cpu = new LiveHardwareSample(now, MonitorReading<double>.Available(14, "fixture"),
            MonitorReading<double>.Unavailable("fixture"), new MemoryRamSample(now.UtcDateTime, 1000, 580),
            MonitorReading<TimeSpan>.Unavailable("fixture"), LiveHardwareSensors.Unavailable);
        var inventory = new HardwareDiscoverySnapshot(now, HardwareDiscoveryState.Complete, [], "fixture", null);
        var nvml = new NvidiaGpuSensorSnapshot(now, false, [], "fixture");
        var disk = WindowsStorageSensorProvider.Join([], []);
        var acpi = new AcpiThermalZoneSnapshot(now, HardwareDiscoveryState.Unavailable, [], "fixture");
        var dxgi = new DxgiGpuSnapshot(now, HardwareDiscoveryState.Complete,
            [new DxgiGpuIdentity(key.LuidHigh, key.LuidLow, "fixture", 0x8086, 1, 1, 1000, false)], null);
        var wddm = new WddmGpuSnapshot(now, HardwareDiscoveryState.Complete,
            [new WddmGpuAdapterSample(key, MonitorReading<double>.Available(80, "fixture"),
                MonitorReading<ulong>.Available(750, "fixture"), MonitorReading<ulong>.Unavailable("fixture"))], null);
        var absent = MonitorReading<double>.Unavailable("fixture");
        var thermal = new D3dKmtGpuSnapshot(now, HardwareDiscoveryState.Complete,
            [new D3dKmtGpuReading(key, MonitorReading<double>.Available(70, "fixture"), absent, absent, absent)], null);
        return new(now, cpu, inventory, nvml, disk, acpi, wddm, dxgi, null, thermal);
    }

    private static void VerifyPortfolio(DateTimeOffset now, WddmGpuKey key)
    {
        var portfolio = Fixture(now, key);
        var newer = portfolio with { WindowsCounters = portfolio.WindowsCounters with
            { CapturedAtUtc = now.AddSeconds(8), Memory = new MemoryRamSample(now.AddSeconds(8).UtcDateTime, 1000, 500) } };
        var s = GfResourceMonitorAdapter.FromPortfolio(newer, key, now.AddSeconds(8));
        Require(s.CpuPercent == 14 && s.RamPercent == 50 && s.GpuPercent == 80 &&
            s.VramPercent == 75 && s.GpuTemperature == 70, "portfólio com relógio antigo mantém fontes válidas");
        Require(s.MetricTimes?.GpuTemperature == now && s.MetricTimes?.Cpu == now.AddSeconds(8) &&
            s.MetricTimes?.GpuIdentity == now, "instantes reais por fonte e identidade");
        var retainedIdentity = portfolio with
        {
            WindowsGpuCounters = portfolio.WindowsGpuCounters! with { CapturedAtUtc = now.AddSeconds(8) },
            D3dKmtGpuSensors = portfolio.D3dKmtGpuSensors! with { CapturedAtUtc = now.AddSeconds(8) },
            WindowsCounters = newer.WindowsCounters
        };
        var retained = GfResourceMonitorAdapter.FromPortfolio(retainedIdentity, key, now.AddSeconds(8));
        Require(retained.GpuTemperature == 70 && retained.MetricTimes?.GpuTemperature == now.AddSeconds(8),
            "contadores novos com identidade ainda válida");
        var identityExpired = GfMonitorMetricTimes.FreshAt(retained, now.AddSeconds(11));
        Require(identityExpired.GpuIdentity is null && identityExpired.GpuPercent is null &&
            identityExpired.VramPercent is null && identityExpired.GpuTemperature is null &&
            identityExpired.CpuPercent == 14, "identidade vencida não é renovada por fonte de dados");
        s = GfResourceMonitorAdapter.FromPortfolio(newer, key, now.AddSeconds(11));
        Require(s.CpuPercent == 14 && s.RamPercent == 50 && s.GpuPercent is null && s.GpuTemperature is null,
            "CPU nova não renova identidade e GPU vencidas");
        s = GfResourceMonitorAdapter.FromPortfolio(portfolio with { WindowsGpuCounters = null }, key, now);
        Require(s.GpuPercent is null && s.GpuTemperature == 70, "falha WDDM não apaga sensor D3DKMT independente");
        Require(GfResourceMonitorAdapter.FromPortfolio(portfolio, new WddmGpuKey(9, 9, 0), now).GpuTemperature is null,
            "não cruzar identidade térmica");
    }

    private static void VerifyGpuSelection(DateTimeOffset now, WddmGpuKey first)
    {
        var second = first with { LuidLow = first.LuidLow + 1 };
        var portfolio = Fixture(now, first);
        var firstCounter = portfolio.WindowsGpuCounters!.Adapters.Single();
        var firstSensor = portfolio.D3dKmtGpuSensors!.Adapters.Single();
        var dxgi = portfolio.DxgiAdapters!.Adapters.Single();
        var secondCounter = firstCounter with { Key = second,
            BusiestEnginePercent = MonitorReading<double>.Available(92, "fixture"),
            DedicatedUsedBytes = MonitorReading<ulong>.Available(500, "fixture") };
        var dual = portfolio with
        {
            DxgiAdapters = portfolio.DxgiAdapters with
                { Adapters = [dxgi, dxgi with { LuidLow = second.LuidLow, Name = "GPU dedicada" }] },
            WindowsGpuCounters = portfolio.WindowsGpuCounters with { Adapters = [secondCounter, firstCounter] },
            D3dKmtGpuSensors = portfolio.D3dKmtGpuSensors with { Adapters = [firstSensor, firstSensor with
                { Key = second, TemperatureC = MonitorReading<double>.Available(61, "fixture") }] }
        };
        Require(GfMonitorSampling.SelectGpu(dual, first, now) == second, "GPU ativa selecionada em topologia híbrida");
        var projection = GfResourceMonitorAdapter.FromPortfolio(dual, second, now);
        Require(projection.GpuPercent == 92 && projection.VramPercent == 50 &&
            projection.GpuTemperature == 61 && projection.GpuDisplayName == "GPU dedicada",
            "uso, VRAM, temperatura e nome pertencem à mesma GPU");
        var tied = dual with { WindowsGpuCounters = dual.WindowsGpuCounters with { Adapters = [firstCounter,
            secondCounter with { BusiestEnginePercent = firstCounter.BusiestEnginePercent }] } };
        Require(GfMonitorSampling.SelectGpu(tied, second, now) == second, "empate conserva a GPU observada");
        var ambiguous = dual with { WindowsGpuCounters = dual.WindowsGpuCounters with { Adapters =
            [secondCounter, firstCounter, secondCounter with { Key = second with { Physical = 1 } }] } };
        Require(GfMonitorSampling.SelectGpu(ambiguous, second, now) == first, "LUID com índices ambíguos não cruza sensores");
        var thermalOnly = ambiguous with { WindowsGpuCounters = ambiguous.WindowsGpuCounters with
            { CapturedAtUtc = now.AddSeconds(-11) } };
        Require(GfMonitorSampling.SelectGpu(thermalOnly, second, now) == second,
            "fonte WDDM expirada não invalida sensor térmico atual");
        Require(GfMonitorSampling.SelectGpu(dual, second, now.AddSeconds(11)) is null,
            "contadores e adaptadores expirados não selecionam GPU");
        var genericZone = dual with { AcpiPlatform = new(now, HardwareDiscoveryState.Complete,
            [new AcpiThermalZone("TZ00", MonitorReading<double>.Available(66, "fixture"))], null) };
        Require(GfResourceMonitorAdapter.FromPortfolio(genericZone, second, now).CpuTemperature is null,
            "zona térmica ACPI genérica não preenche a temperatura da CPU");
    }

    private static void VerifyNativeThermalEvidence(DateTimeOffset now,WddmGpuKey key)
    {
        var other=key with { LuidLow=key.LuidLow+1 };
        var snapshot=Fixture(now,key);
        var sensor=snapshot.D3dKmtGpuSensors!.Adapters.Single() with
        { TemperatureWarningTenthsC=700,TemperatureMaxTenthsC=800 };
        snapshot=snapshot with { D3dKmtGpuSensors=snapshot.D3dKmtGpuSensors with { Adapters=[sensor] } };
        var caps=GfThermalEvidence.FromPortfolio(snapshot,key,1,now);
        Require(caps is not null && caps.WarningC==70 && caps.MaximumC==80 &&
            caps.ObservedAtUtc==now && caps.Matches(key,1,now,now), "par nativo, identidade, geração e tempo");
        Require(GfThermalEvidence.FromPortfolio(snapshot,other,2,now) is null &&
            GfThermalEvidence.FromPortfolio(snapshot,key,1,now.AddSeconds(11)) is null &&
            GfThermalEvidence.FromPortfolio(snapshot with { D3dKmtGpuSensors=null },key,1,now) is null,
            "sem cruzar GPU ou renovar evidência vencida");
        Require(GfThermalEvidence.FromPortfolio(snapshot with { D3dKmtGpuSensors=snapshot.D3dKmtGpuSensors with
            { Adapters=[sensor,sensor] } },key,1,now) is null,"duplicidade física rejeitada");
    }

    // Percurso completo do host: produtor existente -> portfólio -> relay ->
    // janela nativa -> preferências. Somente fixtures; sem leitura de hardware.
    private static void VerifyWindowLifecycle(string path, WddmGpuKey key)
    {
        GfResourceMonitorForm Window() => Application.OpenForms.OfType<GfResourceMonitorForm>().Single();
        Label Metric(int index) => (Label)Window().Controls.Find("MonitorCompactMetric" + index, true).Single();
        var ink = GfMeterScale.InkColors(V269Theme.AzulGf);
        var now = DateTimeOffset.UtcNow;
        var enabled = GfResourceMonitorPreferences.Default with { Enabled = true, OpacityPercent = 75 };
        using (var host = new GfMonitorHost(path, () => true))
        {
            var generation = host.BeginGeneration(key);
            HardwareSensorPortfolio ThermalFixture(DateTimeOffset at, uint temperature)
            {
                var fixture=Fixture(at,key);
                var native=D3dKmtGpuSensorProvider.Join([new D3dKmtAdapterRaw(key,1_000_000_000,1000,500,
                    temperature,2000,800,true,true,TemperatureWarningTenthsC:700)]);
                return fixture with { D3dKmtGpuSensors=native with { CapturedAtUtc=at } };
            }
            Require(host.Publish(generation, ThermalFixture(now,700), now), "publicar evidência nativa antes da janela");
            Require(host.Apply(enabled, now), "abrir monitor pelo host");
            Application.DoEvents();
            Require(Metric(0).Text == "CPU 14%" && Metric(1).Text == "GPU 80%" &&
                Metric(2).Text == "RAM 42%" && Metric(5).Text == "GPU 70°C",
                "replay apresenta dados de todas as fontes disponíveis");
            Require(Metric(5).ForeColor == ink.Yellow,
                "evidência do produtor chega ao aviso térmico da janela compacta");
            var newer = now.AddSeconds(1);
            var p = ThermalFixture(newer,850);
            p = p with { WindowsCounters = p.WindowsCounters with
                { CpuUsagePercent = MonitorReading<double>.Available(25, "fixture") } };
            Require(host.Publish(generation,p,newer) &&
                Metric(0).Text == "CPU 25%" && Metric(5).Text=="GPU 85°C" &&
                Metric(5).ForeColor == ink.Red,
                "temperatura acima do máximo chega ao texto da janela compacta sem atraso");
            Window().Close();
            Require(!host.WantsCollection(false, true) && !host.Preferences().Enabled &&
                !GfResourceMonitorPreferencesStore.Load(path).Enabled, "fechar manualmente desabilita e persiste");
            Require(host.Apply(enabled, newer), "reabertura explícita");
            Require(Application.OpenForms.OfType<GfResourceMonitorForm>().Count() == 1,
                "não criar janelas duplicadas");
            // Descarte pelo shell deve preservar habilitação para restauração.
        }
        Require(!Application.OpenForms.OfType<GfResourceMonitorForm>().Any() &&
            GfResourceMonitorPreferencesStore.Load(path).Enabled, "encerramento libera janela e conserva opção");
        using (var restored = new GfMonitorHost(path, () => true))
        {
            Require(!Application.OpenForms.OfType<GfResourceMonitorForm>().Any() &&
                !restored.WantsCollection(false, true), "construtor não abre ou coleta implicitamente");
            restored.Restore(DateTimeOffset.UtcNow);
            Require(Window().Visible && restored.WantsCollection(false, true), "restauração explícita do shell");
            Require(restored.Apply(enabled with { Enabled = false }, DateTimeOffset.UtcNow),
                "limpar fixture de preferência");
        }
        Require(!Application.OpenForms.OfType<GfResourceMonitorForm>().Any(), "nenhuma janela residual");
    }

    private static void VerifyDirectWindowDisposal(string path)
    {
        var now = DateTimeOffset.UtcNow;
        var enabled = GfResourceMonitorPreferences.Default with { Enabled = true };
        using var host = new GfMonitorHost(path, () => true, (_,_,_) => true);
        Require(host.Apply(enabled, now), "REC-MON-DIRECT: abrir janela sintética");
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var field = typeof(GfMonitorHost).GetField("_window", flags)!;
        var timer = (System.Windows.Forms.Timer)typeof(GfMonitorHost).GetField("_visibilityTimer", flags)!.GetValue(host)!;
        var window = (GfResourceMonitorForm)field.GetValue(host)!;
        Require(timer.Enabled, "REC-MON-DIRECT: timer ativo antes do descarte");
        window.Dispose();
        Require(field.GetValue(host) is null && !timer.Enabled && !host.WantsCollection(false,true) &&
            host.Preferences().Enabled && host.NativePresentationAvailable() is null,
            "REC-MON-DIRECT: liberar janela/timer sem simular fechamento do usuário");
        Require(host.Apply(enabled, now) && field.GetValue(host) is GfResourceMonitorForm next &&
            !ReferenceEquals(window,next) && !next.IsDisposed && timer.Enabled,
            "REC-MON-DIRECT: reabertura com nova janela e assinatura");
        Require(host.Apply(enabled with { Enabled = false },now) && !timer.Enabled,
            "REC-MON-DIRECT: desativação normal continua liberando timer");
        Console.WriteLine("PASS REC-MON-DIRECT: descarte e reabertura sintéticos.");
    }

    private static IEnumerable<Control> Descendants(Control root)
    {
        yield return root;
        foreach(Control child in root.Controls)
            foreach(Control nested in Descendants(child))yield return nested;
    }

    private static void VerifyPresentation(string path)
    {
        bool desktop = false;
        using var host = new GfMonitorHost(path, () => desktop);
        var now = DateTimeOffset.UtcNow;
        var p = GfResourceMonitorPreferences.Default with { Enabled=true };
        Require(host.Apply(p,now) && host.NativePresentationAvailable()==true &&
            !host.WantsCollection(false,true),"desktop oculto não coleta");
        desktop=true; host.RefreshVisibility(); Application.DoEvents();
        var window=Application.OpenForms.OfType<GfResourceMonitorForm>().Single();
        Require(window.Visible && !window.TopMost && host.WantsCollection(false,true),"desktop confirmado mostra monitor");
        int style=GfMonitorNativePresentation.Styles(window.Handle);
        int mask=GfMonitorNativePresentation.Layered|GfMonitorNativePresentation.Transparent|GfMonitorNativePresentation.NoActivate;
        Require((style&mask)==mask,"fixação nativa a 100% de opacidade");
        var expand=window.Controls.OfType<Control>().SelectMany(Descendants)
            .OfType<Button>().Single(x=>x.AccessibleName=="Expandir monitor");
        expand.PerformClick();
        Require(!window.Expanded,"clique atrasado não expande monitor fixado");
        desktop=false; host.RefreshVisibility();
        Require(!window.Visible && !host.WantsCollection(false,true) && host.WantsCollection(true,true),
            "oculto sem bloquear demanda de Início");
        Require(host.Apply(host.Preferences() with { AlwaysOnTop=true },now) && window.Visible && window.TopMost,
            "sobreposição explícita sem outra janela");
        Require(host.Apply(host.Preferences() with { Fixed=false, MonitorTheme=V269Theme.Claro, OpacityPercent=75 },now),
            "desbloquear sem mudar sobreposição");
        Require((GfMonitorNativePresentation.Styles(window.Handle)&GfMonitorNativePresentation.Transparent)==0,
            "desbloqueio remove transparência nativa sem afetar fixação");
        Require(window.TopMost,"tema/fixação mantém sobreposição explícita");
        Require(window.BackColor==V269VisualTokens.ForTheme(V269Theme.Claro).Card,
            "tema próprio preenche o cartão; o destaque permanece no contorno interno");
        expand.PerformClick();
        Require(window.Expanded,"desfixar devolve interação");
        window.SetExpanded(false);
        host.Configure(V269Theme.Dark,false);
        Require(window.BackColor==V269VisualTokens.ForTheme(V269Theme.Claro).Card,
            "tema global não substitui cartão do monitor; destaque segue no contorno interno");
        Require(host.Apply(host.Preferences() with { ScalePercent=125 },now) &&
            host.PlacementAvailable()==true && host.EffectiveScalePercent()==window.EffectiveScalePercent &&
            window.ClientSize.Width==Math.Max(1,(int)Math.Round(552*window.DeviceDpi*window.EffectiveScalePercent/9600d)),
            "escala própria aplicada pelo host");
        Require(host.Apply(host.Preferences() with { AlwaysOnTop=false, Fixed=true },now) && !window.Visible,
            "voltar ao desktop sem sobrepor");
        Require(host.Apply(host.Preferences() with { Enabled=false, MonitorTheme=V269Theme.Dark, ScalePercent=125 },now),
            "desabilitar com preferências novas");
        var stored=GfResourceMonitorPreferencesStore.Load(path);
        Require(!stored.Enabled && stored.MonitorTheme==V269Theme.Dark && stored.ScalePercent==125,
            "fechamento não sobrescreve edição");
        Require(!GfMonitorNativePresentation.ShouldShow(true,true,true,false),
            "falha nativa nunca autoriza exibição");
    }

    private static void VerifyAuditCorrections(string path)
    {
        // A01: janelas em outra tela ou fora da região não bloqueiam o widget.
        var area=new System.Drawing.Rectangle(-1400,40,552,186);
        var other=new System.Drawing.Rectangle(0,0,1920,1080);
        var crossing=new System.Drawing.Rectangle(-1600,0,400,300);
        bool Blocks(System.Drawing.Rectangle b,bool visible=true,bool minimized=false,bool cloaked=false,bool shell=false,bool self=false) =>
            GfMonitorNativePresentation.BlocksDesktopArea(area,b,visible,minimized,cloaked,shell,self);
        Require(!Blocks(other) && Blocks(crossing) &&
            !Blocks(crossing,minimized:true) && !Blocks(crossing,cloaked:true) &&
            !Blocks(crossing,visible:false) && !Blocks(crossing,shell:true) && !Blocks(crossing,self:true),
            "desktop por região: segunda tela e oclusão real da região");
        var p=GfResourceMonitorPreferences.Default with { Enabled=true,AlwaysOnTop=true };
        bool nativeOk=false, saveOk=false;
        int attempts=0, saveEvents=0, nativeEvents=0;
        using var host=new GfMonitorHost(path,()=>true,
            (hwnd,locked,opacity)=>{attempts++;return nativeOk && GfMonitorNativePresentation.Apply(hwnd,locked,opacity);},
            (file,prefs)=>saveOk && GfResourceMonitorPreferencesStore.TrySave(file,prefs));
        host.PersistenceStateChanged+=(_,_)=>saveEvents++;
        host.NativePresentationStateChanged+=(_,_)=>nativeEvents++;
        Require(!host.Apply(p,DateTimeOffset.UtcNow) && host.LastSaveSucceeded()==false &&
            host.NativePresentationAvailable()==false && !host.WantsCollection(false,true),
            "falha nativa oculta, falha de gravação observável");
        Require(saveEvents==1 && nativeEvents>=1,"estados de falha notificados");
        int count=attempts;
        host.RefreshVisibility(long.MinValue);
        Require(attempts==count,"não repetir tentativa antes do prazo");
        nativeOk=true; saveOk=true;
        host.RefreshVisibility(Environment.TickCount64+3000);
        Require(host.NativePresentationAvailable()==true && host.WantsCollection(false,true),
            "recuperação nativa sem reabrir ou mudar preferências");
        Require(host.Save() && host.LastSaveSucceeded()==true && saveEvents==2,
            "recuperação da gravação notificada");
        var window=Application.OpenForms.OfType<GfResourceMonitorForm>().Single();
        saveOk=false; window.SetExpanded(true);
        Require(host.LastSaveSucceeded()==false && saveEvents==3,
            "falha de gravação ao expandir notificada");
        saveOk=true; Require(host.Save(),"regravação explícita");
        var captured=p with { Expanded=true, X=15,Y=20 };
        foreach(var reason in new[]{CloseReason.WindowsShutDown,CloseReason.ApplicationExitCall,CloseReason.FormOwnerClosing})
            Require(GfMonitorHost.PreferencesAfterClose(p,captured,false,reason)==captured,
                "encerramento externo preserva habilitação e posição");
        Require(!GfMonitorHost.PreferencesAfterClose(p,captured,false,CloseReason.UserClosing).Enabled,
            "fechamento manual desabilita");
        var edited=p with { Enabled=false,ScalePercent=125 };
        Require(GfMonitorHost.PreferencesAfterClose(edited,captured,true,CloseReason.UserClosing)==(edited with { X=15,Y=20 }),
            "fechamento comandado conserva edição");
        saveOk=false;
        window.Close();
        Require(!host.Preferences().Enabled && host.LastSaveSucceeded()==false &&
            !host.WantsCollection(false,true),"falha ao fechar não se perde nem conserva janela");
        saveOk=true;
        Require(host.Save() && !GfResourceMonitorPreferencesStore.Load(path).Enabled,
            "repetir gravação após fechamento manual");
        Console.WriteLine("OK Monitor GF: área de desktop, estados de gravação, recuperação nativa e encerramento.");
    }

    private static void VerifyHostPlacement(string path)
    {
        var area=new System.Drawing.Rectangle(0,0,1,1);
        int queries=0, notices=0;
        using var host=new GfMonitorHost(path,()=>{queries++;return true;},workArea:_=>area);
        host.PlacementStateChanged+=(_,_)=>notices++;
        var p=GfResourceMonitorPreferences.Default with { Enabled=true,AlwaysOnTop=true,ScalePercent=150 };
        Require(host.Apply(p,DateTimeOffset.UtcNow) && host.PlacementAvailable()==false &&
            host.EffectiveScalePercent() is null && !host.WantsCollection(false,true),
            "sem espaço mínimo: overlay oculto e sem demanda própria");
        area=new System.Drawing.Rectangle(0,0,10000,10000);
        host.RefreshVisibility();
        Require(host.PlacementAvailable()==true && host.EffectiveScalePercent()==150 &&
            host.WantsCollection(false,true) && host.Preferences().ScalePercent==150 && queries==0,
            "retorno da área útil recupera apresentação, sem sonda de desktop no overlay");
        area=new System.Drawing.Rectangle(0,0,1,1);
        host.RefreshVisibility();
        Require(host.PlacementAvailable()==false && !host.WantsCollection(false,true) &&
            host.WantsCollection(true,true) && notices>=3,"mudança de área oculta sem bloquear Início");
        Require(host.Apply(host.Preferences() with { Enabled=false },DateTimeOffset.UtcNow),"limpar fixture");
    }

    private static void VerifyStandaloneDisposal()
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        // Sem message pump antes do descarte: nenhum tick nativo/coleta.
        using var context = (GfMonitorStandalone)Activator.CreateInstance(typeof(GfMonitorStandalone), nonPublic:true)!;
        var active = typeof(GfMonitorStandalone).GetField("_activeRead",flags)!;
        var timer = (System.Windows.Forms.Timer)typeof(GfMonitorStandalone).GetField("_timer",flags)!.GetValue(context)!;
        using var pending = new CancellationTokenSource();
        int cancellations=0;
        using var registration=pending.Token.Register(()=>cancellations++);
        active.SetValue(context,pending);
        Require(timer.Enabled && !pending.IsCancellationRequested,"REC-MON-STOP: fixture ativa");
        context.Dispose();
        Require(!timer.Enabled && pending.IsCancellationRequested && cancellations==1,
            "REC-MON-STOP: cancelar leitura e parar timer");
        context.Dispose();
        typeof(GfMonitorStandalone).GetMethod("OnTick",flags)!.Invoke(context,[null,EventArgs.Empty]);
        Require(cancellations==1 && typeof(GfMonitorStandalone).GetField("_host",flags)!.GetValue(context) is null,
            "REC-MON-STOP: tick tardio não reabre nem repete cancelamento");
        active.SetValue(context,null);
        Console.WriteLine("PASS REC-MON-STOP: cancelamento cooperativo e descarte sintéticos.");
    }

    private static void VerifyCompactLabelPaint()
    {
        using var label=new GfMonitorCompactLabel{Text="GPU 70°C",ForeColor=System.Drawing.Color.White};
        label.SetCaptionColor(System.Drawing.Color.White);
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var parts=typeof(GfMonitorCompactLabel).GetMethod("Parts",flags)!;
        var first=((string Caption,string Value))parts.Invoke(label,["GPU 70°C"])!;
        var repeat=((string Caption,string Value))parts.Invoke(label,["GPU 70°C"])!;
        Require(ReferenceEquals(first.Caption,repeat.Caption)&&ReferenceEquals(first.Value,repeat.Value),
            "REC-COMPACT-TEXT: reutiliza partes da mesma legenda");
        var other=((string Caption,string Value))parts.Invoke(label,["CPU 12%"])!;
        Require(other.Caption=="CPU"&&other.Value=="12%","REC-COMPACT-TEXT: novo valor não usa legenda antiga");
        var lone=((string Caption,string Value))parts.Invoke(label,["—"])!;
        Require(lone.Caption==""&&lone.Value=="—","REC-COMPACT-TEXT: valor sem legenda preservado");
        foreach(int width in new[]{120,48})
        {
            label.Size=new System.Drawing.Size(width,52);
            using var bitmap=new System.Drawing.Bitmap(180,100);
            using var graphics=System.Drawing.Graphics.FromImage(bitmap);
            graphics.Clear(System.Drawing.Color.Magenta);
            graphics.TranslateTransform(20,12);
            var dirty=new System.Drawing.Rectangle(0,0,width,52);
            graphics.SetClip(dirty);
            using var args=new PaintEventArgs(graphics,dirty);
            typeof(GfMonitorCompactLabel).GetMethod("OnPaint",flags)!.Invoke(label,[args]);
            var bounds=new System.Drawing.Rectangle(20,12,width,52);
            int drawn=0;
            for(int y=0;y<bitmap.Height;y++)for(int x=0;x<bitmap.Width;x++)
                if(bitmap.GetPixel(x,y).ToArgb()!=System.Drawing.Color.Magenta.ToArgb())
                {
                    Require(bounds.Contains(x,y),"REC-COMPACT-TEXT: recorte/translação preservados");
                    drawn++;
                }
            Require(drawn>0,"REC-COMPACT-TEXT: texto continua visível");
        }
        Console.WriteLine("PASS REC-COMPACT-TEXT: partes, atualização e pintura sintética.");
    }

    internal static void Run()
    {
        VerifyStandaloneDisposal();
        VerifyCompactLabelPaint();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var key = new WddmGpuKey(1, 2, 0);
        var old = now.AddSeconds(-11);
        var sample = new GfResourceMonitorSnapshot(now, 14, 90, 42, 80, 48, 75,
            GpuIdentity: key.ToString(), MetricTimes: new(now, old, now, old, now, old));
        var fresh = GfMonitorMetricTimes.FreshAt(sample, now);
        Require(fresh.CpuPercent == 14 && fresh.RamPercent == 42 && fresh.CpuTemperature == 48 &&
            fresh.GpuPercent is null && fresh.VramPercent is null && fresh.GpuTemperature is null,
            "entrega nova não renova GPU antiga");
        // Benchmark estrutural determinístico: sem relógio de desempenho
        // dependente do runner, não clonar em nenhuma passagem ociosa.
        var stable = fresh;
        for (int i = 0; i < 10_000; i++)
            if (!ReferenceEquals(stable, GfMonitorMetricTimes.FreshAt(stable, now)))
                throw new InvalidOperationException("Monitor GF: alocação de snapshot ocioso");
        Require(GfMonitorMetricTimes.FreshAt(sample with { MetricTimes = sample.MetricTimes! with { Cpu = null } }, now).CpuPercent is null,
            "timestamp ausente não herda entrega");
        var caps = GfThermalEvidence.FromD3dKmt(key, 1, key, 1, true, 700, 800, now.AddSeconds(-4));
        var thermal = sample with { Generation = 1, GpuTemperature = 70, GpuThermalEvidence = caps,
            MetricTimes = sample.MetricTimes! with { GpuTemperature = now.AddSeconds(-5) } };
        Require(new GfThermalPresentation().Evidence(thermal, now) is null, "capacidade posterior ao sensor não é comprovada");
        using (var relay = new GfMonitorSnapshotRelay())
        {
            relay.BeginGeneration(1);
            var cached = sample with { MetricTimes = new(now, now.AddSeconds(-9), now, now.AddSeconds(-9), now, now.AddSeconds(-9)) };
            Require(relay.Publish(1, cached, now), "publicação parcial");
            using var binding = relay.Attach(s => Require(s.CpuPercent == 14 && s.GpuTemperature is null && s.GpuPercent is null,
                "replay expira fontes independentemente"), now.AddSeconds(2), () => throw new Exception("replay global ainda fresco"));
        }
        VerifyPortfolio(now, key);
        VerifyGpuSelection(now, key);
        VerifyNativeThermalEvidence(now,key);
        var folder = Path.Combine(Path.GetTempPath(), "gf-monitor-host-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "monitor.json");
        try
        {
            using (var host = new GfMonitorHost(path, () => true))
            {
                Require(!host.WantsCollection(false, true) && host.WantsCollection(true, true) &&
                    !host.WantsCollection(true, false), "demanda não contorna gates");
                Require(host.BeginGeneration(key) == 1, "geração explícita");
                var portfolio = Fixture(now, key);
                Require(host.Publish(1, portfolio, now), "publicar dados já coletados");
                Require(!host.Publish(1, portfolio, now) && !host.Publish(1, portfolio, now.AddSeconds(1)),
                    "rejeitar cache repetido mesmo com nova hora de entrega");
                Require(!host.Publish(1, Fixture(now.AddSeconds(60), key), now.AddSeconds(1)),
                    "rejeitar fonte futura sem contaminar watermark");
                Require(host.Publish(1, Fixture(now.AddSeconds(2), key), now.AddSeconds(2)),
                    "fonte legítima após data futura inválida");
                Require(!host.Publish(1, Fixture(now.AddSeconds(-1), key), now.AddSeconds(1)), "não regredir fonte");
                Require(host.BeginGeneration(null) == 2 && !host.Publish(1, portfolio, now), "geração anterior rejeitada");
                var enabled = GfResourceMonitorPreferences.Default with { Enabled = true, OpacityPercent = 75 };
                Require(host.Apply(enabled, now), "habilitação explícita");
                Application.DoEvents();
                Require(host.WantsCollection(false, true) && !host.WantsCollection(false, false),
                    "monitor fora de Início demanda coleta existente, sem ultrapassar bloqueio");
                host.Configure(V269Theme.Dark, false);
                Require(host.Preferences().OpacityPercent == 75, "preferências aplicadas");
                Require(host.Apply(enabled with { Enabled = false }, now) && !host.WantsCollection(false, true),
                    "desativar libera consumidor e demanda");
            }
            Require(!GfResourceMonitorPreferencesStore.Load(path).Enabled, "desativação persistida");
            VerifyWindowLifecycle(path, key);
            VerifyDirectWindowDisposal(path);
            VerifyPresentation(path);
            VerifyAuditCorrections(path);
            VerifyHostPlacement(path);
        }
        finally { Directory.Delete(folder, recursive: true); }

        foreach (V269Theme theme in Enum.GetValues<V269Theme>())
        {
            Require(GfUniversalMeter.Disk(90, 100, theme).Fraction == .9 &&
                GfUniversalMeter.Disk(101, 100, theme).Fraction is null &&
                GfUniversalMeter.Disk(0, 0, theme).Fraction is null, "ocupação real, sem denominador fictício");
            Require(GfUniversalMeter.Operation(null, GfMeterState.Running, false, theme).State == GfMeterState.Indeterminate &&
                GfUniversalMeter.Operation(100, GfMeterState.Running, true, theme).State == GfMeterState.Running &&
                GfUniversalMeter.Operation(null, GfMeterState.Success, true, theme).State == GfMeterState.Success,
                "progresso sem percentual inventado ou sucesso inferido");
        }
        Console.WriteLine("OK Monitor GF: host optativo, fontes independentes, replay e barras universais.");
    }
}
