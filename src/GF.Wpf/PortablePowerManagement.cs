using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Windows.Controls;
namespace GerenciadorAplicativos;
internal sealed record PowerPlanSnapshot(Guid? ActiveGuid, IReadOnlyDictionary<string, Guid> Available, string? Error)
{
    internal IReadOnlySet<Guid> Listed { get; init; }=new HashSet<Guid>();
    public Guid? For(string key) => Available.TryGetValue(key, out var id) ? id : null;
}

// Planos oficiais do Windows. Em equipamentos com Modern Standby ou restrições
// de firmware, algumas opções podem não estar disponíveis ou não ser aceitas.
internal static class PowerPlanService
{
    private static readonly Guid Balanced = Guid.Parse("381b4222-f694-41f0-9685-ff5bb260df2e");
    private static readonly Guid Saver = Guid.Parse("a1841308-3541-4fab-bc81-f71556f20b4a");
    private static readonly Guid Ultimate = Guid.Parse("e9a42b02-d5df-448d-aa00-03f14749eb61");
    private static readonly Regex GuidPattern = new(@"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b", RegexOptions.Compiled);

    private static string Normalize(string value)
    {
        string decomposed = value.Normalize(NormalizationForm.FormD);
        var result = new StringBuilder();
        foreach (char ch in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                result.Append(char.ToLowerInvariant(ch));
        return result.ToString();
    }

    private static Guid? FirstGuid(string text)
    {
        Match match = GuidPattern.Match(text);
        return match.Success && Guid.TryParse(match.Value, out Guid id) ? id : null;
    }

    public static async Task<PowerPlanSnapshot> ReadAsync(PowerCommandRunner? run=null)
    {
        run??=PortablePowerCommands.RunCommandAsync;
        try
        {
            var schemes = await run("powercfg.exe", new[] { "/list" });
            if (schemes.ExitCode != 0)
                return new(null, new Dictionary<string, Guid>(), "O Windows não conseguiu listar os planos de energia.");
            var active = await run("powercfg.exe", new[] { "/getactivescheme" });
            Guid? activeGuid = active.ExitCode == 0 ? FirstGuid(active.StandardOutput) : null;
            var result = ParsePlans(schemes.StandardOutput);
            var listed=schemes.StandardOutput.Split('\n').Select(FirstGuid).OfType<Guid>().Where(id=>id!=Guid.Empty).ToHashSet();
            if(activeGuid is not Guid verified || !listed.Contains(verified))
                return new(null,result,"Não foi possível identificar o plano ativo entre os esquemas listados.") {Listed=listed};
            return new(verified,result,null) {Listed=listed};
        }
        catch (Exception ex)
        {
            return new(null, new Dictionary<string, Guid>(), "Consulta de energia: " + ex.Message);
        }
    }

    private static Dictionary<string, Guid> ParsePlans(string output)
    {
        var results = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in output.Split('\n'))
        {
            Match matched = GuidPattern.Match(line);
            if (!matched.Success || !Guid.TryParse(matched.Value, out var id)) continue;
            string label = Normalize(line[(matched.Index + matched.Length)..]);
            // GUIDs oficiais são preferidos aos nomes locais e cópias.
            if (id == Balanced) results["balanced"] = id;
            else if (id == Saver) results["saver"] = id;
            else if (id == Ultimate) results["ultimate"] = id;
            else if ((label.Contains("gerenciador final - desempenho maximo") ||
                      label.Contains("ultimate performance") || label.Contains("desempenho maximo")) &&
                     !results.ContainsKey("ultimate")) results["ultimate"] = id;
            else if ((label.Contains("economia de energia") || label.Contains("power saver") ||
                      label.Contains("economia de bateria")) && !results.ContainsKey("saver"))
                results["saver"] = id;
            else if ((label.Contains("equilibrado") || label.Contains("balanced")) &&
                     !results.ContainsKey("balanced")) results["balanced"] = id;
        }
        return results;
    }

    public static bool? HibernateEnabled()
    {
        try
        {
            object? val = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled", null);
            return val is int i ? i != 0 : null;
        }
        catch { return null; }
    }

