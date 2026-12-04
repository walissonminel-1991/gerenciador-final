using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GerenciadorAplicativos;

internal static class GfResourceMonitorTests
{
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Monitor GF: " + message);
    }
    private static IEnumerable<Control> All(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (Control descendant in All(child)) yield return descendant;
        }
    }

    // DrawToBitmap registra uma superfície retangular, não prova o recorte
    // do HWND. Consultar somente a região dos nossos próprios controles.
    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetWindowRgn(IntPtr hwnd, IntPtr region);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PtInRegion(IntPtr region, int x, int y);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr handle);

    private static void VerifyNativeRoundedRegion(Control control, string name)
    {
        Require(control.Visible && control.IsHandleCreated && control.Width > 4 && control.Height > 4,
            "geometria nativa inválida: " + name);
        var region = control.Region;
        Require(region is not null, "região gerenciada ausente: " + name);
        Point[] corners = [new(0, 0), new(control.Width - 1, 0),
            new(0, control.Height - 1), new(control.Width - 1, control.Height - 1)];
        Point center = new(control.Width / 2, control.Height / 2);
        Require(corners.All(p => !region!.IsVisible(p)) && region!.IsVisible(center),
            "recorte gerenciado não arredondado: " + name);
        IntPtr native = CreateRectRgn(0, 0, 0, 0);
        Require(native != IntPtr.Zero, "alocação de região de teste");
        try
        {
            int kind = GetWindowRgn(control.Handle, native);
            Require(kind is 2 or 3, "HWND não possui região válida: " + name);
            Require(corners.All(p => !PtInRegion(native, p.X, p.Y)) &&
                PtInRegion(native, center.X, center.Y), "recorte Win32 divergente: " + name);
        }
        finally { DeleteObject(native); }
    }

    private static void VerifyRoundedRegions(GfResourceMonitorForm form)
    {
        VerifyNativeRoundedRegion(form, "janela");
        var palette = V269VisualTokens.ForTheme(form.CapturePreferences(false).MonitorTheme);
        Require(form.BackColor == palette.Card,
            "a cor de destaque deve ser desenhada no contorno interno, sem preencher o recorte");
        var logos = All(form).OfType<GfMonitorLogoLabel>().Where(x => x.Visible).ToArray();
        Require(logos.Length == 1, "modo ativo possui exatamente um logo");
        VerifyNativeRoundedRegion(logos[0], "logo GF");
    }

    private static Rectangle CaptureBounds(Control control, Form form, Bitmap bitmap) =>
        Rectangle.Intersect(new Rectangle(form.PointToClient(control.PointToScreen(Point.Empty)), control.Size),
            new Rectangle(Point.Empty, bitmap.Size));

    private static int MatchingPixels(Bitmap bitmap, Rectangle area, Color foreground)
    {
        int count = 0;
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                var p = bitmap.GetPixel(x, y);
                if (Math.Abs(p.R - foreground.R) + Math.Abs(p.G - foreground.G) + Math.Abs(p.B - foreground.B) < 65)
                    count++;
            }
        return count;
    }

    private static void VerifyExpandedCapture(GfResourceMonitorForm form, Bitmap bitmap)
    {
        var all = All(form).Where(x => x.Visible).ToArray();
        var bars = all.OfType<GfDynamicProgressBar>().ToArray();
        Require(bars.Length == 6, "expandido exige seis barras");
        // A decisão visual final do proprietário exclui a legenda inteira,
        // inclusive sua linha e a altura antes reservada a ela.
        var expanded = all.OfType<TableLayoutPanel>().Single(x => x.Name == "MonitorExpandedLayout");
        int Scaled(int px) => Math.Max(1, (int)Math.Round(px * form.DeviceDpi / 96d));
        Require(form.ClientSize == new Size(Scaled(552), Scaled(186)),
            "expandido sem legenda deve medir 552 x 186 em 96 DPI");
        Require(expanded.RowCount == 2 && expanded.RowStyles.Count == 2 &&
            expanded.Controls.Count == 2 && expanded.GetControlFromPosition(0, 0) is TableLayoutPanel &&
            expanded.GetControlFromPosition(0, 1) is TableLayoutPanel,
            "somente cabeçalho e painéis, sem linha ou controle de legenda");
        Require(!all.Any(x => x.GetType().Name == "GfMonitorLegend" ||
            x.AccessibleName == "Escalas cromáticas de utilização e temperatura"),
            "legenda cromática não pode reaparecer");
        (string Name, string Value)[] expected = [
            ("Utilização CPU", "14%"), ("Utilização RAM", "42%"),
            ("Utilização GPU", "12%"), ("Utilização VRAM", "15%"),
            ("Temperatura CPU", "48°C"), ("Temperatura GPU", "46°C")
        ];
        foreach (var metric in expected)
        {
            var labels = all.OfType<Label>().Where(x => x.AccessibleName == metric.Name).ToArray();
            var matchingBars = bars.Where(x => x.AccessibleName == metric.Name).ToArray();
            Require(labels.Length == 1 && labels[0].Text == metric.Value && matchingBars.Length == 1,
                "métrica expandida ausente ou duplicada: " + metric.Name);
            var label = labels[0]; var bar = matchingBars[0];
            var labelArea = CaptureBounds(label, form, bitmap);
            var barArea = CaptureBounds(bar, form, bitmap);
            Require(labelArea.Width > 0 && labelArea.Height > 0 && barArea.Width > 0 && barArea.Height > 0,
                "métrica expandida fora da captura: " + metric.Name);
            Require(MatchingPixels(bitmap, labelArea, label.ForeColor) >= 5,
                "valor expandido não renderizado: " + metric.Name);
            Require(MatchingPixels(bitmap, barArea, bar.CurrentFrame.Color) >= 5,
                "preenchimento de barra ausente: " + metric.Name);
        }
    }

    // Gate de pixels: um PNG com os painéis presentes mas sem texto não passa.
    private static void VerifyCompactCapture(GfResourceMonitorForm form, Bitmap bitmap)
    {
        int Scaled(int px) => Math.Max(1, (int)Math.Round(px * form.DeviceDpi / 96d));
        Require(form.ClientSize == new Size(Scaled(552), Scaled(38)), "dimensões do compacto preservadas");
        var labels = All(form).OfType<Label>().Where(x => x.Name.StartsWith("MonitorCompactMetric", StringComparison.Ordinal)).ToArray();
        Require(labels.Length == 5 && labels.All(x => x.Visible && x.Width > 0 && x.Height > 0), "compacto exige cinco métricas visíveis");
        Require(All(form).OfType<GfMonitorGlyph>().Count(x => x.Visible) == 5, "compacto exige cinco pictogramas");
        Require(All(form).OfType<Button>().Count(x => x.Visible) == 2, "compacto exige expandir e fechar");
        string[] expected = ["CPU 14%", "GPU 12%", "RAM 42%", "CPU 48°C", "GPU 46°C"];
        Require(expected.All(x => labels.Any(l => l.Text == x)), "compacto deve apresentar os cinco valores da fixture");
        foreach (var label in labels)
        {
            Require(label is GfMonitorCompactLabel compact && compact.Fits(label.Text) &&
                compact.Fits(label.Text.StartsWith("RAM") ? "RAM 100%" :
                    label.Text.EndsWith("°C") ? label.Text[..3] + " 150°C" : label.Text[..3] + " 100%"),
                "compacto deve acomodar valor de três dígitos sem truncar");
            var box = Rectangle.Intersect(new Rectangle(form.PointToClient(label.PointToScreen(Point.Empty)), label.Size),
                new Rectangle(Point.Empty, bitmap.Size));
            Require(box.Width > 0 && box.Height > 0, "métrica fora da janela");
            var foreground = label.ForeColor;
            int pixels = 0;
            for (int y = box.Top; y < box.Bottom; y++)
                for (int x = box.Left; x < box.Right; x++)
                {
                    var p = bitmap.GetPixel(x, y);
                    if (Math.Abs(p.R - foreground.R) + Math.Abs(p.G - foreground.G) + Math.Abs(p.B - foreground.B) < 65) pixels++;
                }
            Require(pixels >= 5, "captura sem texto renderizado: " + label.Name);
        }
    }

    private static double Contrast(Color foreground, Color background)
    {
        static double Linear(byte value)
        {
            double x = value / 255d;
            return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
        }
        static double Luminance(Color c) => 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
        double a = Luminance(foreground), b = Luminance(background);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static void VerifyContrast(V269Theme theme)
    {
        Color background = V269VisualTokens.ForTheme(theme).Card;
        var (blue, green, yellow, red) = GfMeterScale.InkColors(theme);
        var fill = GfMeterScale.Colors(theme);
        Require(fill.Blue == Color.FromArgb(0,162,232) &&
            fill.Green == Color.FromArgb(34,177,76) &&
            fill.Red == Color.FromArgb(237,28,36) &&
            fill.Yellow == Color.FromArgb(255,223,0),
            "preenchimentos semânticos opacos independentes do tema");
        if (theme == V269Theme.Dark)
            Require(red == Color.FromArgb(242, 116, 126), "vermelho de texto Dark preservado");
        foreach (var kind in new[] { GfMeterKind.Usage, GfMeterKind.InvertedProgress, GfMeterKind.Temperature })
            for (int i = 0; i <= 10_000; i++)
                Require(Contrast(GfMeterScale.InkScaleColor(kind, i / 100d, theme), background) >= 4.5,
                    $"contraste {theme}/{kind}/{i / 100d:F2}%");
        foreach (var (a, b) in new[] { (blue, green), (green, yellow), (yellow, red), (yellow, blue) })
        {
            var cuts = new SortedSet<double> { 0, 1 };
            foreach (var (x, y) in new[] { (a.R, b.R), (a.G, b.G), (a.B, b.B) })
                if (x != y)
                    for (int k = Math.Min(x, y); k < Math.Max(x, y); k++)
                        cuts.Add((k + 0.5 - x) / (y - x));
            double? previous = null;
            foreach (double t in cuts)
            {
                Require(Contrast(GfMeterScale.Mix(a, b, t), background) >= 4.5, "contraste RGB no limite de arredondamento");
                if (previous is double start)
                    Require(Contrast(GfMeterScale.Mix(a, b, (start + t) / 2), background) >= 4.5, "contraste RGB intermediário");
                previous = t;
            }
        }
        // Uma transição ampla percorre a escala, não o segmento azul/vermelho.
        Require(GfMeterScale.ScaleColor(GfMeterKind.Usage, 60, theme) == fill.Green &&
            GfMeterScale.ScaleColor(GfMeterKind.Usage, 75, theme) == fill.Yellow &&
            GfMeterScale.InkScaleColor(GfMeterKind.Usage,60,theme) == green &&
            GfMeterScale.Frame(GfMeterKind.Temperature, 70, theme, 95).ScalePosition == 60 &&
            GfMeterScale.Frame(GfMeterKind.InvertedProgress, 35, theme).Color == fill.Yellow,
            "trajetória de cor e posição térmica");
    }

    private static void VerifyPreferences()
    {
        var defaults = GfResourceMonitorPreferences.Default;
        Require(!defaults.Enabled && defaults.OpacityPercent == 100, "monitor opcional por padrão");
        var invalid = defaults with { OpacityPercent = 2, X = int.MaxValue, Y = 10 };
        Require(invalid.Normalize().OpacityPercent == 40 && invalid.Normalize().X is null,
            "limitar transparência e rejeitar coordenadas absurdas");
        var work = new Rectangle(-1440, 0, 1440, 900);
        Require(GfResourceMonitorPreferences.Fit(new Point(-1440, 880), new Size(552, 186), work, 10) ==
            new Point(-1440, 714), "reencaixar após mudança de modo ou tela");
        var folder = Path.Combine(Path.GetTempPath(), "gf-monitor-fixture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "monitor.json");
        try
        {
            var selected = defaults with { Enabled = true, Expanded = true, AlwaysOnTop = true, OpacityPercent = 75, X = -600, Y = 100 };
            Require(GfResourceMonitorPreferencesStore.TrySave(path, selected), "persistir apenas preferências locais");
            Require(GfResourceMonitorPreferencesStore.Load(path) == selected, "restaurar preferências");
            File.WriteAllText(path, "{invalid");
            Require(GfResourceMonitorPreferencesStore.Load(path) == defaults, "configuração inválida deve falhar fechada");
            File.WriteAllText(path, new string('x', 4097));
            Require(GfResourceMonitorPreferencesStore.Load(path) == defaults, "limite de tamanho");
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    private static void VerifyScale()
    {
        using var form=new GfResourceMonitorForm();
        form.Show(); Application.DoEvents();
        var p=GfResourceMonitorPreferences.Default with { Enabled=true, Fixed=false, AlwaysOnTop=true };
        foreach(V269Theme theme in Enum.GetValues<V269Theme>())
        foreach(int scale in new[]{100,125,150,100})
        {
            form.ApplyPreferences(p with { MonitorTheme=theme,ScalePercent=scale });
            foreach(bool expanded in new[]{false,true})
            {
                form.SetExpanded(expanded); Application.DoEvents();
                int effective=GfResourceMonitorPreferences.FitScale(scale,form.DeviceDpi,
                    Screen.FromPoint(form.Location).WorkingArea.Size) ?? throw new InvalidOperationException("Runner sem área mínima para fixture visual.");
                Require(form.EffectiveScalePercent==effective,"escala efetiva respeita área útil");
                int S(int n)=>Math.Max(1,(int)Math.Round(n*form.DeviceDpi*effective/9600d));
                Require(form.ClientSize==new Size(S(552),S(expanded?186:38)), "escala lógica e DPI sem deriva");
                if(expanded)
                {
                    var bars=All(form).OfType<GfDynamicProgressBar>().Where(x=>x.Visible).ToArray();
                    Require(bars.Length==6 && bars.All(x=>x.Height==S(9)&&x.Width>0),"seis barras proporcionais");
                    Require(All(form).OfType<TableLayoutPanel>().Single(x=>x.Name=="MonitorExpandedLayout").RowCount==2,
                        "escala não reintroduz legenda");
                }
                else
                {
                    var metrics=All(form).OfType<GfMonitorCompactLabel>().Where(x=>x.Visible).ToArray();
                    Require(metrics.Length==5 && metrics.All(x=>x.Fits(x.Name is "MonitorCompactMetric4" or "MonitorCompactMetric5" ?
                        x.Text[..3]+" 150°C" : x.Text[..3]+" 100%")),
                        "escala conserva valores de três dígitos");
                }
                Require(form.CapturePreferences(true).ScalePercent==scale,"escala persistível");
                VerifyRoundedRegions(form);
            }
        }
        form.Close();
    }

    private static void VerifyPlacementRecovery()
    {
        Require(GfResourceMonitorPreferences.FitScale(150,192,new Size(1440,900))==130,
            "DPI alto limita escala à largura útil");
        Require(GfResourceMonitorPreferences.FitScale(150,96,new Size(1920,1080))==150 &&
            GfResourceMonitorPreferences.FitScale(100,192,new Size(1000,900)) is null,
            "área suficiente preserva preferência; insuficiente não promete encaixe");
        var area=new Rectangle(-1440,0,1440,900);
        using var form=new GfResourceMonitorForm(workArea:_=>area);
        var p=GfResourceMonitorPreferences.Default with { Enabled=true,Fixed=false,AlwaysOnTop=true,
            ScalePercent=150,Expanded=true,X=-1200,Y=300 };
        form.ApplyPreferences(p);
        form.Show(); Application.DoEvents();
        Require(form.PlacementAvailable && form.CapturePreferences(true).ScalePercent==150,
            "preferência inicial de escala");
        area=new Rectangle(0,0,Math.Max(1,(int)Math.Round(552d*form.DeviceDpi*110/9600d)),
            Math.Max(1,(int)Math.Round(186d*form.DeviceDpi*150/9600d)));
        Require(form.RecoverPlacement() && form.EffectiveScalePercent==110 &&
            area.Contains(form.Bounds) && form.CapturePreferences(true).ScalePercent==150,
            "tela removida ou reduzida: posição recuperada, tamanho solicitado preservado");
        int changes=0;
        form.ModeChanged+=(_,_)=>changes++;
        for(int i=0;i<100;i++)Require(form.RecoverPlacement(),"recuperação estável");
        Require(changes==0,"estado estável não grava novamente");
        area=new Rectangle(0,0,1,1);
        Require(!form.RecoverPlacement() && !form.PlacementAvailable &&
            form.CapturePreferences(true).ScalePercent==150,"sem área mínima não truncar preferência");
        area=new Rectangle(0,0,Math.Max(1,(int)Math.Round(552d*form.DeviceDpi*150/9600d))+10,
            Math.Max(1,(int)Math.Round(186d*form.DeviceDpi*150/9600d))+10);
        Require(form.RecoverPlacement() && form.EffectiveScalePercent==150 &&
            area.Contains(form.Bounds),"retorno da área útil restaura escala escolhida");
        form.Close();
        Console.WriteLine("OK Monitor GF: escala efetiva, recuperação de posição e preferência preservada.");
    }

    private static void VerifyMultiGpuPresentation()
    {
        const string name="GPU dedicada — adaptador de teste com nome comercial extenso";
        foreach(var theme in Enum.GetValues<V269Theme>())
        {
            using var form=new GfResourceMonitorForm();
            form.Configure(theme,false);form.Show();Application.DoEvents();
            var now=DateTimeOffset.UtcNow;
            form.Present(new GfResourceMonitorSnapshot(now,14,92,42,50,48,61,
                GpuIdentity:"fixture GPU dedicada",GpuDisplayName:name));
            foreach(bool expanded in new[]{false,true})
            {
                form.SetExpanded(expanded);Application.DoEvents();
                var labels=All(form).OfType<Label>().Where(x=>x.Visible).ToArray();
                if(expanded)
                {
                    var title=labels.Single(x=>x.Text=="Monitor GF · "+name);
                    Require(title.AutoEllipsis&&title.Width>0&&title.Height>=title.Font.Height,
                        "cabeçalho multi-GPU com elipse e altura legível");
                }
                else
                {
                    var gpu=labels.Single(x=>x.Name=="MonitorCompactMetric1");
                    Require(gpu.Text=="GPU 92%"&&gpu.AccessibleDescription?.Contains(name)==true&&
                        gpu is GfMonitorCompactLabel compact&&compact.Fits(gpu.Text),
                        "compacto preserva métrica e identidade acessível");
                }
                Require(labels.Any(x=>x.AccessibleDescription?.Contains(name)==true),
                    "identidade acessível permanece no modo ativo");
                VerifyRoundedRegions(form);
            }
            form.Close();
        }
    }

    internal static void Run()
    {
        VerifyMultiGpuPresentation();
        VerifyScale();
        VerifyPlacementRecovery();
        foreach (V269Theme theme in Enum.GetValues<V269Theme>())
        {
            VerifyContrast(theme);
            var (blue, green, yellow, red) = GfMeterScale.Colors(theme);
            Require(GfMeterScale.UsageColor(0, theme) == blue && GfMeterScale.UsageColor(40, theme) == blue &&
                GfMeterScale.UsageColor(60, theme) == green && GfMeterScale.UsageColor(75, theme) == yellow &&
                GfMeterScale.UsageColor(100, theme) == red, "âncoras cromáticas da utilização");
            Require(GfMeterScale.UsageColor(50, theme) == GfMeterScale.Mix(blue, green, .5), "interpolação contínua");
            Require(GfMeterScale.ThermalIndex(75, 80) > GfMeterScale.ThermalIndex(75, 100),
                "mesma temperatura deve respeitar limite de cada componente");
            Require(GfMeterScale.ThermalIndex(80, 80) == 100 && GfMeterScale.ThermalIndex(100, 100) == 100,
                "limite real deve chegar ao vermelho");
            Require(GfMeterScale.Frame(GfMeterKind.Temperature, 80, theme, 80).Immediate &&
                !GfMeterScale.Frame(GfMeterKind.Temperature, 80, theme).Immediate,
                "não inferir limite crítico quando desconhecido");
            Require(GfMeterScale.Frame(GfMeterKind.Usage, double.NaN, theme).Fraction is null &&
                GfMeterScale.Frame(GfMeterKind.Usage, 105, theme).Fraction is null &&
                GfMeterScale.Frame(GfMeterKind.Usage, 0, theme).Fraction == 0,
                "distinguir zero medido de ausente/inválido");
            Require(GfMeterScale.Frame(GfMeterKind.InvertedProgress, 100, theme).Color != green &&
                GfMeterScale.Frame(GfMeterKind.InvertedProgress, null, theme, state: GfMeterState.Success).Color == green &&
                GfMeterScale.Frame(GfMeterKind.Progress, 100, theme).State == GfMeterState.Running,
                "sucesso deve vir do motor, não do percentual");
            Require(GfMeterScale.Frame(GfMeterKind.Progress, null, theme, state: GfMeterState.Indeterminate).Fraction is null &&
                GfMeterScale.Frame(GfMeterKind.Progress, null, theme, state: GfMeterState.Failed).Color == red &&
                GfMeterScale.Frame(GfMeterKind.Progress, 50, theme, state: GfMeterState.Cancelled).Fraction is null,
                "estados de operação independentes");
        }

        var now = DateTimeOffset.UtcNow;
        var filter = new GfMeterSmoother();
        Require(filter.Update(30, now, GfMeterKind.Usage, 3) == 30, "primeira leitura real");
        double? smooth = filter.Update(90, now.AddSeconds(1), GfMeterKind.Usage, 3);
        Require(smooth is > 30 and < 90, "suavização temporal EMA");
        Require(filter.Update(1, now, GfMeterKind.Usage, 3) == smooth, "ignorar amostra fora de ordem");
        Require(filter.Update(null, now.AddSeconds(2), GfMeterKind.Usage, 3) is null &&
            filter.Update(20, now.AddSeconds(3), GfMeterKind.Usage, 3) == 20, "perda de sensor reinicia filtro");
        filter.Reset();
        filter.Update(60, now, GfMeterKind.Temperature, 3, 80);
        Require(filter.Update(80, now.AddSeconds(1), GfMeterKind.Temperature, 3, 80) == 80,
            "limite térmico confirmado tem prioridade imediata");

        var sample = new LiveHardwareSample(now, MonitorReading<double>.Available(24, "fixture"),
            MonitorReading<double>.Unavailable("fixture"), new MemoryRamSample(now.UtcDateTime, 1000, 580),
            MonitorReading<TimeSpan>.Unavailable("fixture"), LiveHardwareSensors.Unavailable);
        var snapshot = GfResourceMonitorAdapter.FromCounters(sample);
        Require(snapshot.CpuPercent == 24 && snapshot.RamPercent == 42 && snapshot.GpuPercent is null &&
            snapshot.CpuTemperature is null && snapshot.VramPercent is null, "adaptador reutiliza CPU/RAM sem inventar GPU/sensores");

        Require(GfResourceMonitorAdapter.IsFresh(now.AddSeconds(-9), now) &&
            !GfResourceMonitorAdapter.IsFresh(now.AddSeconds(-11), now) &&
            !GfResourceMonitorAdapter.IsFresh(now.AddSeconds(6), now), "validar tempo de cada fonte");
        var oldMemory = sample with { Memory = new MemoryRamSample(now.AddSeconds(-30).UtcDateTime, 1000, 580) };
        Require(GfResourceMonitorAdapter.FromCounters(oldMemory).RamPercent is null, "não renovar RAM obsoleta");
        VerifyPreferences();

        // Somente snapshots sintéticos: testar cadência sem esperar 10 s,
        // sem consultar hardware e sem criar um segundo temporizador.
        using(var idle=new GfResourceMonitorForm())
        {
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var timer=(System.Windows.Forms.Timer)typeof(GfResourceMonitorForm)
                .GetField("_freshness",flags)!.GetValue(idle)!;
            var arrived=typeof(GfResourceMonitorForm).GetField("_arrivedTick",flags)!;
            idle.Show();Application.DoEvents();
            Require(!timer.Enabled,"REC-MON-IDLE: janela sem amostra não precisa de tick");
            idle.Present(snapshot with {CapturedAtUtc=DateTimeOffset.UtcNow});
            Require(timer.Enabled,"REC-MON-IDLE: nova leitura reativa expiração");
            idle.Hide();
            Require(!timer.Enabled,"REC-MON-IDLE: janela oculta suspende timer");
            idle.Show();
            Require(timer.Enabled,"REC-MON-IDLE: snapshot válido ao restaurar");
            idle.Hide();arrived.SetValue(idle,Environment.TickCount64-11_000L);
            idle.Show();
            Require(!timer.Enabled,"REC-MON-IDLE: leitura vencida não reativa timer");
            idle.ResetForSnapshotGeneration();
            idle.Present(snapshot with {CapturedAtUtc=DateTimeOffset.UtcNow});
            Require(timer.Enabled,"REC-MON-IDLE: nova geração volta a expirar");
            idle.ResetForSnapshotGeneration();
            Require(!timer.Enabled,"REC-MON-IDLE: reset encerra timer");
            idle.Close();
        }

        using var form = new GfResourceMonitorForm();
        form.Show();
        Application.DoEvents();
        foreach (V269Theme theme in Enum.GetValues<V269Theme>())
        {
            form.Configure(theme, false);
            form.SetExpanded(false);
            Application.DoEvents();
            Require(All(form).OfType<GfDynamicProgressBar>().Count(x => x.Visible) == 0,
                "compacto não deve ter barras");
            int compactHeight = form.ClientSize.Height;
            form.SetExpanded(true);
            Application.DoEvents();
            Require(form.ClientSize.Height > compactHeight &&
                All(form).OfType<GfDynamicProgressBar>().Count(x => x.Visible) == 6,
                "expandido deve ter quatro barras de uso e duas térmicas");
            Require(All(form).OfType<GfDynamicProgressBar>().All(x => x.Width > 0 && x.Height > 0),
                "barras precisam ter geometria válida nos três temas");
            Require(!All(form).OfType<Label>().Any(x => x.Text.Contains("Disco") || x.Text.Contains("GHz") ||
                x.Text.Contains("GB") || x.Text.Contains("atividade", StringComparison.OrdinalIgnoreCase)),
                "métricas excluídas reapareceram");
        }
        form.Present(snapshot with { CapturedAtUtc = now.AddMinutes(-1), CpuPercent = 99 });
        Require(!All(form).OfType<Label>().Any(x => x.Text == "99%"), "rejeitar amostra obsoleta");
        form.Present(snapshot);
        Require(All(form).OfType<Label>().Any(x => x.Text == "24%") &&
            All(form).OfType<Label>().Any(x => x.Text == "42%"), "apresentação de valores reais adaptados");
        // Fixture de GPU: declarar instantes de origem, sem emprestar o relógio da CPU.
        var gpuAt = now.AddSeconds(1);
        form.Present(snapshot with { CapturedAtUtc = gpuAt, GpuPercent = 80, VramPercent = 90, GpuTemperature = 70,
            MetricTimes = snapshot.MetricTimes! with { Gpu = gpuAt, Vram = gpuAt, GpuTemperature = gpuAt } });
        Require(!All(form).OfType<Label>().Any(x => x.Text == "80%" || x.Text == "90%" || x.Text == "70°C"),
            "não aceitar GPU sem identidade");
        gpuAt = now.AddSeconds(2);
        form.Present(snapshot with { CapturedAtUtc = gpuAt, GpuPercent = 80, VramPercent = 90,
            GpuTemperature = 70, GpuIdentity = "fixture selecionada",
            MetricTimes = snapshot.MetricTimes! with { Gpu = gpuAt, Vram = gpuAt, GpuTemperature = gpuAt } });
        Require(All(form).OfType<Label>().Any(x => x.Text == "80%") &&
            All(form).OfType<Label>().Any(x => x.Text == "90%") &&
            All(form).OfType<Label>().Any(x => x.Text == "70°C"), "fixture explícita de GPU identificada");
        // Capturas sintéticas de UI, sem consultar ou identificar hardware real.
        // LayoutCaptures já é publicado pela CI existente; nenhuma alteração de workflow.
        Directory.CreateDirectory("LayoutCaptures");
        foreach (V269Theme theme in Enum.GetValues<V269Theme>())
        {
            using var preview = new GfResourceMonitorForm();
            preview.Configure(theme, false);
            preview.Show();
            preview.Present(new GfResourceMonitorSnapshot(DateTimeOffset.UtcNow, 14, 12, 42, 15,
                48, 46, CpuThermalLimit: 95, GpuThermalLimit: 85, GpuIdentity: "fixture visual"));
            foreach (bool expanded in new[] { false, true })
            {
                preview.SetExpanded(expanded);
                Application.DoEvents();
                Require(preview.ClientSize.Width > 0 && preview.ClientSize.Height > 0, "captura com área válida");
                using var bitmap = new Bitmap(preview.ClientSize.Width, preview.ClientSize.Height);
                preview.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                VerifyRoundedRegions(preview);
                if (expanded) VerifyExpandedCapture(preview, bitmap);
                else VerifyCompactCapture(preview, bitmap);
                bitmap.Save(Path.Combine("LayoutCaptures", $"MonitorGF-{theme}-{(expanded ? "Expandido" : "Compacto")}.png"),
                    System.Drawing.Imaging.ImageFormat.Png);
            }
            preview.Close();
        }
        form.Close();
        Console.WriteLine("OK Monitor GF: regiões gerenciada e Win32, logo e pixels dos seis valores/barras nos três temas.");
        Console.WriteLine("OK Monitor GF: seis métricas, três temas, interpolação, limites, ausência e progresso.");
    }
}
