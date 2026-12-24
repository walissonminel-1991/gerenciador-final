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
            SetGeneralStatus("V269StartWindows",1,PortableGeneralSettings.StartupChecked(observation.Registration),
                !GfTesterProfile.Enabled&&mainTray?.Available==true&&PortableGeneralSettings.StartupChecked(observation.Registration).HasValue,
                GfTesterProfile.Enabled?GfTesterProfile.RestrictedMessage:PortableGeneralSettings.StartupLabel(observation.Registration,mainTray?.Available==true));
            RefreshTrayPreferences();
        }
        finally{generalReading=false;}
    }

    void RefreshTrayPreferences()
    {
        bool available=mainTray?.Available==true&&trayPreferences is not null;
        SetGeneralStatus("V269Notifications",2,trayPreferences?.Notifications,available,
            available?"Aviso genérico de operação concluída, somente quando o GF estiver na bandeja.":"Preferência ou bandeja não confirmada; aviso indisponível.");
        SetGeneralStatus("V269MinimizeTray",3,trayPreferences?.MinimizeToTray,available,
            available?"Minimizar para a bandeja; se a bandeja falhar, manter a janela acessível.":"Bandeja indisponível nesta sessão; minimizar na barra de tarefas.");
    }
    void ChangeTrayPreference(bool notifications)
    {
        var reviewed=trayPreferences;
        RefreshTrayPreferences(); // undo WPF's optimistic toggle
        if(current!=7||maintaining||reviewing||generalReading||mainTray?.Available!=true||reviewed is null)return;
        var wanted=notifications?reviewed with{Notifications=!reviewed.Notifications}:
            reviewed with{MinimizeToTray=!reviewed.MinimizeToTray};
        bool saved=PortableTrayPolicy.StorePreferences(reviewed,wanted);
        trayPreferences=PortableTrayPolicy.ReadPreferences();
        RefreshTrayPreferences();
        State(7,saved?"Preferência geral salva e confirmada.":"Preferência geral não confirmada; confira o estado.");
    }
    void ReviewMainStartup()
    {
        var reviewed=generalObserved?.Registration;
        Get<CheckBox>(7,"V269StartWindows").IsChecked=reviewed.HasValue?PortableGeneralSettings.StartupChecked(reviewed.Value):null;
        if(GfTesterProfile.Enabled||current!=7||maintaining||reviewing||generalReading||mainTray?.Available!=true||
            reviewed is not (MonitorRegistrationState.Enabled or MonitorRegistrationState.Disabled))return;
        var path=Environment.ProcessPath;
        if(path is null||!V269AdminSessionLauncher.IsEligible(path))
        {State(7,"Executável do GF não confirmado.");return;}
        bool enable=reviewed==MonitorRegistrationState.Disabled;
        ReviewAction("GFMainStartup","Inicialização do Gerenciador Final",path,
            (enable?"Iniciar este GF na bandeja ao entrar nesta conta?":"Remover a entrada de início automático deste GF?")+
            " Apenas a entrada do executável abaixo; nenhum serviço, tarefa ou privilégio será configurado.\n"+path,
            async run=>{
                if(mainTray?.Available!=true)return "Bandeja indisponível; nenhuma alteração solicitada.";
                var result=await Task.Run(()=>PortableGeneralSettings.ApplyRegistration(reviewed.Value,enable,path));
                await RefreshGeneralSettings(true);
                return result.Message;
            });
    }

    void ReviewAdminSession()
    {
        // WPF toggles IsChecked when clicked; restore the observed token state
        // before any review. Neither a check state nor a registry value grants elevation.
        var observed=generalObserved?.Elevated;
        Get<CheckBox>(7,"V269Administrator").IsChecked=observed;
        if(maintaining||reviewing||current!=7||observed is not bool elevated)return;
        if(!PortableGeneralSettings.SameElevation(elevated,PortableGeneralSettings.ReadElevation()))
        {
            _=RefreshGeneralSettings(true);return;
        }
        adminHandoff.Reset();
        ReviewAction("GFAdminSession","Modo Administrador","sessao-atual",
            elevated?"Encerrar esta sessão elevada? Abra o GF normalmente depois. Nenhuma elevação automática será configurada.":
                "Encerrar esta sessão e solicitar UAC para abrir uma única sessão elevada do GF? Se cancelar o UAC, reabra o GF manualmente. Nenhum serviço, tarefa ou privilégio persistente será criado.",
            async run=>{
                if(!PortableGeneralSettings.SameElevation(elevated,PortableGeneralSettings.ReadElevation()))
                    return "Estado da sessão mudou ou não confirmado. Nenhuma reabertura solicitada.";
                V269AdminLaunchTicket? prepared=null;
                if(!elevated)
                {
                    OperationPhase(7,run,"Verificando identidade e integridade do executável atual…");
                    prepared=await Task.Run(()=>V269AdminSessionLauncher.Prepare(Environment.ProcessPath??""));
                }
                if(!PortableGeneralSettings.SameElevation(elevated,PortableGeneralSettings.ReadElevation()))
                    return "Estado da sessão não confirmado. Nenhuma reabertura solicitada.";
                if(!adminHandoff.Arm(elevated,prepared))return "Identidade da reabertura não confirmada.";
                return "Encerramento autorizado. Nenhum resultado do UAC foi confirmado.";
            },afterComplete:FinishAdminClose);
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