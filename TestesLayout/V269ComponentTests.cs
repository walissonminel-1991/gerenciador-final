using System.Drawing;
using System.Windows.Forms;
using GerenciadorAplicativos;

/// <summary>
/// Somente componentes visuais isolados: nenhuma consulta ou ação no Windows.
/// Não acoplar a MainForm, que será integrada exclusivamente pelo WORK.
/// </summary>
internal static class V269ComponentTests
{
    internal static void Run(Form host, V269Shell shell)
    {
        VerifyLastTabsFontLifetime();
        VerifySystemSwitchPresentation(host);
        VerifyToolCardGraphicsState();
        VerifyMemoryChartSnapshot(host);
        VerifyToolbarPressLifetime();
        VerifyAdaptiveToolbarBudget();
        VerifyAdaptiveToolbarSortMenu();
        VerifyNavigationViewportBudget();
        VerifyDeferredPageLifetime();
        VerifyAppSortViewportClip(host);
        VerifySearchAppearanceIdempotence(host);
        VerifyWrappedCleanupCaption();
        VerifyCleanupGlyphState();
        VerifyStartupCardMeasure();
        VerifyCleanupDiskPaintLifetime();
        using var update = new V269ActionButton(V269ActionKind.Atualizar);
        using var remove = new V269ActionButton(V269ActionKind.Remover);
        host.Controls.Add(update);
        host.Controls.Add(remove);

        int updateClicks = 0, removeClicks = 0;
        update.Click += (_, _) => updateClicks++;
        remove.Click += (_, _) => removeClicks++;
        Check(!update.Enabled && !remove.Enabled &&
            !update.TabStop && !remove.TabStop,
            "Ações devem nascer bloqueadas e sem ativação por teclado.");

        foreach (V269Theme theme in Enum.GetValues<V269Theme>())
        {
            // Contagens são acumuladas entre temas; medir contra o valor
            // imediatamente anterior ao acionamento bloqueado.
            int clicksBeforeUpdate = updateClicks;
            int clicksBeforeRemove = removeClicks;
            update.ApplyState(false, theme);
            remove.ApplyState(false, theme);
            Check(!update.Enabled && !remove.Enabled &&
                !update.TabStop && !remove.TabStop,
                "Ações não permitidas devem permanecer desabilitadas.");
            Check(update.BackColor == V269VisualTokens.ActionBackground(theme, V269ActionKind.Atualizar, false) &&
                remove.BackColor == V269VisualTokens.ActionBackground(theme, V269ActionKind.Remover, false),
                "Estado neutro deve ser visível independentemente da ação.");
            Check(update.ForeColor == V269VisualTokens.ActionColor(theme, V269ActionKind.Atualizar, false) &&
                remove.ForeColor == V269VisualTokens.ActionColor(theme, V269ActionKind.Remover, false),
                "Cores de ações não permitidas devem corresponder aos tokens.");
            Check(update.AccessibleName?.Contains("não pode", StringComparison.Ordinal) == true &&
                remove.AccessibleName?.Contains("não pode", StringComparison.Ordinal) == true,
                "Leitor de tela deve anunciar a indisponibilidade binária.");
            update.PerformClick(); remove.PerformClick();
            Check(updateClicks == clicksBeforeUpdate &&
                removeClicks == clicksBeforeRemove,
                $"Botão bloqueado não pode disparar Click ({theme}): " +
                $"atualizar={updateClicks}/{clicksBeforeUpdate}, " +
                $"remover={removeClicks}/{clicksBeforeRemove}.");

            update.ApplyState(true, theme);
            remove.ApplyState(true, theme);
            Check(update.Enabled && remove.Enabled && update.TabStop && remove.TabStop,
                "Ação permitida deve estar habilitada e acessível pelo teclado.");
            Check(update.BackColor != remove.BackColor &&
                update.BackColor != V269VisualTokens.ActionBackground(theme, V269ActionKind.Atualizar, false),
                "Verde e vermelho disponíveis devem diferir do neutro.");
            Check(update.ForeColor == V269VisualTokens.ActionColor(theme, V269ActionKind.Atualizar, true) &&
                remove.ForeColor == V269VisualTokens.ActionColor(theme, V269ActionKind.Remover, true),
                "Cores de ícone disponíveis não corresponderam aos tokens.");
            Check(update.AccessibleName?.Contains(": pode", StringComparison.Ordinal) == true &&
                remove.AccessibleName?.Contains(": pode", StringComparison.Ordinal) == true,
                "Leitor de tela deve anunciar a permissão binária.");
            update.PerformClick(); remove.PerformClick();
        }
        Check(updateClicks == 3 && removeClicks == 3,
            "Eventos de componentes permitidos devem funcionar uma vez por acionamento.");
        update.ApplyState(false, V269Theme.Dark);
        remove.ApplyState(false, V269Theme.Dark);
        update.PerformClick(); remove.PerformClick();
        Check(updateClicks == 3 && removeClicks == 3,
            "Revogação de elegibilidade deve impedir cliques posteriores.");
        host.Controls.Remove(update);
        host.Controls.Remove(remove);

        using var appearance = new V269AppearancePanel();
        host.Controls.Add(appearance);
        int changed = 0;
        appearance.AppearanceChanged += (_, _) => changed++;
        Check(appearance.GetOptions() == V269AppearanceOptions.Default,
            "Aparência deve iniciar em Azul GF, 100% e animações ligadas.");
        Check(appearance.Controls.Find("V269UiScale", true).OfType<TrackBar>().Single().Minimum == 90 &&
            appearance.Controls.Find("V269TextScale", true).OfType<TrackBar>().Single().Maximum == 115,
            "Barras devem manter os intervalos aprovados.");
        Check(appearance.Controls.Find("V269ThemeChoice", true)
            .OfType<ComboBox>().Single().DropDownStyle == ComboBoxStyle.DropDownList,
            "Tema deve ser uma seleção fechada, sem texto arbitrário.");

        appearance.SetOptions(new V269AppearanceOptions(V269Theme.Dark, 110, 115, false));
        Check(appearance.GetOptions() == new V269AppearanceOptions(V269Theme.Dark, 110, 115, false) &&
            changed == 0, "Aplicação programática de preferências não pode disparar eventos.");
        Check(appearance.Controls.Find("V269UiPercent", true).Single().Text == "110%" &&
            appearance.Controls.Find("V269TextPercent", true).Single().Text == "115%",
            "Indicadores precisam exibir os valores efetivos.");
        Check(!appearance.GetOptions().CanAnimate(reducedMotion: false),
            "Animações desligadas não podem ser ativadas.");
        appearance.SetOptions(new V269AppearanceOptions(V269Theme.Claro, 1, 500, true));
        Check(appearance.GetOptions().InterfacePercent == 90 &&
            appearance.GetOptions().TextPercent == 115 && changed == 0,
            "Preferências devem respeitar limites sem eventos espúrios.");
        Check(!appearance.GetOptions().CanAnimate(reducedMotion: true) &&
            appearance.GetOptions().CanAnimate(reducedMotion: false),
            "Movimento reduzido deve prevalecer sobre a opção visual.");
        var uiScale = appearance.Controls.Find("V269UiScale", true)
            .OfType<TrackBar>().Single();
        uiScale.Value = 96;
        Check(changed == 1 && appearance.GetOptions().InterfacePercent == 96,
            "Mudança pelo usuário deve publicar exatamente um evento.");
        var themeChoice = appearance.Controls.Find("V269ThemeChoice", true)
            .OfType<ComboBox>().Single();
        themeChoice.SelectedIndex = 0;
        Check(changed == 2 && appearance.GetOptions().Theme == V269Theme.AzulGf,
            "Seleção de tema deve atualizar somente as preferências visuais.");
        Check(uiScale.AccessibleName == "Tamanho da interface" &&
            appearance.Controls.Find("V269TextScale", true).Single().AccessibleName == "Tamanho dos textos",
            "As escalas devem ter nomes acessíveis.");
        // Vinculação apenas visual: muda tema/escalas do shell ao editar
        // controles de aparência, sem reconstruir views ou mexer no painel.
        var pageBeforeBinding = shell.SelectedPage;
        var panelBeforeBinding = shell.RightPane.Current;
        using (var binder = new V269AppearanceBinder(shell, appearance))
        {
            Check(shell.Theme == V269Theme.AzulGf && shell.InterfaceScalePercent == 96 &&
                shell.TextScalePercent == 115,
                "Conexão inicial deve refletir o estado real dos controles.");
            binder.SetOptions(new V269AppearanceOptions(V269Theme.Dark, 110, 114, false));
            Check(shell.Theme == V269Theme.Dark && shell.InterfaceScalePercent == 110 &&
                shell.TextScalePercent == 114 &&
                appearance.GetOptions().AnimationsEnabled == false,
                "Alteração programática deve sincronizar os dois controles nativos.");
            themeChoice.SelectedIndex = 2;
            Check(shell.Theme == V269Theme.Claro &&
                shell.SelectedPage == pageBeforeBinding &&
                ReferenceEquals(shell.RightPane.Current, panelBeforeBinding),
                "Trocar tema no controle deve preservar página e estado do painel.");
            uiScale.Value = 103;
            Check(shell.InterfaceScalePercent == 103 && shell.TextScalePercent == 114,
                "Slider de interface deve atualizar o shell sem alterar a escala de texto.");
            var textSlider = appearance.Controls.Find("V269TextScale", true)
                .OfType<TrackBar>().Single();
            textSlider.Value = 94;
            Check(shell.TextScalePercent == 94 && shell.InterfaceScalePercent == 103,
                "Slider de texto deve atualizar o shell sem alterar a geometria.");
        }
        var themeAfterDispose = shell.Theme;
        var uiAfterDispose = shell.InterfaceScalePercent;
        // Após Dispose, alterar controles de verdade, não só SetOptions
        // (que suprime eventos por definição).
        themeChoice.SelectedIndex = 0;
        uiScale.Value = 100;
        Check(shell.Theme == themeAfterDispose && shell.InterfaceScalePercent == uiAfterDispose,
            "Dispose deve desconectar eventos reais sem assinaturas penduradas.");
        host.Controls.Remove(appearance);

        Check(V269VisualTokens.ForTheme(V269Theme.Dark).Sidebar == ColorTranslator.FromHtml("#1b1e21") &&
            V269VisualTokens.ForTheme(V269Theme.Dark).Content == ColorTranslator.FromHtml("#202327") &&
            V269VisualTokens.ForTheme(V269Theme.Dark).Card == ColorTranslator.FromHtml("#2b2e33") &&
            V269VisualTokens.ForTheme(V269Theme.Dark).Text == ColorTranslator.FromHtml("#d2d7dc") &&
            V269VisualTokens.ForTheme(V269Theme.Claro).Sidebar == ColorTranslator.FromHtml("#d5eaf9"),
            "Tokens de superfície devem preservar a referência visual V2.6.9.");

        // A auditoria usa as cores efetivamente pintadas, não apenas ForeColor
        // do Button. A seleção do HTML tem duas exceções de contraste
        // documentadas; não alterar a arte congelada silenciosamente.
        foreach (var theme in Enum.GetValues<V269Theme>())
        {
            var p=V269VisualTokens.ForTheme(theme);
            var inventory=V269VisualTokens.InventoryPalette(theme);
            var selected=V269VisualTokens.InventorySelection(theme);
            var nav=V269VisualTokens.NavigationSelection(theme);
            var ink=V269VisualTokens.NavigationPaintInk(theme,true);
            double navMin=Math.Min(V269VisualTokens.ContrastRatio(ink,nav.First),
                V269VisualTokens.ContrastRatio(ink,nav.Last));
            foreach(var surface in new[]{p.Card,p.Content,p.Sidebar,p.RightPanel})
            {
                Check(V269VisualTokens.ContrastRatio(p.Text,surface)>=4.5,"texto principal no tema "+theme);
                Check(V269VisualTokens.ContrastRatio(p.SecondaryText,surface)>=4.5,"texto secundário no tema "+theme);
            }
            Check(V269VisualTokens.ContrastRatio(inventory.Ink,inventory.Row)>=4.5 &&
                V269VisualTokens.ContrastRatio(inventory.Ink,inventory.Alternate)>=4.5 &&
                V269VisualTokens.ContrastRatio(V269VisualTokens.InventoryRowInk(theme,true),selected.First)>=4.5 &&
                V269VisualTokens.ContrastRatio(V269VisualTokens.InventoryRowInk(theme,true),selected.Last)>=4.5,
                "inventário normal/alternado/selecionado mantém legibilidade");
            Check(ink.A==255 && nav.First.A==255 && nav.Last.A==255,
                "texto e estado selecionado não recebem opacidade decorativa");
            Console.WriteLine(FormattableString.Invariant(
                $"V269-COLOR-AUDIT theme={theme} nav_selected_min={navMin:F3} gate={(navMin>=4.5?"PASS":"REFERENCE_CONFLICT")}"));
        }

        Console.WriteLine("PASS UI-V269-COMPONENTES: 3 temas, pode/não pode, botões, preferências e acessibilidade.");
    }

