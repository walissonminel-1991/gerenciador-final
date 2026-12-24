using System.Diagnostics;using System.Security.Cryptography;
namespace GerenciadorAplicativos;
internal sealed record UpdateOperationSnapshot(Guid Id, string Key, string Target, UpdateProgress Progress,
    int? ExitCode, bool RestartRequired, string Reason, long DurationMs, bool DiagnosticFailed)
{
    internal bool Active => Progress.Stage < UpdateStage.Confirmed;
    internal bool PreventRetry => Active || Progress.Stage is UpdateStage.Pending or UpdateStage.Confirmed;
    internal string Text => Progress.Stage switch
    {
        UpdateStage.Preparing => "Preparando atualização...",
        UpdateStage.Downloading => Progress.Percent is int p ? $"Baixando instalador — {p}%" : "Baixando instalador...",
        UpdateStage.VerifyingIntegrity => "Verificando integridade...",
        UpdateStage.ValidatingIdentity => "Conferindo identidade do pacote...",
        UpdateStage.ValidatingSignature => "Validando assinatura...",
        UpdateStage.Revalidating => "Conferindo instalação e arquivos em uso...",
        UpdateStage.Installing => "Instalando atualização...",
        UpdateStage.Confirming => "Conferindo versão instalada...",
        UpdateStage.Confirmed => RestartRequired ? "✓ 100% — Atualizado; reinicie o PC" : "✓ 100% — Atualização concluída",
        UpdateStage.Failed => "Falha na atualização — veja detalhes",
        UpdateStage.Pending => RestartRequired ? "Resultado pendente — reinicie e confira" : "Instalação iniciada — não confirmada",
        UpdateStage.Blocked => "Atualização bloqueada — veja detalhes",
        UpdateStage.AuthorizationDeclined => "Autorização do Windows recusada",
        _ => "Atualização cancelada antes da instalação"
    };
    internal string Details => Text + (ExitCode is int code ? $" · código {code}" : "") +
        (Reason.Length > 0 ? " · " + Reason : "") +
        (DiagnosticFailed ? " · Não foi possível gravar parte do diagnóstico." : "");
}

