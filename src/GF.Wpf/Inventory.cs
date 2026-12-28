using Wmi = System.Management;
using W=System.Windows;
using C=System.Windows.Controls;
using Microsoft.Win32;
using System.Runtime.InteropServices;

#if GF_PORTABLE
namespace GerenciadorAplicativos;
#else
namespace GfStudio.Preview;
#endif

#if GF_PORTABLE
// Bindings must not synchronously acquire icon data from shell/WinRT.
// A single bounded worker request is shared by a row and its stale copy;
// completion is observed once per row, never by blocking the Dispatcher.
internal sealed class DeferredInventoryArtwork<T> where T:class
{
    static readonly SemaphoreSlim Slots=new(2);
    readonly Lazy<Task<T?>> pending;
    internal DeferredInventoryArtwork(Func<Task<T?>> reader)
    {
        pending=new(()=>Task.Run(async ()=>{
            await Slots.WaitAsync().ConfigureAwait(false);
            try{return await reader().ConfigureAwait(false);}
            finally{Slots.Release();}
        }),LazyThreadSafetyMode.ExecutionAndPublication);
    }
    internal T? Read(ref int notificationRegistered,Action ready)
    {
        var task=pending.Value;
        if(task.IsCompletedSuccessfully)return task.Result;
        if(task.IsFaulted){_ = task.Exception;return null;}
        if(task.IsCanceled)return null;
        if(Interlocked.Exchange(ref notificationRegistered,1)==0)
            _=task.ContinueWith(done=>{
                if(done.IsCompletedSuccessfully&&done.Result is not null)ready();
                else if(done.IsFaulted)_=done.Exception;
            },CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
        return null;
    }
}
#endif

internal static class GfNativeData
{
#if GF_PORTABLE
    internal sealed class DriverInventoryUnavailable(string status) : IOException(status);
#endif
    internal sealed record Row(string Name,string Version,string Publisher,string? Identity=null)
#if GF_PORTABLE
        : System.ComponentModel.INotifyPropertyChanged
#endif
    {
        internal string Details {get;init;}="";
#if GF_PORTABLE
        // A portable inventory row is a live object. Record-generated equality/hash would
        // include mutable offer state and PropertyChanged subscribers, corrupting WPF Selector's
        // identity-based item store when bindings attach/detach. Stable instance identity also
        // matches the portable action guards' ReferenceEquals checks.
        public bool Equals(Row? other)=>ReferenceEquals(this,other);
        public override int GetHashCode()=>System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
        public bool CanReview {get;init;}=true;
        internal MsixRemovalRequest? MsixRemoval {get;init;}
        public bool CanAppUpdateReview=>CanReview&&MsixRemoval==null;
        public bool CanAppRemoveReview=>CanReview&&!IsStale&&AppRemovalEligible&&TerminalUpdate==null;
        internal bool AppRemovalEligible {get;init;}
        internal bool AppUpdateProven {get;set;}
        internal bool DriverUpdateProven {get;private set;}
        internal bool DriverRemovalProven {get;private set;}
        internal bool CurrentActionBusy {get;private set;}
        internal void SetCurrentActionBusy(bool busy){CurrentActionBusy=busy;PropertyChanged?.Invoke(this,new(nameof(UpdateColorReady)));PropertyChanged?.Invoke(this,new(nameof(RemoveColorReady)));}
        public bool UpdateColorReady=>CanReview&&!IsStale&&!CurrentActionBusy&&(AppUpdateProven||DriverUpdateProven);
        public bool RemoveColorReady=>CanReview&&!IsStale&&!CurrentActionBusy&&(CanAppRemoveReview||DriverRemovalProven);
        internal void SetDriverRemovalAllowed(bool allowed){DriverRemovalProven=allowed;PropertyChanged?.Invoke(this,new(nameof(RemoveColorReady)));}
        internal void SetAppPublishedVersion(bool proven){AppUpdateProven=proven;InventoryStatus=proven?"Versão superior publicada":"Não verificado";PropertyChanged?.Invoke(this,new(nameof(InventoryStatus)));PropertyChanged?.Invoke(this,new(nameof(UpdateColorReady)));}
        internal DateOnly? AppDeclaredDate {get;init;}
        internal long? AppDeclaredSizeBytes {get;init;}
        internal string? AppSizeRoot {get;init;}
        internal long? AppMeasuredSizeBytes {get;set;}
        public long? AppSizeBytes=>AppDeclaredSizeBytes??AppMeasuredSizeBytes;
        public string AppSizeLabel=>AppSizeBytes is long bytes?(bytes>=1073741824?$"{bytes/1073741824d:N2} GiB":$"{bytes/1048576d:N1} MiB")+(AppDeclaredSizeBytes.HasValue?" (estimativa declarada)":" (arquivos locais, tamanho lógico)"):"Não informado";
        internal LocalMsixApp? TerminalUpdate {get;init;}
        internal PortableDriverHistoryView? DriverHistory {get;init;}
        internal PortableDriverDeviceEvidence? DriverEvidence {get;init;}
        internal PortableStartupCard? StartupCard {get;init;}
        internal V269DriverGlyph Glyph {get;init;}
        public string Category {get;init;}="";
        public string DriverSubtitle=>Category+" · "+(CanReview?Publisher:"Somente leitura");
        public string DriverVisualSubtitle=>Category+" · "+Publisher;
        public string StartupPath {get;init;}="N/D";
        string DriverDetail(string label)
        {
            string prefix=label+": ";
            return Details.Split('\n').FirstOrDefault(x=>x.StartsWith(prefix,StringComparison.Ordinal)) is {} line?line[prefix.Length..]:"N/D";
        }
        public string DriverSignature=>DriverDetail("Assinatura");
        public string DriverBus=>DriverDetail("Barramento");
        public string DriverMetadata=>string.Join("\n",Details.Split('\n').Where(x=>!new[]{"Categoria: ","Fabricante: ","Assinatura: ","Barramento: ","Versão instalada: ","Oferta: "}.Any(prefix=>x.StartsWith(prefix,StringComparison.Ordinal))));

        public string AvailableVersion {get;private set;}="—";
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        internal bool IsStale {get;init;}
        internal Row AsStale()
        {
            if(IsStale)return this;
            var stale=this with {CanReview=false,IsStale=true,AppRemovalEligible=false,AppUpdateProven=false,DriverUpdateProven=false,DriverRemovalProven=false,AvailableVersion="—",MsixRemoval=null,TerminalUpdate=null,DriverHistory=null,DriverEvidence=null,StartupCard=null,
                InventoryStatus="Leitura anterior",
                Details="Fotografia anterior; nova leitura necessária para autorizar ações.\n"+Details};
            // Do not carry WPF subscribers from the previous row into its replacement.
            stale.PropertyChanged=null;
            stale.iconNotificationRegistered=0;
            return stale;
        }
        internal void ShowOffers(PortableDriverOfferReviewView? result,bool canInstall=false)
        {
            AvailableVersion=(!CanReview||IsStale)? "—" : result?.Version??"—";
            DriverUpdateProven=CanReview&&!IsStale&&canInstall&&result?.Lines.Any(x=>x.Choice!=null)==true;
            PropertyChanged?.Invoke(this,new(nameof(AvailableVersion)));
            PropertyChanged?.Invoke(this,new(nameof(UpdateColorReady)));
        }
        internal string? CategoryIcon {get;init;}
        internal static (string Label,string? Icon) Visual(DriverInventoryEntry item)
        {
            var kind=(string.IsNullOrWhiteSpace(item.ReportedPnpClass)?item.ReportedDriverClass:item.ReportedPnpClass).Trim().ToUpperInvariant();
            var name=DriverHardwareCatalog.DisplayName(item).ToUpperInvariant();
            return kind switch
            {
                "SYSTEM" when name.Contains("POWER BUTTON") || name.Contains("BOTÃO DE ENERGIA") => ("Energia","power"),
                "SYSTEM" when name.Contains("ACPI") => ("Sistema ACPI","acpi"),
                "SYSTEM" when name.Contains("TIMER") || name.Contains("CLOCK") || name.Contains("TEMPORIZADOR") => ("Temporizador","clock"),
                "SYSTEM" when name.Contains("PCI") || name.Contains("SMBUS") || name.Contains("GPIO") => ("Chipset e barramentos",null),
                "SYSTEM" => ("Sistema","system"),
                "PROCESSOR" => ("Processador","cpu"),
                "COMPUTER" => ("Computador","computer"),
                "VOLUME" or "VOLUMESNAPSHOT" => ("Volume","volume"),
                "KEYBOARD" => ("Teclado","keyboard"),
                "MOUSE" => ("Mouse","mouse"),
                "PRINTQUEUE" or "PRINTER" => ("Impressão","printer"),
                "SOFTWAREDEVICE" or "SOFTWARECOMPONENT" => ("Componente de software","software"),
                "AUDIOPROCESSINGOBJECT" => ("Processamento de áudio","audio"),
                "USB" or "USBDEVICE" => ("USB","usb"),
                "SECURITYDEVICES" => ("Segurança","security"),
                "DISPLAY" => ("Placa de video","gpu"),
                "MONITOR" => ("Monitor","display"),
                "BLUETOOTH" => ("Bluetooth",null),
                "PORTS" => ("Portas","port"),
                _ when V269DriverVisuals.Glyph(item)==V269DriverGlyph.Chip => ("Outros dispositivos","other"),
                _ => (V269DriverVisuals.Category(item),null)
            };
        }
        internal DeferredInventoryArtwork<System.Windows.Media.ImageSource>? LocalImage {get;init;}
        int iconNotificationRegistered;
        public System.Windows.Media.ImageSource? Icon
        {
            get
            {
                if(LocalImage is not {} deferred)return null;
                var dispatcher=System.Windows.Application.Current?.Dispatcher;
                var observer=new WeakReference<Row>(this);
                return deferred.Read(ref iconNotificationRegistered,()=>{
                    if(dispatcher is null||dispatcher.HasShutdownStarted||dispatcher.HasShutdownFinished)return;
                    try
                    {
                        _=dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
                            if(observer.TryGetTarget(out var row))row.PropertyChanged?.Invoke(row,new(nameof(Icon)));
                        }));
                    }
                    catch(InvalidOperationException) when(dispatcher.HasShutdownStarted||dispatcher.HasShutdownFinished){}
                });
            }
        }
        public string Initial=>System.Globalization.StringInfo.GetNextTextElement(Name.Trim()).ToUpperInvariant();
        public string Tint=>Glyph switch{
            V269DriverGlyph.Audio or V269DriverGlyph.Headset or V269DriverGlyph.Chip=>"Warm",
            V269DriverGlyph.Gamepad or V269DriverGlyph.Plug=>"Green",
            V269DriverGlyph.Shield=>"Teal",_=>"Blue"};
        public string LibraryIconKey=>CategoryIcon??(Glyph switch{
            V269DriverGlyph.Monitor=>"monitor",V269DriverGlyph.Bluetooth=>"bluetooth",
            V269DriverGlyph.Ethernet=>"ethernet",V269DriverGlyph.WiFi=>"wifi",V269DriverGlyph.Storage=>"storage",
            V269DriverGlyph.Audio=>"audio",V269DriverGlyph.Headset=>"headset",V269DriverGlyph.Gamepad=>"gamepad",
            V269DriverGlyph.Plug=>"plug",V269DriverGlyph.Usb=>"usb",V269DriverGlyph.Shield=>"security",_=>"chip"});
        public string Symbol=>CategoryIcon switch{
            "cpu"=>"M5,5 H19 V19 H5 Z M8,8 H16 V16 H8 Z M8,2 V5 M12,2 V5 M16,2 V5 M8,19 V22 M12,19 V22 M16,19 V22 M2,8 H5 M2,12 H5 M2,16 H5 M19,8 H22 M19,12 H22 M19,16 H22",
            "computer"=>"M3,3 H16 V15 H3 Z M10,15 V19 M6,19 H14 M19,3 H22 V20 H19 Z",
            "acpi"=>"M4,4 H20 V20 H4 Z M13,7 L9,13 H15 L11,17",
            "display"=>"M2,4 H22 V18 H2 Z M7,21 H17 M5,11 L10,6 M6,15 L15,6",
            "audio"=>"M3,10 V14 M7,6 V18 M12,2 V22 M17,6 V18 M21,10 V14",
            "system"=>"M3,3 H21 V21 H3 Z M7,7 H13 V13 H7 Z M17,7 V13 M7,17 H17",
            "power"=>"M12,2 V12 M6,6 A9,9 0 1 0 18,6",
            "clock"=>"M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 M12,7 V12 L16,14",
            "volume"=>"M2,7 L12,2 22,7 12,12 Z M2,12 L12,17 22,12 M2,17 L12,22 22,17",
            "keyboard"=>"M2,5 H22 V19 H2 Z M6,9 H7 M11,9 H12 M16,9 H17 M6,12 H7 M11,12 H12 M16,12 H17 M8,16 H16",
            "mouse"=>"M5,10 A7,7 0 0 1 19,10 V14 A7,7 0 0 1 5,14 Z M12,6 V10",
            "printer"=>"M6,8 V3 H18 V8 M6,17 H2 V8 H22 V17 H18 M6,14 H18 V21 H6 Z M17,11 H18",
            "software"=>"M2,4 H22 V20 H2 Z M2,8 H22 M9,11 L6,14 9,17 M15,11 L18,14 15,17",
            "port"=>"M2,6 H22 L19,18 H5 Z M7,10 H8 M12,10 H13 M16,10 H17 M9,14 H10 M14,14 H15",
            "other"=>"M3,7 L12,2 21,7 V17 L12,22 3,17 Z M3,7 L12,12 21,7 M12,12 V22",
            _=>SymbolFor(CategoryIcon switch{"usb"=>V269DriverGlyph.Usb,"security"=>V269DriverGlyph.Shield,_=>Glyph})};
        static string SymbolFor(V269DriverGlyph glyph)=>glyph switch{
            V269DriverGlyph.Monitor=>"M2,4 H22 V17 H2 Z M12,17 V21 M7,21 H17",
            V269DriverGlyph.Bluetooth=>"M7,7.5 L17,16 12,21 12,3 17,8 7,16.5",
            V269DriverGlyph.Ethernet=>"M4,3 H20 V13 H4 Z M7,7 H9 M11,7 H13 M15,7 H17 M5,17 H19 V21 H5 Z M8,13 V17 M12,13 V17 M16,13 V17",
            V269DriverGlyph.WiFi=>"M2,8 Q12,0 22,8 M5,12 Q12,6 19,12 M8,16 Q12,12 16,16 M12,20 h0.2",
            V269DriverGlyph.Storage=>"M3,13 L6,5 H18 L21,13 V19 H3 Z M3,13 H21 M6,16 H8",
            V269DriverGlyph.Audio=>"M4,9 V15 H8 L13,19 V5 L8,9 Z M16,8 Q20,12 16,16 M19,5 Q25,12 19,19",
            V269DriverGlyph.Headset=>"M3,12 A9,9 0 0 1 21,12 V20 H17 V12 H21 M3,12 H7 V20 H3 Z M17,20 Q15,23 10,22",
            V269DriverGlyph.Gamepad=>"M1,17 Q2,7 7,7 H17 Q22,7 23,17 Q23,22 16,17 H8 Q1,22 1,17 M7,10 V15 M4.5,12.5 H9.5 M16,11 h0.2 M19,14 h0.2",
            V269DriverGlyph.Plug=>"M8,3 V9 M16,3 V9 M5,9 H19 Q19,18 12,18 Q5,18 5,9 M12,18 V22",
            V269DriverGlyph.Usb=>"M12,22 V3 L9,6 M12,3 L15,6 M12,17 L6,13 V9 M12,14 L18,10 V7 M16,5 H20 V8 H16 Z",
            V269DriverGlyph.Shield=>"M12,2 L20,6 V12 Q20,18 12,22 Q4,18 4,12 V6 Z M8,12 L11,15 16,9",
            _=>"M6,6 H18 V18 H6 Z M10,10 H14 V14 H10 Z M9,2 V6 M15,2 V6 M9,18 V22 M15,18 V22 M2,9 H6 M2,15 H6 M18,9 H22 M18,15 H22"};
