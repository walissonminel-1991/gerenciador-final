using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace GerenciadorAplicativos;

// WPF presentation only. The same root window/lease remains alive.
// Shell callback messages may restore the window, never authorize operations.
internal sealed class PortableMainTray : IDisposable
{
    const uint IconId=269, Callback=0x8000+269, Add=0, Modify=1, Delete=2, SetVersion=4;
    const uint Message=1, Icon=2, Tip=4, Info=16, ShowTip=128;
    const int Select=0x400, KeySelect=0x401, BalloonClick=0x405, ContextMenu=0x7b, LeftUp=0x202;
    readonly Window window;
    HwndSource? source;
    uint taskbarCreated;
    IntPtr handle,icon;
    bool added,hidden,disposed;
    internal bool Available=>!disposed&&source is not null&&taskbarCreated!=0&&icon!=IntPtr.Zero;
    internal bool Hidden=>hidden;
    internal PortableMainTray(Window window)
    {
        this.window=window;
        window.SourceInitialized+=Initialize;
    }

    void Initialize(object? sender,EventArgs e)
    {
        if(disposed||PortableGeneralSettings.ReadElevation()!=false)return;
        handle=new WindowInteropHelper(window).Handle;
        source=HwndSource.FromHwnd(handle);
        if(source is null)return;
        taskbarCreated=RegisterWindowMessage("TaskbarCreated");
        icon=LoadIcon(IntPtr.Zero,new IntPtr(32512)); // shared system application icon
        if(!Available){source=null;return;}
        source.AddHook(OnMessage);
    }

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct NotifyData
    {
        public uint Size;public IntPtr Window;public uint Id,Flags,CallbackMessage;public IntPtr IconHandle;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Tooltip;
        public uint State,StateMask;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string Text;
        public uint TimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)] public string Title;
        public uint InfoFlags;public Guid Guid;public IntPtr BalloonIcon;
    }
    [DllImport("shell32.dll",EntryPoint="Shell_NotifyIconW",CharSet=CharSet.Unicode,ExactSpelling=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool Shell_NotifyIconW(uint message,ref NotifyData data);
    [DllImport("user32.dll",EntryPoint="RegisterWindowMessageW",CharSet=CharSet.Unicode)]
    static extern uint RegisterWindowMessage(string message);
    [DllImport("user32.dll",EntryPoint="LoadIconW")]
    static extern IntPtr LoadIcon(IntPtr instance,IntPtr name);

    NotifyData Data(uint flags)=>new(){Size=(uint)Marshal.SizeOf<NotifyData>(),Window=handle,Id=IconId,
        Flags=flags,CallbackMessage=Callback,IconHandle=icon,Tooltip="Gerenciador Final — abrir",
        Text="",Title=""};

    bool TryAdd()
    {
        if(!Available)return false;
        if(added)return true;
        var data=Data(Message|Icon|Tip|ShowTip);
        if(!Shell_NotifyIconW(Add,ref data))return false;
        added=true;
        data.TimeoutOrVersion=4;
        if(Shell_NotifyIconW(SetVersion,ref data))return true;
        RemoveIcon();return false;
    }
    void RemoveIcon()
    {
        if(!added)return;
        var data=Data(0);Shell_NotifyIconW(Delete,ref data);added=false;
    }
    internal bool TryHide()
    {
        var elevated=PortableGeneralSettings.ReadElevation();
        if(!Available||!window.IsVisible||elevated!=false)return false;
        if(!TryAdd())return false;
        if(!PortableTrayPolicy.AllowHidden(Available,added,elevated)){RemoveIcon();return false;}
        hidden=true;
        window.Hide();
        return true;
    }
    internal void Restore()
    {
        if(!hidden||disposed)return;
        // Show first; never remove the only way back before displaying the window.
        hidden=false;
        window.Show();
        if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;
        window.Activate();
        RemoveIcon();
    }
    internal void Notify(bool enabled)
    {
        if(!PortableTrayPolicy.CanNotify(enabled,hidden,added))return;
        var data=Data(Info);data.Title="Gerenciador Final";data.Text=
            "Uma operação terminou. Abra o GF para consultar o resultado registrado.";
        data.InfoFlags=1;
        if(!Shell_NotifyIconW(Modify,ref data))Restore();
    }
    IntPtr OnMessage(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled)
    {
        if(disposed)return IntPtr.Zero;
        if((uint)message==taskbarCreated&&taskbarCreated!=0)
        {
            // Explorer discarded our icon. Visible recovery takes precedence over hiding.
            added=false;Restore();return IntPtr.Zero;
        }
        if((uint)message!=Callback||!added||!hidden)return IntPtr.Zero;
        long value=lParam.ToInt64();
        int id=(int)((value>>16)&0xffff),code=(int)(value&0xffff);
        if(id!=IconId)return IntPtr.Zero;
        if(code is Select or KeySelect or BalloonClick or ContextMenu or LeftUp)
        {handled=true;Restore();}
        return IntPtr.Zero;
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;window.SourceInitialized-=Initialize;
        RemoveIcon();
        if(source is not null&&!source.IsDisposed)source.RemoveHook(OnMessage);
        source=null;
    }
}

sealed partial class Product
{
    PortableMainTray? mainTray;
    V269GeneralOptions? trayPreferences;
    void SetupTray(bool startInTray)
    {
        mainTray=new(this);
        ContentRendered+=(sender,e)=>{_=RefreshGeneralSettings();};
        if(startInTray)
        {
            // Wait until the existing startup content is rendered, so initial reads
            // are not lost. No hidden host when Shell registration cannot succeed.
            EventHandler? once=null;
            once=(_,_)=>{
                ContentRendered-=once;
                if(mainTray?.TryHide()!=true)State(current,"Não foi possível iniciar na bandeja; janela preservada.");
            };
            ContentRendered+=once;
        }
        Closed+=(_,_)=>mainTray?.Dispose();
    }
    void MinimizeMainWindow()
    {
        if(reviewing)CloseActionPane();
        if(trayPreferences?.MinimizeToTray==true&&mainTray?.TryHide()==true)return;
        WindowState=WindowState.Minimized;
    }
    void NotifyTrayResult()=>mainTray?.Notify(trayPreferences?.Notifications==true);
}

