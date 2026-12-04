using System.Drawing;
using System.Windows.Forms;
using GerenciadorAplicativos;

internal static class LayoutTests
{
    // Apenas instrumentação de testes, sem modificar o watchdog de 240 s.
    private static string activeBlock = "inicialização";
    private static void Measure(string name, Action work)
    {
        string previous = Interlocked.Exchange(ref activeBlock, name);
        using var process=System.Diagnostics.Process.GetCurrentProcess();
        uint gdiBefore=GetGuiResources(process.Handle,0), userBefore=GetGuiResources(process.Handle,1);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Console.WriteLine($"LAYOUT-BLOCK inicio bloco={name}");
        try { work(); }
        finally
        {
            long elapsed=clock.ElapsedMilliseconds;
            uint gdiAfter=GetGuiResources(process.Handle,0), userAfter=GetGuiResources(process.Handle,1);
            Console.WriteLine($"LAYOUT-BLOCK retorno bloco={name} duracao_ms={elapsed} gdi_antes={gdiBefore} gdi_depois={gdiAfter} user_antes={userBefore} user_depois={userAfter}");
            Volatile.Write(ref activeBlock, previous);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]
    private static extern uint GetGuiResources(IntPtr process,uint flags);

    [STAThread]
    static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var suiteClock=System.Diagnostics.Stopwatch.StartNew();
        string configuration = typeof(LayoutTests).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyConfigurationAttribute), false)
            .OfType<System.Reflection.AssemblyConfigurationAttribute>().FirstOrDefault()?.Configuration ?? "indefinida";
        Console.WriteLine($"LAYOUT-SUITE inicio; limite_ms=240000; configuracao={configuration}; percurso={(args.Contains("--work18") ? "WORK18" : args.Length == 0 ? "integral" : "dirigido")}");
        using var deadline = new System.Threading.Timer(
            _ =>
            {
                Console.Error.WriteLine($"LAYOUT-SUITE timeout global; decorrido_ms={suiteClock.ElapsedMilliseconds}; bloco={Volatile.Read(ref activeBlock)}");
                Environment.FailFast("Timeout no teste de layout");
            },
            null, TimeSpan.FromMinutes(4), Timeout.InfiniteTimeSpan);
        Application.EnableVisualStyles();
        // Rotas focais diagnósticas: nunca substituem o percurso integral.
        if (args.Length == 1 && args[0] == "--ui-v269-root-geometry-probe")
        { Measure("L12-root-geometry", V269RootGeometryProbe.Run); return; }
        if (args.Length == 1 && args[0] == "--ui-v269-frames")
        { Measure("REC-FIS-02-PAINT-FRAMES", V269IntegrationTests.RunFramePaintOnly); return; }
        Measure("Monitor_GF", () =>
        {
            GfThermalEvidenceTests.Run();
            GfThermalPresentationTests.Run();
            GfMonitorSnapshotRelayTests.Run();
            GfMonitorWindowBindingTests.Run();
            GfMonitorPreferencesAndProgressTests.Run();
            GfMonitorHostTests.Run();
            GfMonitorSettingsTests.Run();
        });
        if (args.Contains("--monitor-settings-visual")) { GfMonitorSettingsTests.RunMainFormVisual(); return; }
        if (args.Contains("--monitor-gf"))
        {
            D3dKmtGpuSensorProviderTests.Run(); // ABI e fixtures, sem sonda física.
            GfResourceMonitorTests.Run();
            return;
        }
        GfResourceMonitorTests.Run(); // somente fixtures e janela consultiva; sem coleta ou manutenção.
        BundlewareReviewTests.Run(); // política ARP: nenhum comando de desinstalação é iniciado.
        if (!AppServices.TryParseUninstaller(@"C:\cache.exe_folder\uninstall.exe /S", out var uninstallPath, out var uninstallArgs) ||
            uninstallPath != @"C:\cache.exe_folder\uninstall.exe" || uninstallArgs != "/S" ||
            !AppServices.TryParseUninstaller("MsiExec.exe /I{00000000-0000-0000-0000-000000000123}", out _, out var msiArgs) ||
            msiArgs != "/X{00000000-0000-0000-0000-000000000123} /norestart" ||
            AppServices.TryParseUninstaller(null, out _, out _) ||
            AppServices.TryParseUninstaller("uninstall.exe /S\ncmd.exe", out _, out _))
            throw new Exception("Parser de desinstalacao nao preservou o executavel ou aceitou controles.");
        if (args.Contains("--ui-v269")) { V269ShellTests.Run(); V269IntegrationTests.Run(); return; }
        // VF06/C1: o mesmo roteador deve servir para desenho e clique;
        // nenhum pacote e removido por estes testes de interface.
        var msixButton = new ProgramEntry
        {
            Name = "Leitor de documentos", Publisher = "Contoso", Version = "3.2.1.0",
            InventoryOnly = true, InventorySource = "Aplicativo empacotado (MSIX)",
            InventoryId = "MSIX|Contoso.Reader_contosopub",
            MsixPackageName = "Contoso.Reader",
            MsixPackageFamilyName = "Contoso.Reader_contosopub",
            MsixPackageFullName = "Contoso.Reader_3.2.1.0_x64__contosopub",
            MsixPublisherId = "contosopub",
            MsixSystemSigned = false,
            MsixInventoryComplete = true
        };
        if (!msixButton.CanUninstallMsix ||
            msixButton.UninstallAction != "msix-uninstall")
            throw new Exception("VF06: botao MSIX elegivel nao aponta para o novo executor.");
        var msixStale = new ProgramEntry
        {
            Name = msixButton.Name, Publisher = msixButton.Publisher, Version = msixButton.Version,
            InventoryOnly = true, InventorySource = "MSIX — leitura anterior, presença não confirmada",
            InventoryId = msixButton.InventoryId,
            MsixPackageName = msixButton.MsixPackageName,
            MsixPackageFamilyName = msixButton.MsixPackageFamilyName,
            MsixPackageFullName = msixButton.MsixPackageFullName,
            MsixPublisherId = msixButton.MsixPublisherId,
            MsixSystemSigned = false,
            MsixInventoryComplete = false
        };
        if (msixStale.CanUninstallMsix || msixStale.UninstallAction != "uninstall-manual")
            throw new Exception("VF06/C1: snapshot MSIX antigo ou parcial expôs remoção direta.");
        var msixWithoutFullName = new ProgramEntry
        {
            Name = "Leitor MSIX", Version = "1.0.0.0",
            InventoryOnly = true, InventorySource = "Aplicativo empacotado (MSIX)",
            InventoryId = "MSIX|Contoso.Reader_pub",
            MsixPackageFamilyName = "Contoso.Reader_pub",
            MsixPublisherId = "pub", MsixPackageName = "Contoso.Reader",
            MsixSystemSigned = false
        };
        if (msixWithoutFullName.UninstallAction != "uninstall-manual" ||
            new ProgramEntry { Name = "Win32", CanUninstall = true }.UninstallAction != "uninstall")
            throw new Exception("VF06: roteamento de MSIX incompleto ou Win32 foi alterado.");
        if (args.Contains("--monitoramento-storage-relacao"))
        {
            StorageAssociationLinkerTests.Run();
            StorageReliabilityCounterMapperTests.Run();
            var live = WindowsStorageSensorProvider.Capture(CancellationToken.None);
            Console.WriteLine("STORAGE_RELACAO estado=" + live.State +
                "; discos=" + live.Disks.Count +
                "; temperaturas=" + live.Disks.Count(x => x.TemperatureC.Value.HasValue));
            return;
        }
        if (args.Contains("--monitoramento-resumo-nativo"))
        {
            // Diagnóstico explícito sem identificadores; COM WMI em STA.
            // Não inventa dados quando driver/firmware não expõe sensores.
            using var ct = new CancellationTokenSource(TimeSpan.FromSeconds(40));
            try
            {
                // CPU % usa delta temporal; a primeira leitura é somente base,
                // e não pode ser mostrada como zero nem como uso instantâneo.
                var monitor = new LiveHardwareMonitor();
                monitor.Capture();
                Thread.Sleep(300); // única espera curta desta sonda explícita
                ct.Token.ThrowIfCancellationRequested();
                var result = HardwareSensorPortfolioReader.CaptureOnDemand(
                    monitor, ct.Token);
                Console.WriteLine(HardwareMonitoringDiagnosticReport.Format(result));
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("GERENCIADOR FINAL — MONITORAMENTO — CONSULTA INCONCLUSIVA");
                Console.WriteLine("Uma fonte de sensores excedeu o orçamento consultivo; nenhuma manutenção foi executada.");
            }
            return;
        }
        if (args.Contains("--monitoramento-plataforma")) { WindowsPlatformHardwareProviderTests.Run(probeNative: true); return; }
        if (args.Contains("--monitoramento-d3dkmt")) { D3dKmtGpuSensorProviderTests.Run(probeNative: true); return; }
        if (args.Contains("--monitoramento-dxgi")) { DxgiGpuIdentityProviderTests.Run(probeNative: true); return; }
        if (args.Contains("--monitoramento-wddm")) { WindowsWddmGpuProviderTests.Run(probeNative: true); return; }
        if (args.Contains("--monitoramento-provedores")) { HardwareSensorProviderTests.Run(probeNative: true); return; }
        if (args.Contains("--monitoramento-descoberta")) { NativeHardwareDiscoveryTests.Run(includeRealWindowsScan: true); return; }
        if (args.Contains("--monitoramento")) { LiveHardwareMonitoringTests.Run(); NativeHardwareDiscoveryTests.Run(); HardwareSensorProviderTests.Run(); WindowsWddmGpuProviderTests.Run(); DxgiGpuIdentityProviderTests.Run(); D3dKmtGpuSensorProviderTests.Run(); HardwareMonitoringDiagnosticReportTests.Run(); StorageAssociationLinkerTests.Run(); StorageReliabilityCounterMapperTests.Run(); WindowsPlatformHardwareProviderTests.Run(); return; }
        if (args.Contains("--windows-update-p0")) { WindowsUpdateP0Tests.Run(); return; }
        if (args.Contains("--p1-batch")) { AppBatchUpdateP1Tests.Run(); return; }
        if (args.Contains("--beta-local")) { LocalBetaRegressionTests.Run(); GfMonitorSettingsTests.RunMainFormVisual(); return; }
        if (args.Contains("--beta-close")) { BetaCloseTests.Run(); return; }
        if (args.Contains("--lote4")) { Lote4LayoutTests.Run(); return; }
        if (args.Contains("--work18"))
        {
            // Este percurso encerra antes da suíte nativa completa.
            D3dKmtGpuSensorProviderTests.Run();
            Measure("WORK18_UI", Work18UpdateUiTests.Run);
            Measure("WORK18_consulta", Stage3UpdateQueryTests.Run);
            Measure("WORK18_confirmacao", UninstallCleanupTests.VerifyTrayConfirmation);
            // Release: matriz e partição visual independente de Limpeza/Reparo.
            // BetaInternal usa o mesmo SHA e execução e verifica o recibo antes
            // de deixar de repetir essas mesmas capturas. Fora da CI a suíte
            // padrão continua integral.
            Measure("contrato_recibo", TestMaintenanceVisualReceipt);
            Measure("WORK18_workspace", () => TestMainWorkspace(runIntegratedVisualSuite: false));
            Measure("WORK18_manutencao_visual", V269IntegrationTests.RunMaintenanceVisual);
            if(MaintenanceVisualReceipt() is { } receipt)
            {
                File.WriteAllText(receipt.Path,receipt.Identity);
                Console.WriteLine("LAYOUT-SUITE recibo_manutencao_gravado=true");
            }
            Console.WriteLine($"LAYOUT-SUITE fim; decorrido_ms={suiteClock.ElapsedMilliseconds}");
            return;
        }
        if (args.Contains("--etapa3")) { Stage3UpdateQueryTests.Run(); return; }
        if (args.Contains("--lote3")) { Lote3LayoutTests.Run(); return; }
        if (args.Contains("--drivers-readonly"))
        {
            using var driverForm = new MainForm(startServices: false);
            driverForm.Show();
            Application.DoEvents();
            DriverReadOnlyDialogTests.Run(driverForm);
            DriverReadOnlyDialogTemporalTests.Run(driverForm);
            DriverReadOnlyDialogAccessibilityTests.Run(driverForm);
            DriverMainPanelTemporalTests.Run(driverForm);
            DriverListIdentityTests.Run();
            DriverReadOnlyDialogIdentityTests.Run(driverForm);
            DriverReadOnlyDialogEvidenceTests.Run(driverForm);
            DriverReadOnlyDialogHistoryTests.Run(driverForm);
            DriverHistoryPanelCoherenceTests.Run(driverForm);
            DriverHistoryRecoveryTests.Run();
            DriverG119HistoryIdentityTests.Run(driverForm);
            DriverG120HistoryLifetimeTests.Run(driverForm);
            DriverG121PublicationFreezeTests.Run(driverForm);
            DriverG122ConcurrentFreezeTests.Run(driverForm);
            DriverG123AbaRevocationTests.Run(driverForm);
            DriverUpdatePilotDialogTests.Run(driverForm);
            return;
        }
        if (args.Contains("--work9"))
        {
            int failures = 0;
            Work9InventoryTests.Run((ok, label) => { Console.WriteLine((ok ? "PASS " : "FAIL ") + label); if (!ok) failures++; });
            Work9NavigationTests.Run((ok, label) => { Console.WriteLine((ok ? "PASS " : "FAIL ") + label); if (!ok) failures++; });
            if (failures != 0) throw new Exception($"WORK9 UI: {failures} falhas reproduzidas");
            return;
        }
        Measure("Monitor_fontes_e_hardware", () =>
        {
            LiveHardwareMonitoringTests.Run();
            NativeHardwareDiscoveryTests.Run();
            HardwareSensorProviderTests.Run();
            WindowsWddmGpuProviderTests.Run();
        });
        // Exercitar a ABI DXGI em runners Windows sem forçar consultas WMI
        // ou exigir GPU física no host de CI. Ausência é estado inconclusivo.
        Measure("DXGI", () => DxgiGpuIdentityProviderTests.Run(probeNative: OperatingSystem.IsWindows()));
        // Homologação consultiva nativa no runner Windows já autorizado pelo
        // workflow existente. Apenas lê o driver e publica contagens, sem IDs.
        Measure("D3DKMT", () => D3dKmtGpuSensorProviderTests.Run(probeNative: OperatingSystem.IsWindows()));
        HardwareMonitoringDiagnosticReportTests.Run();
        StorageAssociationLinkerTests.Run();
        StorageReliabilityCounterMapperTests.Run();
        // Contadores e inventário WMI reais só no runner Windows. O teste
        // registra contagens agregadas; chipset/VRM sem fonte física ficam sem leitura.
        Measure("Plataforma_Windows", () => WindowsPlatformHardwareProviderTests.Run(probeNative: OperatingSystem.IsWindows()));
        Work9InventoryTests.Run((ok, label) => { if (!ok) throw new Exception(label); Console.WriteLine("OK " + label); });
        Work9NavigationTests.Run((ok, label) => { if (!ok) throw new Exception(label); Console.WriteLine("OK " + label); });
        Measure("WheelScrollTests", WheelScrollTests.Run);
        Measure("V53VirtualCardTests", V53VirtualCardTests.Run);
        Measure("Work11ProgressLayoutTests", Work11ProgressLayoutTests.Run);
        Measure("Work16EcosystemUiTests", Work16EcosystemUiTests.Run);
        Measure("Work12UninstallLayoutTests", Work12UninstallLayoutTests.Run);
        Work14ReliabilityTests.Run((ok, label) => { if (!ok) throw new Exception(label); Console.WriteLine("OK " + label); });
        Measure("ConfirmReviewTests", ConfirmReviewTests.Run);
        Measure("Work7SafetyTests", Work7SafetyTests.Run);
        Measure("UninstallCleanupTests", UninstallCleanupTests.Run);
        // PC fraco v5.13.11.21: 19 MSIX estão no inventário, mas não
        // aparecem na lista de ações. O filtro explícito revela sem permitir
        // atualização nem desinstalação somente pelo nome ou origem.
        var inventoryOnly = new ProgramEntry
        {
            Name = "Leitor MSIX fictício", Version = "1.2.3.4",
            InventoryOnly = true, InventorySource = "Aplicativo empacotado (MSIX)"
        };
        if (ActionableInventory.ShouldShow(inventoryOnly) ||
            !ActionableInventory.ShouldShowInMainList(inventoryOnly, "Todos") ||
            ActionableInventory.ShouldShowInMainList(inventoryOnly, "Com atualização") ||
            !ActionableInventory.ShouldShowInMainList(inventoryOnly, "Inventário") ||
            ActionableInventory.CanUninstall(inventoryOnly))
            throw new Exception("MSIX somente leitura deve aparecer em Todos sem ações autorizadas.");
        var normal = new ProgramEntry { Name = "Aplicativo com ação", CanUninstall = true };
        if (!ActionableInventory.ShouldShowInMainList(normal, "Todos") ||
            !ActionableInventory.ShouldShowInMainList(normal, "Inventário"))
            throw new Exception("Visualizacao de inventario nao pode ocultar aplicativos tradicionais.");

        if (DiagnosticTrace.FormatVersion(new Version(5, 13, 10, 18)) != "v5.13.10.18")
            throw new Exception("Diagnostico perdeu a revisao da compilacao.");
        const string knownId = "a2a4b6b8-1212-4343-8585-919191919191";
        if (WindowsUpdateClient.VerifiedIdentity(knownId, 12) != knownId + "@12" ||
            WindowsUpdateClient.VerifiedIdentity(knownId, 13) == knownId + "@12" ||
            WindowsUpdateClient.VerifiedIdentity("invalido", 12) is not null ||
            WindowsUpdateClient.VerifiedIdentity(knownId, 0) is not null)
            throw new Exception("Windows Update deve preservar GUID e revisao antes de instalar.");
        string selectedIdentity = WindowsUpdateClient.CanonicalSelectedIdentity(
            WindowsUpdateClient.VerifiedIdentity(knownId, 12))
            ?? throw new Exception("Selecao recusou identidade produzida pela consulta.");
        if (!WorkerHost.TryParseUpdateTask("wu-install:" + selectedIdentity, out var parsedSelection) ||
            !parsedSelection.SetEquals([knownId + "@12"]) || parsedSelection.Contains(knownId + "@13"))
            throw new Exception("UI e worker precisam preservar a mesma revisao confirmada, sem instalar no teste.");
        foreach (string invalidIdentity in new[] { knownId, knownId + "@0", knownId + "@-1", knownId + "@01",
            knownId + "@2147483648", knownId + "@12\n", Guid.Empty.ToString("D") + "@12", "invalido@12" })
            if (WindowsUpdateClient.CanonicalSelectedIdentity(invalidIdentity) is not null ||
                WorkerHost.TryParseUpdateTask("wu-install:" + invalidIdentity, out _))
                throw new Exception("Identidade Windows Update ambigua foi aceita.");
        foreach (string invalidTask in new[] { "wu-install:", "wu-install:" + selectedIdentity + ",",
            "wu-install:" + selectedIdentity + "," + selectedIdentity,
            "wu-install:" + selectedIdentity + "," + knownId + "@13",
            "wu-install:" + string.Join(",", Enumerable.Range(1, 31).Select(r => knownId + "@" + r)) })
            if (WorkerHost.TryParseUpdateTask(invalidTask, out _))
                throw new Exception("Worker aceitou selecao vazia, duplicada ou acima do limite.");
        WindowsUpdateP0Tests.Run();
        // Regressao da captura real: WinForms TextBox junta parágrafos se receber
        // somente LF em SetText. Validar CRLF idempotente, inclusive com CR solto.
        if (DarkLogView.NormalizeWindowsLineBreaks("um\n\ndois") != "um\r\n\r\ndois" ||
            DarkLogView.NormalizeWindowsLineBreaks("um\r\n\r\ndois") != "um\r\n\r\ndois" ||
            DarkLogView.NormalizeWindowsLineBreaks("um\rdois") != "um\r\ndois")
            throw new Exception("Normalizacao de paragrafo WinForms falhou.");
        // Fonte criada pelo log deve ser liberada; a fonte explicativa
        // emprestada continua utilizável pelo chamador após o descarte.
        using (var readableFont = new Font("Segoe UI", 10f))
        {
            var view = new DarkLogView();
            var ownedField = typeof(DarkLogView).GetField("_ownedEditorFont",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var owned = (Font)ownedField.GetValue(view)!;
            try
            {
                if (owned.GetHeight(96f) <= 0)
                    throw new Exception("REC-GDI-LOG-FONT: fonte original inválida.");
                view.UseReadableFont(readableFont);
                view.AppendText("Texto sintético pendente.");
                view.Dispose();
                if (ownedField.GetValue(view) is not null)
                    throw new Exception("REC-GDI-LOG-FONT: propriedade da fonte não liberada.");
                bool released = false;
                try { _ = owned.GetHeight(96f); }
                catch (ArgumentException) { released = true; }
                catch (ObjectDisposedException) { released = true; }
                if (!released || readableFont.GetHeight(96f) <= 0)
                    throw new Exception("REC-GDI-LOG-FONT: descarte da fonte própria ou da emprestada incorreto.");
                view.FlushPending();
                view.AppendText("Após descarte.");
            }
            finally { view.Dispose(); }
        }
        // Permite experimentar a contribuicao sem gravar dados ou autorizar coleta.
        string dryRunFolder = Path.Combine(Path.GetTempPath(),
            "GF-Preview-Only-" + Guid.NewGuid().ToString("N"));
        var dryRunRecorder = new AnonymousTelemetry(dryRunFolder);
        using (var privacy = new TelemetryPrivacyDialog(dryRunRecorder))
        {
            privacy.Show();
            Application.DoEvents();
            var betaNotice = Descendants(privacy).OfType<TextBox>()
                .SingleOrDefault(c => c.Name == "PrivacyBetaNotice");
            var betaAccept = Descendants(privacy).OfType<Button>()
                .SingleOrDefault(c => c.Text == "Aceito envio automático");
            if (betaNotice is not { Multiline: true, ReadOnly: true, ScrollBars: ScrollBars.Vertical } ||
                !betaNotice.Text.Contains("7 dias", StringComparison.Ordinal) ||
                !betaNotice.Text.Contains("Revogue", StringComparison.Ordinal) ||
                betaAccept is null || betaAccept.Enabled != BetaTelemetryUploader.IsConfigured)
                throw new Exception("Aviso BETA precisa ser inteiramente rolavel e impedir opt-in sem receptor.");
            var simulate = Descendants(privacy).OfType<Button>().SingleOrDefault(
                b => b.Name == "PrivacyOfflineSimulation")
                ?? throw new Exception("Botao de simulacao segura ausente.");
            var preview = Descendants(privacy).OfType<DarkLogView>().SingleOrDefault(
                view => view.Name == "PrivacyLocalPreview")
                ?? throw new Exception("Previa de coleta acessivel ausente.");
            if (!preview.RenderedText.Contains("COLETA DESATIVADA"))
                throw new Exception("Consentimento ausente nao foi explicado claramente.");
            if (!preview.RenderedText.Contains("COLETA DESATIVADA\r\n\r\n"))
                throw new Exception("Previa inicial nao preservou separacao de paragrafos.");
            simulate.PerformClick();
            // Testar o clique REAL, sem executar diretamente o callback;
            // a animação não condiciona o despacho da simulação.
            for (int attempt = 0; attempt < 30 &&
                !preview.RenderedText.Contains("SIMULAÇÃO CONCLUÍDA"); attempt++)
            {
                System.Threading.Thread.Sleep(20);
                Application.DoEvents();
            }
            if (!preview.RenderedText.Contains("SIMULAÇÃO CONCLUÍDA"))
                throw new Exception("Simulacao nao respondeu ao clique animado.");
            if (!preview.RenderedText.Contains("Nenhuma conexão de envio foi feita.") ||
                !preview.RenderedText.Contains("INVENTADOS"))
                throw new Exception("Simulacao nao explicou os dados ficticios.");
            if (!preview.RenderedText.Contains("SIMULAÇÃO CONCLUÍDA — NADA FOI ENVIADO\r\n\r\n") ||
                !preview.RenderedText.Contains("EXEMPLO COM DADOS INVENTADOS\r\n"))
                throw new Exception("Simulacao perdeu a estrutura de linhas no TextBox Windows.");
            if (dryRunRecorder.Consent != TelemetryConsent.NotAsked ||
                Directory.Exists(dryRunFolder))
                throw new Exception("Simulacao alterou consentimento ou arquivos locais.");
            if (privacy.DialogResult != DialogResult.None)
                throw new Exception("Simulacao aprovou ou recusou consentimento sem autorizacao.");
            privacy.Close();
        }
        foreach (var area in new[] { new Size(1280,720),new Size(1440,900),new Size(2560,1440) })
        foreach (int dpi in new[] {96,144,192})
        {
            using var testFont = new Font("Segoe UI",9.5f*dpi/96f);
            using var dialog = new TelemetryPrivacyDialog(dryRunRecorder);
            dialog.Show();
            dialog.Font = testFont;
            dialog.FitPrivacyArea(area,dpi);
            dialog.PerformLayout();
            Application.DoEvents();
            if(dialog.Width>area.Width || dialog.Height>area.Height)
                throw new Exception($"Aviso de privacidade fora da area {area}, DPI {dpi}.");
            foreach(var button in Descendants(dialog).OfType<Button>())
            {
                var bounds=dialog.RectangleToClient(button.RectangleToScreen(button.ClientRectangle));
                if(!dialog.ClientRectangle.Contains(bounds) || button.ClientSize.Height<TextRenderer.MeasureText(button.Text,button.Font).Height)
                    throw new Exception($"Botao de privacidade cortado em {area}, DPI {dpi}.");
            }
            var notice=Descendants(dialog).OfType<TextBox>().Single(c=>c.Name=="PrivacyBetaNotice");
            if(notice.ScrollBars!=ScrollBars.Vertical || !notice.ReadOnly || notice.ClientSize.Height<40)
                throw new Exception("Aviso precisa preservar rolagem/leitura em area pequena.");
            dialog.Close();
        }
        Console.WriteLine("OK R2: aviso de privacidade em viewports 720p/900p/1440p e escala simulada 100/150/200%; DPI fisico ainda depende de homologacao.");
        if (PrivacyConsentPresentation.ButtonLabel(TelemetryConsent.LocalOnly) != "Coleta local ativa" ||
            PrivacyConsentPresentation.ButtonLabel(TelemetryConsent.Declined) != "Coleta desativada" ||
            !PrivacyConsentPresentation.Explanation(TelemetryConsent.LocalOnly)
                .Contains("Nenhum diagnóstico é enviado", StringComparison.Ordinal) ||
            !PrivacyConsentPresentation.Explanation(TelemetryConsent.LocalOnly)
                .Contains("versão anterior", StringComparison.Ordinal))
            throw new Exception("Estado persistente de privacidade nao e claro.");
        // Requisito universal: calcular pela largura interna e DPI, nao
        // apenas pelo monitor 1440x900. Limites exatos e demais 21 resolucoes.
        if (StartupCardLayout.ColumnsForSpace(1000) != 3 ||
            StartupCardLayout.ColumnsForSpace(885) != 3 ||
            StartupCardLayout.ColumnsForSpace(884) != 2 ||
            StartupCardLayout.ColumnsForSpace(720) != 2 ||
            StartupCardLayout.ColumnsForSpace(590) != 2 ||
            StartupCardLayout.ColumnsForSpace(589) != 1 ||
            StartupCardLayout.CardWidth(1000, 3) > 325)
            throw new Exception("Inicializacao perdeu limites de colunas em 100% DPI.");
        foreach (var (resolutionName, resolution) in StartupWindowSizing.ValidationMatrix
            .Concat(new[] { ("PC FRACO", new Size(1440, 900)) }))
        {
            if (resolution.Width < 1280 || resolution.Height < 720) continue;
            var window = StartupWindowSizing.Fit(new Rectangle(0, 0,
                resolution.Width, Math.Max(300, resolution.Height - 48)),resolution.Height);
            foreach (int dpi in new[] { 96, 120, 144, 192 })
            {
                // Simular padding da janela/sistema e scrollbar; conferir
                // largura sem rolagem horizontal em todas as escalas.
                int space = Math.Max(1, window.Width - 92);
                int columns = StartupCardLayout.ColumnsForSpace(space, dpi);
                int width = StartupCardLayout.CardWidth(space, columns, dpi);
                int occupied = columns * (width + StartupCardLayout.MarginWidth(dpi));
                if (columns < 1 || columns > StartupCardLayout.MaxColumns ||
                    width < 1 || occupied > space ||
                    space - occupied >= columns)
                    throw new Exception($"Grade Inicializacao incorreta: {resolutionName}, DPI={dpi}, {columns}x{width} em {space}.");
                if (columns > 1 && width < (int)Math.Ceiling(286d * dpi / 96d))
                    throw new Exception($"Inicializacao compactou demasiado: {resolutionName}, DPI={dpi}.");
            }
        }
        Console.WriteLine("OK: Inicializacao em todas as resolucoes >=720p, DPI 100/125/150/200%.");
        Measure("V52DpiActionLayoutTests", V52DpiActionLayoutTests.Run);
        TestStartupBounds();
        TestWorkspaceProportions();
        var p5Samples = new List<PerformanceSample>();
        using (LocalPerformanceMetrics.Measure(PerformanceStage.InitialInventoryLoad, p5Samples.Add))
            System.Threading.Thread.SpinWait(10000);
        if (p5Samples.Count != 1 || p5Samples[0].Stage != PerformanceStage.InitialInventoryLoad ||
            p5Samples[0].DurationMs < 0 || p5Samples[0].AllocatedBytes < 0 ||
            !p5Samples[0].Format().Contains("DESEMPENHO.LOCAL etapa=InitialInventoryLoad", StringComparison.Ordinal) ||
            !p5Samples[0].Format().Contains("cpu_ms=", StringComparison.Ordinal))
            throw new Exception("P5 medicao inicial deve produzir um registro agregado e sem dados privados.");
        Console.WriteLine("OK P5 primeira tentativa de inventario tem metrica agregada propria");
        TestHoverRepaintBounds();
        TestRamHistoryAndSampling();
        TestSafeMemoryPolicyAndLogCache();
        TestSamplingCadence();

        Measure("contrato_recibo", TestMaintenanceVisualReceipt);
        Measure("workspace_integrado", () => TestMainWorkspace());
        Console.WriteLine($"LAYOUT-SUITE fim; decorrido_ms={suiteClock.ElapsedMilliseconds}");
    }

    private static void TestMainWorkspace(bool runIntegratedVisualSuite = true)
    {
        Console.WriteLine("Criando janela de teste, sem iniciar os servicos");
        using var form = new MainForm(startServices: false);
        if (form.MaximizeBox || form.FormBorderStyle != FormBorderStyle.None ||
            !form.HasCustomCaption)
            throw new Exception("Barra da janela nao pode mostrar botao de maximizar.");
        form.Show();
        // O PC FRACO nao pode receber WS_EX_COMPOSITED global: esse estilo
        // transforma cada repintura nativa numa composicao de toda a arvore.
        if ((GetWindowLong(form.Handle, -20) & 0x02000000) != 0)
            throw new Exception("Composicao global pesada continua habilitada.");
        var surface = form.Controls.OfType<TableLayoutPanel>().Single();
        surface.Dock = DockStyle.None;
        // O log recebe muitas mensagens na inicializacao. Validar que cada
        // uma chega completa, mas a interface faz uma so atualizacao visual.
        var log = Descendants(form).OfType<DarkLogView>().Single();
        _ = log.RenderedText; // Drenar mensagens do construtor, se houver.
        int flushesBefore = log.BatchFlushCount;
        for (int i = 0; i < 150; i++)
            log.AppendText($"Lote de diagnostico {i:D2}\n");
        if (log.BatchFlushCount != flushesBefore)
            throw new Exception("Registro redesenhou antes de consolidar a rajada.");
        string allLines = log.RenderedText;
        if (log.BatchFlushCount != flushesBefore + 1 || !allLines.Contains("Lote de diagnostico 00") ||
            !allLines.Contains("Lote de diagnostico 149") ||
            allLines.Split("Lote de diagnostico ").Length != 151)
            throw new Exception("Registro perdeu linhas ou redesenhou por mensagem.");
        Console.WriteLine("OK: 150 linhas em uma pintura do Registro.");
        // Fixture local de renderizacao para evitar o filtro silencioso.
        var fixtureField = typeof(MainForm).GetField("_installed",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?? throw new Exception("Fixture de inventario ausente.");
        var fixture = (List<ProgramEntry>)fixtureField.GetValue(form)!;
        fixture.AddRange(new[]
        {
            new ProgramEntry { Name = "Zulu", CanUninstall = true },
            new ProgramEntry { Name = "Alfa", IsUpdate = true, CanUninstall = true, AvailableVersion = "2" },
            new ProgramEntry { Name = "Beta", InventoryOnly = true }
        });
        var renderFixture = typeof(MainForm).GetMethod("RenderPrograms",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?? throw new Exception("Fixture RenderPrograms ausente.");
        renderFixture.Invoke(form, null);
        var fixtureList = Descendants(form).OfType<DarkProgramList>().Single();
        if (fixtureList.Items.Count != 3 ||
            fixtureList.Items[0].Name != "Alfa" ||
            fixtureList.Items[1].Name != "Beta" ||
            fixtureList.Items[2].Name != "Zulu" ||
            fixtureList.Items[1].CanUninstall)
            throw new Exception("Todos deve incluir apps protegidos e manter atualizacoes no topo.");
        fixture.Clear();
        renderFixture.Invoke(form, null);
        Console.WriteLine("OK: Todos preserva todas as entradas e ordena atualizacoes primeiro.");
        // Somente política sintética: nenhuma receita é baixada ou instalada.
        (string Id, string Target)? SyntheticRecipe(ProgramEntry e) =>
            e.IsUpdate ? ("receita-" + e.InventoryId, "2.0") : null;
        var batchA = new ProgramEntry { Name = "App A", InventoryId = "REG|APP_A",
            Version = "1.0", AvailableVersion = "2.0", Publisher = "Teste", IsUpdate = true };
        var batchB = new ProgramEntry { Name = "App B", InventoryId = "REG|APP_B",
            Version = "1.0", AvailableVersion = "2.0", Publisher = "Teste", IsUpdate = true };
        var batchProtected = new ProgramEntry { Name = "App protegido", InventoryId = "REG|PROTECTED",
            Version = "1.0", AvailableVersion = "2.0", IsUpdate = true, InventoryOnly = true };
        var planned = AppBatchUpdatePolicy.Select([batchB, batchA, batchProtected], true, true, SyntheticRecipe);
        if (planned.Length != 2 || planned[0].InventoryId != batchA.InventoryId ||
            planned[1].InventoryId != batchB.InventoryId ||
            AppBatchUpdatePolicy.Select([batchA], false, true, SyntheticRecipe).Length != 0 ||
            AppBatchUpdatePolicy.Select([batchA], true, false, SyntheticRecipe).Length != 0 ||
            AppBatchUpdatePolicy.Revalidate(planned[0], [batchA, batchB], true, true, SyntheticRecipe) != batchA ||
            AppBatchUpdatePolicy.Revalidate(planned[0], [batchA, batchA], true, true, SyntheticRecipe) is not null)
            throw new Exception("Lote de atualizações aceitou inventário parcial, duplicata ou perdeu identidade.");
        batchA.AvailableVersion = "2.1";
        if (AppBatchUpdatePolicy.Revalidate(planned[0], [batchA], true, true, SyntheticRecipe) is not null)
            throw new Exception("Lote de atualizações aceitou versão alterada entre consulta e execução.");
        Console.WriteLine("OK P1 Atualizar todos: seleção conservadora, ordem, identidade e revogação.");
        AppBatchUpdateP1Tests.Run();


        var repairCards = Descendants(form).OfType<V269RepairCard>().ToArray();
        if (repairCards.Length != 12 || !repairCards.Any(card => card.AccessibleName == "Verificar Windows") ||
            !repairCards.Any(card => card.AccessibleName == "Escolher ponto de restauração") ||
            repairCards.SingleOrDefault(card => card.AccessibleName == "Reparar Windows")?.Command is not { Enabled: false } ||
            repairCards.SingleOrDefault(card => card.AccessibleName == "Reparar rede")?.Command is not { Enabled: false })
            throw new Exception("Reparo do Windows deve iniciar bloqueado; assistente de restauracao deve existir.");
        var nav = Descendants(form).OfType<V269Shell>().Single();
        var pages = Enum.GetValues<V269Page>();
        if (pages.Length != 8 || pages.Any(page => nav.PageContent(page) is null))
            throw new Exception("A janela principal deve hospedar as oito abas nativas.");
        nav.SelectPage(V269Page.Drivers);
        Application.DoEvents();
        Control placeholder = Descendants(form).SingleOrDefault(c =>
            c.Name == "DriversPlaceholder")
            ?? throw new Exception("Pagina DRIVERS ausente.");
        var driverCards = Descendants(placeholder).OfType<DarkDriverList>().SingleOrDefault()
            ?? throw new Exception("DRIVERS deve usar tabela virtualizada.");
        if (!placeholder.Visible || Descendants(placeholder).OfType<DataGridView>().Any() ||
            Descendants(placeholder).OfType<Button>()
                .Count(b => b.Name == "DriverInventoryRefresh") != 1)
            throw new Exception("DRIVERS nao pode usar grade antiga nem oferecer alteracao de drivers.");
        if (Descendants(placeholder).OfType<TextBox>().SingleOrDefault(t => t.Name == "DriverInventorySearch")
                is not { PlaceholderText: "Pesquisar driver ou dispositivo..." } ||
            Descendants(placeholder).OfType<Button>().Single(b => b.Name == "DriverInventoryRefresh")
                is not { Text: "Verificar" } verifyDrivers ||
            !verifyDrivers.AccessibleDescription!.Contains("Não modifica drivers"))
            throw new Exception("Busca ou descrição acessível de consulta segura ausente.");
        if (Descendants(placeholder).OfType<DarkScrollableFlow>().Any())
            throw new Exception("DRIVERS nao deve mostrar rolagem duplicada.");
        if (Descendants(placeholder).OfType<Button>().Any(b =>
                b.Text is "Todos" or "Presentes" or "Falhas PnP" or "Sem driver" or "Outros" or "Limpar" or "Atualizar drivers" ||
                b.Name is "DriverSyntheticLabOpen" or "DriverUpdateAction" or "DriverUninstallAction" or "DriverUpdateEligible") ||
            Descendants(placeholder).Any(c => c.Name == "DriverCompactFilter"))
            throw new Exception("Drivers: filtros, limpeza de pesquisa e atualização global não pertencem ao HTML aprovado.");
        // BETA: sem botao permanente no cabecalho. Revogacao acessivel pela bandeja.
        if (Descendants(form).OfType<Button>().Any(b => b.Name == "PrivacyStatusButton"))
            throw new Exception("BETA nao pode mostrar botao permanente de coleta no cabecalho.");
        var trayMenu = typeof(MainForm).GetField("_trayMenu",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            ?.GetValue(form) as ContextMenuStrip;
        if (trayMenu?.Items.Find("TrayPrivacy", true).SingleOrDefault()
            is not ToolStripMenuItem { Enabled: true })
            throw new Exception("BETA perdeu acesso a privacidade e revogacao pela bandeja.");
        var fakeDrivers = Enumerable.Range(0, 184).Select(i => new DriverInventoryEntry(
            "TEST\\\\ID" + i, "Dispositivo sintetico " + i,
            "Fabricante de teste", "1.2.3." + i, "oem" + i + ".inf",
            true, i % 3 == 0 ? true : i % 3 == 1 ? false : null)).ToArray();
        driverCards.SetItems(fakeDrivers);
        if (!driverCards.TableMode || driverCards.Items.Count != 184 ||
            !ReferenceEquals(driverCards.SelectedItem, fakeDrivers[0]) || driverCards.ActionsCurrent)
            throw new Exception("Drivers: a tabela virtualizada perdeu registros ou confundiu seleção visual com autorização.");
        if (DriverListFilters.Apply(fakeDrivers, "Todos", "").Length != 184 ||
            DriverListFilters.Apply(fakeDrivers, "Presentes", "").Length != 62 ||
            DriverListFilters.Apply(fakeDrivers, "Não confirmados", "").Length != 122 ||
            DriverListFilters.Apply(fakeDrivers, "Problemas", "").Length != 0 ||
            DriverListFilters.Apply(fakeDrivers, "Todos", "oem18.inf").Length != 1 ||
            DriverListFilters.Apply(fakeDrivers, "Todos", fakeDrivers[183].DeviceId).Length != 1 ||
            DriverListFilters.Apply(fakeDrivers, "Todos", "fabricante DE TESTE").Length != 184)
            throw new Exception("Pesquisa e filtros DRIVERS falharam na amostra de 184 itens.");
        var pnpFixture = fakeDrivers.Select((d, i) => i == 1
            ? d with { PnpProblemCode = 28 } : d).ToArray();
        if (DriverListFilters.Apply(pnpFixture, "Problemas", "").Length != 1 ||
            DriverListFilters.Apply(pnpFixture, "Problemas", "PnP 28").Length != 1)
            throw new Exception("Filtro de diagnostico PnP nao distingue problemas.");
        var unboundFixture = pnpFixture.Select((d, i) => i == 1
            ? d with { WithoutSignedDriverAssociation = true } : d).ToArray();
        if (DriverListFilters.Apply(unboundFixture, "Sem driver", "").Length != 1 ||
            DriverListFilters.Apply(pnpFixture, "Sem driver", "").Length != 0 ||
            DriverListFilters.Apply(unboundFixture, "Sem driver", "PnP 28").Length != 1)
            throw new Exception("Filtro sem driver confundiu problema PnP com ausência de associação WMI.");
        var privateRecord = new DriverInventoryEntry(@"PCI\ID-SIGILOSO", "NOME-SIGILOSO",
            "PROVEDOR-SIGILOSO", "1.0", "SIGILOSO.inf", null, false)
        {
            HardwareIds = [@"PCI\HARDWARE-SIGILOSO"],
            PnpProblemCode = 28,
            WithoutSignedDriverAssociation = true
        };
        var enrichedRecord = privateRecord with
        {
            Present = true, PnpProblemCode = 0, WithoutSignedDriverAssociation = false,
            DeviceId = @"ACPI\TEST\1", DeviceName = "Dispositivo desconhecido",
            DeviceMetadata = new("MODELO-SIGILOSO", "")
        };
        var anonymous = DriverTriageSummary.Format(new DriverInventoryResult(
            [privateRecord, enrichedRecord], true, "ERRO-SIGILOSO"));
        if (!anonymous.Contains("Inventário parcial: sim") ||
            !anonymous.Contains("Associações presentes: 1; nomes genéricos no Windows: 1; no GF: 0.") ||
            !anonymous.Contains("Falhas PnP relatadas pelo Windows: 1") ||
            !anonymous.Contains("Sem linha de driver assinado associada no WMI: 1") ||
            new[] { privateRecord.DeviceId, privateRecord.DeviceName, privateRecord.Provider,
                privateRecord.InfName, privateRecord.HardwareIds[0], "ERRO-SIGILOSO", "MODELO-SIGILOSO" }
                .Any(value => anonymous.Contains(value, StringComparison.OrdinalIgnoreCase)))
            throw new Exception("Resumo anônimo vazou dado sensível ou perdeu contagem.");
        Console.WriteLine("OK DRIVERS UX: filtro ausência WMI e resumo de contagens sem identificadores.");
        // Todos os drivers continuam apenas texto; filtros nao fazem instalacoes.
        driverCards.SetItems(Array.Empty<DriverInventoryEntry>());
        DriverReadOnlyDialogTests.Run(form);
        Directory.CreateDirectory("LayoutCaptures");

        int tested = 0;
        // 21 resolucoes da matriz e a referencia real de 1440x900 do usuario.
        var scenarios = StartupWindowSizing.ValidationMatrix
            .Concat(new[] { ("Referencia 1440x900", new Size(1440, 900)) });
        var layoutFailures = new List<string>();
        foreach (var (name, resolution) in scenarios)
        {
            // A geometria do monitor e simulada sem alterar resolucao do runner.
            // A tela virtual 8K nao precisa criar bitmaps/GDI de 5 mil pixels:
            // testar limites no modelo e rolagem no viewport acessivel.
            var monitor = new Rectangle(0, 0, resolution.Width,
                Math.Max(300, resolution.Height - 48));
            var opening = StartupWindowSizing.Fit(monitor,resolution.Height);
            surface.Size = new Size(
                Math.Clamp(opening.Width - 16, 520, 1400),
                Math.Clamp(opening.Height - 39, 400, 1040));
            Application.DoEvents();

            bool capture = (resolution.Width <= 1366 &&
                (resolution.Height <= 800 || resolution == new Size(1280, 1024))) ||
                resolution == new Size(1440, 900);
            foreach (V269Page tab in pages)
            {
                try
                {
                    nav.SelectPage(tab);
                    Application.DoEvents();
                    var buttonsByPage = pages.Select(page => nav.Controls.Find("V269Nav" + page, true)
                        .OfType<Button>().Single()).ToArray();
                    var bounds = buttonsByPage.Select(button => button.Bounds).ToArray();
                    if (bounds.Any(bound => bound.Width < 1 || bound.Height < 1) ||
                        bounds.Select(bound => bound.Left).Distinct().Count() != 1 ||
                        bounds.Select(bound => bound.Width).Distinct().Count() != 1 ||
                        bounds.Zip(bounds.Skip(1)).Any(pair => pair.First.Bottom > pair.Second.Top))
                        throw new Exception($"Navegação lateral incorreta em {name}.");
                    buttonsByPage[(int)tab].PerformClick();
                    if (nav.SelectedPage != tab || nav.PageContent(tab) is not { Visible: true })
                        throw new Exception($"Aba não selecionável: {tab} em {name}.");

                    // Limpeza integrada removeu duas ferramentas independentes.
                    // As seis ferramentas Windows restantes devem ocupar ate tres colunas.
                    if ((resolution == new Size(1920, 1080) ||
                         resolution == new Size(2560, 1440)) && (tab is V269Page.Limpeza or V269Page.Reparo))
                    {
                        int expected = 3;
                        int toolCount = tab == V269Page.Limpeza ? 6 : 12;
                        var toolFlow = Descendants(form).OfType<DarkScrollableFlow>()
                            .FirstOrDefault(x => x.EmbeddedInPage &&
                                x.Content.Controls.Count == toolCount);
                        if (toolFlow is null)
                            throw new Exception("Cartoes de ferramentas indisponiveis.");
                        var row = toolFlow.Content.Controls.Cast<Control>().ToArray();
                        int firstTop = row.Min(c => c.Top);
                        int firstRowCount = row.Count(c => c.Top == firstTop);
                        if (firstRowCount > expected)
                            throw new Exception("Ferramentas excessivamente comprimidas: " +
                                resolution + " aba=" + tab + " colunas=" + firstRowCount);
                    }

                    // Nao deixar cartes enormes quando a largura permite
                    // duas ou tres linhas e nao sacrificar textos em PC FRACO.
                    if ((tab is V269Page.Limpeza or V269Page.Reparo) && resolution == new Size(1440, 900))
                    {
                        int count = tab == V269Page.Limpeza ? 6 : 12;
                        var toolFlow = Descendants(form).OfType<DarkScrollableFlow>()
                            .Single(x => x.EmbeddedInPage && x.Content.Controls.Count == count);
                        var cards = toolFlow.Content.Controls.OfType<Panel>().ToArray();
                        int maxCardHeight = V269AppTable.Scale(116,
                            V269AppearanceOptions.Default.InterfacePercent, form.DeviceDpi);
                        if (cards.Length != count || cards.Any(x => x.Height > maxCardHeight))
                            throw new Exception($"Cartoes ainda excessivamente altos em 1440x900: aba {tab} " +
                                $"limite={maxCardHeight}px dpi={form.DeviceDpi}");
                        foreach (Panel card in cards)
                        {
                            if (tab == V269Page.Limpeza)
                            {
                                var command = Descendants(card).OfType<Button>().Single();
                                if (card is not V269CleanupCard || command.Text is not ("Limpar" or "Abrir") ||
                                    command.AccessibleName == command.Text || command.Bottom > card.ClientSize.Height ||
                                    command.Right > card.ClientSize.Width)
                                    throw new Exception("Cartão de limpeza divergente do HTML: " + command.AccessibleName);
                            }
                            var label = Descendants(card).OfType<Label>().Single();
                            int required = TextRenderer.MeasureText(label.Text, label.Font,
                                new Size(Math.Max(90, label.ClientSize.Width -
                                    label.Padding.Horizontal), 800),
                                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;
                            if (label.Height - label.Padding.Vertical + 4 < required)
                                throw new Exception("Texto de ferramenta cortado em 1440x900: " + label.Text);
                        }
                    }
                    if (tab == V269Page.Aplicativos)
                    {
                        var toolbar=Descendants(form).OfType<TableLayoutPanel>().Single(x=>x.Name=="V269AppsToolbar");
                        var verify=toolbar.Controls.OfType<Button>().Single(b=>b.Name=="V269AppsVerify");
                        var search=toolbar.Controls.Find("V269AppsSearch",true).OfType<TextBox>().Single();
                        var sort=toolbar.Controls.OfType<ComboBox>().Single();
                        if(!verify.Visible||!search.Visible||!sort.Visible||sort.Items.Count!=5||
                            toolbar.Controls.Cast<Control>().Any(x=>x.Visible&&x.Right>toolbar.ClientSize.Width+2))
                            throw new Exception("Barra do HTML de Aplicativos incompleta ou cortada.");
                        var apps=Descendants(form).OfType<TableLayoutPanel>().Single(x=>x.Name=="V269AppsPage");
                        if(apps.RowCount!=2||apps.Controls.Count!=2||
                            Descendants(apps).OfType<Button>().Any(x=>x.Name!="V269AppsVerify"&&x.Name!="V269AppsDetails")||
                            Descendants(apps).Any(x=>x.Name is "V269AppsMore" or "V269AppsFooter" or "V269AppsExtraCommands" or "V269AppsExtraScroll"))
                            throw new Exception("Aplicativos contém controles fora do HTML aprovado.");
                    }
                    if (tab == V269Page.Sistema)
                    {
                        var modules=Descendants(form).OfType<TableLayoutPanel>().Single(x=>x.Name=="V269SystemModules");
                        var update=modules.Controls.Find("V269WindowsUpdateSection",false).Single();
                        var energy=modules.Controls.Find("V269EnergySection",false).Single();
                        var ram=modules.Controls.Find("MemoryRamDashboard",false).Single();
                        if(!update.Visible||!energy.Visible||!ram.Visible||
                            update.Top>=energy.Top||energy.Top>=ram.Top||
                            update.Right>modules.ClientSize.Width||energy.Right>modules.ClientSize.Width||
                            ram.Right>modules.ClientSize.Width)
                            throw new Exception("Sistema: três módulos devem coexistir e respeitar o viewport.");

                    }

                    // Somente a pagina pode rolar quando o conteudo ultrapassar
                    // seu viewport; ferramentas e discos embutidos jamais mostram
                    // uma segunda barra vertical.
                    foreach (var flow in Descendants(form).OfType<DarkScrollableFlow>())
                    {
                        if (flow.EmbeddedInPage && flow.HasVerticalScrollbar)
                            throw new Exception($"Rolagem duplicada: {name} aba={tab}");
                        if (flow.IsPageViewport && flow.Visible &&
                            flow.Content.Controls.Count == 1 &&
                            flow.Content.Controls[0].Height <= flow.ClientSize.Height &&
                            flow.HasVerticalScrollbar)
                            throw new Exception($"Rolagem fantasma: {name} aba={tab}");
                    }

                    if (tab == V269Page.Limpeza)
                    {
                        if (Descendants(form).OfType<Button>().Any(b =>
                            b.AccessibleName == "Otimizar unidades"))
                            throw new Exception("Nao deve existir otimizacao global de todos os discos.");
                        // Cartao sintetico: a nova acao fica ao lado do nome
                        // e aponta exclusivamente para o volume representado.
                        var diskBuilder = typeof(MainForm).GetMethod("CreateDiskCard",
                            System.Reflection.BindingFlags.NonPublic |
                            System.Reflection.BindingFlags.Instance)!;
                        using var diskFixture = (Control)diskBuilder.Invoke(form,
                            new object[] { new DiskUsageInfo(@"C:\", "Sistema",
                                250000000000L, 100000000000L, "NTFS") })!;
                        var diskButton = Descendants(diskFixture).OfType<Button>()
                            .SingleOrDefault(b => b.Name == "OptimizeVolumeC");
                        if (diskButton is null || !diskButton.Enabled ||
                            diskButton.Text != "Otimizar" ||
                            (string?)diskButton.Tag != "optimize-volume:C" ||
                            diskFixture is not V269CleanupDiskCard ||
                            diskButton.Parent != diskFixture || !diskFixture.ClientRectangle.Contains(diskButton.Bounds))
                            throw new Exception($"Otimizar deve aparecer junto ao nome da unidade: {name}");
                        using var unsupportedFixture = (Control)diskBuilder.Invoke(form,
                            new object[] { new DiskUsageInfo(@"D:\", "Nao elegivel",
                                250000000000L, 100000000000L, "exFAT") })!;
                        if (Descendants(unsupportedFixture).OfType<Button>()
                            .SingleOrDefault(b => b.Name == "OptimizeVolumeD") is not { Enabled: false })
                            throw new Exception("Unidade nao elegivel deve ter otimizacao desabilitada.");
                        if (Descendants(form).OfType<ComboBox>()
                            .Any(c => c.Name == "TestDiagnosticProfile"))
                            throw new Exception("BETA nao pode exibir seletor PC FORTE/PC FRACO.");
                        var cleanupPreview = typeof(MainForm).GetField("_cleanupPreview",
                            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                            ?.GetValue(form) as Control;
                        var preview = cleanupPreview?.Parent as TableLayoutPanel;
                        if (preview is null || preview.RowCount != 1 ||
                            preview.ColumnCount != 2 ||
                            preview.ColumnStyles[1].SizeType != SizeType.Absolute ||
                            preview.ColumnStyles[1].Width != 0 ||
                            preview.Height < 32 || cleanupPreview!.Height < 16 ||
                            !preview.RectangleToScreen(preview.ClientRectangle)
                                .Contains(cleanupPreview.RectangleToScreen(cleanupPreview.ClientRectangle)))
                            throw new Exception($"Linha de resumo de discos BETA cortada: {name} {resolution} " +
                                $"preview={preview?.Height} resumo={cleanupPreview?.Height} " +
                                $"DPI={preview?.DeviceDpi} linhas={preview?.RowCount}");
                    }
                    var allButtons = Descendants(form).OfType<Button>()
                        .Where(b => b.Visible).ToArray();
                    // A página apresenta ações individuais, inativas antes da consulta.
                    if (tab == V269Page.Drivers)
                    {
                        int minDriverHeight = driverCards.TableHeaderHeight + driverCards.TableRowHeight;
                        if (driverCards.Height < minDriverHeight ||
                            driverCards.Width < placeholder.Width - 70)
                            throw new Exception($"DRIVERS não aproveita o espaço para a tabela: {name} {resolution} " +
                                $"lista={driverCards.Size} raiz={placeholder.Size}");
                        if (Descendants(placeholder).Any(c => c.Name == "DriverCompactFilter") ||
                            placeholder is not TableLayoutPanel driverRoot ||
                            driverRoot.RowStyles[1].Height != 0 || driverRoot.RowStyles[2].Height != 0 ||
                            driverRoot.RowStyles[4].Height != 0)
                            throw new Exception($"Drivers: faixa de filtros não liberou espaço: {name} {resolution}");
                        var driverButtons = Descendants(placeholder).OfType<Button>().ToArray();
                        if (Descendants(placeholder).OfType<DataGridView>().Any() ||
                            driverCards.ActionsCurrent ||
                            driverButtons.Any(b => b.Name is "DriverUpdateAction" or "DriverUninstallAction" ||
                                b.Text.Contains("Desinstalar", StringComparison.OrdinalIgnoreCase)))
                            throw new Exception("Drivers: cartões virtuais devem bloquear manutenção sem consulta.");
                    }
                    else if (allButtons.Length == 0)
                        throw new Exception($"Nenhum botao apresentado: {name} {resolution} aba={tab}");
                    var buttons = allButtons.Where(b => b.Enabled).ToArray();

                    // Navegacao somente: nao clicar nem executar comandos destrutivos.
                    foreach (var button in buttons)
                    {
                        if (!button.Focus())
                            throw new Exception($"Botao sem foco: {resolution} aba={tab} {button.Text}");
                        Application.DoEvents();
                        if (!FullyVisible(button))
                            throw new Exception($"Botao inacessivel: {resolution} aba={tab} {button.Text}");
                    }

                    if (capture)
                    {
                        // A matriz continua verificando foco e visibilidade de todas as ações.
                        // A captura de Início deve, porém, representar o estado de abertura
                        // e não a posição de rolagem do último botão testado.
                        if (tab == V269Page.Inicio && nav.PageContent(tab) is V269HomeDashboard home)
                        {
                            home.Focus();
                            Application.DoEvents();
                            home.AutoScrollPosition = Point.Empty;
                            home.PerformLayout();
                            Application.DoEvents();
                            if (nav.LayoutWindowWidth is >= 940 and <= 1090 &&
                                home.ClientSize.Width >= 470 * home.DeviceDpi / 96 &&
                                home.Cards[0].Top != home.Cards[1].Top)
                                throw new Exception("Início perdeu as duas colunas do breakpoint CSS de 940–1090.");
                        }
                        // Nao criar bitmaps gigantes (5K/8K); nesses casos a
                        // cobertura verifica geometria, foco e navegabilidade.
                        using var shot = new Bitmap(surface.Width, surface.Height);
                        surface.DrawToBitmap(shot, new Rectangle(Point.Empty, surface.Size));
                        shot.Save($"LayoutCaptures/{resolution.Width}x{resolution.Height}-aba{tab}.png");
                    }
                    Console.WriteLine($"OK {name} {resolution.Width}x{resolution.Height} aba={tab}: {buttons.Length} botoes");
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    string failure = $"{name} {resolution.Width}×{resolution.Height}, {tab}: {ex.Message}";
                    layoutFailures.Add(failure);
                    Console.WriteLine("FALHA MATRIZ V2.6.9: " + failure);
                }
            }
            tested++;
        }
        if (layoutFailures.Count != 0)
            throw new InvalidOperationException(
                $"A matriz V2.6.9 encontrou {layoutFailures.Count} problema(s) de layout." + Environment.NewLine +
                string.Join(Environment.NewLine, layoutFailures));
        const int expectedCombinations = 176;
        if (tested != 22 || tested * pages.Length != expectedCombinations)
            throw new Exception($"Esperadas 176 combinacoes; encontradas {tested * pages.Length}.");
        Console.WriteLine($"OK: {expectedCombinations} combinacoes resolucao/aba validadas.");
        // Provar no runner Windows que o botao Minimizar oculta a janela
        // e que Abrir restaura, sem encerrar a coleta nem criar janelas.
        IntPtr originalHandle = form.Handle;
        V269Page originalTab = nav.SelectedPage;
        var duration = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 12; i++)
        {
            form.MinimizeToTray();
            Application.DoEvents();
            // ShowInTaskbar permanece true para nao destruir o HWND.
            // A janela oculta desaparece da barra de tarefas por Hide().
            if (form.Visible || !form.ShowInTaskbar || !form.IsInTray ||
                !form.HasActiveTrayIcon || form.Handle != originalHandle)
                throw new Exception("Minimizar recriou a janela ou falhou na bandeja.");
            form.RestoreFromTray();
            Application.DoEvents();
            if (!form.Visible || !form.ShowInTaskbar || form.IsInTray ||
                form.HasActiveTrayIcon || form.Handle != originalHandle ||
                nav.SelectedPage != originalTab)
                throw new Exception("Restaurar recriou o HWND ou perdeu o layout selecionado.");
        }
        duration.Stop();
        Console.WriteLine($"OK: 12 ciclos de bandeja, HWND estavel, {duration.ElapsedMilliseconds} ms no runner");
        // Layout util em espaco limitado: os itens e botoes devem permanecer
        // focaveis mesmo quando as paginas fazem rolagem.
        nav.SelectPage(V269Page.Aplicativos);
        var commandButtons = Descendants(form).OfType<ModernButton>()
            .Where(x => x.Visible && !x.IsDisposed).ToArray();
        if (commandButtons.Any(x => x.Text.Contains('\n')))
            throw new Exception("Botoes ainda carregam quebra de linha forcada.");
        var programList = Descendants(form).OfType<DarkProgramList>().Single();
        if (programList.ItemHeight > 70)
            throw new Exception("Lista de programas ainda usa linhas excessivamente altas.");
        nav.SelectPage(V269Page.Sistema);
        var setSystemView = typeof(MainForm).GetMethod("SetSystemView",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        setSystemView.Invoke(form, ["energy"]);
        Application.DoEvents();
        var activateButtons = Descendants(form).OfType<Button>()
            .Where(b => b.Text == "Ativar" && b.Parent is TableLayoutPanel).ToArray();
        if (activateButtons.Length != 3 ||
            activateButtons.Any(b => b.Width > 130 || b.Height > 33))
            throw new Exception("Botoes Ativar ainda demasiadamente largos.");
        nav.SelectPage(V269Page.Reparo);
        Application.DoEvents();
        var repairFlow = Descendants(form).OfType<DarkScrollableFlow>()
            .Single(flow => flow.Name == "RepairActions");
        var repairCardPanels = repairFlow.Content.Controls.OfType<V269RepairCard>().ToArray();
        var repairTools = repairCardPanels.Select(card => card.Command).ToArray();
        if (repairCardPanels.Length != 12 || repairTools.Any(button => button.Width >= button.Parent!.ClientSize.Width) ||
            repairTools.Select(button => button.Font.SizeInPoints).Distinct().Count() != 1)
            throw new Exception("Os doze cartões de Reparo devem ter comandos compactos e tipografia uniforme.");
        var longRepair = repairCardPanels.Single(card => card.AccessibleName == "Restaurar configurações da rede");
        if (longRepair.Command.Text != "Restaurar" ||
            !Descendants(longRepair).OfType<Label>().Any(label => label.Text == longRepair.AccessibleName))
            throw new Exception("O título integral deve ficar no cartão e o comando deve ser compacto.");
        if (!repairCardPanels.Any(card => card.AccessibleName == "Diagnosticar USB") ||
            !repairCardPanels.Any(card => card.AccessibleName == "Diagnosticar chipset") ||
            !repairCardPanels.Any(card => card.AccessibleName == "Diagnosticar tela azul") ||
            Descendants(nav.PageContent(V269Page.Reparo)!).OfType<Label>().Any(label => label.Name == "RepairDiagnosticResult" || label.Text == "DIAGNÓSTICO DE REDE"))
            throw new Exception("Diagnósticos e resultados devem ocupar o painel lateral, sem duplicar cartões.");
        var firstRow = repairCardPanels.Where(card => card.Top == repairCardPanels.Min(x => x.Top))
            .OrderBy(card => card.Left).ToArray();
        if (repairFlow.ClientSize.Width >= 1100)
        {
            int occupied = firstRow.Length == 0 ? 0 :
                firstRow[^1].Right - firstRow[0].Left;
            if (firstRow.Length != 3 ||
                occupied < repairFlow.Content.ClientSize.Width * 0.85)
                throw new Exception("Reparo e Rede deve usar 3 colunas e preencher a largura disponivel.");
        }
        Size savedRepairSurface = surface.Size;
        try
        {
            Directory.CreateDirectory("LayoutCaptures");
            foreach (var screen in new[] { new Size(1440, 900), new Size(2560, 1440) })
            {
                // Simular o viewport, como na matriz acima. Redimensionar o
                // Form seria limitado pelo monitor fisico do runner (e pela
                // politica de 60%), nao pelo monitor sintetico deste cenario.
                var opening = StartupWindowSizing.Fit(new Rectangle(0, 0, screen.Width, screen.Height - 48),screen.Height);
                surface.Size = new Size(opening.Width - 16, opening.Height - 39);
                surface.PerformLayout(); Application.DoEvents();
                var row = repairCardPanels.Where(card => card.Top == repairCardPanels.Min(c => c.Top))
                    .OrderBy(card => card.Left).ToArray();
                if (row.Length is < 1 or > 3 || row[^1].Right - row[0].Left < repairFlow.Content.ClientSize.Width * 0.85)
                    throw new Exception($"Reparo deve preencher tres colunas: monitor={screen}, viewport={repairFlow.ClientSize}, colunas={row.Length}.");
                using var capture = new Bitmap(surface.Width, surface.Height);
                surface.DrawToBitmap(capture, new Rectangle(Point.Empty, surface.Size));
                capture.Save(Path.Combine("LayoutCaptures", $"Reparo-{screen.Width}x{screen.Height}.png"),
                    System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        finally { surface.Size = savedRepairSurface; surface.PerformLayout(); Application.DoEvents(); }
        nav.SelectPage(V269Page.Sistema);
        setSystemView.Invoke(form, ["memory"]);
        Application.DoEvents();
        TestMemoryPanel(form);
        var pageViewports = Descendants(form).OfType<DarkScrollableFlow>()
            .Where(flow => flow.IsPageViewport).ToArray();
        // DRIVERS agora usa a mesma lista virtualizada de Aplicativos,
        // sem rolagem externa duplicada. Limpeza, Reparo e Sistema têm um viewport cada.
        if (pageViewports.Length != 3)
            throw new Exception($"Esperadas três páginas com rolagem controlada e " +
                $"DRIVERS com lista propria; encontradas {pageViewports.Length}");
        var systemCards = Descendants(form).OfType<DarkScrollableFlow>()
            .SelectMany(flow => flow.Content.Controls.Cast<Control>());
        if (systemCards.Any(c => c is TableLayoutPanel panel &&
            panel.BackColor == Color.FromArgb(38, 50, 63) && panel.Height > 150))
            throw new Exception("Cartoes do sistema extrapolam layout compacto.");
        form.Close();
        Console.WriteLine($"PASSOU: {tested} cenarios de tela, bandeja, foco e fechamento.");
        // O teste do novo shell cria um Form próprio; executá-lo após a suíte
        // legada evita modificar a ordem das janelas e o estado de foco dela.
        Measure("shell_V269", V269ShellTests.Run);
        if (runIntegratedVisualSuite)
        {
            string evidence = CheckMaintenanceVisualReceipt(MaintenanceVisualReceipt());
            bool alreadyTested = evidence == "valido";
            Console.WriteLine($"LAYOUT-SUITE recibo_manutencao_estado={evidence}; recibo_manutencao_valido={alreadyTested}; executar_particao_manutencao={!alreadyTested}");
            Measure("integracao_V269", () => V269IntegrationTests.Run(includeMaintenanceVisual: !alreadyTested));
        }
    }

    private static (string Path,string Identity)? MaintenanceVisualReceipt()
    {
        return BuildMaintenanceVisualReceipt(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"),
            Environment.GetEnvironmentVariable("GITHUB_SHA"), Environment.GetEnvironmentVariable("GITHUB_RUN_ID"),
            Environment.GetEnvironmentVariable("GITHUB_RUN_ATTEMPT"), "LayoutCaptures");
    }

    private static (string Path,string Identity)? BuildMaintenanceVisualReceipt(string? actions, string? sha,
        string? run, string? attempt, string folder)
    {
        if(actions!="true")return null;
        if(sha is null||sha.Length!=40||!sha.All(Uri.IsHexDigit)||
            !long.TryParse(run,out long runId)||runId<=0||
            !int.TryParse(attempt,out int attemptId)||attemptId<=0)return null;
        string identity=$"V269-TOOLS-COMPLETE:{sha}:{runId}:{attemptId}";
        // Só escrito após o retorno integral da partição de testes.
        // Não aceitar recibos de outro checkout, execução ou tentativa.
        return (Path.Combine(folder,$"V269-tools-{sha}-{runId}-{attemptId}.ok"),identity);
    }

    private static string CheckMaintenanceVisualReceipt((string Path,string Identity)? receipt)
    {
        if (receipt is not { } proof) return "sem_identidade_ci";
        try
        {
            // Um recibo truncado, estranho ou inacessível nunca dispensa testes.
            if (!File.Exists(proof.Path)) return "ausente";
            return string.Equals(File.ReadAllText(proof.Path), proof.Identity, StringComparison.Ordinal) ? "valido" : "incompativel";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { return "indisponivel"; }
    }

    private static void TestMaintenanceVisualReceipt()
    {
        string folder=Path.Combine(Path.GetTempPath(), "GF-receipt-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string sha=new('a',40), otherSha=new('b',40);
            var receipt=BuildMaintenanceVisualReceipt("true", sha, "10", "1", folder)!.Value;
            void Require(bool condition) { if(!condition) throw new Exception("Recibo visual aceitou identidade inválida ou perdeu prova válida."); }
            Require(CheckMaintenanceVisualReceipt(null)=="sem_identidade_ci" && CheckMaintenanceVisualReceipt(receipt)=="ausente");
            File.WriteAllText(receipt.Path, receipt.Identity);
            Require(CheckMaintenanceVisualReceipt(receipt)=="valido");
            foreach(var wrong in new[]{BuildMaintenanceVisualReceipt("true",otherSha,"10","1",folder),
                BuildMaintenanceVisualReceipt("true",sha,"11","1",folder),BuildMaintenanceVisualReceipt("true",sha,"10","2",folder)})
            {
                Require(CheckMaintenanceVisualReceipt(wrong)=="ausente");
                File.WriteAllText(wrong!.Value.Path,receipt.Identity);
                Require(CheckMaintenanceVisualReceipt(wrong)=="incompativel");
            }
            Require(BuildMaintenanceVisualReceipt("false",sha,"10","1",folder) is null &&
                BuildMaintenanceVisualReceipt("true","inválido","10","1",folder) is null &&
                BuildMaintenanceVisualReceipt("true",sha,"0","1",folder) is null &&
                BuildMaintenanceVisualReceipt("true",sha,"10","0",folder) is null);
            File.WriteAllText(receipt.Path,receipt.Identity[..^1]);
            Require(CheckMaintenanceVisualReceipt(receipt)=="incompativel");
            Console.WriteLine("PASS recibo visual: SHA, run, tentativa, ausência e conteúdo incompatível; fallback integral.");
        }
        finally { Directory.Delete(folder,true); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr handle, int index);


    private static void TestSamplingCadence()
    {
        if (ProcessSamplingPolicy.IntervalMs(true, false) != 2_000 ||
            ProcessSamplingPolicy.IntervalMs(false, false) != 12_000 ||
            ProcessSamplingPolicy.IntervalMs(false, true) != 20_000 ||
            ProcessSamplingPolicy.IntervalMs(true, true) != 20_000)
            throw new Exception("Coleta economica deve priorizar bandeja e permitir 2s na aba Processos.");
        if (!(ProcessSamplingPolicy.ForegroundIntervalMs <
              ProcessSamplingPolicy.BackgroundIntervalMs &&
              ProcessSamplingPolicy.BackgroundIntervalMs <
              ProcessSamplingPolicy.TrayIntervalMs))
            throw new Exception("Amostragem de processos nao esta adaptativa.");
        if (!ProcessSamplingPolicy.ShouldReadProcessDetails(true, false) ||
            ProcessSamplingPolicy.ShouldReadProcessDetails(false, false) ||
            ProcessSamplingPolicy.ShouldReadProcessDetails(true, true) ||
            ProcessSamplingPolicy.ShouldReadProcessDetails(false, true))
            throw new Exception("Leitura detalhada de processos nao pode ocorrer na bandeja/outras abas.");
        Console.WriteLine("OK: amostragem 2s na aba; contadores globais a 12s ou 20s em background.");
    }

    private static void TestSafeMemoryPolicyAndLogCache()
    {
        const ulong GiB = 1073741824UL;
        var policy = new SafeMemoryOptimizationPolicy();
        var low = new MemoryRamSample(DateTime.UtcNow, 8 * GiB, GiB);
        var safe = new MemoryRamSample(DateTime.UtcNow, 8 * GiB, 4 * GiB);
        var start = DateTime.UtcNow;

        if (policy.ShouldOptimize(low, true, start))
            throw new Exception("Limpeza automática deve começar desligada.");
        policy.AutomaticEnabled = true;
        if (policy.ShouldOptimize(low, false, start) ||
            policy.ShouldOptimize(low, false, start.AddSeconds(20)) ||
            !policy.ShouldOptimize(low, false, start.AddSeconds(40)))
            throw new Exception("Política exige pressão persistente antes de otimizar.");
        policy.RecordRun(start.AddSeconds(40));
        if (policy.ShouldOptimize(low, true, start.AddMinutes(1)) ||
            policy.ShouldOptimize(low, true, start.AddMinutes(2)) ||
            policy.ShouldOptimize(low, true, start.AddMinutes(3)))
            throw new Exception("Cooldown de limpeza foi ignorado.");
        if (!policy.ShouldOptimize(low, true, start.AddMinutes(16)))
            throw new Exception("Auto deveria poder agir após cooldown e pressão contínua.");
        policy.RecordRun(start.AddMinutes(16));
        if (policy.ShouldOptimize(low, true, start.AddMinutes(17)) ||
            policy.ShouldOptimize(safe, false, start.AddMinutes(18)) ||
            policy.ShouldOptimize(low, false, start.AddMinutes(19)) ||
            policy.ShouldOptimize(low, false, start.AddMinutes(20)))
            throw new Exception("Amostra normal deve quebrar a sequência de pressão.");
        policy.AutomaticEnabled = false;
        if (policy.ShouldOptimize(low, true, start.AddMinutes(40)))
            throw new Exception("Otimização desativada não deve agir.");

        var counter = new AppCacheCleanupCounter();
        counter.Register(2048);
        counter.Register(-100);
        if (counter.Operations != 2 || counter.DiscardedBufferBytes != 2048)
            throw new Exception("Contador não pode inventar memória positiva.");

        using var mockLog = new DarkLogView();
        for (int i = 0; i < 250; i++) mockLog.AppendText($"Mensagem {i:D3}: apenas cache do GF.\n");
        long dropped = mockLog.CompactOldLog(2000, 400);
        if (dropped <= 0 || mockLog.RenderedText.Contains("Mensagem 000") ||
            !mockLog.RenderedText.Contains("Mensagem 249"))
            throw new Exception("Compactação do log não preservou mensagens recentes.");

        using var signal = new WindowsLowMemorySignal();
        _ = signal.IsLow(); // disponibilidade é opcional, não exige admin.
        Console.WriteLine("OK: política de pressão persistente, cooldown, log próprio e limite de cache.");
    }

    private static void TestHoverRepaintBounds()
    {
        // Viewports equivalentes a listas em janelas menores/maiores:
        // a passagem do cursor por um botao deve invalidar somente a linha.
        // Evita atribuir resultados de DPI fisico aos runners descartaveis.
        var mouseMove = typeof(DarkProgramList).GetMethod("OnMouseMove",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            ?? throw new Exception("V5 manipulador de movimento ausente.");
        var mouseLeave = typeof(DarkProgramList).GetMethod("OnMouseLeave",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            ?? throw new Exception("V5 manipulador de saida ausente.");
        foreach (int width in new[] { 600, 1000 })
        {
            using var host = new Form { ClientSize = new Size(width, 260), ShowInTaskbar = false };
            using var list = new DarkProgramList { Dock = DockStyle.Fill, ItemHeight = 66 };
            host.Controls.Add(list);
            list.SetItems(new[]
            {
                new ProgramEntry { Name = "Ferramenta sintética A", CanUninstall = true },
                new ProgramEntry { Name = "Ferramenta sintética B", CanUninstall = true }
            });
            host.Show();
            Application.DoEvents();
            var invalidated = new List<Rectangle>();
            list.Invalidated += (_, e) => invalidated.Add(e.InvalidRect);
            int x = AppRowGeometry.UninstallButton(
                new Rectangle(0, 0, list.ClientSize.Width, list.ItemHeight)).Left + 12;
            void Hover(int y)
            {
                mouseMove.Invoke(list, new object[] { new MouseEventArgs(MouseButtons.None, 0, x, y, 0) });
            }
            Hover(28);
            if (invalidated.Count == 0 || invalidated.Any(rect => rect.Height > list.ItemHeight))
                throw new Exception($"V5 hover inicial redesenhou toda a viewport: {width}");
            invalidated.Clear();
            Hover(list.ItemHeight + 28);
            if (invalidated.Count < 2 || invalidated.Any(rect => rect.Height > list.ItemHeight))
                throw new Exception($"V5 mudança de hover não limitou as duas linhas: {width}");
            invalidated.Clear();
            mouseLeave.Invoke(list, new object[] { EventArgs.Empty });
            if (invalidated.Count == 0 || invalidated.Any(rect => rect.Height > list.ItemHeight))
                throw new Exception($"V5 saída do hover redesenhou toda a viewport: {width}");
            host.Close();
        }
        Console.WriteLine("OK V5 hover de botoes invalida somente linhas afetadas em viewports 600/1000");
    }

    private static void TestRamHistoryAndSampling()
    {
        const ulong GiB = 1073741824UL;
        var history = new MemoryRamHistory();
        history.Add(new MemoryRamSample(DateTime.UtcNow, 8 * GiB, 2 * GiB));
        if (history.Samples.Count != 1 ||
            history.Samples[0].UsedPercent != 75 ||
            history.Samples[0].UsedBytes != 6 * GiB)
            throw new Exception("RAM: memoria usada/disponivel calculada incorretamente.");
        for (int i = 0; i < MemoryRamHistory.Capacity + 10; i++)
            history.Add(new MemoryRamSample(DateTime.UtcNow, 8 * GiB, GiB));
        if (history.Samples.Count != MemoryRamHistory.Capacity ||
            history.ConfirmedReclaimedBytes != 0)
            throw new Exception("RAM: historico ilimitado ou inventou limpeza.");
        if (WindowsMemoryDetails.Bytes(1024, 4096) != 4194304 ||
            WindowsMemoryDetails.Bytes(ulong.MaxValue, 4096) != 0 ||
            WindowsMemoryDetails.Bytes(1000, 0) != 0)
            throw new Exception("RAMMap: conversao de paginas de memoria deve impedir overflow.");
        var current = MemoryRamReader.Capture();
        if (current is null || current.TotalBytes == 0 ||
            current.AvailableBytes > current.TotalBytes)
            throw new Exception("RAM: leitura local do Windows invalida.");
        Console.WriteLine("OK: RAM, limite de amostras e limpeza nao inventada.");
    }

    private static void TestMemoryPanel(MainForm form)
    {
        var graph = Descendants(form).OfType<MemoryRamChart>().Single();
        if (!graph.Visible ||
            graph.ContextMenuStrip?.Items.Cast<ToolStripItem>().Any(x=>x.Text=="Abrir Gerenciador de Tarefas")!=true ||
            Descendants(form).OfType<Button>().All(x => x.Name != "MemoryAutoOptimization") ||
            Descendants(form).OfType<Button>().All(x => x.Name != "MemoryManualOptimization") ||
            Descendants(form).OfType<Label>().All(x => x.Name != "MemoryCandidates"))
            throw new Exception("RAM: grafico ou acesso a Tarefas do Windows ausente.");
        const ulong GiB = 1073741824UL;
        int samplesBefore = graph.SampleCount;
        form.PreviewMemoryRamForTests(new MemoryRamSample(DateTime.UtcNow, 8 * GiB, 2 * GiB));
        form.PreviewMemoryRamForTests(new MemoryRamSample(DateTime.UtcNow, 8 * GiB, 3 * GiB));
        Application.DoEvents();
        if (graph.SampleCount != Math.Min(MemoryRamHistory.Capacity, samplesBefore + 2) ||
            !Descendants(form).OfType<Label>().Any(x => x.Name == "MemoryAvailable" && x.Text.Contains("3,00") || x.Name == "MemoryAvailable" && x.Text.Contains("3.00")) ||
            !Descendants(form).OfType<Label>().Any(x => x.Name == "MemoryCleaned" && x.Text.Contains("0 KB")))
            throw new Exception("RAM: dados inconsistentes: pontos=" + graph.SampleCount +
                ", disponivel=" + Descendants(form).OfType<Label>().FirstOrDefault(x => x.Name == "MemoryAvailable")?.Text +
                ", liberada=" + Descendants(form).OfType<Label>().FirstOrDefault(x => x.Name == "MemoryCleaned")?.Text);
        Console.WriteLine("OK: grafico de RAM, valores e botao do Windows.");
    }

    private static void TestStartupBounds()
    {
        if (StartupWindowSizing.ValidationMatrix.Length != 21)
            throw new Exception("A matriz precisa de 21 resolucoes.");
        foreach(var (name,resolution) in StartupWindowSizing.ValidationMatrix.Concat(
            new[]{("PC FRACO",new Size(1440,900))}))
        {
            var area=new Rectangle(100,64,resolution.Width,resolution.Height-48);
            int expected=resolution.Height>=1080?60:resolution.Height>=720?80:90;
            if(StartupWindowSizing.BasePercent(resolution.Height)!=expected)
                throw new Exception($"Faixa de janela incorreta: {name}");
            foreach(int scale in new[]{90,100,110})
            {
                var opening=StartupWindowSizing.Fit(area,resolution.Height,scale);
                int W(int n)=>Math.Clamp((int)(((long)n*expected*scale+5000L)/10000L),1,n);
                if(opening.Size!=new Size(W(area.Width),W(area.Height))||
                    opening.X!=area.Left+(area.Width-opening.Width)/2||
                    opening.Y!=area.Top+(area.Height-opening.Height)/2||!area.Contains(opening))
                    throw new Exception($"Dimensão fixa incorreta: {name} escala {scale}: {opening}");
                if(StartupWindowSizing.AllowedMinimum(opening)!=opening.Size||
                    StartupWindowSizing.MaximumSizeFor(area,resolution.Height,scale)!=opening.Size)
                    throw new Exception($"Limites de tamanho fixo incorretos: {name}");
                var recovered=StartupWindowSizing.KeepVisible(new Rectangle(-3000,-3000,9000,9000),
                    area,resolution.Height,scale);
                if(recovered.Size!=opening.Size||!area.Contains(recovered)||
                    StartupWindowSizing.KeepVisible(opening,area,resolution.Height,scale)!=opening)
                    throw new Exception($"Recuperação de monitor incorreta: {name}");
            }
            var standard = StartupWindowSizing.Fit(area, resolution.Height);
            foreach (bool left in new[] { false, true })
            foreach (bool top in new[] { false, true })
            foreach (int scale in new[] { 90, 100, 110 })
            {
                Size target = StartupWindowSizing.MaximumSizeFor(area, resolution.Height, scale);
                var snapped = StartupWindowSizing.SnapCorner(standard, target, area, resolution.Height, left, top);
                if (snapped.Scale != scale || snapped.Bounds.Size != target || !area.Contains(snapped.Bounds))
                    throw new Exception($"Arraste fora dos tamanhos admitidos: {name}/{scale}");
                var raw = new Rectangle(left ? standard.Right - target.Width : standard.Left,
                    top ? standard.Bottom - target.Height : standard.Top, target.Width, target.Height);
                if (area.Contains(raw) && raw != snapped.Bounds)
                    throw new Exception($"Arraste perdeu a âncora de um canto: {name}/{scale}");
            }
            var smallest = StartupWindowSizing.SnapCorner(standard, new Size(-100, -100), area, resolution.Height, false, false);
            var largest = StartupWindowSizing.SnapCorner(standard, new Size(50000, 50000), area, resolution.Height, true, true);
            if (smallest.Scale != 90 || largest.Scale != 110 ||
                !area.Contains(smallest.Bounds) || !area.Contains(largest.Bounds))
                throw new Exception($"Arraste não respeitou os limites extremos: {name}");
            Console.WriteLine($"Fit OK {name}: {resolution.Width}x{resolution.Height} faixa={expected}%");
        }
    }

    private static void TestWorkspaceProportions()
    {
        foreach (int dpi in new[] { 96, 120, 144, 168, 192, 240, 288 })
        foreach (int height in new[] { 480, 560, 680, 900, 1100 })
        {
            var (header, log) = StartupWindowSizing.WorkspaceRows(height, dpi);
            if (header <= 0 || log < 95 || height - header - log < 140)
                throw new Exception($"Layout sem registro legivel ou area de ferramentas: {height} dpi={dpi}, header={header}, log={log}");
            if (dpi == 96 && height >= 560 && log < 130)
                throw new Exception($"Registro demasiadamente fino: {height}, log={log}");
        }
        Console.WriteLine("OK: proporcoes de registro/cabecalho em 100%, 125%, 150% e 200%.");
    }

    internal static bool FullyVisible(Control control)
    {
        Rectangle bounds = control.RectangleToScreen(control.ClientRectangle);
        for (Control? parent = control.Parent; parent != null && parent is not Form; parent = parent.Parent)
            if (!parent.RectangleToScreen(parent.ClientRectangle).Contains(bounds))
            {
                Console.WriteLine($"CLIP {control.Text} tela={bounds} pai={parent.GetType().Name} area={parent.RectangleToScreen(parent.ClientRectangle)}");
                return false;
            }
        return bounds.Width > 0 && bounds.Height > 0;
    }

    static IEnumerable<Control> Descendants(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (Control nested in Descendants(child)) yield return nested;
        }
    }
}