    // Reversão somente para um esquema que o Windows lista como existente.
    public static async Task<int> RestorePreviousAsync(Guid previous, Action<string> log, Guid expectedCurrent, PowerCommandRunner? run=null)
    {
        run??=PortablePowerCommands.RunCommandAsync;
        var observed=await ReadAsync(run);
        if(observed.Error!=null||observed.ActiveGuid!=expectedCurrent||!observed.Listed.Contains(previous)||previous==expectedCurrent)
        {
            log("O plano anterior ou o plano atual mudou; nenhuma alteração realizada.");
            return 1;
        }
        var set = await run("powercfg.exe", new[] { "/setactive", previous.ToString("D") }, log);
        if (set.ExitCode != 0) return set.ExitCode;
        var check = await run("powercfg.exe", new[] { "/getactivescheme" });
        if (check.ExitCode != 0 || FirstGuid(check.StandardOutput) != previous)
        {
            log("Não foi possível confirmar a restauração do plano anterior.");
            return 1;
        }
        log("Plano de energia anterior restaurado e confirmado.");
        return 0;
    }

    public static async Task<int> ApplyAsync(string key, Action<string> log, Guid expectedBefore, Guid? expectedTarget, PowerCommandRunner? run=null,Action<Guid>? confirmedTarget=null)
    {
        run??=PortablePowerCommands.RunCommandAsync;
        Guid template = key switch
        {
            "balanced" => Balanced,
            "saver" => Saver,
            "ultimate" => Ultimate,
            _ => Guid.Empty
        };
        if (template == Guid.Empty) return 2;
        var snapshot = await ReadAsync(run);
        if (snapshot.Error is not null)
        {
            log(snapshot.Error);
            return 1;
        }
        Guid? target = snapshot.For(key);
        if(snapshot.ActiveGuid!=expectedBefore||target!=expectedTarget||target==expectedBefore||(target.HasValue&&!snapshot.Listed.Contains(target.Value)))
        {
            log("O plano atual ou o destino mudou após a revisão; nenhuma alteração realizada.");
            return 1;
        }
        Guid? created = null;
        async Task<PowerCommandResult> Cmd(params string[] arguments)
            => await run("powercfg.exe", arguments,
                line => { if (!string.IsNullOrWhiteSpace(line)) log(line); });
        if (target is null)
        {
            log("Plano indisponível na lista. Tentando disponibilizar o esquema oficial sem modificar outros planos...");
            var duplicate = await Cmd("/duplicatescheme", template.ToString("D"));
            if (duplicate.ExitCode != 0)
            {
                log("O Windows não permitiu criar este plano (código " + duplicate.ExitCode + ").");
                log("Alguns dispositivos e configurações de energia não aceitam esse esquema.");
                return duplicate.ExitCode;
            }
            target = FirstGuid(duplicate.StandardOutput);
            if (target is not Guid newId || newId==Guid.Empty || snapshot.Listed.Contains(newId))
            {
                log("Não foi possível confirmar um novo GUID; nenhuma ativação, renomeação ou exclusão foi realizada.");
                return 1;
            }
            var createdState=await ReadAsync(run);
            if(createdState.Error!=null||createdState.ActiveGuid!=expectedBefore||!createdState.Listed.Contains(newId))
            {
                log("A nova cópia ou o plano ativo não pôde ser confirmado. Nenhuma ativação realizada.");
                return 1;
            }
            created = target;
            if (key == "ultimate")
            {
                // Nome fixo para reconhecer a cópia na próxima execução e não gerar duplicatas.
                var name = await Cmd("/changename", target.Value.ToString("D"), "Gerenciador Final - Desempenho Maximo",
                    "Plano oficial Ultimate Performance; pode aumentar o consumo de energia.");
                if (name.ExitCode != 0) log("Aviso: o Windows não conseguiu atribuir um nome à cópia do plano.");
            }
        }
        log("Solicitando ativação do plano " + key + "...");
        var result = await Cmd("/setactive", target.Value.ToString("D"));
        if (result.ExitCode != 0)
        {
            log("O Windows recusou a ativação do plano. Código " + result.ExitCode + ".");
            if (created is not null)
            {
                var current=await ReadAsync(run);
                if(current.Error==null&&current.ActiveGuid!=created&&current.Listed.Contains(created.Value))
                {
                    var cleanup = await Cmd("/delete", created.Value.ToString("D"));
                    if (cleanup.ExitCode == 0) log("Cópia não utilizada removida.");
                }
            }
            return result.ExitCode;
        }
        var verify = await Cmd("/getactivescheme");
        if (verify.ExitCode != 0 || FirstGuid(verify.StandardOutput) != target)
        {
            log("Não foi possível confirmar que o Windows adotou o plano solicitado.");
            return 1;
        }
        confirmedTarget?.Invoke(target.Value);
        log("Plano ativado e confirmado pelo Windows.");
        return 0;
    }
}


