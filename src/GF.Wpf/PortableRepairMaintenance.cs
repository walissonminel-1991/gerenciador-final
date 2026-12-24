using System.Diagnostics;
using System.Windows.Controls;

namespace GerenciadorAplicativos;

// Exact original GF operations (01d79086 Program.cs:4248–4264).
// No arbitrary command, no automatic elevation/reboot, no inference from exit 0.
internal enum RepairCommand { FlushDns, WinsockReset, IpReset }
internal static class PortableRepairMaintenance
{
    internal static (string File,string[] Args) CommandShape(RepairCommand command)=>command switch
        {
            RepairCommand.FlushDns=>("ipconfig.exe",new[]{"/flushdns"}),
            RepairCommand.WinsockReset=>("netsh.exe",new[]{"winsock","reset"}),
            RepairCommand.IpReset=>("netsh.exe",new[]{"int","ip","reset"}),
            _=>throw new ArgumentOutOfRangeException(nameof(command))
        };
    internal static ProcessStartInfo BuildCommand(RepairCommand command)
    {
        string system=Environment.SystemDirectory;
        if(string.IsNullOrWhiteSpace(system)||!Path.IsPathFullyQualified(system))throw new InvalidOperationException("Diretório do Windows indisponível.");
        var (file,args)=CommandShape(command);
        var start=new ProcessStartInfo(Path.Combine(system,file)){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=system};
        foreach(var arg in args)start.ArgumentList.Add(arg);
        return start;
    }
    static async Task<int> RunCommand(RepairCommand command)
    {
        using var process=Process.Start(BuildCommand(command))??throw new InvalidOperationException("Comando não iniciado.");
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
    internal static bool IsFresh(NetworkScan scan,string task,TimeSpan age)=>
        age>=TimeSpan.Zero&&age<TimeSpan.FromMinutes(5)&&NetworkDiagnostics.SuggestTargetedRepair(scan)==task;
    internal static bool SameRoute(NetworkScan before,NetworkScan fresh)
    {
        var a=before.Checks.Where(c=>c.Name is "Adaptador" or "Gateway").ToArray();
        var b=fresh.Checks.Where(c=>c.Name is "Adaptador" or "Gateway").ToArray();
        return a.Length==2&&b.Length==2&&a.All(c=>c.State=="OK")&&a.SequenceEqual(b);
    }
    internal static async Task<string> RunGuided(NetworkScan before,string task,Action<string> phase,
        Func<Task<NetworkScan>>? scan=null,Func<RepairCommand,Task<int>>? run=null)
    {
        if(!GfTesterProfile.NetworkDiagnosticsAllowed)return GfTesterProfile.RestrictedMessage;
        if(NetworkDiagnostics.SuggestTargetedRepair(before)!=task||task is not ("flush-dns" or "network-repair-winsock"))
            return "Diagnóstico insuficiente. Nenhum comando iniciado.";
        scan??=()=>Task.Run(NetworkDiagnostics.AnalyzeAsync);run??=RunCommand;
        phase("Revalidando diagnóstico e rota IPv4.");
        var fresh=await scan();
        if(!SameRoute(before,fresh)||NetworkDiagnostics.SuggestTargetedRepair(fresh)!=task)
            return "O diagnóstico ou a rota mudou. Nenhum comando iniciado; analise novamente.";
        bool dns=task=="flush-dns";
        phase(dns?"Limpando apenas o cache DNS.":"Solicitando redefinição do catálogo Winsock.");
        int code=await run(dns?RepairCommand.FlushDns:RepairCommand.WinsockReset);
        if(code!=0)return $"O Windows informou erro ({code}). Nenhum reparo confirmado; refaça a análise.";
        if(!dns)return "Redefinição Winsock solicitada. Reinicie manualmente o Windows e execute Analisar rede novamente. A recuperação não foi confirmada.";
        phase("Consultando novamente os dois nomes DNS.");
        var after=await scan();
        var verified=SameRoute(fresh,after)?NetworkRepairOutcome.ReviewDnsAfterFlush(fresh,after,NetworkRepairWorkerState.CommandReturnedZero):NetworkDnsVerification.Inconclusive;
        string result=verified switch{
            NetworkDnsVerification.TestRecovered=>"Pós-flush DNS: os dois nomes resolveram; não comprova que o flush foi a causa.",
            NetworkDnsVerification.PartiallyRecovered=>"Pós-flush DNS parcial: somente um dos dois nomes resolveu.",
            NetworkDnsVerification.TestStillFailing=>"Pós-flush: nenhum dos nomes resolveu. Confira rede, proxy ou servidor.",
            _=>"Pós-flush DNS inconclusivo."
        };
        return result+Environment.NewLine+Environment.NewLine+string.Join(Environment.NewLine,after.Checks.Select(c=>$"{c.Name} [{c.State}]: {c.Detail}"));
    }
    internal static async Task<string> ResetNetwork(Action<string> phase,Func<RepairCommand,Task<int>>? run=null)
    {
        if(!GfTesterProfile.AdvancedRepairAllowed)return GfTesterProfile.RestrictedMessage;
        run??=RunCommand;
        phase("Redefinindo catálogo Winsock.");
        int first=await run(RepairCommand.WinsockReset);
        phase("Redefinindo configurações IP.");
        int second=await run(RepairCommand.IpReset);
        return first==0&&second==0?"Redefinições solicitadas. Reinicie manualmente para completar algumas alterações; a recuperação não foi confirmada.":
            $"Resultado parcial ou falha (Winsock {first}; IP {second}). Reanalise antes de repetir.";
    }
    internal static async Task<string> RequestRestorePoint(Action<string> phase)
    {
        if(!GfTesterProfile.AdvancedRepairAllowed)return GfTesterProfile.RestrictedMessage;
        var result=await Task.Run(()=>{
            var lines=new List<string>();
            var code=RestorePointService.Request(lines.Add);
            return (code,string.Join(Environment.NewLine,lines));
        });
        return result.Item1==0?result.Item2:"Solicitação não confirmada pelo Windows."+Environment.NewLine+result.Item2;
    }
    internal static string OpenRestoreAssistant()
    {
        if(!GfTesterProfile.AdvancedRepairAllowed)return GfTesterProfile.RestrictedMessage;
        string system=Environment.GetFolderPath(Environment.SpecialFolder.System);
        if(string.IsNullOrWhiteSpace(system)||!Path.IsPathFullyQualified(system))throw new InvalidOperationException("Diretório do Windows indisponível.");
        string path=Path.Combine(system,"rstrui.exe");
        if(!File.Exists(path))throw new FileNotFoundException("Assistente indisponível.",path);
        using var assistant=Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
        return "Assistente oficial solicitado ao Windows; nenhuma restauração foi iniciada pelo Gerenciador.";
    }
}
internal sealed partial class Product
{
    NetworkScan? lastRepairNetwork;
    long repairNetworkIssued;
    bool RepairAdministrator()
    {
        return IsAdministrator();
    }
    void InvalidateRepairNetwork()
    {
        lastRepairNetwork=null;repairNetworkIssued=0;
        Get<Button>(4,"V269RepairCommand3").IsEnabled=false;
    }
    bool FreshRepairNetwork(NetworkScan scan,string task)=>ReferenceEquals(lastRepairNetwork,scan)&&
        PortableRepairMaintenance.IsFresh(scan,task,Stopwatch.GetElapsedTime(repairNetworkIssued));
    void StoreRepairNetwork(NetworkScan? scan)
    {
        InvalidateRepairNetwork();
        if(!GfTesterProfile.NetworkDiagnosticsAllowed||scan is null||NetworkDiagnostics.SuggestTargetedRepair(scan)==null)return;
        lastRepairNetwork=scan;repairNetworkIssued=Stopwatch.GetTimestamp();
        Get<Button>(4,"V269RepairCommand3").IsEnabled=true;
    }
    void BindRepairMaintenance()
    {
        Bind(4,"V269RepairCommand3",()=>{
            if(maintaining||reviewing||current!=4)return;
            var before=lastRepairNetwork;
            string? task=NetworkDiagnostics.SuggestTargetedRepair(before);
            if(before==null||task==null||!FreshRepairNetwork(before,task)){InvalidateRepairNetwork();PresentAction("Reparar rede");ExplainAction("Requer diagnóstico recente e rota IPv4 inequívoca. Analise a rede novamente.");return;}
            if(!RepairAdministrator()){PresentAction("Reparar rede");ExplainAction("Reabra o GF como administrador para esta operação. Nenhum comando iniciado.");return;}
            string detail=task=="flush-dns"?
                "Os dois nomes não resolveram. Isso não comprova corrupção do cache. Limpar apenas o cache DNS e consultar os nomes novamente? Não altera servidores DNS.":
                "DNS respondeu, mas as duas conexões TCP falharam. Não comprova defeito no Winsock. Redefinir apenas o catálogo Winsock? A rede pode cair; reinício somente manual.";
            ReviewAction("V269RepairCommand3","Reparar rede",task,detail,run=>ExecuteRepairMaintenance(task,run,before));
        },"Requer diagnóstico recente; revalida rota e oferta após confirmação.");
        InvalidateRepairNetwork();
        Bind(4,"V269RepairCommand9",()=>{
            ReviewProtected("V269RepairCommand9","Restaurar configurações da rede","network-reset",
                "Redefinir configurações IP e Winsock? A conexão pode cair e configurações de rede podem ser alteradas. Reinício somente manual.",true);
        },"Redefinição ampla da rede, confirmação explícita.");
        Bind(4,"V269RepairCommand10",()=>{
            ReviewProtected("V269RepairCommand10","Criar ponto de restauração","create-restore-point",
                "Solicitar ponto de restauração ao Windows? A Proteção do Sistema deve estar habilitada. O Windows pode reutilizar ponto recente; não substitui backup.",true);
        },"Solicitar ponto pela API original do Windows.");
        Bind(4,"V269RepairCommand11",()=>{
            ReviewProtected("V269RepairCommand11","Escolher ponto de restauração","restore-assistant",
                "Abrir o assistente oficial? Você poderá escolher e confirmar um ponto no próprio Windows. Aplicativos e atualizações posteriores podem ser removidos; reinício pode ser necessário.",false);
        },"Abrir apenas o assistente oficial, sem iniciar restauração.");
    }
    void ReviewProtected(string actionId,string title,string task,string detail,bool requiresAdmin)
    {
        if(!GfTesterProfile.AllowsCommand(actionId))return;
        if(maintaining||reviewing||current!=4)return;
        if(requiresAdmin&&!RepairAdministrator())
        {
            PresentAction(title);ExplainAction("Reabra o GF como administrador. Nenhuma operação iniciada.");return;
        }
        ReviewAction(actionId,title,task,detail,run=>ExecuteRepairMaintenance(task,run));
    }
    async Task<string> ExecuteRepairMaintenance(string task,int run,NetworkScan? before=null)
    {
        if(!GfTesterProfile.AdvancedRepairAllowed)return GfTesterProfile.RestrictedMessage;
        if(task!="restore-assistant"&&!RepairAdministrator())return "Autorização administrativa indisponível; nenhuma operação iniciada.";
        if(task is "flush-dns" or "network-repair-winsock")
        {
            if(before==null||!FreshRepairNetwork(before,task))return "Diagnóstico expirado ou alterado; nenhum comando iniciado.";
        }
        if(task is "flush-dns" or "network-repair-winsock" or "network-reset")InvalidateRepairNetwork();
        void Phase(string text)=>OperationPhase(4,run,text);
        switch(task)
        {
            case "flush-dns":case "network-repair-winsock":return await PortableRepairMaintenance.RunGuided(before!,task,Phase);
            case "network-reset":return await PortableRepairMaintenance.ResetNetwork(Phase);
            case "create-restore-point":Phase("Solicitando ponto ao Windows.");return await PortableRepairMaintenance.RequestRestorePoint(Phase);
            case "restore-assistant":return PortableRepairMaintenance.OpenRestoreAssistant();
            default:return "Comando não permitido.";
        }
    }
}