#endif
        public string Installation {get;init;}="";
        public string InventoryStatus {get;set;}="";
        public override string ToString()=>Name;
    }
    internal static Dictionary<string,string> StorageMedia()
    {
        var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var service=new Wmi.ManagementScope(@"\\.\root\Microsoft\Windows\Storage");service.Connect();if(!service.IsConnected)return result;
            var disks=QueryCore("MSFT_Disk",service,"Number","UniqueId","BusType");
            var media=QueryCore("MSFT_PhysicalDisk",service,"UniqueId","MediaType");
            var parts=QueryCore("MSFT_Partition",service,"DiskNumber","DriveLetter");
            foreach(var part in parts)
            {
                // SWbem exposes CIM char16 as a numeric code on Windows.
                if(ushort.TryParse(part[1],out var code))part[1]=((char)code).ToString();
                if(part[1].Length!=1||!char.IsAsciiLetter(part[1][0]))continue;
                var ids=disks.Where(d=>d[0]==part[0]&&d[1].Length!=0).ToArray();
                if(ids.Length!=1)continue;
                var matches=media.Where(m=>m[0].Equals(ids[0][1],StringComparison.OrdinalIgnoreCase)).ToArray();
                if(matches.Length==1 && matches[0][1] is "3" or "4")
                    result[part[1]]=matches[0][1]=="3"?"HD":ids[0][2]=="17"?"SSD NVMe":ids[0][2]=="11"?"SSD SATA":"SSD";
            }
        }
        catch(Exception ex) when(ex is Wmi.ManagementException or COMException or InvalidComObjectException or UnauthorizedAccessException or InvalidCastException)
        {result.Clear();}
        return result;
    }
    static List<string[]> Query(string table,params string[] fields)=>QueryCore(table,null,fields);
    static List<string[]> QueryCore(string table,Wmi.ManagementScope? borrowedService,params string[] fields)
    {
        var rows=new List<string[]>();
        try
        {
            var service=borrowedService??new Wmi.ManagementScope(table.StartsWith("MSFT_")?@"\\.\root\Microsoft\Windows\Storage":@"\\.\root\cimv2");
            if(borrowedService is null)service.Connect();
            if(!service.IsConnected)return rows;
            using var searcher=new Wmi.ManagementObjectSearcher(service,new Wmi.ObjectQuery($"SELECT {string.Join(",",fields)} FROM {table}"),new Wmi.EnumerationOptions{ReturnImmediately=true,Rewindable=false,BlockSize=32,Timeout=TimeSpan.FromSeconds(12)});
            using var result=searcher.Get();foreach(Wmi.ManagementObject row in result)
            using(row)
            {
                var values=new string[fields.Length];
                for(int i=0;i<fields.Length;i++)values[i]=Convert.ToString(row.GetPropertyValue(fields[i]))?.Trim()??"";
                rows.Add(values);
            }
        }
#if !GF_PORTABLE
        catch(Exception ex) when(ex is Wmi.ManagementException or COMException or InvalidComObjectException){Console.Error.WriteLine($"{table}: {ex}");}
#else
        catch(Exception) {throw;}
#endif
        return rows;
    }

    internal static void RoundNavigation(C.Image image)
    {
        if(double.IsFinite(image.Width)&&double.IsFinite(image.Height))
            image.Clip=new W.Media.RectangleGeometry(new W.Rect(0,0,image.Width,image.Height),10,10);
    }

    internal static bool StartupActionAvailable(Row row) =>
        row.CanReview && row.StartupCard is {CanReview:true} &&
        row.Installation is "Habilitado" or "Desabilitado";

    // Visual projection only. The selected identity is re-read by ShowStartupActions.
    internal static void ProjectStartupCard(Row row,C.TextBlock icon,C.Button button,bool nativeGeometry)
    {
        bool available=StartupActionAvailable(row);
        bool enabled=row.Installation=="Habilitado";
        string kind=row.Identity??"";
        bool file=kind.StartsWith("file|",StringComparison.OrdinalIgnoreCase)
            ||row.Publisher.StartsWith("Pasta",StringComparison.OrdinalIgnoreCase)
            ||row.InventoryStatus.StartsWith("Pasta",StringComparison.OrdinalIgnoreCase);
        bool application=row.InventoryStatus=="Aplicativo";
        string shape=application?"M2,2 H10 V10 H2 Z M14,2 H22 V10 H14 Z M2,14 H10 V22 H2 Z M14,14 H22 V22 H14 Z":
            file?"M2,5 H10 L12,7 H22 V20 H2 Z":
            "M5,2 H14 L20,8 V22 H5 Z M14,2 V8 H20 M8,12 H17 M8,16 H17";
        var path=new W.Shapes.Path{Data=W.Media.Geometry.Parse(shape),Width=24,Height=24,Stretch=W.Media.Stretch.Uniform,
            StrokeThickness=1.7,StrokeLineJoin=W.Media.PenLineJoin.Round,IsHitTestVisible=false};
        path.SetResourceReference(W.Shapes.Shape.StrokeProperty,application?"GFFDC044":"GF72C4ED");
        icon.Inlines.Clear();icon.Inlines.Add(new W.Documents.InlineUIContainer(path){BaselineAlignment=W.BaselineAlignment.Center});
        icon.ToolTip=file?"Pasta de inicialização":application?"Aplicativo":row.Publisher;
        icon.IsHitTestVisible=false;
        button.Content=available?(enabled?"Desativar na inicialização":"Ativar na inicialização"):"Somente leitura";
        button.ToolTip=available?"Revisar alteração; confirmação obrigatória":"Somente leitura - ver detalhes";
        W.Automation.AutomationProperties.SetName(button,(string)button.Content+" - "+row.Name);
        if(nativeGeometry){
            double right=C.Canvas.GetLeft(button)+button.Width;
            button.Width=available?225:145;C.Canvas.SetLeft(button,right-button.Width);
            button.FontSize=14;button.FontWeight=W.FontWeights.SemiBold;
        }
    }
    internal static C.Button[] StartupList(C.Canvas page,IReadOnlyList<Row> rows,Func<string,W.FrameworkElement> find,Action<Row>? onSelect=null,Action<Row>? onAction=null,Func<Row,bool>? canSelect=null)
    {
        var selected=(C.TextBlock)find("StartupSelected");
        var origin=(C.TextBlock)find("StartupOrigin");
        var range=(C.TextBlock)find("StartupRange");
        var content=new C.Canvas {Width=992,Height=Math.Max(0,((rows.Count+2)/3)*169-12)};
        var scroll=new SceneGuardScrollViewer {Width=1014,Height=681,Content=content,Focusable=true,
            VerticalScrollBarVisibility=C.ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=C.ScrollBarVisibility.Disabled,
            Background=W.Media.Brushes.Transparent};
        W.Automation.AutomationProperties.SetAutomationId(scroll,"StartupScroll");
        W.Automation.AutomationProperties.SetName(scroll,"Entradas de inicialização");
        C.Canvas.SetLeft(scroll,300);C.Canvas.SetTop(scroll,203);
        var previous=page.Children.OfType<C.ScrollViewer>().FirstOrDefault(v=>W.Automation.AutomationProperties.GetAutomationId(v)=="StartupScroll");
        var slots=previous?.Tag as (C.Border face,C.TextBlock icon,C.TextBlock title,C.TextBlock scope,C.Button button)[] ?? Enumerable.Range(0,12).Select(i=>{
            var title=(C.TextBlock)find("StartupName"+i);
            var scope=(C.TextBlock)find("StartupScope"+i);
            var button=(C.Button)find("StartupDetails"+i);
            int pos=page.Children.IndexOf(title);
            if(pos<2||page.Children[pos-2] is not C.Border face||page.Children[pos-1] is not C.TextBlock icon)
                throw new InvalidDataException("Estrutura do cartão de inicialização "+i);
            return (face,icon,title,scope,button);
        }).ToArray();
        scroll.Tag=slots;
        if(previous!=null)page.Children.Remove(previous);
        foreach(var legacy in page.Children.OfType<C.Button>().Where(b=>b.Name is "StartupBack" or "StartupNext").ToArray())
            page.Children.Remove(legacy);
        foreach(var s in slots)
        {
            page.Children.Remove(s.face);page.Children.Remove(s.icon);page.Children.Remove(s.title);
            page.Children.Remove(s.scope);page.Children.Remove(s.button);
        }
        bool Select(Row row)
        {
            if(canSelect!=null&&!canSelect(row))return false;
            content.Tag=row;selected.Text=row.Name;
            selected.ToolTip=row.Name;
            origin.Text="Origem: "+row.Publisher+"\n\nEscopo: "+row.Version.Replace(" • ","\n\nSituação: ");
            onSelect?.Invoke(row);return true;
        }
        range.Text=rows.Count switch {0=>"Nenhuma entrada",1=>"1 entrada",_=>$"{rows.Count} entradas"};
        selected.Text="Sem seleção";origin.Text="";
        var buttons=new C.Button[rows.Count];
        for(int i=0;i<rows.Count;i++)
        {
            var row=rows[i];
            var s=slots[i<12?i:9+i%3];
            T Add<T>(T source,T copy) where T:W.FrameworkElement
            {
                var target=copy;
                if(source.Tag is string keys)
                {
                    foreach(var pair in keys.Split(';'))
                    {
                        var parts=pair.Split('=',2);
                        if(parts.Length!=2 || !parts[1].StartsWith("GF"))continue;
                        var property=(target,parts[0]) switch
                        {
                            (C.TextBlock,"Foreground")=>C.TextBlock.ForegroundProperty,
                            (C.Border,"Background")=>C.Border.BackgroundProperty,
                            (C.Border,"BorderBrush")=>C.Border.BorderBrushProperty,
                            (C.Button,"Background")=>C.Control.BackgroundProperty,
                            (C.Button,"Foreground")=>C.Control.ForegroundProperty,
                            (C.Button,"BorderBrush")=>C.Control.BorderBrushProperty,
                            _=>null
                        };
                        if(property!=null)target.SetResourceReference(property,parts[1]);
                    }
                }
                target.Width=source.Width;target.Height=source.Height;
                C.Canvas.SetLeft(target,C.Canvas.GetLeft(source)-300);
                C.Canvas.SetTop(target,C.Canvas.GetTop(source)-203+Math.Max(0,i/3-3)*169);
                content.Children.Add(target);
                return target;
            }
            C.TextBlock Label(C.TextBlock source,string value)
            {
                var t=Add(source,new C.TextBlock{Foreground=source.Foreground,FontSize=source.FontSize,
                    FontWeight=source.FontWeight,TextWrapping=source.TextWrapping,FontFamily=source.FontFamily});
                t.Text=value;t.ToolTip=value;t.TextTrimming=W.TextTrimming.CharacterEllipsis;return t;
            }
            var face=Add(s.face,new C.Border{Background=s.face.Background,BorderBrush=s.face.BorderBrush,
                CornerRadius=s.face.CornerRadius,BorderThickness=s.face.BorderThickness});face.DataContext=row;
            var cardIcon=Label(s.icon,s.icon.Text);Label(s.title,row.Name);Label(s.scope,row.Version);
            var button=buttons[i]=Add(s.button,new SceneGuardButton{Content=s.button.Content,Background=s.button.Background,
                Foreground=s.button.Foreground,BorderBrush=s.button.BorderBrush,FontSize=s.button.FontSize,
                FontWeight=s.button.FontWeight,Padding=s.button.Padding});
            button.IsEnabled=true;button.Focusable=true;button.ToolTip="Mostrar origem";
            W.Automation.AutomationProperties.SetAutomationId(button,"StartupDetails"+i);
            W.Automation.AutomationProperties.SetName(button,"Ver detalhes de "+row.Name);
            ProjectStartupCard(row,cardIcon,button,true);
            face.MouseLeftButtonDown+=(_,_)=>{if(SceneAccess.Allowed(button))Select(row);};
            button.Click+=(_,_)=>{if(SceneAccess.Allowed(button)){if(Select(row)&&StartupActionAvailable(row))onAction?.Invoke(row);}};
        }
        if(rows.Count>0)Select(rows[0]);
        page.Children.Add(scroll);
        return buttons;
    }

    internal static List<Row> Startup() =>
        Query("Win32_StartupCommand","Name","Location").Where(x=>x[0].Length!=0)
        .Select(x=>new Row(x[0],x[1].StartsWith("HKLM",StringComparison.OrdinalIgnoreCase)?"Computador":
            x[1].StartsWith("HKCU",StringComparison.OrdinalIgnoreCase)?"Usuário":"Windows",
            x[1].Contains("Run",StringComparison.OrdinalIgnoreCase)?"Registro":"Inicialização"))
        .OrderBy(r=>r.Name,StringComparer.CurrentCultureIgnoreCase).ToList();

    internal static List<Row> Inventory(bool drivers,Action<string>? notice=null,PortableReliabilitySession? reliability=null)
    {
#if GF_PORTABLE
        if(drivers)
        {
            using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(2));
            var inventory=DriverStoreAudit.CaptureForDisplay(timeout.Token);
            if(inventory.Partial && inventory.Items.Count==0)
            {
                var native=NativeHardwareDiscovery.Capture();
                var devices=native.Devices.Where(d=>!string.IsNullOrWhiteSpace(d.InstanceId)).Select(d=>
                    new DriverInventoryEntry(d.InstanceId,d.Name,"","","",null,true)
                    {ReportedPnpClass=d.SetupClass}).ToArray();
                if(devices.Length==0)throw new DriverInventoryUnavailable(inventory.Status);
                var linked=DriverBindingEvidence.Enrich(new DriverInventoryResult(devices,true,inventory.Status),timeout.Token);
                notice?.Invoke(" • Inventário parcial via SetupAPI • somente leitura • WMI sem dados válidos");
                var result=new List<Row>(devices.Length);
                var duplicateNative=!GfTesterProfile.DriverInterventionsAllowed?null:linked.Items.GroupBy(x=>x.DeviceId,StringComparer.OrdinalIgnoreCase)
                    .Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach(var x in linked.Items)
                {
                    var visual=Row.Visual(x);
                    result.Add(new Row(x.DeviceName,Field(x.DeviceBinding?.Version),"N/D",x.DeviceId){
                        CanReview=false,DriverEvidence=duplicateNative is null?null:PortableDriverDeviceEvidence.Create(x,linked,!duplicateNative.Contains(x.DeviceId)),Category=visual.Label,CategoryIcon=visual.Icon,Glyph=V269DriverVisuals.Glyph(x),
                        Details="Fonte: SetupAPI • somente leitura (WMI sem dados válidos)\nCategoria: "+visual.Label+
                            "\nClasse PnP: "+Field(x.ReportedPnpClass)+"\nAssinatura: N/D\nPacote: "+Field(x.DeviceBinding?.InfName)+
                            "\nPresente: Sim"});
                }
                return result;
            }
            // OEM operations require a complete, uniquely identified snapshot.
            // Partial WMI rows are useful for consultation but not for action review.
            if(inventory.Partial)notice?.Invoke(" • Inventário parcial via WMI • somente leitura");
            var duplicateDevices=!GfTesterProfile.DriverInterventionsAllowed?null:inventory.Items.GroupBy(x=>x.DeviceId,StringComparer.OrdinalIgnoreCase)
                .Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return inventory.Items.Select(x=>{var visual=Row.Visual(x);return new Row(DriverHardwareCatalog.DisplayName(x),Field(x.Version),Field(x.Provider),x.DeviceId)
            {
                CanReview=duplicateDevices is not null&&PortableDriverDeviceEvidence.CanReview(x,inventory,!duplicateDevices.Contains(x.DeviceId)),
                DriverEvidence=duplicateDevices is null?null:PortableDriverDeviceEvidence.Create(x,inventory,!duplicateDevices.Contains(x.DeviceId)),
                DriverHistory=duplicateDevices is null?null:PortableDriverHistoryView.Create(x,inventory,!duplicateDevices.Contains(x.DeviceId)),
                Category=visual.Label,CategoryIcon=visual.Icon,Glyph=V269DriverVisuals.Glyph(x), Details="Categoria: "+visual.Label+"\n"+(inventory.Partial?"Inventário parcial\n":"")+
                    "Classe: "+Field(x.ReportedDriverClass)+"\nAssinatura: "+x.SignatureLabel+
                    "\nBarramento: "+Field(x.DeviceId.Split('\\')[0])+"\nPacote: "+Field(x.InfName)+
                    "\nPresente: "+(x.Present switch{true=>"Sim",false=>"Não",_=>"N/D"})
            };}).ToList();
        }
        static string Field(string? s)=>string.IsNullOrWhiteSpace(s)?"N/D":s;