internal sealed record PowerCommandResult(int ExitCode,string StandardOutput,string StandardError);
internal delegate Task<PowerCommandResult> PowerCommandRunner(string executable,string[] args,Action<string>? log=null);
internal static class PortablePowerCommands
{
    internal static bool? HibernateEnabled()=>PowerPlanService.HibernateEnabled();
    internal static async Task<bool> ChangeHibernateAsync(bool expected,bool desired,Func<bool?>? read=null,PowerCommandRunner? run=null)
    {
        read??=HibernateEnabled;run??=RunCommandAsync;
        if(expected==desired||read()!=expected)return false;
        var result=await run("powercfg.exe",new[]{"-h",desired?"on":"off"});
        return result.ExitCode==0&&read()==desired;
    }
    internal static bool Allowed(string[] args)
        =>args is ["/list"] or ["/getactivescheme"] ||
            (args.Length==2&&(args[0] is "/setactive" or "/duplicatescheme" or "/delete")&&Guid.TryParseExact(args[1],"D",out var plan)&&plan!=Guid.Empty) ||
            (args.Length==4&&args[0]=="/changename"&&Guid.TryParseExact(args[1],"D",out var renamed)&&renamed!=Guid.Empty&&
                args[2]=="Gerenciador Final - Desempenho Maximo"&&args[3]=="Plano oficial Ultimate Performance; pode aumentar o consumo de energia.") ||
            (args.Length==2&&args[0]=="-h"&&(args[1] is "on" or "off"));
    internal static ProcessStartInfo Build(string[] args)
    {
        if(!Allowed(args))throw new InvalidOperationException("Operação powercfg fora do contrato GF.");
        var system=Environment.SystemDirectory;
        if(!Path.IsPathFullyQualified(system))throw new InvalidOperationException("Diretório do Windows indisponível.");
        var p=new ProcessStartInfo(Path.Combine(system,"powercfg.exe")){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=system,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in args)p.ArgumentList.Add(arg);
        return p;
    }
    internal static async Task<PowerCommandResult> RunCommandAsync(string executable,string[] args,Action<string>? log=null)
    {
        if(executable!="powercfg.exe")throw new InvalidOperationException("Executável fora do contrato.");
        var info=Build(args);
        using var p=Process.Start(info)??throw new InvalidOperationException("powercfg não iniciado.");
        var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();
        if(args is ["/list"] or ["/getactivescheme"])
        {
            try{await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));}
            catch(TimeoutException)
            {
                // This process was started by this invocation solely for a read.
                try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}
                return new(-1,"","Consulta powercfg sem retorno no prazo.");
            }
        }
        else await p.WaitForExitAsync();
        string text=await output,error=await errors;
        if(log!=null)foreach(string line in text.Split((char)10).Where(s=>!string.IsNullOrWhiteSpace(s)).Take(20))log(line.Trim());
        return new(p.ExitCode,text,error);
    }
}

