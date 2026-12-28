using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace GerenciadorAplicativos;

internal enum BlueScreenEventSource { SystemErrorReporting, KernelPower, EventLog }
// Classified, non-sensitive stop subtypes only; do not retain the kernel addresses.
internal enum BlueScreenSubtype { None, PowerRequestTimeout, PowerPnpTimeout, DirectedPowerTimeout,
    DpcSingleTimeout, DpcCumulativeTimeout, CriticalProcess, CriticalThread,
    WheaMachineCheck, WheaPciExpress, StorageBadBlockStatus, StorageUnavailableStatus,
    StorageIoStatus, KernelPoolResources }
internal enum BlueScreenDumpEvidence { NotChecked, NoneLocated, CandidateLocated, Unconfirmed }
internal enum BlueScreenDumpReferenceEvidence { NotRecorded, OutsideStandardLocations, Missing, Stale, MetadataCompatible, Unconfirmed }

internal sealed record BlueScreenEvent(BlueScreenEventSource Source, DateTimeOffset RecordedAt, uint? StopCode)
{
    // O caminho do registro WER e dado consultivo efemero. Nunca e emitido no relatorio.
    internal string? ReferencedDumpPath { get; init; }
    internal BlueScreenSubtype Subtype { get; init; }
    internal string SourceLabel => Source switch
    {
        BlueScreenEventSource.SystemErrorReporting => "WER-SystemErrorReporting, evento 1001",
        BlueScreenEventSource.KernelPower => "Kernel-Power, evento 41",
        _ => "EventLog, evento 6008"
    };
}

internal sealed record BlueScreenDiagnosis(IReadOnlyList<BlueScreenEvent> Events, bool Partial)
{
    internal BlueScreenDumpEvidence DumpEvidence { get; init; } = BlueScreenDumpEvidence.NotChecked;
    internal BlueScreenDumpReferenceEvidence DumpReferenceEvidence { get; init; } = BlueScreenDumpReferenceEvidence.NotRecorded;
    internal string Summary => Events.Any(entry => entry.StopCode.HasValue)
        ? "Tela azul: código de parada registrado"
        : Events.Count > 0 ? "Tela azul: desligamento inesperado, causa indeterminada"
        : Partial ? "Tela azul: consulta inconclusiva" : "Tela azul: sem registros no período consultado";

