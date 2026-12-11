using System.Reflection;
using System.Windows.Forms;
using GerenciadorAplicativos;

internal static class Work9NavigationTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    internal static void Run(Action<bool, string> check)
    {
        Work2MemorySamplingTests.Run(check);
        Work2CleanupPresentationTests.Run(check);
        Work2SettingsPersistenceTests.Run(check);
        Work2AppProjectionTests.Run(check);
        Work2AppCommandTests.Run(check);
        using var form = new MainForm(startServices: false, deferSystemForTests: true, deferCleanupForTests: true, deferSettingsForTests: true, deferAppProjectionForTests: true);
        form.Show(); Application.DoEvents();
        var nav = (V269Shell)typeof(MainForm).GetField("_nav", Private)!.GetValue(form)!;
        var inventory = (List<ProgramEntry>)typeof(MainForm).GetField("_installed", Private)!.GetValue(form)!;
        var listField = typeof(MainForm).GetField("_programList", Private)!;
        var command = typeof(MainForm).GetMethod("SetAppVerify", Private)!;
        var actions = typeof(MainForm).GetMethod("SetAppActionsEnabled", Private)!;
        var verifyField = typeof(MainForm).GetField("_checkUpdatesButton", Private)!;
        var render = typeof(MainForm).GetMethod("RenderPrograms", Private)!;
        var first = new ProgramEntry { Name = "GF synthetic old", InventoryId = "synthetic-old" };
        var latest = new ProgramEntry { Name = "GF synthetic current", InventoryId = "synthetic-current" };
        inventory.Add(first); render.Invoke(form, null);
        inventory.Clear(); inventory.Add(latest); render.Invoke(form, null);
        command.Invoke(form, ["Cancelar consulta", true]);
        actions.Invoke(form, [false]);
        check(nav.PageContent(V269Page.Aplicativos) is null && listField.GetValue(form) is null && verifyField.GetValue(form) is null && inventory.Count == 1,
            "Inventário e comandos atualizados sem criar view");
        nav.SelectPage(V269Page.Aplicativos);
        var appPage = nav.PageContent(V269Page.Aplicativos);
        var list = (DarkProgramList)listField.GetValue(form)!;
        var verify = (Button)verifyField.GetValue(form)!;
        check(verify.Text == "Cancelar consulta" && verify.Enabled && !list.ActionsEnabled, "Primeira entrada preserva estado operacional");
        command.Invoke(form, ["Verificar", true]); actions.Invoke(form, [true]);
        check(list.Items.Count == 1 && ReferenceEquals(list.Items[0], latest), "Primeira entrada projeta apenas inventário vigente");
        nav.SelectPage(V269Page.Inicio);
        inventory.Clear(); render.Invoke(form, null);
        nav.SelectPage(V269Page.Aplicativos);
        check(list.Items.Count == 0 && ReferenceEquals(appPage, nav.PageContent(V269Page.Aplicativos)) && ReferenceEquals(list,listField.GetValue(form)), "Reentrada conserva view e reconcilia remoções");
        nav.SelectPage(V269Page.Inicio);
        var settingsField = typeof(MainForm).GetField("_v269Settings", Private)!;
        check(nav.PageContent(V269Page.Configuracoes) is null && settingsField.GetValue(form) is null,
            "Configurações não materializa a página na abertura");
        nav.SelectPage(V269Page.Configuracoes);
        var settingsPage = (V269SettingsPage)nav.PageContent(V269Page.Configuracoes)!;
        check(ReferenceEquals(settingsPage, settingsField.GetValue(form)) &&
            settingsPage.Appearance.GetOptions() == V269AppearanceOptions.Default,
            "Primeira entrada projeta preferências da sessão sintética");
        nav.SelectPage(V269Page.Inicio);
        nav.SelectPage(V269Page.Configuracoes);
        check(ReferenceEquals(settingsPage, nav.PageContent(V269Page.Configuracoes)),
            "Configurações conserva a mesma página na reentrada");
        nav.SelectPage(V269Page.Inicio);
        var diskField = typeof(MainForm).GetField("_diskCards", Private)!;
        var summaryField = typeof(MainForm).GetField("_diskSummary", Private)!;
        check(nav.PageContent(V269Page.Limpeza) is null && diskField.GetValue(form) is null && summaryField.GetValue(form) is null,
            "Limpeza não constrói controles antes da entrada");
        typeof(MainForm).GetMethod("SetCleanupRow", Private)!.Invoke(form, [CleanupTarget.UserTemp, "Prévia sintética"]);
        nav.SelectPage(V269Page.Limpeza);
        var cleanupPage = nav.PageContent(V269Page.Limpeza);
        var diskView = diskField.GetValue(form);
        var cleanupRows = (Dictionary<CleanupTarget, (Label Title, Label State)>)typeof(MainForm).GetField("_cleanupRows", Private)!.GetValue(form)!;
        check(cleanupPage is not null && diskView is DarkScrollableFlow && cleanupRows[CleanupTarget.UserTemp].State.Text == "Prévia sintética",
            "Primeira entrada projeta estado anterior sem consulta ou execução");
        nav.SelectPage(V269Page.Inicio);
        nav.SelectPage(V269Page.Limpeza);
        check(ReferenceEquals(cleanupPage, nav.PageContent(V269Page.Limpeza)) && ReferenceEquals(diskView, diskField.GetValue(form)),
            "Limpeza conserva identidade na reentrada");
        nav.SelectPage(V269Page.Inicio);
        var titleField = typeof(MainForm).GetField("_v269StartupTitle", Private)!;
        var cardsField = typeof(MainForm).GetField("_v269StartupCards", Private)!;
        check(nav.PageContent(V269Page.Inicializacao) is null && titleField.GetValue(form) is null &&
            cardsField.GetValue(form) is null, "Inicialização não cria controles antes da primeira entrada");
        var memory = (MemoryRamSamplingSession)typeof(MainForm).GetField("_memorySamplingSession", Private)!.GetValue(form)!;
        check(nav.PageContent(V269Page.Sistema) is null &&
            typeof(MainForm).GetField("_memoryDashboardView", Private)!.GetValue(form) is null,
            "Sistema não materializa a view RAM antes da entrada");
        var sample = new MemoryRamSample(DateTime.UtcNow, 100, 40);
        memory.Collect(() => sample, _ => { });
        check(memory.History.Samples.Count == 1 && nav.PageContent(V269Page.Sistema) is null,
            "A coleta em segundo plano independe da view");
        var setView = typeof(MainForm).GetMethod("SetSystemView", Private)!;
        var refresh = typeof(MainForm).GetMethod("RefreshStartupEntriesAsync", Private)!;
        nav.SelectPage(V269Page.Sistema);
        var systemPage = nav.PageContent(V269Page.Sistema);
        var chart = (MemoryRamChart)typeof(MainForm).GetField("_memoryChart", Private)!.GetValue(form)!;
        check(systemPage is not null && chart.SampleCount == 1 && memory.History.Samples.Count == 1,
            "Primeira abertura projeta histórico sem adicionar amostra duplicada");
        check(typeof(MainForm).GetFields(Private).All(field => field.FieldType != typeof(ToolTip)),
            "WU-UI1 nenhum componente tooltip na janela principal");
        setView.Invoke(form, ["update"]);
        typeof(MainForm).GetMethod("DrawWindowsUpdates", Private)!.Invoke(form, null);
        var search = (Button)typeof(MainForm).GetField("_searchWindowsUpdatesButton", Private)!.GetValue(form)!;
        var summary = (Label)typeof(MainForm).GetField("_systemPanelSummary", Private)!.GetValue(form)!;
        bool scanning = (bool)typeof(MainForm).GetField("_windowsUpdateScanning", Private)!.GetValue(form)!;
        bool checkedWU = (bool)typeof(MainForm).GetField("_windowsUpdateChecked", Private)!.GetValue(form)!;
        check(search.Name == "WindowsUpdateExplicitSearch" && search.Text == "Verificar atualizações" &&
            search.Enabled && !scanning && !checkedWU &&
            summary.Text.Contains("Verificar atualizações", StringComparison.Ordinal),
            "WU-UI2 visualização sem consulta e botão de busca explícito");
        nav.SelectPage(V269Page.Inicializacao);
        var page = nav.PageContent(V269Page.Inicializacao);
        var title = (Label)titleField.GetValue(form)!;
        var cards = (DarkScrollableFlow)cardsField.GetValue(form)!;
        check(page is not null && title.Parent == page && cards.Parent == page,
            "Inicialização materializa a página e os controles na primeira entrada");
        nav.SelectPage(V269Page.Sistema);
        check(ReferenceEquals(systemPage, nav.PageContent(V269Page.Sistema)), "Sistema preserva view na reentrada");
        nav.SelectPage(V269Page.Inicializacao);
        check(ReferenceEquals(page, nav.PageContent(V269Page.Inicializacao)) &&
            ReferenceEquals(title, titleField.GetValue(form)) && ReferenceEquals(cards, cardsField.GetValue(form)),
            "Inicialização conserva a mesma página e os controles na reentrada");
        foreach (bool leaveMainTab in new[] { false, true })
        {
            nav.SelectPage(V269Page.Inicializacao);
            var pending = new TaskCompletionSource<IReadOnlyList<StartupItem>>();
            var task = (Task)refresh.Invoke(form,
                [(Func<Task<IReadOnlyList<StartupItem>>>)(() => pending.Task)])!;
            nav.SelectPage(leaveMainTab ? V269Page.Aplicativos : V269Page.Sistema);
            nav.SelectPage(V269Page.Inicializacao);
            title.Text = "RESULTADO DA NAVEGACAO MAIS NOVA";
            pending.SetResult([new StartupItem("GF W9 OLD", "synthetic", "registry", "synthetic", true, false)]);
            Pump(task);
            check(title.Text == "RESULTADO DA NAVEGACAO MAIS NOVA",
                leaveMainTab ? "W9-UI2 sair e voltar a aba principal ignora consulta antiga" :
                    "W9-UI1 Inicializacao Update Inicializacao ignora conclusao antiga");
        }
        nav.SelectPage(V269Page.Inicializacao);
        var current = (Task)refresh.Invoke(form,
            [(Func<Task<IReadOnlyList<StartupItem>>>)(() => Task.FromResult<IReadOnlyList<StartupItem>>([]))])!;
        Pump(current);
        check(title.Text.Contains("Inicialização"), "W9-UI controle positivo consulta atual atualiza a tela");
        form.Close();
    }

    private static void Pump(Task task)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!task.IsCompleted && clock.Elapsed < TimeSpan.FromSeconds(5))
        { Application.DoEvents(); Thread.Sleep(5); }
        if (!task.IsCompleted) throw new TimeoutException("Consulta sintetica nao concluiu");
        task.GetAwaiter().GetResult(); Application.DoEvents();
    }
}
