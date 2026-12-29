using System.Windows;using System.Windows.Automation;using System.Windows.Controls;
namespace GerenciadorAplicativos;
sealed partial class Product
{
    GeneralSettingsObservation? generalObserved;
    bool generalReading;long generalReadAt;
    readonly PortableAdminHandoff adminHandoff=new();
    void SetupGeneralSettings()
    {
        // Captured design values are not installed preferences. Only routes
        // with a real WPF implementation can become editable.
        foreach(var id in new[]{"V269Administrator","V269StartWindows","V269Notifications","V269MinimizeTray","V269Collect"})
        {
            var c=Get<CheckBox>(7,id);
            c.IsThreeState=true;c.IsChecked=null;c.IsEnabled=false;
            ToolTipService.SetShowOnDisabled(c,true);
        }
        SetGeneralStatus("V269Notifications",2,false,false,"Notificações na bandeja indisponíveis neste GF WPF.");
        SetGeneralStatus("V269MinimizeTray",3,false,false,"Minimizar para a bandeja indisponível; minimizar mantém a janela na barra de tarefas.");
        SetGeneralStatus("V269Collect",4,false,false,"Envio automático desativado; histórico técnico local e exportação manual disponíveis.");
        SetGeneralStatus("V269Administrator",0,null,false,"Privilégios ainda não verificados.");
        SetGeneralStatus("V269StartWindows",1,null,false,"Registro de inicialização ainda não consultado; bandeja indisponível.");
        Get<CheckBox>(7,"V269Administrator").Click+=(sender,_)=>{if(sender is DependencyObject d&&SceneAccess.Allowed(d))ReviewAdminSession();};
        Get<CheckBox>(7,"V269StartWindows").Click+=(sender,_)=>{if(sender is DependencyObject d&&SceneAccess.Allowed(d))ReviewMainStartup();};
        Get<CheckBox>(7,"V269Notifications").Click+=(sender,_)=>{if(sender is DependencyObject d&&SceneAccess.Allowed(d))ChangeTrayPreference(true);};
        Get<CheckBox>(7,"V269MinimizeTray").Click+=(sender,_)=>{if(sender is DependencyObject d&&SceneAccess.Allowed(d))ChangeTrayPreference(false);};
        Bind(7,"V269PrivacyInfo",()=>{
            if(maintaining||reviewing||current!=7)return;
            PresentAction("Privacidade e coleta de dados");
            ExplainAction(PortableGeneralSettings.PrivacyText);
        },"Explicar coleta desativada, relatórios locais e consultas explícitas.");
    }

    void SetGeneralStatus(string id,int row,bool? value,bool enabled,string help)
    {
        var c=Get<CheckBox>(7,id);
        c.IsChecked=value;c.IsEnabled=enabled;c.ToolTip=help;
        AutomationProperties.SetHelpText(c,help);
        AutomationProperties.SetItemStatus(c,help);
        Text(7,"V269SettingDescription"+row,help);
    }

    async Task RefreshGeneralSettings(bool force=false)
    {
        if(generalReading||hardwareStop.IsCancellationRequested)return;
        if(!force&&generalObserved is not null&&Environment.TickCount64-generalReadAt<10000)return;
        generalReading=true;
        try
        {
            var observation=await Task.Run(PortableGeneralSettings.Read);
            var preferences=await Task.Run(PortableTrayPolicy.ReadPreferences);
            if(hardwareStop.IsCancellationRequested)return;
            generalObserved=observation;generalReadAt=Environment.TickCount64;
            trayPreferences=preferences;
            SetGeneralStatus("V269Administrator",0,observation.Elevated,observation.Elevated.HasValue,
                PortableGeneralSettings.AdminLabel(observation.Elevated));
            SetGeneralStatus("V269StartWindows",1,observation.Startup.Checked,
                observation.StartupWritable&&observation.Startup.Checked.HasValue,
                !observation.StartupWritable?"Conta interativa não confirmada; entrada preservada.":
                observation.PreviousGfCommand is not null?"Entrada anterior; ative para iniciar esta versão.":
                PortableGeneralSettings.StartupLabel(observation.Registration,mainTray?.Available==true));
            RefreshTrayPreferences();
        }
        finally{generalReading=false;}
    }