    internal string Describe()
    {
        var lines = new List<string>
        {
            Summary, $"Log Sistema do Windows · últimos {BlueScreenDiagnostic.LookbackDays} dias."
        };
        var latestStop = Events.Where(entry => entry.StopCode.HasValue).MaxBy(entry => entry.RecordedAt);
        if (latestStop is not null)
        {
            lines.Add($"Código mais recente: 0x{latestStop.StopCode:X8} · {Registered(latestStop)}.");
            if (BlueScreenDiagnostic.Advice(latestStop.StopCode!.Value) is { } advice)
            {
                lines.Add($"Código: {advice.Name}. {advice.Meaning}");
                lines.Add("Próxima verificação: " + advice.Next);
                lines.Add("Referência Microsoft: " + advice.Reference);
            }
            else
                lines.Add("Código sem orientação específica no GF. Consulte a referência oficial antes de alterar o sistema: https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-code-reference2.");
        }
        // Interpret only the parameters carried by this same stop event. If equally recent
        // evidence conflicts, preserve the general guidance instead of selecting one subtype.
        if(latestStop is not null && latestStop.Subtype!=BlueScreenSubtype.None &&
           !Events.Any(e=>e.RecordedAt==latestStop.RecordedAt&&e.StopCode==latestStop.StopCode&&
                e.Subtype!=BlueScreenSubtype.None&&e.Subtype!=latestStop.Subtype) &&
            BlueScreenDiagnostic.SubtypeAdvice(latestStop.Subtype) is {} detail)
        {
            lines.Add("Detalhe do registro: "+detail.Meaning);
            lines.Add("Próxima verificação específica: "+detail.Next);
        }
        var latestUnexpected = Events.Where(entry => !entry.StopCode.HasValue).MaxBy(entry => entry.RecordedAt);
        if (latestUnexpected is not null)
            lines.Add($"Registro mais recente sem código de parada: {Registered(latestUnexpected)}.");
        if (Events.Count > 0)
        {
            lines.Add(DumpEvidence switch
            {
                BlueScreenDumpEvidence.CandidateLocated => "Há um arquivo de despejo candidato nos locais padrão; conteúdo e vínculo com o incidente ainda não analisados.",
                BlueScreenDumpEvidence.NoneLocated => "Nenhum arquivo de despejo foi localizado nos locais padrão; investigação baseada no log.",
                BlueScreenDumpEvidence.Unconfirmed => "Não foi possível confirmar a presença de arquivo de despejo nos locais padrão.",
                _ => "Arquivo de despejo não consultado."
            });
            if(DumpReferenceEvidence!=BlueScreenDumpReferenceEvidence.NotRecorded)
                lines.Add(DumpReferenceEvidence switch
                {
                    BlueScreenDumpReferenceEvidence.MetadataCompatible => "O despejo citado no registro de parada mais recente existe no local padrão; modificação em até 24 h do registro. Conteúdo e vínculo causal não confirmados.",
                    BlueScreenDumpReferenceEvidence.Stale => "O despejo citado existe, mas sua modificação está fora da janela de 24 h do registro; pode ser de outro incidente.",
                    BlueScreenDumpReferenceEvidence.Missing => "O despejo citado no registro não foi localizado como arquivo não vazio no local padrão.",
                    BlueScreenDumpReferenceEvidence.OutsideStandardLocations => "O registro cita um local fora do escopo padrão; não foi acessado.",
                    _ => "Não foi possível confirmar os metadados do despejo citado no registro."
                });
            lines.Add(latestStop is null
                ? "Sem código de parada, a causa é indeterminada; não há correção automática segura."
                : "O código não identifica sozinho um componente culpado. Se a causa não for confirmada, mantenha o registro para investigação.");
            lines.Add("Nenhuma correção foi executada. Qualquer reparo ou alteração de driver requer evidência e confirmação próprias.");
        }
        if (Partial)
            lines.Add("A consulta ao log do Windows ficou incompleta.");
        lines.Add("Confira os registros em Visualizador de Eventos → Logs do Windows → Sistema. Para investigar um código de parada, consulte a referência oficial da Microsoft.");
        return string.Join('\n', lines);
    }

    private static string Registered(BlueScreenEvent entry) =>
        $"{entry.RecordedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture)}" +
        $" (hora local, {entry.SourceLabel})";
}

internal static class BlueScreenDiagnostic
{
    internal const string Channel = "System";
    internal const string SystemErrorProvider = "Microsoft-Windows-WER-SystemErrorReporting";
    internal const string PowerProvider = "Microsoft-Windows-Kernel-Power";
    internal const string ShutdownProvider = "EventLog";
    internal const int LookbackDays = 14;
    internal const int RecordLimit = 128;
    private const int XmlLimit = 64 * 1024;
    private static readonly XNamespace EventNs = "http://schemas.microsoft.com/win/2004/08/events/event";

    internal static BlueScreenDiagnosis Evaluate(IEnumerable<string> records, bool partial = false)
    {
        var entries = new List<BlueScreenEvent>();
        int read = 0;
        foreach (var record in records)
        {
            if (read++ == RecordLimit) { partial = true; break; }
            if (Parse(record) is { } entry) entries.Add(entry);
            else partial = true;
        }
        return new(entries, partial);
    }