sealed partial class Product
{
    PowerPlanSnapshot? latestPower;
    Guid? previousPower;
    bool? latestHibernate;
    static readonly (string Id,string Label,string Key,string Title)[] PowerBindings={
        ("Itemgfn0052","Itemgfn0051","balanced","Padrão"),
        ("Itemgfn0057","Itemgfn0056","saver","Economia"),
        ("Itemgfn0062","Itemgfn0061","ultimate","Desempenho máximo")};
    readonly SemaphoreSlim powerReadGate=new(1,1);
    void BindPowerActions()
    {
        foreach(var (id,label,key,title) in PowerBindings)
        {
            Bind(5,id,()=>_=ReviewPower(key,title),"Consultar e revisar plano de energia "+title);
            Get<Button>(5,id).ToolTip=null;Text(5,label,"Aguardando consulta");
        }
        Bind(5,"Itemgfn0067",()=>_=ReviewPreviousPower(),"Restaurar somente o plano anterior verificado.");
        Get<Button>(5,"Itemgfn0067").IsEnabled=false;
        Bind(5,"V269Hibernation",()=>_=ReviewHibernate(),"Consultar e confirmar mudança da hibernação.");
        Get<Button>(5,"V269Hibernation").ToolTip=null;
        Text(5,"Itemgfn0066","Aguardando consulta");
        // Existing initial-read queue, outside tab switch. No recurring query or timer.
        reads.Add(RefreshPowerState);
    }
    async Task RefreshPowerState()
    {
        await powerReadGate.WaitAsync();
        try
        {
        if(hardwareStop.IsCancellationRequested)return;
        var powerTask=Task.Run(()=>PowerPlanService.ReadAsync());
        var hibernateTask=Task.Run(PortablePowerCommands.HibernateEnabled);
        var observed=await powerTask;var hibernate=await hibernateTask;
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        if(hardwareStop.IsCancellationRequested)return;
        latestPower=observed;latestHibernate=hibernate;
        foreach(var (id,label,key,title) in PowerBindings)
        {
            Guid? guid=observed.For(key);
            bool active=guid.HasValue&&guid==observed.ActiveGuid;
            Text(5,label,observed.Error!=null?"Consulta inconclusiva":active?"Ativo":guid.HasValue?"Disponível":"Pode exigir criação");
            var button=Get<Button>(5,id);button.IsEnabled=!active;button.Content=active?"Ativo":"Ativar";
        }
        Text(5,"Itemgfn0066",hibernate is bool activeHibernate?(activeHibernate?"Ativada":"Desativada"):"N/D");
        var toggle=Get<Button>(5,"V269Hibernation");toggle.Content=hibernate==true?"●":hibernate==false?"○":"—";
        Get<Button>(5,"Itemgfn0067").IsEnabled=observed.Error==null&&previousPower is Guid previous&&observed.Listed.Contains(previous)&&observed.ActiveGuid.HasValue&&previous!=observed.ActiveGuid;
        }
        finally{powerReadGate.Release();}
    }
    async Task<bool> CaptureEnergyForReview()
    {
        if(maintaining||reviewing||current!=5)return false;
        PresentAction("Energia • consulta");
        ExplainAction("Consultando os planos e a hibernação; nenhuma alteração iniciada.");
        int view=actionView;maintaining=true;
        try{await RefreshPowerState();}
        finally{maintaining=false;}
        return !hardwareStop.IsCancellationRequested&&IsVisible&&InView(5,view);
    }
    async Task ReviewPower(string key,string title)
    {
        if(!await CaptureEnergyForReview())return;
        var snapshot=latestPower;
        if(snapshot is null||snapshot.Error!=null||snapshot.ActiveGuid is not Guid before)
        {PresentAction("Energia");ExplainAction("Não foi possível comprovar o plano atual. Nenhuma alteração disponível.");return;}
        if(snapshot.For(key)==before){PresentAction("Energia");ExplainAction("Plano já ativo. Nenhuma alteração necessária.");State(5,"Plano já ativo.");return;}
        if(!IsAdministrator()){PresentAction("Energia");ExplainAction("Reabra o GF como administrador. Nenhuma alteração iniciada.");return;}
        Guid? target=snapshot.For(key);
        string detail=$"Ativar plano {title}? O Windows pode modificar consumo e desempenho.";
        if(key=="ultimate")detail+=" Pode aumentar calor, ruído e consumo, sem garantia de FPS superior.";
        if(target==null)detail+=" O esquema oficial pode precisar ser criado, se o Windows permitir.";
        else detail+=" Esquema revisado: "+target.Value.ToString("D")+".";
        ReviewAction("GFPowerPlan"+key,"Planos de energia",before.ToString("D")+"|"+key+"|"+(target?.ToString("D")??"criar"),detail,run=>RunPowerChange(key,before,target,run));
    }
    async Task<string> RunPowerChange(string key,Guid before,Guid? target,int run)
    {
        if(!IsAdministrator())return "Sessão administrativa indisponível. Nenhuma alteração iniciada.";
        OperationPhase(5,run,"Aplicando e verificando plano pelo Windows.");
        var messages=new List<string>();
        Guid? confirmedIdentity=null;
        int code=await Task.Run(()=>PowerPlanService.ApplyAsync(key,messages.Add,before,target,confirmedTarget:id=>confirmedIdentity=id));
        await RefreshPowerState();
        var after=latestPower;
        bool confirmed=code==0&&after?.Error==null&&after?.ActiveGuid is Guid active&&active!=before&&confirmedIdentity==active;
        if(confirmed)previousPower=before;
        Get<Button>(5,"Itemgfn0067").IsEnabled=after?.Error==null&&previousPower is Guid previous&&after?.ActiveGuid is Guid now&&previous!=now&&after.Listed.Contains(previous);
        return confirmed?string.Join(Environment.NewLine,messages):"Ativação não confirmada no estado atual. "+string.Join(Environment.NewLine,messages);
    }
    async Task ReviewPreviousPower()
    {
        if(!await CaptureEnergyForReview())return;
        if(previousPower is not Guid previous||latestPower?.Error!=null||latestPower?.ActiveGuid is not Guid currentGuid||previous==currentGuid||!latestPower.Listed.Contains(previous))
        {PresentAction("Energia");ExplainAction("Plano anterior indisponível, já ativo ou não confirmado. Nenhuma alteração iniciada.");return;}
        if(!IsAdministrator()){PresentAction("Energia");ExplainAction("Reabra o GF como administrador.");return;}
        ReviewAction("GFPowerRestore","Restaurar plano anterior",currentGuid.ToString("D")+"|"+previous.ToString("D"),"Restaurar somente o plano anterior desta sessão, se ainda existir no Windows?",async run=>{
            if(!IsAdministrator()||previousPower!=previous)return "Plano ou autorização mudou; nada executado.";
            OperationPhase(5,run,"Restaurando e conferindo plano anterior.");
            var messages=new List<string>();int code=await Task.Run(()=>PowerPlanService.RestorePreviousAsync(previous,messages.Add,currentGuid));
            await RefreshPowerState();
            bool confirmed=code==0&&latestPower?.Error==null&&latestPower?.ActiveGuid==previous;
            if(confirmed)previousPower=null;
            Get<Button>(5,"Itemgfn0067").IsEnabled=latestPower?.Error==null&&previousPower is Guid restore&&latestPower?.ActiveGuid is Guid now&&restore!=now&&latestPower.Listed.Contains(restore);
            return (confirmed?"":"Restauração não confirmada. ")+string.Join(Environment.NewLine,messages);
        });
    }
    async Task ReviewHibernate()
    {
        if(!await CaptureEnergyForReview())return;
        if(latestHibernate is not bool before){PresentAction("Hibernação");ExplainAction("Não foi possível verificar o estado. Nenhuma alteração oferecida.");return;}
        if(!IsAdministrator()){PresentAction("Hibernação");ExplainAction("Reabra o GF como administrador.");return;}
        bool desired=!before;
        ReviewAction("GFHibernate","Hibernação",desired?"on":"off",
            desired?"Ativar hibernação? O Windows pode reservar espaço em disco.":"Desativar hibernação? Pode impedir hibernação e inicialização rápida, até ser ativada novamente.",async run=>{
                if(!IsAdministrator())return "Autorização indisponível; nada executado.";
                OperationPhase(5,run,"Alterando e conferindo a hibernação.");
                var confirmed=await Task.Run(()=>PortablePowerCommands.ChangeHibernateAsync(before,desired));
                await RefreshPowerState();
                return confirmed&&latestHibernate==desired?"Hibernação "+(desired?"ativada":"desativada")+" e confirmada.":"Alteração não confirmada pelo Windows.";
        });
    }
}