    // Eventos sintéticos do próprio controle; não simulam input físico nem
    // conectam a barra a qualquer operação de manutenção.
    private static void VerifyAdaptiveToolbarBudget()
    {
        // Exercita os limites exatos em unidades físicas, sem depender de monitor.
        foreach (int scale in new[] { 1, 2, 3 })
        foreach (bool details in new[] { false, true })
        {
            int v=115*scale, s=140*scale, o=170*scale, d=82*scale;
            int threshold=v+s+o+(details?d:0);
            for(int width=1;width<=threshold+100*scale;width++)
            {
                var p=V269AdaptiveToolbar.Measure(width,v,s,o,d,207*scale,details);
                if(p.Mode==V269AdaptiveToolbar.Mode.Inline)
                    Check(p.Verify>=v && p.Sort>=o && width-p.Verify-p.Sort-p.Details>=s,
                        "toolbar inline preserva as larguras mínimas");
                else if(p.Mode==V269AdaptiveToolbar.Mode.Overflow)
                    Check(p.SortInMenu && p.More>0 && p.Rows==1 &&
                        width-p.Verify-p.Details-p.More>=s,
                        "Priority+ mantém busca, consulta e detalhes, sem cortar o menu");
                else if(p.Mode==V269AdaptiveToolbar.Mode.TwoRows)
                    Check(!p.SortInMenu && width-p.Verify>=Math.Max(s,o) && p.Rows==2,
                        "toolbar em duas linhas preserva os filtros");
                else Check(p.Rows==(details?4:3) && p.SortInMenu==(width<o),
                    "toolbar estreita conserva todos os comandos");
            }
            Check(V269AdaptiveToolbar.Measure(threshold,v,s,o,d,207*scale,details).Mode==
                V269AdaptiveToolbar.Mode.Inline,"transição inline no limite exato");
            Check(V269AdaptiveToolbar.Measure(threshold-1,v,s,o,d,207*scale,details).Mode!=
                V269AdaptiveToolbar.Mode.Inline,"transição antes do corte");
        }
    }