#else
        if(drivers)return Query("Win32_PnPSignedDriver","DeviceName","DriverVersion","Manufacturer","DeviceID")
            .Where(r=>r[0].Length>0).Select(r=>new Row(r[0],r[1],r[2],r[3])).ToList();
#endif
#if GF_PORTABLE
        var scan=PortableAppActions.Scan();
        var visible=scan.Items.Where(x=>!x.Hidden).ToArray();
        var rows=visible
            .Select(x=>{bool update=false; /* A local installation recipe is not a current official update observation. */return new Row(x.Name,x.Version,x.Publisher,x.InventoryId){
                CanReview=scan.Complete&&!x.Restricted,
                AppRemovalEligible=scan.Complete&&!x.Restricted&&(PortableAppActions.CanRemove(x,scan)||(!PortableAppActions.SharedSevenZipEditions(x,scan.Items)&&PortableRegisteredUninstall.CanOffer(x))),
                AppUpdateProven=update,
                AppDeclaredDate=x.DeclaredDate,AppDeclaredSizeBytes=x.DeclaredSizeBytes,AppSizeRoot=x.InstallLocation,
                LocalImage=new(()=>Task.FromResult(V269LocalIconSource.Parse(x.DisplayIcon) is {} local?LocalIcons.Read(local):null)), Installation=x.DateLabel,
                InventoryStatus=x.Restricted?"Somente leitura":update?"Atualização disponível":"Não verificado",
                Details=(x.RegisteredMsi?"Instalação / última manutenção (MSI, declarada): ":"Instalação (declarada): ")+x.DateLabel+
                    "\nTipo: "+(x.RegisteredMsi?"Windows Installer (MSI)":"Registro do Windows")+
                    "\nEscopo: "+(x.InventoryId.StartsWith("CurrentUser|")?"Usuário atual":"Computador")+
                    "\nRegistro: "+(x.InventoryId.Contains("|Registry64|")?"64 bits":"32 bits")+
                    "\nProteção: "+(x.Restricted?"Somente inventário":"Sujeito à verificação de elegibilidade")+"\nLocal: "+Field(x.InstallLocation)
            };}).ToList();
        var packages=LocalMsixInventory.ReadCurrentUser();
        var complete=packages.Status=="ok" && packages.Failures==0 && packages.Items.All(x=>!x.Stale);
        notice?.Invoke((scan.Complete?"":" • Registro parcial")+(complete?"":" • MSIX incompleto"));
        var registry=visible.Select(x=>new InstalledApp(x.Name,x.Version,x.Publisher,false,
            InstallType:x.RegisteredMsi?"msi":"registry",InventoryId:x.InventoryId,InstallLocation:x.InstallLocation)).ToArray();
        var merged=LocalMsixInventory.MergeWithRegistry(packages.Items,registry);
        // Prefer the actual MSIX row only when complete coverage proves an
        // exact current-user ARP alias. Keep registry safety inventory intact.
        if(scan.Complete&&complete)
        {
            var aliases=registry.Where(r=>merged.Any(p=>LocalMsixInventory.IsProvenRegistryAlias(p,r)))
                .Select(r=>r.InventoryId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            rows.RemoveAll(r=>r.Identity is {} id&&aliases.Contains(id));
        }
        var reviewableMsix=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var app in merged)
        {
            var date=app.DeclaredDate?.ToString("dd/MM/yyyy",System.Globalization.CultureInfo.InvariantCulture)??"Não informado";
            var request=new MsixRemovalRequest(app.PackageFullName,app.PackageFamilyName,app.PackageName,
                app.PublisherId,app.Version,app.Name,LocalMsixInventory.InventoryId(app),app.SystemSigned);
            bool eligible=scan.Complete&&complete&&!app.Stale&&MsixUninstall.CanOffer(request);
            bool terminal=scan.Complete&&complete&&PortableTerminalUpdate.CanOffer(app);
            if(eligible||terminal)reviewableMsix.Add(LocalMsixInventory.InventoryId(app));
            rows.Add(new Row(app.Name,app.Version,app.Publisher,LocalMsixInventory.InventoryId(app)){
                CanReview=eligible||terminal,TerminalUpdate=terminal?app:null,AppRemovalEligible=eligible,AppDeclaredDate=app.DeclaredDate,AppSizeRoot=app.ObservedLocation,MsixRemoval=eligible?request:null,Installation=date,
                InventoryStatus=app.Stale?"Leitura anterior":eligible||terminal?"Revisão MSIX":complete?"Somente leitura":"Inventário parcial",
                Details="Microsoft Store • MSIX • Usuário atual\nInstalação ou atualização: "+date+
                    "\nArquitetura: "+Field(app.ObservedArchitecture)+"\nPacote: "+app.PackageFullName+
                    (eligible?"\nRemoção do usuário atual exige revisão.":terminal?"\nConsultar versão oficial do Terminal.":"\nSomente inventário")+(app.Stale?" • última leitura completa":"")+"\n"+app.DeclaredDescription,
                LocalImage=new(()=>PackageLogo(app,complete))
            });
        }
        if(!scan.Complete||!complete)
            for(int i=0;i<rows.Count;i++)rows[i]=rows[i] with {CanReview=false,AppRemovalEligible=false,AppUpdateProven=false,MsixRemoval=null,TerminalUpdate=null,IsStale=true,InventoryStatus="Inventário parcial"};
        if(reliability is not null)
        {
            var removable=rows.Where(x=>x.AppRemovalEligible&&x.Identity is not null).Select(x=>x.Identity!).ToHashSet(StringComparer.OrdinalIgnoreCase);
            try{reliability.ObserveReviewed(visible,merged,scan.Complete&&complete,reviewableMsix,removable);}
            catch(Exception ex) when(ex is not OutOfMemoryException){try{reliability.ReadFailed();}catch(Exception failure) when(failure is not OutOfMemoryException){}}
        }
        return rows;
        static async Task<System.Windows.Media.ImageSource?> PackageLogo(LocalMsixApp app,bool complete)
        {
            if(V269MsixIconSource.From(app,complete) is not {} source)return null;
            var bytes=await PackageIcons.ReadMsixAsync(source).ConfigureAwait(false);
            if(bytes is null)return null;
            try
            {
                using var stream=new MemoryStream(bytes);
                var image=new System.Windows.Media.Imaging.BitmapImage();
                image.BeginInit();
                image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                image.DecodePixelWidth=48;
                image.StreamSource=stream;
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch(Exception ex) when(ex is IOException or NotSupportedException or FormatException or ArgumentException or ExternalException){return null;}
        }
#else
        var rows=new HashSet<Row>();
        foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
        {
            using var root=RegistryKey.OpenBaseKey(hive,view);
            using var list=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            if(list==null)continue;
            foreach(string key in list.GetSubKeyNames())
            {
                try
                {
                    using var entry=list.OpenSubKey(key);
                    if(entry?.GetValue("DisplayName") is string name && !string.IsNullOrWhiteSpace(name) && entry.GetValue("SystemComponent") is not 1)
                        rows.Add(new(name,entry.GetValue("DisplayVersion") as string??"",entry.GetValue("Publisher") as string??""));
                }
                catch(UnauthorizedAccessException){continue;}
            }
        }
        return rows.ToList();
#endif
    }

    internal static Dictionary<string,string> Hardware()=>ReadHardware(true);