    void RefreshTrayPreferences()
    {
        bool editable=trayPreferences is not null;
        bool available=mainTray?.Available==true;
        SetGeneralStatus("V269Notifications",2,trayPreferences?.Notifications,editable,
            !editable?"Preferência não confirmada; arquivo preservado.":available?
            "Aviso de operação concluída quando o GF estiver na bandeja.":"Preferência editável; avisos na bandeja em sessão comum.");
        SetGeneralStatus("V269MinimizeTray",3,trayPreferences?.MinimizeToTray,editable,
            !editable?"Preferência não confirmada; arquivo preservado.":available?
            "Minimizar para a bandeja; se falhar, manter a janela acessível.":"Preferência editável; nesta sessão, minimizar na barra de tarefas.");
    }
    void ChangeTrayPreference(bool notifications)
    {
        var reviewed=trayPreferences;
        RefreshTrayPreferences(); // undo WPF's optimistic toggle
        if(current!=7||maintaining||reviewing||generalReading||reviewed is null)return;
        var wanted=notifications?reviewed with{Notifications=!reviewed.Notifications}:
            reviewed with{MinimizeToTray=!reviewed.MinimizeToTray};
        bool saved=PortableTrayPolicy.StorePreferences(reviewed,wanted);
        trayPreferences=PortableTrayPolicy.ReadPreferences();
        RefreshTrayPreferences();
        State(7,saved?"Preferência geral salva e confirmada.":"Preferência geral não confirmada; confira o estado.");
    }
    bool CanChangeGeneral(string id)=>current==7&&IsVisible&&!maintaining&&!reviewing&&!generalReading&&
        !exportingDiagnostic&&!hardwareStop.IsCancellationRequested&&GfTesterProfile.AllowsCommand(id);
    async void ReviewMainStartup()
    {
        var reviewed=generalObserved?.Startup;
        Get<CheckBox>(7,"V269StartWindows").IsChecked=reviewed?.Checked;
        if(!CanChangeGeneral("GFMainStartup")||generalObserved?.StartupWritable!=true||reviewed?.Checked is not bool enabled)return;
        var path=Environment.ProcessPath;
        if(path is null||!V269AdminSessionLauncher.IsEligible(path)){State(7,"Executável do GF não confirmado.");return;}
        maintaining=true;PortableDiagnosticSession.Operation(7,"confirmado");
        try
        {
            var result=await Task.Run(()=>reviewed.PreviousGfCommand is not null?
                PortableGeneralSettings.ReplacePrevious(reviewed,path):PortableGeneralSettings.ApplyRegistration(reviewed.State,!enabled,path));
            await RefreshGeneralSettings(true);
            State(7,result.Message);
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {PortableDiagnosticSession.Failure("CONFIGURACOES.FALHA",ex);State(7,"Inicialização não confirmada. Nenhuma alteração adicional executada.");}
        finally{maintaining=false;PortableDiagnosticSession.Operation(7,"fim");}
    }

    async void ReviewAdminSession()
    {
        bool? observed=generalObserved?.Elevated;
        Get<CheckBox>(7,"V269Administrator").IsChecked=observed;
        if(!CanChangeGeneral("GFAdminSession")||observed is not bool elevated)return;
        if(!PortableGeneralSettings.SameElevation(elevated,PortableGeneralSettings.ReadElevation()))
        {await RefreshGeneralSettings(true);return;}
        if(elevated)
        {State(7,"Encerrando a sessão elevada. Abra o GF normalmente depois.");Close();return;}
        maintaining=true;PortableDiagnosticSession.Operation(7,"confirmado");
        bool success=false;
        try
        {
            State(7,"Solicitando UAC; a sessão atual continuará aberta até a nova janela estar pronta.");
            var prepared=await Task.Run(()=>V269AdminSessionLauncher.Prepare(Environment.ProcessPath??""));
            if(PortableGeneralSettings.ReadElevation()==false)
                success=await Task.Run(()=>V269AdminSessionLauncher.RequestWhileOpen(prepared));
            if(!success)State(7,"Elevação não confirmada; sessão comum preservada.");
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {PortableDiagnosticSession.Failure("CONFIGURACOES.FALHA",ex);State(7,"Elevação não concluída; sessão comum preservada.");}
        finally{maintaining=false;PortableDiagnosticSession.Operation(7,"fim");}
        if(success)Close();
        else await RefreshGeneralSettings(true);
    }

    void FinishAdminClose()
    {
        if(!adminHandoff.Armed)return;
        if(!adminHandoff.TryBeginClose(PortableGeneralSettings.ReadElevation()))
        {
            State(7,"Estado da sessão não confirmado; reabertura cancelada.");return;
        }
        try{Close();}
        finally{adminHandoff.FinishClose();}
    }

    V269AdminLaunchTicket? ConsumeAdminRestart()=>adminHandoff.Consume();



}