    private static void VerifyDeferredPageLifetime()
    {
        using var shell = new V269Shell();
        int builds=0, untouched=0, changes=0;
        using var home=new Panel();
        shell.SetPageContent(V269Page.Inicio,home);
        shell.RegisterDeferredPage(V269Page.Drivers,()=>
        {
            builds++;
            Check(shell.SelectedPage==V269Page.Inicio,"fábrica roda antes de publicar seleção");
            return new Panel();
        });
        shell.RegisterDeferredPage(V269Page.Reparo,()=>{untouched++;return new Panel();});
        Check(builds==0 && shell.PageContent(V269Page.Drivers) is null,"registro não monta controles");
        shell.NavigationChanged+=(_,e)=>
        {
            changes++;
            Check(shell.PageContent(e.Page) is not null,"evento observa view materializada");
        };
        shell.SelectPage(V269Page.Drivers);
        var view=shell.PageContent(V269Page.Drivers);
        shell.SelectPage(V269Page.Inicio);
        shell.SelectPage(V269Page.Drivers);
        Check(builds==1 && untouched==0 && changes==3 &&
            ReferenceEquals(view,shell.PageContent(V269Page.Drivers)),"reentrada reutiliza a view; outras fábricas não executam");
    }

    private static void VerifyNavigationViewportBudget()
    {
        for (int available = 1; available <= 800; available++)
        foreach (int minimum in new[] { 30, 44, 65 })
        {
            const int fixedHeight = 42, count = 8;
            int requested = Math.Min(58, Math.Max(20, (available - fixedHeight) / count));
            var plan = V269Shell.NavigationViewport(available, fixedHeight, count, requested, minimum);
            Check(plan.RowHeight >= minimum && plan.RowHeight >= requested &&
                plan.RequiredHeight == fixedHeight + count * plan.RowHeight &&
                plan.Scroll == (plan.RequiredHeight > available),
                "navegação preserva o piso dimensional antes de acionar rolagem");
        }
    }

