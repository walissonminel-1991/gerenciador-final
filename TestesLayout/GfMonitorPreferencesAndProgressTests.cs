using System.Windows.Forms;
using GerenciadorAplicativos;

internal static class GfMonitorPreferencesAndProgressTests
{
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Preferências/progresso Monitor GF: " + message);
    }

    internal static void Run()
    {
        var dir = Directory.CreateTempSubdirectory("gf-monitor-config-fixture-");
        try
        {
            string path = Path.Combine(dir.FullName, "monitor.json");
            File.WriteAllText(path, "{\"Version\":1,\"Enabled\":true}");
            Require(GfResourceMonitorPreferencesStore.Load(path) == GfResourceMonitorPreferences.Default,
                "configuração incompleta não pode ativar o monitor");
            var selected = GfResourceMonitorPreferences.Default with { Enabled = true, X = -120, Y = 30, OpacityPercent = 85 };
            Require(GfResourceMonitorPreferencesStore.TrySave(path, selected) &&
                GfResourceMonitorPreferencesStore.Load(path) == selected, "preferência completa preservada");
            string valid = File.ReadAllText(path);
            File.WriteAllText(path, "{\"Version\":1,\"Enabled\":true,\"Expanded\":false,\"AlwaysOnTop\":false,\"OpacityPercent\":85,\"SnapToEdges\":true,\"X\":-120,\"Y\":30}");
            Require(GfResourceMonitorPreferencesStore.Load(path) == selected, "migração estrita v1 para v2 com fixação segura");
            var customized = selected with { Fixed = false, ScalePercent = 135, MonitorTheme = V269Theme.Claro, AlwaysOnTop = true };
            Require(GfResourceMonitorPreferencesStore.TrySave(path,customized) &&
                GfResourceMonitorPreferencesStore.Load(path) == customized, "tema, escala, fixação e sobreposição persistem");
            File.WriteAllText(path,valid.Replace("\"Fixed\":true","\"Fixed\":null"));
            Require(GfResourceMonitorPreferencesStore.Load(path) == GfResourceMonitorPreferences.Default,"fixação inválida rejeitada");
            File.WriteAllText(path, valid.Insert(1, "\"Enabled\":false,"));
            Require(GfResourceMonitorPreferencesStore.Load(path) == GfResourceMonitorPreferences.Default,
                "chave duplicada rejeitada");
            File.WriteAllText(path, valid.Replace("\"OpacityPercent\":85", "\"OpacityPercent\":\"85\""));
            Require(GfResourceMonitorPreferencesStore.Load(path) == GfResourceMonitorPreferences.Default,
                "tipo inválido não ativa o monitor");
        }
        finally { dir.Delete(recursive: true); }

        foreach (var theme in Enum.GetValues<V269Theme>())
        {
            var colors = GfMeterScale.Colors(theme);
            foreach (var (percent, color) in new[] { (0, colors.Red), (35, colors.Yellow), (100, colors.Blue) })
            {
                var operation = GfUniversalMeter.Operation(percent, GfMeterState.Running, true, theme);
                Require(operation.Color == color && operation.ScaleKind == GfMeterKind.InvertedProgress &&
                    operation.Fraction == percent / 100d && operation.State == GfMeterState.Running,
                    "progresso de operação usa a escala invertida e o percentual real");
            }
            var initial = GfUniversalMeter.Update(new(UpdateStage.Downloading, 10, 100), theme);
            Require(initial.ScaleKind == GfMeterKind.InvertedProgress &&
                initial.Color == GfMeterScale.ScaleColor(GfMeterKind.InvertedProgress,10,theme),
                "download inicia na faixa vermelha, não na azul");
            var success = GfUniversalMeter.Operation(null,GfMeterState.Success,true,theme);
            Require(success.Color == colors.Green && success.Fraction == 1 && success.Immediate,
                "verde somente após confirmação do motor");
            var downloading = GfUniversalMeter.Update(new(UpdateStage.Downloading, 100, 100), theme);
            Require(downloading.Fraction == 1 && downloading.State == GfMeterState.Running &&
                downloading.Color == GfMeterScale.Colors(theme).Blue, "100% dos bytes não confirma instalação");
            Require(GfUniversalMeter.Update(new(UpdateStage.Confirmed), theme).State == GfMeterState.Success,
                "sucesso somente após confirmação");
            foreach (var stage in new[] { UpdateStage.Pending, UpdateStage.Blocked, UpdateStage.Failed,
                UpdateStage.Cancelled, UpdateStage.AuthorizationDeclined })
                Require(GfUniversalMeter.Update(new(stage), theme).Fraction is null,
                    "estado terminal não confirmado sem progresso fictício: " + stage);
            Require(GfUniversalMeter.Uninstall(UninstallStage.Cleaning, theme).State == GfMeterState.Indeterminate,
                "limpeza de resíduos não informa percentual inventado");
            Require(GfUniversalMeter.Uninstall(UninstallStage.Finished, theme).State == GfMeterState.Success,
                "desinstalação finalizada tem estado explícito");
            foreach (var stage in new[] { UninstallStage.Partial, UninstallStage.Pending, UninstallStage.Failed, UninstallStage.Cancelled })
                Require(GfUniversalMeter.Uninstall(stage, theme).Fraction is null,
                    "desinstalação incompleta nunca equivale a 100%: " + stage);
        }

        using var host = new Form();
        using var bar = new GfDynamicProgressBar { Width = 180, Height = 10 };
        host.Controls.Add(bar); host.Show(); Application.DoEvents();
        var frame = GfMeterScale.Frame(GfMeterKind.Progress, null, V269Theme.AzulGf, state: GfMeterState.Indeterminate);
        bar.Configure(V269Theme.AzulGf, true);
        bar.Present(frame, "fixture");
        Require(bar.IsAnimationRunning(), "indeterminado visível anima");
        bar.Configure(V269Theme.AzulGf, false);
        Require(!bar.IsAnimationRunning(), "desativar animação para o timer");
        bar.Configure(V269Theme.AzulGf, true);
        bar.Present(frame, "fixture");
        Require(bar.IsAnimationRunning(), "reapresentar frame idêntico não congela animação");
        bar.Configure(V269Theme.Dark, true);
        Require(bar.IsAnimationRunning(), "troca de tema mantém indeterminado");
        bar.Hide(); Require(!bar.IsAnimationRunning(), "barra oculta não anima");
        bar.Show(); Require(bar.IsAnimationRunning(), "barra visível restaura animação");
        const System.Reflection.BindingFlags handleFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var destroy = typeof(Control).GetMethod("DestroyHandle",handleFlags)!;
        var recreate = typeof(Control).GetMethod("RecreateHandle",handleFlags)!;
        recreate.Invoke(bar,[]);
        Require(bar.IsHandleCreated,"REC-METER-HWND: HWND recriado pelo ciclo WinForms");
        Require(bar.Visible,"REC-METER-HWND: visibilidade preservada pelo ciclo WinForms");
        Require(bar.IsAnimationRunning(),"REC-METER-HWND: indeterminado retoma na recriação");
        bar.Configure(V269Theme.Dark,false);
        recreate.Invoke(bar,[]);
        Require(bar.IsHandleCreated && bar.Visible && !bar.IsAnimationRunning(),
            "REC-METER-HWND: preferência sem animação preservada na recriação");
        bar.Configure(V269Theme.Dark,true);
        bar.Present(GfMeterScale.Frame(GfMeterKind.Progress, null, V269Theme.Dark, state: GfMeterState.Success), "concluído");
        Require(!bar.IsAnimationRunning(), "conclusão confirmada encerra timer");
        int invalidations = 0;
        bar.Invalidated += (_, _) => invalidations++;
        bar.Configure(V269Theme.Dark, true);
        Require(invalidations == 0 && !bar.IsAnimationRunning(),
            "REC-METER-CONFIG: configuração equivalente não repinta nem reinicia timer");
        bar.Configure(V269Theme.Dark, false);
        Require(invalidations > 0 && !bar.IsAnimationRunning(),
            "REC-METER-CONFIG: alteração real desliga e reapresenta");
        invalidations = 0;
        bar.Configure(V269Theme.Dark, false);
        Require(invalidations == 0 && !bar.IsAnimationRunning(),
            "REC-METER-CONFIG: repetir animação desligada não repinta");
        bar.Configure(V269Theme.Claro, false);
        Require(invalidations > 0 && bar.CurrentFrame.State == GfMeterState.Success,
            "REC-METER-CONFIG: tema novo repinta sem mudar resultado confirmado");
        bar.Configure(V269Theme.Claro, true);
        bar.Present(GfMeterScale.Frame(GfMeterKind.Progress, null, V269Theme.Claro,
            state: GfMeterState.Indeterminate), "consulta");
        Require(bar.IsAnimationRunning(), "REC-METER-CONFIG: indeterminado continua animado");
        invalidations = 0;
        bar.Configure(V269Theme.Claro, true);
        Require(invalidations == 0 && bar.IsAnimationRunning(),
            "REC-METER-CONFIG: configuração equivalente conserva animação ativa");
        destroy.Invoke(bar,[]);
        Require(!bar.IsHandleCreated && !bar.IsAnimationRunning(),"REC-METER-HWND: sem HWND animação parada");
        bar.Present(frame,"fixture sem handle");
        Require(!bar.IsAnimationRunning(),"REC-METER-HWND: reapresentar sem HWND não reinicia timer");
        Console.WriteLine("PASS REC-METER-CONFIG: invalidação e estados sintéticos.");
        host.Close();
    }
}