#if GF_PORTABLE
    internal static Dictionary<string,HomeField> HardwareInventory(CancellationToken stop,Action<WindowsPlatformHardwareSnapshot>? diagnostic=null)
    {
        var fields=HomeField.All.Where(x=>x.Value==HomeSource.Inventory)
            .ToDictionary(x=>x.Key,_=>HomeField.Absent);
        void Value(string id,string? value)=>fields["Metric"+id]=HomeField.Value(value);
        void Safe(string ids,Action read)
        {
            try{read();}
            catch(Exception ex) when(ex is not OutOfMemoryException and not OperationCanceledException)
            {
                foreach(string id in ids.Split(' '))fields[id.StartsWith("Model")?id:"Metric"+id]=HomeField.Failed;
            }
        }
        Safe("4_0 4_1 4_2",()=>{
            var row=Query("Win32_OperatingSystem","Caption","BuildNumber","OSArchitecture").SingleOrDefault();
            if(row is null)return;
            Value("4_0",row[0]);Value("4_1",row[1]);Value("4_2",row[2]);
        });
        Safe("Model0 0_0 0_1 0_2 0_3 0_4 2_1 2_2 2_3 3_0 3_1 3_2 3_3 3_4 4_6",()=>{
            var platform=WindowsPlatformHardwareProvider.Capture(stop,includeLogicalCpuLoads:false);
            diagnostic?.Invoke(platform);
            foreach(var (id,value) in HomeField.Platform(platform))
                fields[id]=value;
        });
        Safe("4_4",()=>{
            using var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State");
            Value("4_4",key?.GetValue("UEFISecureBootEnabled") switch {1=>"Ativa",0=>"Inativa",_=>null});
        });
        Safe("4_5",()=>Value("4_5",V269TpmReader.Capture()));
        return fields;
    }
