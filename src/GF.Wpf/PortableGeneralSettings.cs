using Microsoft.Win32;
namespace GerenciadorAplicativos;
internal sealed record GeneralSettingsObservation(bool? Elevated,MonitorRegistrationState Registration,string? PreviousGfCommand=null,bool StartupWritable=false)
{
    internal StartupEntryObservation Startup=>new(Registration,PreviousGfCommand);
}
internal static class PortableGeneralSettings
{
    internal const string PrivacyText="Esta candidata WPF não registra nem envia diagnóstico colaborativo automaticamente. "+
        "O GF registra desempenho e operações em diário técnico local, sem envio; gere diagnóstico para exportar GF-DIAG-1 em Documentos. "+
        "O histórico técnico local de inventário guarda somente códigos e contagens, não nomes nem identificadores. "+
        "Consultas explícitas às fontes oficiais de aplicativos e Windows Update são conexões necessárias ao serviço solicitado; não significam consentimento para telemetria. "+
        "A opção de coleta permanece desativada; nenhuma configuração de consentimento de outra versão é alterada.";

    internal static bool? ReadElevation()
    {
        try
        {
            using var identity=System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch(Exception ex) when(ex is UnauthorizedAccessException or System.Security.SecurityException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {return null;}
    }

    static MonitorRegistrationState ReadRegistrationKey(RegistryKey? key,string expected)
    {
        if(key is null||!key.GetValueNames().Contains(StartupTrayRegistration.ValueName,StringComparer.OrdinalIgnoreCase))
            return MonitorRegistrationState.Disabled;
        object? raw=key.GetValue(StartupTrayRegistration.ValueName,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        return raw is null?MonitorRegistrationState.Conflict:
            PortableMonitorStartup.Classify(raw,key.GetValueKind(StartupTrayRegistration.ValueName),expected);
    }
    internal static MonitorRegistrationState ReadRegistration()
    {
        try
        {
            var expected=StartupTrayRegistration.Command(Environment.ProcessPath??"");
            using var key=Registry.CurrentUser.OpenSubKey(StartupTrayRegistration.RunPath,false);
            return ReadRegistrationKey(key,expected);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException or ArgumentException)
        {return MonitorRegistrationState.Unavailable;}
    }
    internal static MonitorRegistrationResult ApplyRegistration(MonitorRegistrationState reviewed,bool enable,string path)
    {
        if(!CanWriteStartup())return new(ReadRegistration(),"Conta interativa não confirmada; nenhuma alteração.");
        if(!string.Equals(path,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase)||
            !V269AdminSessionLauncher.IsEligible(path))
            return new(ReadRegistration(),"Executável do GF não confirmado; nenhuma alteração solicitada.");
        var result=PortableMonitorStartup.ApplyChecked(reviewed,enable,ReadRegistration,desired=>{
            if(!CanWriteStartup())throw new InvalidOperationException("Conta interativa não confirmada.");
            string expected=StartupTrayRegistration.Command(path);
            // Reuse the original stable executable-path guard before writing the opt-in.
            var identity=V269AdminSessionLauncher.Prepare(path);
            if(!V269AdminSessionLauncher.Verify(identity))throw new InvalidOperationException("Executável alterado.");
            using var key=desired?Registry.CurrentUser.CreateSubKey(StartupTrayRegistration.RunPath,true):
                Registry.CurrentUser.OpenSubKey(StartupTrayRegistration.RunPath,true);
            if(ReadRegistrationKey(key,expected)!=reviewed)throw new InvalidOperationException("Identidade da entrada alterada.");
            if(desired)
            {
                if(key is null)throw new IOException("Registro indisponível.");
                key.SetValue(StartupTrayRegistration.ValueName,expected,RegistryValueKind.String);
            }
            else key?.DeleteValue(StartupTrayRegistration.ValueName,false);
        });
        return result with{Message=result.Message.Replace("Monitor","GF",StringComparison.Ordinal)};
    }
    internal static StartupEntryObservation ObserveRegistration()
    {
        try
        {
            var expected=StartupTrayRegistration.Command(Environment.ProcessPath??"");
            using var key=Registry.CurrentUser.OpenSubKey(StartupTrayRegistration.RunPath,false);
            return PortableMonitorStartup.ObserveEntry(key,StartupTrayRegistration.ValueName,StartupTrayRegistration.TrayArgument,expected);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException or ArgumentException)
        {return new(MonitorRegistrationState.Unavailable);}
    }
    internal static MonitorRegistrationResult ReplacePrevious(StartupEntryObservation reviewed,string path)
    {
        if(!CanWriteStartup())return new(ReadRegistration(),"Conta interativa não confirmada; nenhuma alteração.");
        return PortableMonitorStartup.ReplacePrevious(reviewed,StartupTrayRegistration.ValueName,StartupTrayRegistration.TrayArgument,path,ObserveRegistration);
    }
    internal static GeneralSettingsObservation Read()
    {
        var elevation=ReadElevation();var startup=ObserveRegistration();
        return new(elevation,startup.State,startup.PreviousGfCommand,CanWriteStartup());
    }
    internal static bool SameElevation(bool reviewed,bool? observed)=>observed.HasValue&&observed.Value==reviewed;
    // No automatic elevation: even in a same-account elevated GF we register only
    // the normal --tray command in HKCU. A credential-based runas of another
    // account must not write a preference that will affect that other login.
    internal static bool StartupAccountEligible(bool? elevated,bool? sameInteractiveUser)=>
        elevated==false||elevated==true&&sameInteractiveUser==true;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr GetShellWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [System.Runtime.InteropServices.DllImport("advapi32.dll")]
    static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);
    internal static bool CanWriteStartup()
    {
        var elevated=ReadElevation();
        if(elevated!=true)return StartupAccountEligible(elevated,null);
        IntPtr process=IntPtr.Zero,token=IntPtr.Zero;
        try
        {
            var shell=GetShellWindow();
            if(shell==IntPtr.Zero||GetWindowThreadProcessId(shell,out uint pid)==0||pid==0)return false;
            process=OpenProcess(0x1000,false,pid);
            if(process==IntPtr.Zero||!OpenProcessToken(process,0x0008,out token))return false;
            using var owner=new System.Security.Principal.WindowsIdentity(token);
            using var current=System.Security.Principal.WindowsIdentity.GetCurrent();
            return StartupAccountEligible(elevated,owner.User is {} sid&&current.User is {} own&&sid.Equals(own));
        }
        catch(Exception ex) when(ex is UnauthorizedAccessException or System.Security.SecurityException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {return false;}
        finally{if(token!=IntPtr.Zero)CloseHandle(token);if(process!=IntPtr.Zero)CloseHandle(process);}
    }
    internal static string AdminLabel(bool? elevated)=>elevated switch
    {
        true=>"Sessão elevada; desligar encerra o GF para reabertura normal.",
        false=>"Sessão comum; ative para solicitar o UAC do Windows.",
        _=>"Privilégios não verificados. Alteração indisponível."
    };
    internal static bool? StartupChecked(MonitorRegistrationState state)=>state switch
    {
        MonitorRegistrationState.Enabled=>true,
        MonitorRegistrationState.Disabled=>false,
        _=>null
    };
    internal static string StartupLabel(MonitorRegistrationState state,bool trayAvailable=false)=>state switch
    {
        MonitorRegistrationState.Enabled=>trayAvailable?"Entrada deste executável registrada; o Windows pode impedir o lançamento.":"Entrada registrada; bandeja indisponível nesta sessão.",
        MonitorRegistrationState.Disabled=>trayAvailable?"Sem entrada de inicialização do GF nesta conta.":"Sem entrada; ativação configura o próximo login da conta.",
        MonitorRegistrationState.Conflict=>"Entrada existente divergente; preservada. Alteração indisponível.",
        _=>"Registro de inicialização não confirmado; alteração indisponível."
    };
}



// Pure one-shot handoff. Normal closure alone is never authorisation for UAC.
internal sealed class PortableAdminHandoff
{
    bool? reviewed;
    V269AdminLaunchTicket? ticket;
    bool closing,closed;
    internal bool Armed=>reviewed.HasValue&&!closing&&!closed;
    internal void Reset(){reviewed=null;ticket=null;closing=closed=false;}
    internal bool Arm(bool elevated,V269AdminLaunchTicket? prepared)
    {
        Reset();
        if(elevated==(prepared is not null))return false;
        reviewed=elevated;ticket=prepared;
        return true;
    }
    internal bool TryBeginClose(bool? observed)
    {
        if(!Armed||!PortableGeneralSettings.SameElevation(reviewed!.Value,observed))
        {
            Reset();return false;
        }
        closing=true;return true;
    }
    internal void MarkClosed()=>closed=closing;
    internal void FinishClose()
    {
        closing=false;
        if(!closed)Reset();
    }
    internal V269AdminLaunchTicket? Consume()
    {
        var result=closed?ticket:null;
        Reset();return result;
    }
}




internal static class PortableTrayPolicy
{
    internal static bool StartInTray(string[] args)=>args.Length==1&&args[0]==StartupTrayRegistration.TrayArgument;
    internal static bool AllowHidden(bool available,bool added,bool? elevated)=>available&&added&&elevated==false;
    internal static bool CanNotify(bool enabled,bool hidden,bool added)=>enabled&&hidden&&added;
    internal static V269GeneralOptions? ReadPreferences()=>ReadPreferencesAt(V269GeneralSettingsStore.PathForUser);
    // A corrupt/denied file is not the same as the original default for a new profile.
    internal static V269GeneralOptions? ReadPreferencesAt(string path)
    {
        if(!Path.IsPathFullyQualified(path))return null;
        try
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return null;
            using var stream=InstallerFileGuard.OpenRead(path,true);
            if(stream.Length>4096)return null;
            using var doc=System.Text.Json.JsonDocument.Parse(stream);
            var root=doc.RootElement;
            if(root.ValueKind!=System.Text.Json.JsonValueKind.Object||root.EnumerateObject().Count()!=2||
                !root.TryGetProperty("Notifications",out var notifications)||
                !root.TryGetProperty("MinimizeToTray",out var tray)||
                notifications.ValueKind is not (System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False)||
                tray.ValueKind is not (System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False))return null;
            return new(notifications.GetBoolean(),tray.GetBoolean());
        }
        catch(FileNotFoundException){return new();}
        catch(DirectoryNotFoundException){return new();}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception or InvalidDataException or ArgumentException)
        {return null;}
    }
    internal static bool StorePreferences(V269GeneralOptions reviewed,V269GeneralOptions wanted)=>
        StorePreferencesAt(V269GeneralSettingsStore.PathForUser,reviewed,wanted);
    internal static bool StorePreferencesAt(string path,V269GeneralOptions reviewed,V269GeneralOptions wanted)
    {
        if(!Path.IsPathFullyQualified(path)||ReadPreferencesAt(path)!=reviewed)return false;
        try{string parent=Path.GetDirectoryName(InstallerFileGuard.ValidateLocalPath(path))!;
            for(string? p=parent;p!=null;p=Path.GetDirectoryName(p)){if(Directory.Exists(p)&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false;}
            Directory.CreateDirectory(parent);using var pin=InstallerFileGuard.PinDirectory(parent,true);using var coordination=InstallerFileGuard.OpenCoordinationLock(path+".lock");
            if(ReadPreferencesAt(path)!=reviewed)return false;V269GeneralSettingsStore.Write(path,wanted);return ReadPreferencesAt(path)==wanted;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or System.ComponentModel.Win32Exception or InvalidDataException or ArgumentException){return false;}
    }
}
