using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Collections;
using System.Net;
using Microsoft.Win32;

var asm=AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args.Single()));
const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
Type T(string n)=>asm.GetType("GerenciadorAplicativos."+n,true)!;
object? S(string t,string m,params object?[] a)=>T(t).GetMethod(m,flags)!.Invoke(null,a);
object? I(object o,string m,params object?[] a)=>o.GetType().GetMethod(m,flags)!.Invoke(o,a);
object New(string t,params object?[] a)=>Activator.CreateInstance(T(t),BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,a,null)!;
object? P(object o,string n)=>o.GetType().GetProperty(n,flags)!.GetValue(o);
object E(string t,string n)=>Enum.Parse(T(t),n);
Array A(string t,params object[] entries){Array arr=Array.CreateInstance(T(t),entries.Length);for(int i=0;i<entries.Length;i++)arr.SetValue(entries[i],i);return arr;}
var results=new List<object>();var errors=new List<string>();int pass=0,fail=0;string group="";int beginPass=0,beginFail=0;
void Group(string name,Action test){group=name;beginPass=pass;beginFail=fail;try{test();}catch(Exception e){fail++;errors.Add(group+": exception "+(e.InnerException??e).Message);}results.Add(new{group,passed=pass-beginPass,failed=fail-beginFail});}
void C(bool value,string reason){if(value)pass++;else{fail++;errors.Add(group+": "+reason);}}
void Throws<TException>(Action a,string reason) where TException:Exception {try{a();C(false,reason);}catch(Exception e){C((e.InnerException??e) is TException,reason);}}
bool B(object? o)=>o is true;
string? Str(object? o)=>o?.ToString();
var now=new DateTime(2026,12,28,16,0,0,DateTimeKind.Utc);var dto=new DateTimeOffset(now);
Group("Inicio/consistencia e sensores",()=>{
 C((int?)S("HomeField","SumPositive",(object)new[]{"8","4"})==12,"sum positive");
 foreach(var a in new[]{Array.Empty<string>(),new[]{"1","0"},new[]{"5","?"},new[]{"2147483647","1"},new[]{"-1"}})
  C(S("HomeField","SumPositive",(object)a)==null,"reject invalid/overflow sum");
 C(Str(S("HomeField","Uniform",(object)new[]{"DDR4","ddr4"}))=="DDR4","uniform ignore case");
 C(S("HomeField","Uniform",(object)new[]{"DDR4","DDR5"})==null,"different modules");
 C(Str(S("HomeField","Firmware",(object)new[]{"true","false"}))=="Mista (firmware)","mixed firmware");
 C(S("HomeField","Firmware",(object)new[]{"invalid"})==null,"invalid firmware null");
 var retention=New("HomeFieldRetention");var observed=S("HomeField","Value","GPU X")!;
 var absent=T("HomeField").GetProperty("Absent",flags)!.GetValue(null)!;
 I(retention,"ObserveGpu","A","LUID1",false,false);
 I(retention,"Resolve","Model1",observed,1000L,500);
 C(Str(P(I(retention,"Resolve","Model1",absent,20000L,500)!,"Text"))=="GPU X *","static retained visibly stale");
 I(retention,"ObserveGpu","B","LUID2",false,false);
 C(Str(P(I(retention,"Resolve","Model1",absent,21000L,500)!,"Text"))=="N/D","topology invalidates identity");
 I(retention,"Resolve","Metric1_5",S("HomeField","Value","40°C")!,1000L,500);
 C(Str(P(I(retention,"Resolve","Metric1_5",absent,1600L,500)!,"Text"))=="N/D","dynamic timeout");
 foreach(var v in new object?[]{null,-1,ulong.MaxValue,1.1,true,"-1","18446744073709551615","abc"})
  C(S("StorageReliabilityCounterMapper","ParseUnsigned",v)==null,"invalid storage sample");
 C((ulong?)S("StorageReliabilityCounterMapper","ParseUnsigned","0")==0,"reported zero preserved");
 C((ulong?)S("StorageReliabilityCounterMapper","ParseUnsigned",123L)==123,"valid storage number");
});
Group("Aplicativos/identidade e dimensao",()=>{
 foreach(var v in new object?[]{null,0,-1,1.5,"100",long.MaxValue})C(S("AppInventoryMetadata","RegistrySizeBytes",v)==null,"reject invalid ARP KiB");
 C((long?)S("AppInventoryMetadata","RegistrySizeBytes",1)==1024,"1 KiB");
 C((long?)S("AppInventoryMetadata","RegistrySizeBytes",uint.MaxValue)==(long)uint.MaxValue*1024,"large KiB");
 var today=new DateOnly(2026,12,28);
 C((DateOnly?)S("V269AppOrdering","ParseRegistryDate","20240229",today)==new DateOnly(2024,2,29),"leap date");
 foreach(var v in new object?[]{null,"20230229","20261229","19791231","2024-01-01","99999999",20240101})
  C(S("V269AppOrdering","ParseRegistryDate",v,today)==null,"invalid or future installation date");
});
Group("Drivers/guardas antes de download",()=>{
 foreach(var c in new[]{"Printer","Image","Ports","pRiNtEr"})C(B(S("DriverUpdatePilot","AllowedClass",c)),"allow eligible class "+c);
 foreach(var c in new string?[]{null,"","Display","Net","USB","System","DiskDrive","SCSIAdapter","Firmware","Unknown"})C(!B(S("DriverUpdatePilot","AllowedClass",c)),"reject essential/unknown class");
 for(int mask=0;mask<512;mask++){
  var a=Enumerable.Range(0,9).Select(i=>(object)((mask&(1<<i))!=0)).ToArray();
  var check=New("DriverUpdatePilotCheck",a);
  C(B(P(check,"BeforeDownload"))==((mask&255)==255),"download gate mask "+mask);
  C(B(P(check,"BeforeInstall"))==(mask==511),"install gate mask "+mask);
 }
 C(!B(S("DriverResidualReviewPolicy","MayDeleteFromWindows",true)),"never delete Windows driver residues");
 C(!B(S("DriverResidualReviewPolicy","MayDeleteFromWindows",false)),"never delete without evidence");
});
Group("Limpeza/escopo restrito",()=>{
 foreach(var id in new[]{"clean-user-temp","clean-windows-temp","clear-update-cache","clean-directx-cache","empty-recycle-bin"})C(S("CleanupTarget","FromTask",id)!=null,"known target "+id);
 foreach(var id in new[]{"clean-all","C:\\Windows","format","empty-recycle-bin --all",""})C(S("CleanupTarget","FromTask",id)==null,"unknown target");
 C(B(P(S("CleanupTarget","FromTask","clean-windows-temp")!,"Elevated")),"system temp requires admin");
 C(B(P(S("CleanupTarget","FromTask","clear-update-cache")!,"Elevated")),"WU cache requires admin");
 C(!B(P(S("CleanupTarget","FromTask","empty-recycle-bin")!,"CanScanDirectory")),"recycle bin is not arbitrary directory");
 C(S("CleanupTarget","ResolveApprovedDirectory","/","/")==null,"volume root rejected");
 C(S("CleanupTarget","ResolveApprovedDirectory","/tmp/gf-audit/temp","/tmp/gf-audit/other")==null,"changed directory rejected");
 C(Str(S("CleanupTarget","ResolveApprovedDirectory","/tmp/gf-audit/temp","/tmp/gf-audit/temp"))=="/tmp/gf-audit/temp","reviewed scope");
});
Group("RAM manual / proteção de identidade",()=>{
 var target=New("MemoryTrimTarget",123,now,"fixture","/tmp/gf-fixture.exe",512L*1048576);
 C(B(S("SelectiveMemoryTrim","SameAuthorizedIdentity",target,123,now,"/tmp/gf-fixture.exe")),"same PID/time/exe");
 C(!B(S("SelectiveMemoryTrim","SameAuthorizedIdentity",target,124,now,"/tmp/gf-fixture.exe")),"different PID");
 C(!B(S("SelectiveMemoryTrim","SameAuthorizedIdentity",target,123,now.AddSeconds(1),"/tmp/gf-fixture.exe")),"PID reused");
 C(!B(S("SelectiveMemoryTrim","SameAuthorizedIdentity",target,123,now,"/tmp/gf-other.exe")),"different executable");
});
Group("Reparo/Rede e BSOD",()=>{
 foreach(var (wire,want) in new[]{("DONE|0","CommandReturnedZero"),("DONE|1","CommandReturnedError"),("DONE|-1","CommandReturnedError"),("DONE|01","NotConfirmed"),("DONE|+1","NotConfirmed"),("DONE|0|1","NotConfirmed"),("OK","NotConfirmed"),("DONE|2147483648","NotConfirmed")})
  C(Str(S("NetworkRepairOutcome","FromWire",wire))==want,"wire "+wire);
 foreach(var ip in new[]{"127.0.0.1","169.254.1.1","0.0.0.0","224.0.0.1","::1","255.255.255.255"})C(!B(S("NetworkDiagnostics","HasUsableIpv4",IPAddress.Parse(ip))),"reject IP "+ip);
 C(B(S("NetworkDiagnostics","HasUsableIpv4",IPAddress.Parse("192.168.1.10"))),"valid IPv4");
 object Scan(string a,string b)=>New("NetworkScan",A("NetworkCheck",New("NetworkCheck","DNS",a,"fixture"),New("NetworkCheck","DNS alternativo",b,"fixture")),a!="OK"||b!="OK");
 var before=Scan("Atenção","Atenção");var after=Scan("OK","OK");
 C(Str(S("NetworkRepairOutcome","ReviewDnsAfterFlush",before,after,E("NetworkRepairWorkerState","CommandReturnedZero")))=="TestRecovered","two DNS tests recovery");
 C(Str(S("NetworkRepairOutcome","ReviewDnsAfterFlush",before,after,E("NetworkRepairWorkerState","CommandReturnedError")))=="NotEvaluated","command error never success");
 C(Str(S("NetworkRepairOutcome","ReviewDnsAfterFlush",before,Scan("OK","Atenção"),E("NetworkRepairWorkerState","CommandReturnedZero")))=="PartiallyRecovered","partial is partial");
 foreach(uint code in new uint[]{0x9F,0x124,0x1A,0x50,0x7E,0x3B,0xA,0xD1,0x116,0x133,0x7B,0xEF,0x101,0x139,0x7A,0x154,0xC2,0x109})C(S("BlueScreenDiagnostic","Advice",code)!=null,"specific BSOD "+code);
 C(S("BlueScreenDiagnostic","Advice",0u)==null&&S("BlueScreenDiagnostic","Advice",0xffffffffu)==null,"unknown stop code not invented");
});
Group("Sistema/Windows Update e energia",()=>{
 string id="71fe8684-ad39-44f3-9d8c-a7fa606b4f08";
 C(Str(S("WindowsUpdateSearchPolicy","VerifiedIdentity",id,7))==id+"@7","canonical update GUID/revision");
 C(S("WindowsUpdateSearchPolicy","VerifiedIdentity",Guid.Empty.ToString(),1)==null,"empty GUID");
 C(S("WindowsUpdateSearchPolicy","VerifiedIdentity",id,0)==null,"zero revision");
 foreach(var v in new[]{id+"@07",id+"@0",id+"@-1",id+"@1 ",id+"@x","arbitrary"})C(S("WindowsUpdateSearchPolicy","CanonicalSelectedIdentity",v)==null,"reject malformed update id");
 foreach(int code in new[]{0,1,3,4,5})Throws<InvalidDataException>(()=>S("WindowsUpdateSearchPolicy","RequireSuccessfulSearch",code),"reject WUA partial code "+code);
 S("WindowsUpdateSearchPolicy","RequireSuccessfulSearch",2);C(true,"successful scan allowed");
 var first=New("WinUpdateChoice",id+"@7","fixture","KB0",false,true);
 var conflict=New("WinUpdateChoice",id+"@8","fixture","KB0",false,true);
 Throws<InvalidDataException>(()=>S("WindowsUpdateSearchPolicy","ValidateOffers",A("WinUpdateChoice",first,conflict)),"conflicting revision");
 foreach(var a in new[]{new[]{"-h","on"},new[]{"-h","off"},new[]{"/getactivescheme"},new[]{"/setactive",id}})C(B(S("PortablePowerCommands","Allowed",(object)a)),"bounded power command");
 foreach(var a in new[]{new[]{"/restoredefaultschemes"},new[]{"-h","invalid"},new[]{"/setactive",Guid.Empty.ToString()},new[]{"/delete","arbitrary"},new[]{"-h","on","extra"}})C(!B(S("PortablePowerCommands","Allowed",(object)a)),"arbitrary power command rejected");

});
Group("Inicializacao e Configuracoes",()=>{
 foreach(var n in new[]{"GerenciadorFinal","gerenciadorfinal-monitor","GerenciadorFinal-Revisao","", "evil\r\n"})C(!B(S("StartupManager","CanManageRegistryName",n)),"protect own/startup name");
 C(B(S("StartupManager","CanManageRegistryName","App fixture")),"ordinary startup entry");
 C(B(S("StartupManager","RegistryPayloadMatches","String","a.exe",RegistryValueKind.String,"a.exe")),"exact startup payload");
 C(!B(S("StartupManager","RegistryPayloadMatches","String","a.exe",RegistryValueKind.String,"b.exe")),"changed startup payload");
 C(!B(S("StartupManager","RegistryPayloadMatches","String","a.exe",RegistryValueKind.ExpandString,"a.exe")),"changed registry kind");
 var ticket=New("ProductActionTicket");
 void Arm()=>I(ticket,"Arm","remove","target",1,dto);
 Arm();C(B(I(ticket,"Take","remove","target",1,dto.AddMinutes(5))),"one exact action");C(!B(I(ticket,"Take","remove","target",1,dto)),"one-shot consumed");
 Arm();C(!B(I(ticket,"Take","remove","other",1,dto)),"changed identity");C(!B(I(ticket,"Take","remove","target",1,dto)),"mismatch consumes");
 Arm();C(!B(I(ticket,"Take","remove","target",1,dto.AddMinutes(6))),"expired consent");
 Arm();C(!B(I(ticket,"Take","remove","target",2,dto)),"different page");
 Arm();C(!B(I(ticket,"Take","remove","target",1,dto.AddSeconds(-1))),"time inversion");
 Arm();I(ticket,"Cancel");C(!B(I(ticket,"Take","remove","target",1,dto)),"cancel");
 foreach(bool available in new[]{false,true})foreach(bool added in new[]{false,true})foreach(bool? elevated in new bool?[]{null,false,true})C(B(S("PortableTrayPolicy","AllowHidden",available,added,elevated))==(available&&added&&elevated==false),"tray guard");
 foreach(string arg in new[]{"--tray","--monitor"}){
  C(B(S("PortableMonitorStartup","IsPreviousGfCommand","\"C:\\GF antigo\\GerenciadorFinal.exe\" "+arg,arg)),"canonical old GF");
  foreach(string cmd in new[]{"\"C:\\GF\\other.exe\" "+arg,"\"C:\\GF\\GerenciadorFinal.exe\" "+arg+" --x","\"\\\\server\\GF\\GerenciadorFinal.exe\" "+arg,"\"C:\\GF\\..\\GerenciadorFinal.exe\" "+arg})
   C(!B(S("PortableMonitorStartup","IsPreviousGfCommand",cmd,arg)),"unknown old launch command stays protected");
 }

});
Group("Perfil de testadores / Auto-start e elevação",()=>{
 bool Flag(string n)=>B(T("GfTesterProfile").GetProperty(n,flags)!.GetValue(null));
 C(Flag("Enabled"),"tester build");
 foreach(var n in new[]{"MonitorAllowed","NetworkDiagnosticsAllowed","DriverInterventionsAllowed","AutomaticMemoryAllowed","AdvancedRepairAllowed","AdvancedCleanupAllowed","ThemeChangesAllowed"})C(!Flag(n),"restricted "+n);
 foreach(string id in new[]{"V269MonitorStartup","GFMonitorOpen","GFDriverUpdate","GFNetworkRepair","V269NetworkTest","GFConnectionQuality","V269RepairCommand1","V269RepairCommand2","V269RepairCommand3","V269RepairCommand9","V269RepairCommand10","V269RepairCommand11","V269CleanupCommand4","GFRamAuto"})C(!B(S("GfTesterProfile","AllowsCommand",id)),"blocked "+id);
 foreach(string id in new[]{"GFAdminSession","GFMainStartup","GFRamTrim","GFStartupToggle","GFInstallReviewedMsi","V269CleanupCommand0","V269RepairCommand4","V269RepairCommand5","V269RepairCommand6","V269RepairCommand7","V269RepairCommand8"})C(B(S("GfTesterProfile","AllowsCommand",id)),"allowed "+id);
 foreach(string[] argv in new[]{Array.Empty<string>(),new[]{"--monitor"},new[]{"--tray","--other"},new[]{"--gf-admin-handoff="+Guid.NewGuid().ToString("N")}})C(!B(S("PortableTrayPolicy","StartInTray",(object)argv)),"not automatic tray");
 C(B(S("PortableTrayPolicy","StartInTray",(object)new[]{"--tray"})),"exact tray opt-in");
 var nonce=Guid.NewGuid();string valid="--gf-admin-handoff="+nonce.ToString("N");
 bool Parse(string[] argv){object?[] ps={argv,Guid.Empty};return B(T("GfAdminHandoffEvents").GetMethod("TryParse",flags)!.Invoke(null,ps))&&(Guid)ps[1]! != Guid.Empty;}
 C(Parse(new[]{valid}),"valid unique handoff");
 C(Parse(new[]{valid,"--gf-shell-compacto"}),"whitelisted presentation argument");
 foreach(var argv in new[]{Array.Empty<string>(),new[]{valid,valid},new[]{valid,"--tray"},new[]{valid,"--monitor"},new[]{valid,"--unknown"},new[]{"--gf-admin-handoff=invalid"},new[]{"--gf-admin-handoff="+Guid.Empty.ToString("N")}})C(!Parse(argv),"invalid handoff rejected");
 foreach(var (state,prev,want) in new (string,string?,bool?)[]{("Enabled",null,true),("Disabled",null,false),("Conflict","old",false),("Conflict",null,null),("Unavailable",null,null)})C((bool?)P(New("StartupEntryObservation",E("MonitorRegistrationState",state),prev),"Checked")==want,"startup state "+state);
});
Group("Catálogo independente de hardware",()=>{
 object Identity(int slot,string name,uint? vendor=null)=>S("StudioHardwareFamilyCatalog","Resolve",slot,name,vendor)!;
 string? Key(int slot,object identity)=>Str(S("GfHardwareArtCatalog","FamilyKey",slot,identity));
 foreach(var (slot,name,vendor,key) in new (int,string,uint?,string)[]{
  (0,"AMD Ryzen 5 4500 6-Core Processor",null,"e07-hardware-ryzen-5"),
  (1,"AMD Radeon RX590 GME",0x1002,"e07-hardware-gpu-amd-radeon-rx"),
  (1,"NVIDIA GeForce RTX 5060 Ti",0x10de,"e07-hardware-gpu-nvidia-geforce-rtx"),
  (0,"Intel(R) Core(TM) i5-12400F",null,"e07-hardware-cpu-intel-core-i5"),
  (1,"Intel Arc A770",0x8086,"e07-hardware-gpu-intel-arc")})
  C(Key(slot,Identity(slot,name,vendor))==key,"known family "+name);
 foreach(var (slot,name,vendor) in new (int,string,uint?)[]{
  (1,"AMD Radeon RX590 GME",0x10de),(1,"Microsoft Basic Display Adapter",null),(1,"NVIDIA GeForce RTX GTX",0x10de),
  (1,"AMD HDMI Audio Controller",0x1002),(0,"unknown",null)})
  C(Key(slot,Identity(slot,name,vendor))==null,"neutral on unconfirmed "+name);
 foreach(var (caption,key) in new[]{("Microsoft Windows 10 IoT Enterprise LTSC","e07-hardware-windows-10-enterprise"),("Microsoft Windows 11 Pro","e07-hardware-windows-11-pro"),("Windows 10 Home Single Language","e07-hardware-windows-10-home"),("Windows Server 2022","e07-hardware-windows-symbol")})
  C(Str(S("GfHardwareArtCatalog","WindowsKey",caption))==key,"OS family "+caption);
 foreach(bool? elevated in new bool?[]{null,false,true})foreach(bool? same in new bool?[]{null,false,true})
  C(B(S("PortableGeneralSettings","StartupAccountEligible",elevated,same))==(elevated==false||elevated==true&&same==true),"interactive startup identity");
});
Console.WriteLine(JsonSerializer.Serialize(new{scope="exact R272 tester artifact; read-only pure policies; no registry, UAC, driver, cleanup, repair, network or WPF execution",pass,fail,results,errors},new JsonSerializerOptions{WriteIndented=true}));
return fail==0?0:1;