#endif
    static Dictionary<string,string> ReadHardware(bool includeLive)
    {
        var values=new Dictionary<string,string>();
        void Bind(string table,string fields,params string[] ids)
        {
            var row=Query(table,fields.Split(',')).FirstOrDefault();
            if(row==null)return;
            for(int i=0;i<ids.Length;i++)if(row[i].Length>0)values[ids[i]]=row[i];
        }
        if(includeLive)
            Bind("Win32_OperatingSystem","Caption,BuildNumber,OSArchitecture,TotalVisibleMemorySize,FreePhysicalMemory","Metric4_0","Metric4_1","Metric4_2","total","free");
        else
            Bind("Win32_OperatingSystem","Caption,BuildNumber,OSArchitecture","Metric4_0","Metric4_1","Metric4_2");
        Bind("Win32_BaseBoard","Manufacturer,Product","Metric3_0","Metric3_1");
        if(includeLive)
            Bind("Win32_Processor","NumberOfCores,NumberOfLogicalProcessors,LoadPercentage,Architecture,L3CacheSize,SocketDesignation",
                "cores","threads","Metric0_6","architecture","cacheKB","Metric3_4");
        else
            Bind("Win32_Processor","NumberOfCores,NumberOfLogicalProcessors,Architecture,L3CacheSize,SocketDesignation",
                "cores","threads","architecture","cacheKB","Metric3_4");
        string? cpu=values.GetValueOrDefault("architecture") switch
        {
            "0"=>"x86","5"=>"ARM","6"=>"IA64","9"=>"x64","12"=>"ARM64",_=>null
        };
        if(cpu!=null)values["Metric0_0"]=cpu;
        if(int.TryParse(values.GetValueOrDefault("cacheKB"),out var cache)&&cache>0)
            values["Metric0_4"]=$"{cache/1024d:0.##} MiB";
        Bind("Win32_BIOS","SMBIOSBIOSVersion","Metric3_3");
        if(includeLive)
        {
            var uptime=TimeSpan.FromMilliseconds(Environment.TickCount64);
            values["Metric4_3"]=$"{uptime.Days}d {uptime.Hours:00}h {uptime.Minutes:00}min";
        }
        Bind("Win32_VideoController","DriverVersion","Metric1_3");
        Bind("Win32_PhysicalMemory","ConfiguredClockSpeed,SMBIOSMemoryType","Metric2_2","memoryType");
        string? memory=values.GetValueOrDefault("memoryType") switch
        {
            "24"=>"DDR3","26"=>"DDR4","30"=>"LPDDR4","34"=>"DDR5","35"=>"LPDDR5",_=>null
        };
        if(memory!=null)values["Metric2_1"]=memory;
        if(values.ContainsKey("Metric2_2"))values["Metric2_2"]+=" MHz";
        if(values.ContainsKey("Metric0_6"))values["Metric0_6"]+="%";
        if(values.ContainsKey("cores")&&values.ContainsKey("threads"))values["Metric0_1"]=values["cores"]+"/"+values["threads"];
        if(double.TryParse(values.GetValueOrDefault("total"),out double total)&&total>0&&double.TryParse(values.GetValueOrDefault("free"),out double free))
        {
            double used=total-free;
            values["Percent"]=(100*used/total).ToString();
            values["Metric2_0"]=$"{total/1048576:F1} GiB";
            values["Metric2_5"]=$"{used/total:P0}";
            values["Metric2_6"]=$"{free/1048576:F1} GiB";
            values["RamUsage"]=$"{used/1048576:F2} / {total/1048576:F2} GiB ({used/total:P0})";
            values["RamFree"]="Disponível: "+values["Metric2_6"];
        }
        return values;
    }

#if GF_PORTABLE
    private sealed record InventoryBindings(Action Detach,Action Revoke,Action RefreshEvidence);
    internal static void RefreshEvidenceOrdering(C.TextBox search)=> (search.Tag as InventoryBindings)?.RefreshEvidence();
    // Explicit Verificar only: no network or driver-store package audit during tab navigation.
    // These observations color review buttons; execution still requires the existing fresh guards.
    internal static async Task<string> VerifyInventoryColors(List<Row> rows,bool drivers,bool administrator,CancellationToken cancellation)
    {
        using var budget=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        budget.CancelAfter(TimeSpan.FromMinutes(2));var token=budget.Token;
        if(drivers)
        {
            if(!GfTesterProfile.DriverInterventionsAllowed)return "";
            var inventory=DriverStoreAudit.CaptureWithPackages(token);
            if(inventory.Partial)return " • Driver Store inconclusivo";
            var unique=inventory.Items.GroupBy(x=>x.DeviceId,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single(),StringComparer.OrdinalIgnoreCase);
            var reviewable=rows.Where(x=>x.CanReview&&!x.IsStale&&x.Identity is not null&&unique.TryGetValue(x.Identity,out var d)&&d.Version==x.Version&&d.Provider==x.Publisher).ToArray();
            foreach(var row in reviewable)row.SetDriverRemovalAllowed(administrator&&DriverSilentUninstall.Evaluate(inventory,unique[row.Identity!]).Allowed);
            var official=await DriverOfficialLookup.Start(inventory,token).WaitAsync(token);
            if(official.Partial)return " • Ofertas de drivers inconclusivas";
            foreach(var row in reviewable)
            {
                token.ThrowIfCancellationRequested();
                var report=PortableDriverOfferReviewView.Create(inventory,unique[row.Identity!],official,token);
                row.ShowOffers(report,administrator);
            }
            return " • Consulta oficial concluída";
        }
        var local=PortableAppActions.Scan();
        var scan=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
        if(!local.Complete||scan.Registry.ReadFailures>0||scan.Msix.Failures>0||scan.Msix.Status!="ok")return " • Fontes Registro/MSIX incompletas";
        var rowById=rows.Where(x=>x.CanReview&&!x.IsStale&&x.Identity is not null).GroupBy(x=>x.Identity!,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single(),StringComparer.OrdinalIgnoreCase);
        var chosen=new Dictionary<string,ProgramEntry>(StringComparer.OrdinalIgnoreCase);
        foreach(var app in local.Items)
            if(rowById.TryGetValue(app.InventoryId,out var row)&&row.Name==app.Name&&row.Version==app.Version&&row.Publisher==app.Publisher&&
                PortableAutomaticDiscovery.ExactForAdvisory(app,scan) is {} verified&&!PortableAppActions.HasPending(app.InventoryId)&&!PortableReviewedMsi.PendingFor(app))
                chosen.TryAdd(app.InventoryId,verified);
        if(chosen.Count==0)return " • Nenhuma identidade elegível para consulta";
        var all=scan.Items.ToArray();
        var result=await AutomaticUpdateDiscovery.QueryAsync(all,all.Select(x=>PortableAutomaticDiscovery.Project(x,chosen.GetValueOrDefault(x.InventoryId)!)).ToArray(),token);
        token.ThrowIfCancellationRequested();
        var fresh=MaintenanceInventoryBridge.ScanAllInstalledAppsForSafety();
        if(fresh.Registry.ReadFailures>0||fresh.Msix.Failures>0||fresh.Msix.Status!="ok")return " • Registro/MSIX mudou ou está incompleto";
        var after=fresh.Items.GroupBy(x=>x.InventoryId,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single(),StringComparer.OrdinalIgnoreCase);
        foreach(var finding in result.Findings.Where(x=>x.EvidenceKind=="authenticated-installer-manifest").GroupBy(x=>x.Installed.InventoryId,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1).Select(g=>g.Single()))
        {
            var id=finding.Installed.InventoryId;
            if(chosen.TryGetValue(id,out var before)&&after.TryGetValue(id,out var current)&&rowById.TryGetValue(id,out var row)&&
               AutomaticAppInstallation.Binding(before)==AutomaticAppInstallation.Binding(current)&&
               VerifiedUpdaters.TryVersion(row.Version,out var old)&&VerifiedUpdaters.TryVersion(finding.LatestVersion,out var next)&&next>old)
                row.SetAppPublishedVersion(true);
        }
        return result.Diagnostic.Status=="ok"&&!scan.Incomplete&&!fresh.Incomplete?" • Consulta oficial concluída":" • Consulta oficial parcial (sem autorização de execução)";
    }
    private const string StaleNotice=" \u2022 Fotografia anterior \u2022 somente leitura at\u00e9 nova consulta v\u00e1lida";