    private static void VerifyAdaptiveToolbarSortMenu()
    {
        using var sort = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        sort.Items.AddRange(["Nome", "Instalados recentemente", "Ordem manual"]);
        sort.SelectedIndex = 0;
        int events = 0;
        sort.SelectedIndexChanged += (_, _) => events++;
        using (var menu = V269AdaptiveToolbar.CreateSortMenu(sort))
        {
            var options = menu.Items.OfType<ToolStripMenuItem>().ToArray();
            Check(options.Length == 3 && options[0].Checked, "menu usa opções reais e seleção atual");
            options[2].PerformClick();
            Check(sort.SelectedIndex == 2 && events == 1, "menu aciona o handler original exatamente uma vez");
        }
        using (var menu = V269AdaptiveToolbar.CreateSortMenu(sort))
            Check(menu.Items.OfType<ToolStripMenuItem>().Last().Checked, "menu reabre com seleção preservada");
        sort.Enabled = false;
        using (var menu = V269AdaptiveToolbar.CreateSortMenu(sort))
            Check(menu.Items.OfType<ToolStripMenuItem>().All(i => !i.Enabled),
                "transbordo não contorna bloqueio da ordenação");
    }

    private static void VerifyToolbarPressLifetime()
    {
        using var button = new V269AppToolbarButton("Verificar", true);
        var type = typeof(V269AppToolbarButton);
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        bool Pressed() => (bool)type.GetField("_pressed", flags)!.GetValue(button)!;
        void Mouse(string method, MouseButtons which) =>
            type.GetMethod(method, flags)!.Invoke(button, [new MouseEventArgs(which, 1, 5, 5, 0)]);
        foreach (var theme in Enum.GetValues<V269Theme>())
        {
            button.ApplyOptions(V269AppearanceOptions.Default with { Theme = theme });
            Mouse("OnMouseDown", MouseButtons.Right);
            Check(!Pressed(), "REC-TOOLBAR-PRESS: botão direito não pressiona ação");
            Mouse("OnMouseDown", MouseButtons.Left);
            Check(Pressed(), "REC-TOOLBAR-PRESS: botão esquerdo inicia estado visual");
            Mouse("OnMouseUp", MouseButtons.Right);
            Check(Pressed(), "REC-TOOLBAR-PRESS: soltar direito não encerra esquerdo");
            Mouse("OnMouseUp", MouseButtons.Left);
            Check(!Pressed(), "REC-TOOLBAR-PRESS: soltar esquerdo limpa estado");
            Mouse("OnMouseDown", MouseButtons.Left);
            button.Capture = false;
            type.GetMethod("OnMouseCaptureChanged", flags)!.Invoke(button, [EventArgs.Empty]);
            Check(!Pressed(), "REC-TOOLBAR-PRESS: perda de captura limpa estado");
            Mouse("OnMouseDown", MouseButtons.Left);
            button.Enabled = false;
            Check(!Pressed(), "REC-TOOLBAR-PRESS: desabilitação limpa estado");
            Mouse("OnMouseDown", MouseButtons.Left);
            Check(!Pressed(), "REC-TOOLBAR-PRESS: desabilitado não assume estado pressionado");
            button.Enabled = true;
            Check(!Pressed(), "REC-TOOLBAR-PRESS: reabilitação não restaura pressão antiga");
        }
        Console.WriteLine("PASS REC-TOOLBAR-PRESS: estado sintético nos três temas.");
    }