internal sealed class UpdateOperation
{
    private readonly object gate = new();
    private readonly Func<string, bool>? diagnostic;
    private readonly Action<UpdateOperationSnapshot>? completed;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private UpdateOperationSnapshot snapshot;
    private int reportedBucket = -1;
    internal UpdateOperation(string key, string target, Func<string, bool>? diagnostic,
        Action<UpdateOperationSnapshot>? completed = null)
    {
        this.diagnostic = diagnostic;
        this.completed = completed;
        snapshot = new(Guid.NewGuid(), key, target, new(UpdateStage.Preparing), null, false, "", 0, false);
        Record("INICIO");
    }
    internal UpdateOperationSnapshot Snapshot { get { lock (gate) return snapshot; } }
    internal void Report(UpdateProgress progress)
    {
        lock (gate)
        {
            if (!snapshot.Active || progress.Stage >= UpdateStage.Confirmed ||
                progress.Stage < snapshot.Progress.Stage) return; // callback antigo ou conclusão tardia
            if (progress.Stage == UpdateStage.Downloading &&
                (progress.Bytes < snapshot.Progress.Bytes || progress.Bytes < 0)) return;
            bool changed = snapshot.Progress.Stage != progress.Stage;
            snapshot = snapshot with { Progress = progress, DurationMs = clock.ElapsedMilliseconds };
            int bucket = (progress.Percent ?? -10) / 10;
            if (changed || bucket != reportedBucket || progress.DownloadCompleted)
            {
                reportedBucket = bucket;
                Record(progress.DownloadCompleted ? "DOWNLOAD_CONCLUIDO" : "ETAPA");
            }
        }
    }
    internal void Finish(UpdateStage stage, int? exit = null, string reason = "")
    {
        if (stage < UpdateStage.Confirmed) throw new ArgumentOutOfRangeException(nameof(stage));
        lock (gate)
        {
            if (!snapshot.Active) return;
            snapshot = snapshot with { Progress = new(stage), ExitCode = exit, RestartRequired = exit is 3010 or 1641,
                Reason = reason, DurationMs = clock.ElapsedMilliseconds };
            Record("FIM");
            // O histórico consultivo nunca pode alterar o resultado nem autorizar repetição.
            try { completed?.Invoke(snapshot); } catch { /* erro de registro isolado */ }
        }
    }
    internal void Complete(UpdateAttemptResult result) => Finish(result.State switch
    {
        UpdateAttemptState.Confirmed => UpdateStage.Confirmed,
        UpdateAttemptState.Failed => UpdateStage.Failed,
        UpdateAttemptState.Blocked or UpdateAttemptState.AlreadyAttempted => UpdateStage.Blocked,
        UpdateAttemptState.Cancelled => result.AuthorizationDeclined ? UpdateStage.AuthorizationDeclined : UpdateStage.Cancelled,
        _ => UpdateStage.Pending
    }, result.ExitCode, result.State switch
    {
        UpdateAttemptState.Failed => "O instalador informou erro. Consulte Registro e diagnóstico.",
        UpdateAttemptState.Blocked => "A instalação mudou ou não atende à receita autorizada.",
        UpdateAttemptState.Indeterminate => "Confira a versão antes de uma nova tentativa; o instalador pode continuar.",
        _ => ""
    });
    internal void Fail(Exception exception, bool installerStarted)
    {
        if (!Snapshot.Active) return; // falha posterior do catálogo não apaga versão confirmada
        string reason = exception switch
        {
            HttpRequestException => "Falha ao baixar o instalador (HTTP/rede). Tente novamente quando a conexão voltar.",
            CryptographicException => exception is UpdateSignatureException || Snapshot.Progress.Stage == UpdateStage.ValidatingSignature
                ? "Assinatura digital rejeitada; o instalador não foi executado."
                : "Integridade SHA-256 rejeitada; o instalador não foi executado.",
            InvalidDataException => "Pacote incompleto, incompatível ou não autorizado; instalação interrompida.",
            IOException => "Download ou acesso ao arquivo interrompido.",
            System.ComponentModel.Win32Exception av when WindowsExecutionFailure.IsAntivirus(av.NativeErrorCode)
                => WindowsExecutionFailure.Describe(av.NativeErrorCode)!,
            System.ComponentModel.Win32Exception => "O Windows bloqueou o início do instalador.",
            _ => "Não foi possível concluir esta etapa. Consulte Registro e diagnóstico."
        };
        if (installerStarted) reason = "O instalador foi iniciado; confira a versão antes de tentar novamente.";
        lock (gate)
        {
            // Tipo fechado; nunca registrar Message, URL, linha de comando ou caminho externo.
            Record("ERRO_" + exception.GetType().Name);
            Finish(installerStarted ? UpdateStage.Pending : exception is System.ComponentModel.Win32Exception ? UpdateStage.Blocked : UpdateStage.Failed,
                exit: exception is System.ComponentModel.Win32Exception native ? native.NativeErrorCode : exception.HResult, reason: reason);
        }
    }
    private void Record(string evt)
    {
        // Só metadados fechados e hash local: nenhum caminho, nome de usuário ou saída externa.
        try
        {
            if (diagnostic is not null && !diagnostic($"ATUALIZACAO.{evt} op={snapshot.Id:N} app={snapshot.Key} " +
                $"etapa={snapshot.Progress.Stage} bytes={snapshot.Progress.Bytes} total={snapshot.Progress.Total} " +
                $"percentual={snapshot.Progress.Percent} retorno={snapshot.ExitCode} reinicio={snapshot.RestartRequired} ms={snapshot.DurationMs}"))
                snapshot = snapshot with { DiagnosticFailed = true };
        }
        catch { snapshot = snapshot with { DiagnosticFailed = true }; }
    }
}