#endif
    internal static async Task Populate(C.ListBox list,C.TextBox search,C.ComboBox order,bool drivers,bool check,Action<bool>? publishing=null,CancellationToken cancellation=default,PortableReliabilitySession? reliability=null,bool discover=false,bool administrator=false)
    {
#if GF_PORTABLE
        string? selected=(list.SelectedItem as Row)?.Identity;
        // Invalidate the prior snapshot before the asynchronous read, under the
        // existing publishing guard so retained-scene presentation stays coherent.
        if(search.Tag is InventoryBindings previous)
        {
            publishing?.Invoke(true);
            try{previous.Revoke();}
            finally{publishing?.Invoke(false);}
        }
#endif
        string warning=""; List<Row> rows;
        reliability?.ReadStarted();
        try{rows=check?Inventory(drivers,reliability:reliability):await Task.Run(()=>Inventory(drivers,value=>warning=value,reliability),cancellation);}
        catch{if(reliability is not null)try{await Task.Run(reliability.ReadFailed);}catch(Exception ex) when(ex is not OutOfMemoryException){} throw;}
#if GF_PORTABLE
        if(discover&&!check&&rows.Any(x=>x.CanReview&&!x.IsStale))
        {
            try{warning+=await Task.Run(()=>VerifyInventoryColors(rows,drivers,administrator,cancellation),cancellation);}
            catch(OperationCanceledException) when(cancellation.IsCancellationRequested){throw;}
            catch(Exception ex) when(ex is not OutOfMemoryException){warning+=" • Consulta oficial inconclusiva";}
        }
#endif
        if(!check)
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        cancellation.ThrowIfCancellationRequested();
        publishing?.Invoke(true);
        try
        {
        list.Tag=warning;
#if !GF_PORTABLE
        string? selected=(list.SelectedItem as Row)?.Identity;
#endif
        void Filter()
        {
            var subset=rows.Where(r=>r.Name.Contains(search.Text,StringComparison.CurrentCultureIgnoreCase));
#if GF_PORTABLE
            if(!drivers){list.ItemsSource=AppInventoryOrdering.Apply(subset,(AppInventorySort)Math.Clamp(order.SelectedIndex,0,AppInventoryOrdering.Labels.Length-1));}
            else{list.ItemsSource=DriverInventoryOrdering.Apply(subset,(DriverInventorySort)Math.Clamp(order.SelectedIndex,0,DriverInventoryOrdering.Labels.Length-1));}
#else
            list.ItemsSource=(order.SelectedIndex==1?subset.OrderByDescending(r=>r.Name):subset.OrderBy(r=>r.Name)).ToArray();
#endif
        }
        search.IsReadOnly=false;
        search.Focusable=order.Focusable=true;
        int ordering=order.SelectedIndex;
#if GF_PORTABLE
        if(search.Tag is InventoryBindings previousBindings)previousBindings.Detach();
#else
        if(search.Tag is Action detach)detach();
#endif
        order.Items.Clear();
#if GF_PORTABLE
        if(drivers)
        {
            foreach(var label in DriverInventoryOrdering.Labels)order.Items.Add(label);
            order.Style=(W.Style)order.FindResource("GFAppOrderingStyle");
            W.Automation.AutomationProperties.SetName(order,"Ordenar drivers");
        }
        else
        {
            foreach(var label in AppInventoryOrdering.Labels)order.Items.Add(label);
            order.Style=(W.Style)order.FindResource("GFAppOrderingStyle");
            W.Automation.AutomationProperties.SetName(order,"Ordenar aplicativos");
        }
#else
        foreach(var label in GfOperationSimulation.ApprovedChoices(drivers?"V269DriversSort":"V269AppSort").Take(2))order.Items.Add(label);
#endif
#if GF_PORTABLE
        order.SelectedIndex=drivers?Math.Clamp(ordering,0,DriverInventoryOrdering.Labels.Length-1):Math.Clamp(ordering,0,AppInventoryOrdering.Labels.Length-1);
#else
        order.SelectedIndex=ordering==1?1:0;
#endif
        void SearchChanged(object sender,C.TextChangedEventArgs e)=>Filter();
#if GF_PORTABLE
        var sizeCancellation=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        bool sizeStarted=false;
#endif
        void OrderChanged(object sender,C.SelectionChangedEventArgs e)
        {
            Filter();
#if GF_PORTABLE
            order.ToolTip="Ordenar • "+order.SelectedItem;
            W.Automation.AutomationProperties.SetHelpText(order,order.ToolTip.ToString());
            if(!drivers)
            {
                order.ToolTip="Ordenar • "+order.SelectedItem;
                W.Automation.AutomationProperties.SetHelpText(order,order.ToolTip.ToString());
                if(order.SelectedIndex>=0&&AppInventoryOrdering.IsSize((AppInventorySort)order.SelectedIndex))_=EnrichSizes();
            }
#endif
        }
        search.TextChanged+=SearchChanged;
        order.SelectionChanged+=OrderChanged;
#if GF_PORTABLE
        async Task EnrichSizes()
        {
            if(sizeStarted||rows.Any(x=>x.IsStale))return;
            sizeStarted=true;var token=sizeCancellation.Token;
            order.ToolTip="Ordenar • coletando tamanhos locais sem bloquear a interface";
            try
            {
                var measured=await Task.Run(()=>{
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    var allRoots=rows.Select(x=>(row:x,root:AppInventoryMetadata.CanonicalMeasuredRoot(x.AppSizeRoot))).ToArray();
                    var candidates=allRoots.Where(x=>x.row.AppSizeBytes==null)
                        .Where(x=>x.root!=null).ToArray();
                    var locations=allRoots.Select(x=>x.root).Where(x=>x!=null)
                        .GroupBy(x=>x!,StringComparer.OrdinalIgnoreCase).ToDictionary(x=>x.Key,x=>x.Count(),StringComparer.OrdinalIgnoreCase);
                    var result=new List<(Row row,long bytes)>();
                    foreach(var item in candidates)
                    {
                        token.ThrowIfCancellationRequested();
                        if(timer.Elapsed>TimeSpan.FromSeconds(15))break;
                        if(locations[item.root!]!=1||locations.Keys.Any(x=>!x.Equals(item.root,StringComparison.OrdinalIgnoreCase)&&(x.StartsWith(item.root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||item.root!.StartsWith(x+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))))continue;
                        if(AppInventoryMetadata.MeasureLogicalBytes(item.root!,TimeSpan.FromSeconds(1),token) is long length)
                            result.Add((item.row,length));
                    }
                    return result;
                },token);
                if(token.IsCancellationRequested||rows.Any(x=>x.IsStale))return;
                var selectedIdentity=(list.SelectedItem as Row)?.Identity;
                foreach(var (row,bytes) in measured)row.AppMeasuredSizeBytes=bytes;
                if(order.SelectedIndex>=0&&AppInventoryOrdering.IsSize((AppInventorySort)order.SelectedIndex))
                {Filter();RestoreSelection(selectedIdentity);}
                order.ToolTip="Ordenar • "+order.SelectedItem+" • "+rows.Count(x=>x.AppSizeBytes.HasValue)+" tamanhos identificados de "+rows.Count;
                W.Automation.AutomationProperties.SetHelpText(order,order.ToolTip.ToString());
            }
            catch(OperationCanceledException){}
        }
        void Detach(){sizeCancellation.Cancel();sizeCancellation.Dispose();search.TextChanged-=SearchChanged;order.SelectionChanged-=OrderChanged;}
#else
        void Detach(){search.TextChanged-=SearchChanged;order.SelectionChanged-=OrderChanged;}
#endif
        void RestoreSelection(string? identity)
        {
            if(identity!=null&&list.Items.OfType<Row>().Where(r=>string.Equals(r.Identity,identity,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray() is [var match])
                list.SelectedItem=match;
        }
#if GF_PORTABLE
        void Revoke()
        {
            sizeCancellation.Cancel();
            var identity=(list.SelectedItem as Row)?.Identity;
            list.Tag=StaleNotice;
            for(int i=0;i<rows.Count;i++)rows[i]=rows[i].AsStale();
            Filter();RestoreSelection(identity);
        }
        void RefreshEvidence(){
            bool relevant=drivers?DriverInventoryOrdering.IsOffer((DriverInventorySort)order.SelectedIndex):
                (AppInventorySort)order.SelectedIndex is AppInventorySort.OnlyUpdates or AppInventorySort.UpdatesFirst;
            if(!relevant)return;
            var identity=(list.SelectedItem as Row)?.Identity;publishing?.Invoke(true);
            try{Filter();RestoreSelection(identity);}finally{publishing?.Invoke(false);}
        }
        search.Tag=new InventoryBindings(Detach,Revoke,RefreshEvidence);
#else
        search.Tag=(Action)Detach;
#endif
#if GF_PORTABLE
        list.ItemTemplate=(W.DataTemplate)list.FindResource(drivers?(GfLayoutRegion.GetCompactInventory(list)?"GFCompactDriverRow":GfLayoutRegion.GetPreparedSelection(list)?"GFDriversVisualRow":"InventoryRow"):(GfLayoutRegion.GetCompactInventory(list)?"GFCompactApplicationRow":"ApplicationRow"));
#else
        search.Tag=(Action)Detach;
        list.ItemTemplate=Template();
#endif
        Filter();
        RestoreSelection(selected);
#if GF_PORTABLE
        if(!drivers&&order.SelectedIndex>=0&&AppInventoryOrdering.IsSize((AppInventorySort)order.SelectedIndex))_=EnrichSizes();
#endif
        if(check)
        {
            if(rows.Count==0)throw new InvalidDataException("Inventário vazio");
            search.Text=Guid.NewGuid().ToString();
            if(list.Items.Count!=0)throw new InvalidDataException("Filtro");
            search.Clear();
            order.SelectedIndex=1;
            if(!list.Items.Cast<Row>().SequenceEqual(rows.OrderByDescending(r=>r.Name)))throw new InvalidDataException("Ordenação");
            order.SelectedIndex=0;
            Console.WriteLine($"Drivers={drivers}, registros={rows.Count}, filtro e ordenação OK");
        }
        }
        finally{publishing?.Invoke(false);}
    }
    static System.Windows.DataTemplate Template()
    {
        var line=new System.Windows.FrameworkElementFactory(typeof(C.StackPanel));
        line.SetValue(C.StackPanel.OrientationProperty,C.Orientation.Horizontal);
        foreach(string field in new[]{"Name","Version","Publisher"})
        {
            var cell=new System.Windows.FrameworkElementFactory(typeof(C.TextBlock));
            cell.SetValue(C.TextBlock.WidthProperty,field=="Name"?400d:250d);
            cell.SetValue(C.TextBlock.PaddingProperty,new System.Windows.Thickness(10,16,4,16));
            cell.SetValue(C.TextBlock.TextTrimmingProperty,System.Windows.TextTrimming.CharacterEllipsis);
            cell.SetBinding(C.TextBlock.TextProperty,new System.Windows.Data.Binding(field));
            line.AppendChild(cell);
        }
        return new System.Windows.DataTemplate{VisualTree=line};
    }
}

#if GF_PORTABLE
// Projection of the already correlated original audit. No second SetupAPI/log
// read, no new motor or maintenance authority, and no raw log or device ID in
// display data. Each frozen row carries only the bounded relevant observations.
internal sealed record PortableDriverHistoryLine(DateTime Started,DriverInstallOutcome Outcome)
{
    internal string Label=>Outcome switch {
        DriverInstallOutcome.Succeeded=>"Sucesso informado pelo Windows",
        DriverInstallOutcome.Failed=>"Falha informada pelo Windows",
        DriverInstallOutcome.Unknown=>"Resultado desconhecido",
        _=>"Resultado desconhecido"
    };
    internal string Display=>Started.ToString("dd/MM/yyyy HH:mm:ss.fff",System.Globalization.CultureInfo.InvariantCulture)+" • "+Label;
}
internal sealed record PortableDriverHistoryView(string Inf,string Coverage,IReadOnlyList<PortableDriverHistoryLine> Lines)
{
    internal const string Limit="Registro de instalação não comprova uso atual e não autoriza remoção.";
    internal static PortableDriverHistoryView Create(DriverInventoryEntry entry,DriverInventoryResult inventory,bool unique)
    {
        if(inventory.Partial)
            return new("N/D","Inventário parcial; vínculo dispositivo/INF não confirmado.",[]);
        if(string.IsNullOrWhiteSpace(entry.DeviceId)||!DriverPackageLinks.IsValidInf(entry.InfName)||
            !unique)
            return new("N/D","Identidade do dispositivo ou INF ausente/ambígua.",[]);
        var history=inventory.WindowsHistory;
        if(history is null||history.Unavailable)
            return new(entry.InfName,"Histórico Windows indisponível; não é possível concluir ausência de eventos.",[]);
        // The original audit calls DriverWindowsHistory.Correlate per entry.
        // Filter that bounded result again at the presentation boundary rather
        // than scan the log or invent a link from name or version alone.
        var linked=entry.WindowsEvents.Where(e=>e.DeviceId.Equals(entry.DeviceId.Trim(),StringComparison.OrdinalIgnoreCase)&&
            e.InfName.Equals(entry.InfName,StringComparison.OrdinalIgnoreCase)).ToArray();
        bool partial=history.Partial||history.TailOnly||history.RejectedSections>0||linked.Length!=entry.WindowsEvents.Count;
        var lines=linked.OrderByDescending(e=>e.Started).Take(20)
            .Select(e=>new PortableDriverHistoryLine(e.Started,e.Outcome)).ToArray();
        string coverage=partial?"Histórico parcial; não permite concluir ausência de outros eventos.":"Histórico dos registros Windows consultados.";
        if(history.TailOnly)coverage+=" Trecho final do log.";
        if(history.RejectedSections>0)coverage+=" Seções não interpretadas: "+history.RejectedSections+".";
        if(lines.Length==0)coverage+=" Nenhum vínculo dispositivo/INF explícito nos registros consultados.";
        else coverage+=" "+lines.Length+" evento(s), até 20; data/hora local do log, sem fuso inferido.";
        return new(entry.InfName,coverage,Array.AsReadOnly(lines));
    }
}
#endif

#if GF_PORTABLE
// Explicit comparison of a fresh original WMI observation, separate from
// SetupAPI events and maintenance. Original v1 owns hash, validation and
// atomic persistence. This adapter never reconstructs past installations.
internal static class PortableDriverSnapshotHistory
{
    internal static DriverHistoryResult CaptureAndRecord(CancellationToken validity) =>
        CompareCaptured(DriverHistory.DefaultPath,DateTimeOffset.UtcNow,
            DriverInventory.CaptureForHistory,validity);

    internal static DriverHistoryResult CompareCaptured(string path,DateTimeOffset at,
        Func<CancellationToken,DriverInventoryResult> capture,CancellationToken validity)
    {
        if(!Path.IsPathFullyQualified(path))
            return new(false,false,0,0,0,"Histórico local indisponível: perfil sem caminho válido.");
        validity.ThrowIfCancellationRequested();
        var inventory=capture(validity);
        validity.ThrowIfCancellationRequested();
        var frozen=DriverInventorySnapshot.FreezeStable(inventory,validity);
        validity.ThrowIfCancellationRequested();
        var result=DriverHistory.Record(path,frozen,at,validity);
        if(frozen.HistoryExcludedPrinterAliases>0)
            result=result with {Message=result.Message+" Escopo PnP: "+frozen.HistoryExcludedPrinterAliases+
                " alias de impressão sem instância/INF excluído após comprovação pela fila e pelo spooler. Não é driver PnP."};
        return result;
    }
}
#endif

#if GF_PORTABLE
// Read-only projection of evidence already collected by the original audit.
// No second SetupAPI/WMI query, no interpretation as health or authority.
internal sealed record PortableDriverDeviceEvidence(string Coverage,string Pnp,string Presence,string Association,
    string Binding,string Store,string Signature)
{
    internal const string Limit="O vínculo consultivo não comprova assinatura criptográfica, arquivos carregados, saúde ou compatibilidade e não autoriza manutenção.";
    internal static bool CanReview(DriverInventoryEntry entry,DriverInventoryResult inventory,bool unique)=>
        GfTesterProfile.DriverInterventionsAllowed&&!inventory.Partial&&unique&&
        !string.IsNullOrWhiteSpace(entry.DeviceId)&&DriverInventory.ValidHardwareId(entry.DeviceId);
    internal static PortableDriverDeviceEvidence Create(DriverInventoryEntry entry,DriverInventoryResult inventory,bool unique)
    {
        string pnp=entry.PnpStatusLabel;
        string presence=entry.PresenceLabel;
        string signature=entry.SignatureLabel;
        bool identified=unique&&DriverInventory.ValidHardwareId(entry.DeviceId);
        string association=entry.WithoutSignedDriverAssociation?"Sem associação Win32_PnPSignedDriver observada; não prova ausência de pacote.":"Associação WMI: "+(DriverPackageLinks.IsValidInf(entry.InfName)?entry.InfName:"N/D");
        if(!identified)
            return new("Identidade PnP ausente, inválida ou ambígua; somente leitura.",pnp,presence,association,
                "N/D (identidade não comprovada)","N/D (identidade não comprovada)",signature);
        if(inventory.Partial)
            return new("Inventário parcial; evidências consultivas, sem liberação de ações.",pnp,presence,association,
                "N/D (comparação WMI/SetupAPI não confirmada)","N/D (inventário parcial)",signature);
        string binding=entry.BindingStatus switch
        {
            DriverBindingStatus.Confirmed=>"INF e versão concordam entre WMI e SetupAPI.",
            DriverBindingStatus.Conflicting=>"INF ou versão diverge entre WMI e SetupAPI; candidatura WUA bloqueada pelo motor original.",
            DriverBindingStatus.Incomplete=>"Comparação WMI/SetupAPI incompleta.",
            _=>"Associação SetupAPI indisponível; N/D."
        };
        var package=entry.PackageEvidence;
        string store=!DriverPackageLinks.IsValidInf(entry.InfName)||package is null
            ?"Vínculo de pacote N/D; não comprova ausência."
            :!string.Equals(entry.InfName,package.InfName,StringComparison.OrdinalIgnoreCase)
                ?"INF do pacote diverge da associação WMI; preservar."
                :package.Label;
        if(inventory.Store?.Partial==true)store+=" Auditoria do Driver Store parcial.";
        return new("Fotografia consultiva do inventário, não diagnóstico independente.",pnp,presence,association,binding,store,signature);
    }
}
#endif

#if GF_PORTABLE
// Present the original WUA triage without relabeling its experimental positive
// text as a denial of the G3.2 route. A choice is only a review candidate.
internal sealed record PortableDriverOfferReviewLine(string Title,int Revision,string Reason,DriverUpdatePilotChoice? Choice);
internal sealed record PortableDriverOfferReviewView(string Summary,string Classification,string Coverage,string Version,
    IReadOnlyList<PortableDriverOfferReviewLine> Lines)
{
    internal static PortableDriverOfferReviewView Create(DriverInventoryResult inventory,DriverInventoryEntry selected,
        DriverOfficialResult official,CancellationToken validity)
    {
        validity.ThrowIfCancellationRequested();
        string summary=DriverOfferReview.Summary(inventory,official);
        string classification=DriverCandidateTriage.ClassDisposition(selected.ReportedDriverClass);
        validity.ThrowIfCancellationRequested();
        if(inventory.Partial||official.Partial||official.SearchContext is not { Source:"Windows Update",Online:true })
            return new(summary,classification,"Consulta inconclusiva; nenhuma versão ou ação autorizada.","—",[]);
        var rows=inventory.Items.Where(d=>string.Equals(d.DeviceId,selected.DeviceId,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if(rows.Length!=1||!Equals(rows[0],selected)||!DriverInventory.ValidHardwareId(selected.DeviceId))
            return new(summary,classification,"Instância PnP ausente ou ambígua; somente consulta.","—",[]);
        var matches=official.Matches.Where(m=>string.Equals(m.DeviceId,selected.DeviceId,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(matches.Length==0)
            return new(summary,classification,official.Offered==0?"Nenhuma oferta observada nesta busca; não comprova driver atualizado.":"Nenhum vínculo PnP comprovado para esta instância nesta busca.","—",[]);
        // The current original WUA contract exposes no offered DriverVer. Never
        // substitute installed version, driver date, revision or vendor text.
        var versions=matches.Where(m=>m.OfferedNumericVersionProven&&!string.IsNullOrWhiteSpace(m.OfferedNumericVersion))
            .Select(m=>m.OfferedNumericVersion!).Distinct(StringComparer.Ordinal).Take(2).ToArray();
        string version=versions.Length==1&&matches.All(m=>m.OfferedNumericVersionProven&&!string.IsNullOrWhiteSpace(m.OfferedNumericVersion))?versions[0]:"—";
        var lines=new List<PortableDriverOfferReviewLine>();
        foreach(var match in matches.Take(20))
        {
            validity.ThrowIfCancellationRequested();
            if(!DriverUpdatePilot.TryPrepare(inventory,official,match,out var choice)||choice is null)
                lines.Add(new(match.Offer.Title,match.Offer.Revision,DriverOfferReview.Explain(inventory,official,match),null));
            else if(!DriverG32RecoveryTicket.CanOffer(inventory,selected,choice))
            {
                var oem=DriverSilentUninstall.Evaluate(inventory,selected);
                lines.Add(new(match.Offer.Title,match.Offer.Revision,"BLOQUEADO G3.2: "+(oem.Allowed?"requisitos de identidade, classe ou associação OEM não comprovados.":oem.Reason),null));
            }
            else
                lines.Add(new(match.Offer.Title,match.Offer.Revision,"Candidato apenas à revisão G3.2; versão numérica ofertada, ranking e pacote remoto não comprovados. Backup verificado, autorização e revalidação obrigatórios.",choice));
        }
        validity.ThrowIfCancellationRequested();
        return new(summary,classification,matches.Length>20?"Exibindo 20 de "+matches.Length+" vínculos; outros não autorizados por esta tela.":"Vínculos consultivos da instância; nenhuma instalação iniciada.",version,lines.AsReadOnly());
    }
}
#endif

#if GF_PORTABLE
// Read-only evidence around the original StartupManager.Toggle. It does not
// implement a second writer, nor promise atomicity against other processes.
internal sealed record PortableStartupPayload(string Kind,string Value);
internal sealed record PortableStartupEvidence(PortableStartupPayload? Origin,PortableStartupPayload? Destination);
internal static class PortableStartupReview
{
    const string RunKey=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    const string DisabledKey=@"SOFTWARE\Microsoft\Windows\CurrentVersion\RunDisabledByGerenciador";
    const string RegistryPrefix="Meu usuário · Registro Run · ";
    const string FilePrefix="Meu usuário · Pasta Inicializar · ";
    const string Unconfirmed="Alteração não confirmada; confira origem e destino antes de tentar novamente.";
    static readonly StringComparer Identity=StringComparer.OrdinalIgnoreCase;

    internal static string Execute(StartupItem entry) => ExecuteChecked(entry,
        entry.Kind=="file"?Environment.GetFolderPath(Environment.SpecialFolder.Startup):"",
        ()=>StartupManager.ReadForReview(entry),(item,payload)=>StartupManager.ToggleReviewed(item,payload.Kind,payload.Value),ReadNativeEvidence);

    internal static bool TryExpected(StartupItem entry,string startupRoot,out StartupItem? expected)
    {
        expected=null;
        if(!entry.Editable||string.IsNullOrWhiteSpace(entry.Locator)||entry.Locator.Any(char.IsControl))return false;
        if(entry.Kind=="registry")
        {
            if(!StartupManager.CanManageRegistryName(entry.Locator)||!Identity.Equals(entry.Name,entry.Locator)||!entry.Details.StartsWith(RegistryPrefix,StringComparison.Ordinal))return false;
            expected=entry with {Enabled=!entry.Enabled};
            return true;
        }
        if(!StartupManager.TryFileTarget(entry,startupRoot,out var target)||target is null)return false;
        expected=entry with {Locator=target,Enabled=!entry.Enabled,Details=FilePrefix+target};
        return true;
    }

    internal static string ExecuteChecked(StartupItem entry,string startupRoot,
        Func<IReadOnlyList<StartupItem>> read,Action<StartupItem> toggle,
        Func<StartupItem,StartupItem,PortableStartupEvidence> evidence)
        =>ExecuteChecked(entry,startupRoot,read,(item,_)=>toggle(item),evidence);
    internal static string ExecuteChecked(StartupItem entry,string startupRoot,
        Func<IReadOnlyList<StartupItem>> read,Action<StartupItem,PortableStartupPayload> toggle,
        Func<StartupItem,StartupItem,PortableStartupEvidence> evidence)
    {
        bool dispatched=false;
        try
        {
            if(!TryExpected(entry,startupRoot,out var expected)||expected is null)
                return "Entrada fora do escopo ou inválida; nenhuma alteração executada.";
            bool Relevant(StartupItem x)=>x.Kind==entry.Kind&&
                (Identity.Equals(x.Locator,entry.Locator)||Identity.Equals(x.Locator,expected.Locator));
            var current=read().Where(Relevant).Take(2).ToArray();
            if(current.Length!=1||current[0]!=entry)
                return "Entrada mudou, origem ambígua ou destino ocupado; nenhuma alteração executada.";
            var before=evidence(entry,expected);
            if(before.Origin is null||before.Destination!=null)
                return "Origem indisponível ou destino ocupado; nenhuma alteração executada.";
            if(entry.Kind=="registry"&&(!string.Equals(entry.Details,RegistryPrefix+before.Origin.Value,StringComparison.Ordinal)||
                before.Origin.Kind is not ("String" or "ExpandString")))
                return "Valor do Registro mudou ou tipo não comprovado; nenhuma alteração executada.";
            if(entry.Kind=="file"&&before.Origin.Kind!="file")
                return "Arquivo não comprovado; nenhuma alteração executada.";
            dispatched=true;
            toggle(current[0],before.Origin!); // reviewed payload reaches the sole writer.
            var post=read().Where(Relevant).Take(2).ToArray();
            var after=evidence(entry,expected); // same origin/destination orientation
            if(post.Length!=1||post[0]!=expected||after.Origin!=null||after.Destination!=before.Origin)
                return Unconfirmed;
            return "Alteração confirmada na leitura de origem e destino; efeito esperado no próximo login.";
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            return dispatched?Unconfirmed:"Consulta de segurança inconclusiva; nenhuma alteração executada.";
        }
    }

    internal static PortableStartupEvidence ReadNativeEvidence(StartupItem entry,StartupItem expected)
    {
        if(entry.Kind=="file")
            return ReadFileEvidence(entry.Locator,expected.Locator);
        if(entry.Kind!="registry")throw new InvalidOperationException();
        using var root=RegistryKey.OpenBaseKey(RegistryHive.CurrentUser,RegistryView.Default);
        PortableStartupPayload? ReadValue(string path)
        {
            using var key=root.OpenSubKey(path,writable:false);
            if(key is null)return null;
            var names=key.GetValueNames().Where(n=>Identity.Equals(n,entry.Locator)).Take(2).ToArray();
            if(names.Length==0)return null;
            if(names.Length!=1)throw new IOException();
            var kind=key.GetValueKind(names[0]);
            if(kind is not (RegistryValueKind.String or RegistryValueKind.ExpandString))throw new IOException();
            if(key.GetValue(names[0],null,RegistryValueOptions.DoNotExpandEnvironmentNames) is not string raw||
                key.GetValueKind(names[0])!=kind)throw new IOException();
            return new(kind.ToString(),raw);
        }
        return new(ReadValue(entry.Enabled?RunKey:DisabledKey),ReadValue(entry.Enabled?DisabledKey:RunKey));
    }

    internal static PortableStartupEvidence ReadFileEvidence(string origin,string destination)
    {
        if(!Path.IsPathFullyQualified(origin)||!Path.IsPathFullyQualified(destination)||
            !Identity.Equals(Path.GetDirectoryName(origin),Path.GetDirectoryName(destination)))throw new IOException();
        // A redirected or inaccessible directory is not proof of a safe source.
        for(DirectoryInfo? d=new(Path.GetDirectoryName(origin)!);d!=null;d=d.Parent)
            if(!d.Exists||(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException();
        PortableStartupPayload? ReadFile(string path)
        {
            FileAttributes attrs;
            try{attrs=File.GetAttributes(path);}
            catch(FileNotFoundException){return null;}
            if((attrs&(FileAttributes.ReparsePoint|FileAttributes.Directory|FileAttributes.Device))!=0)throw new IOException();
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            return new("file",Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)));
        }
        return new(ReadFile(origin),ReadFile(destination));
    }
}
#endif

#if GF_PORTABLE
// A card is an immutable, process-local identity for one original StartupItem.
// No path or command in UI action tickets. A replacement snapshot gets new
// cards, even when the underlying entry has the same values.
internal sealed record PortableStartupCard(StartupItem Entry,string Ticket,string Origin,string Scope,string Description,bool CanReview);
internal sealed class PortableStartupSelection
{
    static readonly StringComparer Identity=StringComparer.OrdinalIgnoreCase;
    IReadOnlyList<PortableStartupCard> current=[];
    internal PortableStartupCard? Selected {get;private set;}
    internal static IReadOnlyList<PortableStartupCard> CreateCards(IReadOnlyList<StartupItem> entries,bool registryComplete=true,bool folderComplete=true)
    {
        string Key(StartupItem e)=>e.Kind+"\0"+e.Locator;
        var counts=entries.GroupBy(Key,Identity).ToDictionary(g=>g.Key,g=>g.Count(),Identity);
        var cards=new List<PortableStartupCard>(entries.Count);
        foreach(var entry in entries)
        {
            bool user=entry.Kind is "file" or "registry";
            bool reviewable=user&&entry.Editable&&(entry.Kind=="registry"?registryComplete:folderComplete);
            bool unique=counts[Key(entry)]==1&&!string.IsNullOrWhiteSpace(entry.Locator)&&!entry.Locator.Any(char.IsControl);
            if(entry.Kind=="file")
            {
                bool disabled=entry.Locator.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase);
                string other=disabled?entry.Locator[..^9]:entry.Locator+".disabled";
                unique&=entry.Enabled!=disabled&&!counts.ContainsKey("file\0"+other);
            }
            string origin=entry.Kind=="file"||entry.Details.StartsWith("Todos os usuários · Pasta Inicializar",StringComparison.Ordinal)
                ?"Pasta de inicialização"
                :entry.Kind=="machine"&&entry.Details.StartsWith("Todos os usuários · Registro 32 bits",StringComparison.Ordinal)
                    ?"Registro Run (32 bits)"
                    :entry.Kind=="machine"&&entry.Details.StartsWith("Todos os usuários · Registro 64 bits",StringComparison.Ordinal)
                        ?"Registro Run (64 bits)":"Registro Run";
            string scope=user?"Usuário atual":"Todos os usuários / somente leitura";
            string label=entry.Kind=="file"?Path.GetFileName(entry.Locator):entry.Name;
            string description=label+" • "+origin+" • "+scope+" • "+(entry.Enabled?"Ativa":"Inativa");
            cards.Add(new(entry,Guid.NewGuid().ToString("N"),origin,scope,description,reviewable&&unique));
        }
        return cards.AsReadOnly();
    }
    internal void Replace(IReadOnlyList<PortableStartupCard> cards)
    {
        current=cards.ToArray();
        Selected=current.FirstOrDefault();
    }
    internal void Invalidate()
    {
        current=[];
        Selected=null;
    }
    internal bool TrySelect(PortableStartupCard card,bool allowChange)
    {
        if(ReferenceEquals(Selected,card))return true;
        if(!allowChange||!current.Any(c=>ReferenceEquals(c,card)))return false;
        Selected=card;
        return true;
    }
    internal bool CanReview(PortableStartupCard card)=>card.CanReview&&ReferenceEquals(Selected,card);
}
#endif