    private static BlueScreenEvent? Parse(string xml)
    {
        if (xml.Length > XmlLimit) return null;
        try
        {
            using var text = new StringReader(xml);
            using var reader = XmlReader.Create(text, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = XmlLimit
            });
            var root = XDocument.Load(reader).Root;
            if (root?.Name != EventNs + "Event") return null;
            var system = root.Element(EventNs + "System");
            if ((string?)system?.Element(EventNs + "Channel") != Channel ||
                !DateTimeOffset.TryParseExact((string?)system.Element(EventNs + "TimeCreated")?.Attribute("SystemTime"),
                    "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var stamp))
                return null;

            string? provider = (string?)system.Element(EventNs + "Provider")?.Attribute("Name");
            string? eventId = (string?)system.Element(EventNs + "EventID");
            var data = root.Element(EventNs + "EventData")?.Elements(EventNs + "Data") ?? [];
            switch (provider, eventId)
            {
                case (SystemErrorProvider, "1001"):
                    var werCode = ReadField(data, "param1");
                    if (werCode is not [var payload] || ParseWerCode(payload) is not uint code)
                        return null;
                    var reference=ReadField(data,"param2");
                    return new(BlueScreenEventSource.SystemErrorReporting, stamp, code)
                    { ReferencedDumpPath=reference is [var path]&&path.Length is >0 and <=512&&!path.Any(char.IsControl)?path:null,
                        Subtype=WerSubtype(code,payload) };
                case (PowerProvider, "41"):
                    var powerCode = ReadField(data, "BugcheckCode");
                    if (powerCode.Length == 0)
                        return new(BlueScreenEventSource.KernelPower, stamp, null);
                    if (powerCode is not [var value] || !uint.TryParse(value, NumberStyles.None,
                            CultureInfo.InvariantCulture, out var decimalCode))
                        return null;
                    return new(BlueScreenEventSource.KernelPower, stamp, decimalCode == 0 ? null : decimalCode)
                    { Subtype=decimalCode==0?BlueScreenSubtype.None:PowerSubtype(decimalCode,data) };
                case (ShutdownProvider, "6008"):
                    return new(BlueScreenEventSource.EventLog, stamp, null);
                default:
                    return null;
            }
        }
        catch (XmlException) { return null; }
    }

    // Official stop-code identifiers, not automatic cause or repair decisions.
    internal static (string Name, string Meaning, string Next, string Reference)? Advice(uint code) => code switch
    {
        0x9F => ("DRIVER_POWER_STATE_FAILURE", "Falha relacionada à transição de energia de um driver.",
            "Consulte Drivers e o histórico de mudanças; identifique o dispositivo antes de revisar atualização ou reversão.",
            "https://learn.microsoft.com/windows-hardware/drivers/debugger/bug-check-0x9f--driver-power-state-failure"),
        0x124 => ("WHEA_UNCORRECTABLE_ERROR", "O mecanismo WHEA registrou erro grave de hardware.",
            "Confira sensores e eventos WHEA; faça diagnóstico do fabricante antes de concluir qual componente falhou.",
            "https://learn.microsoft.com/windows-hardware/drivers/debugger/bug-check-0x124---whea-uncorrectable-error"),
        0x1A => ("MEMORY_MANAGEMENT", "O Windows detectou uma falha de gerenciamento de memória.",
            "Verifique memória e eventos de hardware; o Diagnóstico de Memória do Windows exige reinício confirmado. Aliviar RAM não corrige esse código.",
            "https://learn.microsoft.com/pt-br/windows-hardware/drivers/debugger/bug-check-0x1a--memory-management"),
        0x50 => ("PAGE_FAULT_IN_NONPAGED_AREA", "O kernel detectou acesso inválido a memória.",
            "Revise alterações recentes de drivers e o diagnóstico de memória; não remova um driver sem identificação.",
            "https://learn.microsoft.com/pt-br/windows-hardware/drivers/debugger/bug-check-0x50--page-fault-in-nonpaged-area"),
        0x7E => ("SYSTEM_THREAD_EXCEPTION_NOT_HANDLED", "Uma exceção do sistema não foi tratada.",
            "Correlacione eventos de sistema e drivers recentes; use Verificar Windows somente como teste de integridade.",
            "https://learn.microsoft.com/windows-hardware/drivers/debugger/bug-check-0x7e--system-thread-exception-not-handled"),
        0x3B => ("SYSTEM_SERVICE_EXCEPTION", "Ocorreu uma exceção em serviço de sistema.",
            "Correlacione eventos e mudanças de drivers; verifique a integridade do Windows antes de qualquer reparo.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0x3b--system-service-exception"),
        0xA => ("IRQL_NOT_LESS_OR_EQUAL", "Um acesso a memória inválida ocorreu no kernel em nível elevado de interrupção.",
            "Compare eventos e mudanças recentes de drivers; consulte Drivers e confirme a origem antes de qualquer atualização.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0xa--irql-not-less-or-equal"),
        0xD1 => ("DRIVER_IRQL_NOT_LESS_OR_EQUAL", "Um driver acessou memória indevida em nível elevado de interrupção.",
            "Consulte o histórico de drivers e dispositivos recentes; o código sozinho não identifica o driver a modificar.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0xd1--driver-irql-not-less-or-equal"),
        0x116 => ("VIDEO_TDR_FAILURE", "Falhou a recuperação do subsistema gráfico após exceder o tempo limite.",
            "Confira os eventos de vídeo, temperatura da GPU e histórico do driver gráfico. Não altere o tempo limite do Windows para ocultar a falha.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0x116---video-tdr-failure"),
        0x133 => ("DPC_WATCHDOG_VIOLATION", "Uma operação de alta prioridade ocupou tempo excessivo no kernel.",
            "Compare o log Sistema e o histórico de drivers; investigue o dispositivo associado antes de corrigir.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0x133-dpc-watchdog-violation"),
        0x7B => ("INACCESSIBLE_BOOT_DEVICE", "O Windows perdeu acesso à partição de inicialização.",
            "Priorize a cópia dos dados, consulte a saúde do disco e o histórico do controlador de armazenamento. Não altere modo de inicialização ou driver essencial automaticamente.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0x7b--inaccessible-boot-device"),
        0xEF => ("CRITICAL_PROCESS_DIED", "Um processo ou thread essencial ao Windows terminou inesperadamente.",
            "Compare os eventos do sistema e use Verificar Windows como teste de integridade; só considere reparo se a verificação indicar problema.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0xef--critical-process-died"),
        0x101 => ("CLOCK_WATCHDOG_TIMEOUT", "Uma interrupção esperada de um processador não chegou no prazo.",
            "Consulte temperatura da CPU e eventos WHEA, revise mudanças recentes e procure diagnóstico do fabricante. Não ajuste tensão ou frequência automaticamente.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0x101---clock-watchdog-timeout"),
        0x139 => ("KERNEL_SECURITY_CHECK_FAILURE", "O kernel detectou corrupção de uma estrutura interna crítica.",
            "Compare eventos e drivers recentes; considere teste de memória com reinício confirmado e análise do despejo. O código não prova infecção.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0x139--kernel-security-check-failure"),
        0x7A => ("KERNEL_DATA_INPAGE_ERROR", "Uma página de dados do kernel não pôde ser lida para a memória.",
            "Priorize cópia dos dados e consulte saúde do armazenamento, eventos de E/S e diagnóstico de memória. Não inicie correção de disco sem verificar e confirmar.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0x7a--kernel-data-inpage-error"),
        0x154 => ("UNEXPECTED_STORE_EXCEPTION", "O componente de armazenamento de memória do kernel encontrou uma exceção inesperada.",
            "Consulte eventos, saúde do armazenamento e Verificar Windows; não atribua a falha automaticamente a SSD ou RAM.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0x154--unexpected-store-exception"),
        0xC2 => ("BAD_POOL_CALLER", "O kernel detectou uma solicitação inválida ao gerenciador de memória.",
            "Revise eventos e drivers recentes; considere diagnóstico de memória mediante confirmação. Não alivie RAM como tentativa de reparar o código.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0xc2--bad-pool-caller"),
        0x109 => ("CRITICAL_STRUCTURE_CORRUPTION", "O kernel detectou alteração ou corrupção crítica de código ou dados.",
            "Consulte os eventos recentes, Verificar Windows e diagnóstico de memória. Só corrija após identificar evidência específica.",
            "https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-0x109---critical-structure-corruption"),
        _ => null
    };

    // Microsoft bug-check parameter tables: 0x9F, 0x133, 0xEF, 0x124 and 0x7A.
    // Parameters can contain kernel pointers. Classify transiently; never print or store them.
    private static bool TryHexParameter(ReadOnlySpan<char> token,out ulong value)
    {
        value=0;token=token.Trim();
        return token.Length is >=3 and <=18&&token.StartsWith("0x",StringComparison.OrdinalIgnoreCase)&&
            ulong.TryParse(token[2..],NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out value);
    }
    private static BlueScreenSubtype WerSubtype(uint code,string payload)
    {
        int delimiter=payload.IndexOf(' ');
        if(delimiter<0)return BlueScreenSubtype.None;
        var tail=payload.AsSpan(delimiter).Trim();
        if(tail.Length<3||tail[0]!='('||tail[^1]!=')')return BlueScreenSubtype.None;
        var fields=tail[1..^1].ToString().Split(',');
        if(fields.Length!=4)return BlueScreenSubtype.None;
        Span<ulong> values=stackalloc ulong[4];
        for(int i=0;i<4;i++)if(!TryHexParameter(fields[i].AsSpan(),out values[i]))return BlueScreenSubtype.None;
        return ClassifyParameters(code,values);
    }
    private static BlueScreenSubtype PowerSubtype(uint code,IEnumerable<XElement> data)
    {
        Span<ulong> values=stackalloc ulong[4];
        for(int i=0;i<4;i++)
        {
            var field=ReadField(data,"BugcheckParameter"+(i+1).ToString(CultureInfo.InvariantCulture));
            if(field is not [var token]||!TryHexParameter(token.AsSpan(),out values[i]))return BlueScreenSubtype.None;
        }
        return ClassifyParameters(code,values);
    }
    private static BlueScreenSubtype ClassifyParameters(uint code,ReadOnlySpan<ulong> values)
    {
        ulong p1=values[0],p2=values[1],p3=values[2],p4=values[3];
        // Check minimum consistency where official parameters identify a non-null object,
        // time or reserved zero. A category is neither a faulting device nor a diagnosis.
        switch(code)
        {
            case 0x9F:
                if(p1==3&&p2!=0&&p4!=0)return BlueScreenSubtype.PowerRequestTimeout;
                if(p1==4&&p2!=0&&p3!=0&&p4!=0)return BlueScreenSubtype.PowerPnpTimeout;
                if(p1==5&&p2!=0&&p3!=0&&p4==0)return BlueScreenSubtype.DirectedPowerTimeout;
                break;
            case 0x133:
                if(p1==0&&p3!=0&&p2>p3)return BlueScreenSubtype.DpcSingleTimeout;
                if(p1==1&&p2!=0&&p3!=0&&p4==0)return BlueScreenSubtype.DpcCumulativeTimeout;
                break;
            case 0xEF:
                if(p1!=0&&p2==0)return BlueScreenSubtype.CriticalProcess;
                if(p1!=0&&p2==1)return BlueScreenSubtype.CriticalThread;
                break;
            case 0x124:
                if(p1==0&&p2!=0)return BlueScreenSubtype.WheaMachineCheck;
                if(p1==4&&p2!=0&&p3==0&&p4==0)return BlueScreenSubtype.WheaPciExpress;
                break;
            case 0x7A:
                // STATUS may be represented as a 32-bit value or sign-extended NTSTATUS.
                if(p4==0||!(p2<=uint.MaxValue||(p2>>32)==uint.MaxValue&&(p2&0x80000000)!=0))break;
                return unchecked((uint)p2) switch
                {
                    0xC000009C or 0xC000016A=>BlueScreenSubtype.StorageBadBlockStatus,
                    0xC000009D or 0xC000000E=>BlueScreenSubtype.StorageUnavailableStatus,
                    0xC0000185=>BlueScreenSubtype.StorageIoStatus,
                    0xC000009A=>BlueScreenSubtype.KernelPoolResources,
                    _=>BlueScreenSubtype.None
                };
        }
        return BlueScreenSubtype.None;
    }
    internal static (string Meaning,string Next)? SubtypeAdvice(BlueScreenSubtype value)=>value switch
    {
        BlueScreenSubtype.PowerRequestTimeout=>("Uma solicitação de energia excedeu o prazo de resposta.","Examine o histórico de suspensão/retomada e drivers recentes; o despejo é necessário para identificar o dispositivo."),
        BlueScreenSubtype.PowerPnpTimeout=>("A transição de energia aguardou o subsistema Plug-and-Play além do prazo.","Compare eventos de descoberta e inicialização de dispositivos com o horário da falha."),
        BlueScreenSubtype.DirectedPowerTimeout=>("Um dispositivo não concluiu a transição de energia dirigida no prazo.","Correlacione o histórico de energia e dispositivos, sem alterar configurações automaticamente."),
        BlueScreenSubtype.DpcSingleTimeout=>("Uma rotina de alta prioridade excedeu seu prazo individual.","A análise da pilha do despejo pode identificar a rotina; compare o histórico de drivers."),
        BlueScreenSubtype.DpcCumulativeTimeout=>("O tempo acumulado em nível elevado de interrupção ultrapassou o limite.","A falha pode não apontar a rotina responsável; correlacione eventos e diagnóstico do despejo."),
        BlueScreenSubtype.CriticalProcess=>("O registro distingue o encerramento de um processo crítico.","Verifique os eventos imediatamente anteriores; o registro não identifica o nome nem a causa."),
        BlueScreenSubtype.CriticalThread=>("O registro distingue o encerramento de uma thread crítica.","Verifique os eventos imediatamente anteriores; o registro não identifica a thread nem a causa."),
        BlueScreenSubtype.WheaMachineCheck=>("WHEA registrou uma exceção de verificação da máquina.","Correlacione eventos WHEA e diagnósticos de hardware; isso não demonstra que a CPU esteja defeituosa."),
        BlueScreenSubtype.WheaPciExpress=>("WHEA registrou erro irrecuperável no barramento PCI Express.","Correlacione os eventos WHEA e o dispositivo PCIe; não atribua a falha automaticamente à placa de vídeo."),
        BlueScreenSubtype.StorageBadBlockStatus=>("O status de entrada de dados é compatível com falha de leitura de setores.","Priorize cópia dos dados e diagnóstico de saúde do armazenamento; não inicie correção sem confirmação."),
        BlueScreenSubtype.StorageUnavailableStatus=>("O status indica que um dispositivo de armazenamento não estava acessível.","Priorize os dados; verifique saúde, conexão/controlador e eventos de armazenamento."),
        BlueScreenSubtype.StorageIoStatus=>("O status registra uma falha de entrada/saída no dispositivo.","Priorize os dados e investigue logs e saúde do armazenamento; o código não identifica a unidade."),
        BlueScreenSubtype.KernelPoolResources=>("O status indica insuficiência de recursos do pool não paginado.","Consulte eventos e consumo de memória do kernel; aliviar RAM de aplicativos não é uma correção comprovada."),
        _=>null
    };

    private static string[] ReadField(IEnumerable<XElement> data, string name) =>
        data.Where(element => (string?)element.Attribute("Name") == name)
            .Select(element => element.Value.Trim()).Take(2).ToArray();

    private static uint? ParseWerCode(string payload)
    {
        var span = payload.AsSpan();
        if (!span.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return null;
        int delimiter = span.IndexOf(' ');
        var token = delimiter < 0 ? span[2..] : span[2..delimiter];
        if (delimiter >= 0)
        {
            var parameters = span[delimiter..].TrimStart();
            if (parameters.Length < 3 || parameters[0] != '(' || parameters[^1] != ')') return null;
        }
        return token.Length is >= 1 and <= 8 &&
            uint.TryParse(token, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code) &&
            code != 0 ? code : null;
    }
}