    private static void VerifyAppSortViewportClip(Form host)
    {
        using var viewport = new Panel { Bounds = new Rectangle(0, 0, 100, 50) };
        using var combo = new V269AppSortCombo { Bounds = new Rectangle(70, 0, 100, 24) };
        combo.Items.AddRange(["Nome", "Instalados recentemente"]);
        combo.SelectedIndex = 1;
        host.Controls.Add(viewport);
        viewport.Controls.Add(combo);
        try
        {
            _ = combo.Handle;
            var paint = typeof(V269AppSortCombo).GetMethod("PaintClosed",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            foreach (var theme in Enum.GetValues<V269Theme>())
            {
                combo.ApplyOptions(V269AppearanceOptions.Default with { Theme = theme });
                var visible = combo.VisibleAppSortBounds();
                Check(visible.X == 0 && visible.Width == 30 && visible.Height > 0,
                    "REC-APP-SORT-CLIP: respeitar a borda do viewport");
                using var image = new Bitmap(combo.Width, combo.Height);
                using (var graphics = Graphics.FromImage(image))
                {
                    graphics.Clear(Color.Magenta);
                    // Um clip anterior mais restrito não pode ser ampliado.
                    graphics.SetClip(new Rectangle(0, 0, 20, combo.Height));
                    paint.Invoke(combo, [graphics]);
                }
                Check(image.GetPixel(10, combo.Height / 2).ToArgb() != Color.Magenta.ToArgb(),
                    "REC-APP-SORT-CLIP: região visível continua pintada");
                for (int x = 20; x < image.Width; x++)
                    for (int y = 0; y < image.Height; y++)
                        Check(image.GetPixel(x, y).ToArgb() == Color.Magenta.ToArgb(),
                            "REC-APP-SORT-CLIP: não pintar fora do clip original");
                Check(combo.SelectedIndex == 1 && combo.DropDownStyle == ComboBoxStyle.DropDownList,
                    "REC-APP-SORT-CLIP: preservar seleção e controle nativo");
            }
            combo.Left = viewport.Width + 1;
            Check(combo.VisibleAppSortBounds().IsEmpty,
                "REC-APP-SORT-CLIP: seletor inteiramente fora do viewport");
        }
        finally { host.Controls.Remove(viewport); }
        Console.WriteLine("PASS REC-APP-SORT-CLIP: recorte sintético nos três temas.");
    }

    private static void VerifySearchAppearanceIdempotence(Form host)
    {
        using var editor = new V269AppSearchEditor { Text = "sintético" };
        using var frame = new V269AppSearchBox(editor) { Dock = DockStyle.None, Bounds = new Rectangle(0, 0, 250, 42) };
        host.Controls.Add(frame);
        try
        {
            _ = frame.Handle; _ = editor.Handle;
            var initial = V269AppearanceOptions.Default;
            frame.ApplyOptions(initial);
            editor.Select(1, 3);
            var originalFont = editor.Font;
            float originalFontSize = originalFont.Size;
            var originalBounds = editor.Bounds;
            int frameInvalidations = 0, editorInvalidations = 0;
            frame.Invalidated += (_, _) => frameInvalidations++;
            editor.Invalidated += (_, _) => editorInvalidations++;
            frame.ApplyOptions(initial);
            Check(frameInvalidations == 0 && editorInvalidations == 0 &&
                ReferenceEquals(originalFont, editor.Font) && originalBounds == editor.Bounds,
                "REC-APP-SEARCH-IDEMPOTENT: opções equivalentes não repintam nem recriam fonte");
            var alternate = initial with { Theme = V269Theme.Dark, TextPercent = 110 };
            frame.ApplyOptions(alternate);
            Check(frameInvalidations > 0 && editorInvalidations > 0 && editor.Font.Size > originalFontSize,
                "REC-APP-SEARCH-IDEMPOTENT: mudança real conserva atualização de aparência");
            Check(editor.Text == "sintético" && editor.SelectionStart == 1 && editor.SelectionLength == 3,
                "REC-APP-SEARCH-IDEMPOTENT: preservar texto e seleção nativos");
            frameInvalidations = editorInvalidations = 0;
            frame.ApplyOptions(alternate);
            Check(frameInvalidations == 0 && editorInvalidations == 0,
                "REC-APP-SEARCH-IDEMPOTENT: segundo tema também é idempotente");
        }
        finally { host.Controls.Remove(frame); }
        Console.WriteLine("PASS REC-APP-SEARCH-IDEMPOTENT: invalidação sintética.");
    }

    private static void VerifyMemoryChartSnapshot(Form host)
    {
        using var chart = new MemoryRamChart { Bounds = new Rectangle(0,0,260,100) };
        host.Controls.Add(chart);
        try
        {
            _ = chart.Handle;
            var options=V269AppearanceOptions.Default;
            chart.ApplyOptions(options);
            var start=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
            var samples=Enumerable.Range(0,100).Select(i=>new MemoryRamSample(start.AddSeconds(i),100,40)).ToList();
            chart.SetSamples(samples);
            var field=typeof(MemoryRamChart).GetField("_samples",
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
            var snapshot=(MemoryRamSample[])field.GetValue(chart)!;
            Check(chart.SampleCount==90&&snapshot[0].At==start.AddSeconds(10),
                "REC-RAM-CHART: últimos 90 pontos em ordem");
            samples[10]=new MemoryRamSample(start,100,1);
            Check(snapshot[0].AvailableBytes==40,"REC-RAM-CHART: origem não altera cópia privada");
            samples[10]=new MemoryRamSample(start.AddSeconds(10),100,40);
            int invalidations=0;
            chart.Invalidated+=(_,_)=>invalidations++;
            chart.ApplyOptions(options);
            chart.SetSamples(samples);
            Check(invalidations==0&&ReferenceEquals(snapshot,field.GetValue(chart)),
                "REC-RAM-CHART: estado equivalente não aloca vetor nem repinta");
            samples[99]=new MemoryRamSample(start.AddMinutes(5),200,80);
            chart.SetSamples(samples);
            Check(invalidations==0&&snapshot[^1].TotalBytes==200&&snapshot[^1].At==start.AddMinutes(5),
                "REC-RAM-CHART: dados novos com percentual igual atualizam sem repintura");
            samples[99]=new MemoryRamSample(start.AddMinutes(6),200,40);
            chart.SetSamples(samples);
            Check(invalidations>0&&snapshot[^1].UsedPercent==80&&ReferenceEquals(snapshot,field.GetValue(chart)),
                "REC-RAM-CHART: percentual diferente repinta com vetor reutilizado");
            invalidations=0;
            chart.ApplyOptions(options with { Theme=V269Theme.Dark });
            Check(invalidations>0,"REC-RAM-CHART: tema diferente repinta");
            invalidations=0;
            chart.SetSamples(Array.Empty<MemoryRamSample>());
            Check(invalidations>0&&chart.SampleCount==0,"REC-RAM-CHART: limpar pontos repinta");
        }
        finally { host.Controls.Remove(chart); }
        Console.WriteLine("PASS REC-RAM-CHART: cópia limitada, reuso e invalidação sintéticos.");
    }

    private static void VerifyToolCardGraphicsState()
    {
        var paint=typeof(V269ToolCard).GetMethod("OnPaint",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
        foreach(var theme in Enum.GetValues<V269Theme>())
        {
            using var card=new V269CleanupCard("Fixture", "Somente desenho", 0) { Size=new Size(200,114) };
            card.ApplyOptions(V269AppearanceOptions.Default with { Theme=theme });
            using var bitmap=new Bitmap(300,180);
            using var graphics=Graphics.FromImage(bitmap);
            graphics.Clear(Color.Magenta);
            graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.None;
            graphics.TranslateTransform(12,18);
            var dirty=new Rectangle(8,8,150,80);
            graphics.SetClip(dirty);
            using var transform=graphics.Transform;
            var clip=graphics.ClipBounds;
            using var args=new PaintEventArgs(graphics,dirty);
            paint.Invoke(card,[args]);
            using var after=graphics.Transform;
            Check(graphics.SmoothingMode==System.Drawing.Drawing2D.SmoothingMode.None&&
                after.Elements.SequenceEqual(transform.Elements)&&graphics.ClipBounds==clip,
                "REC-TOOL-GDI: pintura não modifica estado do chamador");
            int changed=0;
            for(int y=0;y<bitmap.Height;y++)for(int x=0;x<bitmap.Width;x++)
                if(bitmap.GetPixel(x,y).ToArgb()!=Color.Magenta.ToArgb())
                {
                    Check(new Rectangle(20,26,150,80).Contains(x,y),"REC-TOOL-GDI: preservar recorte transladado");
                    changed++;
                }
            Check(changed>0,"REC-TOOL-GDI: cartão continua desenhado");
        }
        Console.WriteLine("PASS REC-TOOL-GDI: estado gráfico e recorte nos três temas.");
    }

    private static void VerifySystemSwitchPresentation(Form host)
    {
        using var toggle=new V269SystemSwitch("FixtureSwitch","Somente visual"){Size=new Size(60,28)};
        host.Controls.Add(toggle);
        try
        {
            _=toggle.Handle;
            var options=V269AppearanceOptions.Default;
            toggle.ApplyOptions(options);
            toggle.SetState(null);
            int invalidations=0,clicks=0;
            toggle.Invalidated+=(_,_)=>invalidations++;
            toggle.Click+=(_,_)=>clicks++;
            toggle.ApplyOptions(options);toggle.SetState(null);
            Check(invalidations==0&&toggle.AccessibleDescription=="Indisponível",
                "REC-SWITCH-IDEMPOTENT: repetição conserva estado sem pintura");
            toggle.SetState(true);
            Check(invalidations>0&&toggle.State==true&&toggle.AccessibleDescription=="Ativada",
                "REC-SWITCH-IDEMPOTENT: alteração real repinta e anuncia");
            invalidations=0;toggle.SetState(true);
            Check(invalidations==0,"REC-SWITCH-IDEMPOTENT: estado ativo repetido não repinta");
            toggle.SetState(false);
            Check(invalidations>0&&toggle.AccessibleDescription=="Desativada"&&clicks==0,
                "REC-SWITCH-IDEMPOTENT: mudança de apresentação não aciona comando");
            invalidations=0;
            toggle.ApplyOptions(options with { Theme=V269Theme.Dark });
            Check(invalidations>0,"REC-SWITCH-IDEMPOTENT: tema diferente repinta");
            using var bitmap=new Bitmap(100,60);
            using var graphics=Graphics.FromImage(bitmap);
            graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.None;
            graphics.TranslateTransform(5,7);
            graphics.SetClip(new Rectangle(0,0,40,28));
            using var before=graphics.Transform;
            var clip=graphics.ClipBounds;
            using var args=new PaintEventArgs(graphics,new Rectangle(0,0,40,28));
            typeof(V269SystemSwitch).GetMethod("OnPaint",System.Reflection.BindingFlags.Instance|
                System.Reflection.BindingFlags.NonPublic)!.Invoke(toggle,[args]);
            using var after=graphics.Transform;
            Check(graphics.SmoothingMode==System.Drawing.Drawing2D.SmoothingMode.None&&
                before.Elements.SequenceEqual(after.Elements)&&graphics.ClipBounds==clip,
                "REC-SWITCH-IDEMPOTENT: estado GDI do chamador preservado");
        }
        finally {host.Controls.Remove(toggle);}
        Console.WriteLine("PASS REC-SWITCH-IDEMPOTENT: estado, tema e GDI sintéticos.");
    }

    private static void VerifyLastTabsFontLifetime()
    {
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        using var card=new V269StartupCard("Fixture","Descrição","power","Consultar",false,null,false);
        using var heading=new V269ModuleHeading("Fixture","memory");
        foreach(var entry in new[]{(Control:(Control)card, Fields:new[]{"_titleFont","_hintFont"}),
            (Control:(Control)heading, Fields:new[]{"_ownedFont"})})
        {
            var fields=entry.Fields.Select(name=>entry.Control.GetType().GetField(name,flags)!).ToArray();
            var fonts=fields.Select(field=>(Font)field.GetValue(entry.Control)!).ToArray();
            Check(fonts.All(font=>font.GetHeight()>0),"REC-LASTTABS-FONT: fontes válidas antes do descarte");
            bool observed=false;
            entry.Control.Disposed+=(_,_) => observed=true;
            entry.Control.Dispose();
            Check(observed&&fields.All(field=>field.GetValue(entry.Control) is null),
                "REC-LASTTABS-FONT: referências próprias liberadas quando Dispose retorna");
            entry.Control.Dispose();
        }
        Console.WriteLine("PASS REC-LASTTABS-FONT: ordem e descarte idempotente sintéticos.");
    }

    private static void VerifyWrappedCleanupCaption()
    {
        using var button=new V269CleanupButton("Consultar detalhes do sistema", "document",wrapCaption:true);
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var cache=typeof(V269CleanupButton).GetField("_wrappedCaption",flags)!;
        var measure=typeof(V269CleanupButton).GetMethod("WrappedCaptionHeight",flags)!;
        const TextFormatFlags format=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|
            TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl;
        foreach(int scale in new[]{90,100,110})
        {
            button.ApplyOptions(V269AppearanceOptions.Default with {TextPercent=scale});
            foreach(int width in new[]{40,65,95,140})
            {
                int expected=TextRenderer.MeasureText(button.Text,button.Font,new Size(width,1000),format).Height;
                Check((int)measure.Invoke(button,[width])! ==expected,"REC-WRAP-CAPTION: medida original");
                var saved=cache.GetValue(button);
                Check((int)measure.Invoke(button,[width])! ==expected&&Equals(saved,cache.GetValue(button)),
                    "REC-WRAP-CAPTION: repetição preserva cache");
            }
        }
        button.Text="Outra legenda de comprimento diferente";
        int result=(int)measure.Invoke(button,[95])!;
        Check(result==TextRenderer.MeasureText(button.Text,button.Font,new Size(95,1000),format).Height,
            "REC-WRAP-CAPTION: texto atualizado");
        var font=(Font)typeof(V269CleanupButton).GetField("_font",flags)!.GetValue(button)!;
        Check(font.GetHeight()>0,"REC-WRAP-CAPTION: fonte válida antes do descarte");
        bool observed=false;
        button.Disposed+=(_,_)=>observed=true;
        button.Dispose();
        Check(observed&&cache.GetValue(button) is null&&typeof(V269CleanupButton).GetField("_font",flags)!.GetValue(button) is null,
            "REC-WRAP-CAPTION: cache e fonte liberados após Dispose");
        Console.WriteLine("PASS REC-WRAP-CAPTION: medidas, fonte e ciclo de vida sintéticos.");
    }

    private static void VerifyCleanupGlyphState()
    {
        foreach(var theme in Enum.GetValues<V269Theme>())
        foreach(string kind in new[]{"brush","folder","monitor","trash","cpu","power","bolt","memory","clock","cloud","document","apps","lock","download","check","search","shield","refresh","fallback"})
        {
            using var a=new Bitmap(64,64);
            using var b=new Bitmap(64,64);
            foreach(var bitmap in new[]{a,b})
            {
                using var g=Graphics.FromImage(bitmap);
                g.Clear(Color.Magenta);
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.None;
                g.TranslateTransform(4,6);
                g.SetClip(new Rectangle(0,0,40,40));
                using var before=g.Transform;
                var clip=g.ClipBounds;
                V269CleanupGlyph.Draw(g,kind,new Rectangle(2,2,32,32),theme);
                using var after=g.Transform;
                Check(before.Elements.SequenceEqual(after.Elements)&&g.ClipBounds==clip&&
                    g.SmoothingMode==System.Drawing.Drawing2D.SmoothingMode.None,"REC-GLYPH-STATE: contexto restaurado");
            }
            int drawn=0;
            for(int y=0;y<a.Height;y++)for(int x=0;x<a.Width;x++)
            {
                var pixel=a.GetPixel(x,y);
                Check(pixel==b.GetPixel(x,y),"REC-GLYPH-STATE: geometria repetida determinística");
                if(pixel.ToArgb()!=Color.Magenta.ToArgb())
                {
                    Check(new Rectangle(4,6,40,40).Contains(x,y),"REC-GLYPH-STATE: recorte preservado");
                    drawn++;
                }
            }
            Check(drawn>0,"REC-GLYPH-STATE: glifo visível");
        }
        Console.WriteLine("PASS REC-GLYPH-STATE: 19 glifos x 3 temas, estado e desenho repetido.");
    }

    private static void VerifyStartupCardMeasure()
    {
        using var card=new V269StartupCard("Aplicativo de exemplo","Descrição que precisa quebrar em várias linhas",
            "power","Desativar inicialização",true,null,false);
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var title=(Label)typeof(V269StartupCard).GetField("_title",flags)!.GetValue(card)!;
        var hint=(Label)typeof(V269StartupCard).GetField("_hint",flags)!.GetValue(card)!;
        var titleHeight=typeof(V269StartupCard).GetMethod("TitleHeight",flags)!;
        var hintHeight=typeof(V269StartupCard).GetMethod("HintHeight",flags)!;
        var desired=typeof(V269StartupCard).GetProperty("DesiredCommandWidth",flags)!;
        const TextFormatFlags f=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix;
        foreach(int scale in new[]{90,100,110})
        {
            card.ApplyOptions(V269AppearanceOptions.Default with {TextPercent=scale,InterfacePercent=scale});
            int S(int n)=>V269AppTable.Scale(n,scale,card.DeviceDpi);
            foreach(int width in new[]{160,240,320})
            {
                int a=Math.Max(S(25),TextRenderer.MeasureText(title.Text,title.Font,
                    new Size(Math.Max(1,width-S(12)*2-S(29)),1000),f).Height);
                int b=Math.Max(hint.Font.Height,TextRenderer.MeasureText(hint.Text,hint.Font,
                    new Size(Math.Max(1,width-S(12)*2),1000),f).Height)+S(3);
                int c=Math.Max(((V269CleanupButton)card.Command).RequiredCaptionWidth,
                    TextRenderer.MeasureText(card.Command.Text,card.Command.Font).Width+S(30));
                for(int pass=0;pass<2;pass++)
                    Check((int)titleHeight.Invoke(card,[width])! ==a&&(int)hintHeight.Invoke(card,[width])! ==b&&
                        (int)desired.GetValue(card)! ==c,"REC-STARTUP-MEASURE: equivalência de medidas");
            }
        }
        title.Text="Título diferente";
        hint.Text="Outra descrição";
        card.Command.Text="Abrir";
        int actual=card.HeightForWidth(200);
        Check(actual>0&&card.HeightForWidth(200)==actual,"REC-STARTUP-MEASURE: atualização estável");
        card.Dispose();
        foreach(string field in new[]{"_titleMeasure","_hintMeasure","_commandMeasure"})
            Check(typeof(V269StartupCard).GetField(field,flags)!.GetValue(card) is null,
                "REC-STARTUP-MEASURE: descartar cache "+field);
        Console.WriteLine("PASS REC-STARTUP-MEASURE: 9 combinações, repetição e descarte sintéticos.");
    }

    private static void VerifyCleanupDiskPaintLifetime()
    {
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        foreach(var theme in Enum.GetValues<V269Theme>())
        {
            using var card=new V269CleanupDiskCard("Fixture","50%","Livre: 50 GB",.5);
            card.ApplyOptions(V269AppearanceOptions.Default with {Theme=theme});
            card.Size=new Size(450,card.HeightForWidth(450));
            using var bitmap=new Bitmap(500,100);
            using var graphics=Graphics.FromImage(bitmap);
            graphics.Clear(Color.Magenta);
            graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.None;
            graphics.TranslateTransform(5,7);
            var dirty=new Rectangle(5,5,100,40);
            graphics.SetClip(dirty);
            using var before=graphics.Transform;
            var clip=graphics.ClipBounds;
            using var args=new PaintEventArgs(graphics,dirty);
            typeof(V269CleanupDiskCard).GetMethod("OnPaint",flags)!.Invoke(card,[args]);
            using var after=graphics.Transform;
            Check(graphics.SmoothingMode==System.Drawing.Drawing2D.SmoothingMode.None&&
                before.Elements.SequenceEqual(after.Elements)&&graphics.ClipBounds==clip,
                "REC-DISK-PAINT-LIFETIME: contexto preservado");
            int painted=0;
            for(int y=0;y<bitmap.Height;y++)for(int x=0;x<bitmap.Width;x++)
                if(bitmap.GetPixel(x,y).ToArgb()!=Color.Magenta.ToArgb())
                {
                    Check(new Rectangle(10,12,100,40).Contains(x,y),"REC-DISK-PAINT-LIFETIME: recorte");
                    painted++;
                }
            Check(painted>0,"REC-DISK-PAINT-LIFETIME: desenho real");
            var fields=new[]{"_nameFont","_dataFont"}.Select(n=>typeof(V269CleanupDiskCard).GetField(n,flags)!).ToArray();
            var fonts=fields.Select(f=>(Font)f.GetValue(card)!).ToArray();
            bool observed=false;
            card.Disposed+=(_,_)=>{
                if(observed)return;
                Check(fonts.All(f=>f.GetHeight()>0),"REC-DISK-PAINT-LIFETIME: fonte viva durante descarte");
                observed=true;
            };
            card.Dispose();
            Check(observed&&fields.All(f=>f.GetValue(card) is null),"REC-DISK-PAINT-LIFETIME: liberação final");
            card.Dispose();
            Check(fields.All(f=>f.GetValue(card) is null),"REC-DISK-PAINT-LIFETIME: descarte idempotente");
        }
        Console.WriteLine("PASS REC-DISK-PAINT-LIFETIME: GDI, fontes e descarte nos três temas.");
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("UI-V269-COMPONENTES: " + message);
    }
}
