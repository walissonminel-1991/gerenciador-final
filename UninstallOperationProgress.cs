namespace GerenciadorAplicativos;

internal enum UninstallStage { Preparing, AwaitingConsent, Working, Confirming, Inspecting, AwaitingCleanup, Cleaning, Finished, Partial, Pending, Failed, Cancelled }
internal sealed record UninstallOperationSnapshot(UninstallStage Stage, string Text, string Details)
{
    internal bool Active => Stage < UninstallStage.Finished;
    internal bool PreventRetry => Active || Stage == UninstallStage.Pending;
}

// A desinstalacao nao fornece uma porcentagem confiavel. Todos os estados
// ativos usam animacao indeterminada; nenhum deles fabrica progresso numerico.
internal sealed class UninstallOperationStore
{
    private readonly object gate = new();
    private readonly Action<UninstallOperationSnapshot>? onFinished;
    internal UninstallOperationStore(Action<UninstallOperationSnapshot>? onFinished = null)
        => this.onFinished = onFinished;
    private readonly Dictionary<string, UninstallOperationSnapshot> operations = new(StringComparer.Ordinal);
    private sealed record KeyHolder(string Value);
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<ProgramEntry, KeyHolder> identities = new();
    private string Key(ProgramEntry app) => identities.GetValue(app, p => new(string.Concat(new[] {
        p.InventoryId, p.Name, p.Publisher, p.InstallLocation, p.MsiProductCode,
        p.UninstallString, p.QuietUninstallString }.Select(s => s.ToUpperInvariant()).Select(s => s.Length + ":" + s)))).Value;
    internal UninstallOperationSnapshot? Find(ProgramEntry app)
    { lock (gate) return operations.GetValueOrDefault(Key(app)); }
    internal void Set(ProgramEntry app, UninstallStage stage, string? details = null)
    {
        string text = stage switch
        {
            UninstallStage.Preparing => "Preparando desinstalação...",
            UninstallStage.AwaitingConsent => "Aguardando sua confirmação...",
            UninstallStage.Working => "Desinstalador trabalhando...",
            UninstallStage.Confirming => "Conferindo remoção...",
            UninstallStage.Inspecting => "Verificando resíduos...",
            UninstallStage.AwaitingCleanup => "Aguardando decisão sobre resíduos...",
            UninstallStage.Cleaning => "Limpando resíduos autorizados...",
            UninstallStage.Finished => "Concluída — veja o resumo",
            UninstallStage.Partial => "Desinstalação concluída · limpeza parcial",
            UninstallStage.Pending => "Conclusão pendente — confira o resumo",
            UninstallStage.Failed => "Falha — confira o resumo",
            _ => "Operação cancelada"
        };
        lock (gate)
        {
            string key = Key(app);
            if (!operations.ContainsKey(key) && operations.Count >= 256)
            {
                string? retired = operations.FirstOrDefault(p => !p.Value.PreventRetry).Key;
                if (retired is null) return;
                operations.Remove(retired);
            }
            var snapshot = new UninstallOperationSnapshot(stage, text, details ?? text);
            operations[key] = snapshot;
            if (!snapshot.Active) { try { onFinished?.Invoke(snapshot); } catch { /* histórico opcional */ } }
        }
    }
}

internal static class UninstallResultSummary
{
    // Apenas apresentação: nunca escolher arbitrariamente um recibo
    // duplicado nem usar esta classificação para autorizar limpeza.
    private static (IntegratedResidualPlan? Plan,IntegratedCleanupResult? Result,bool Ambiguous)
        EvidenceFor(ResidualBatchResult? batch,string appId)
    {
        var plans=batch?.Inspections?.Where(p=>p.Context.App.TechnicalId==appId).Take(2).ToArray()??[];
        var results=batch?.Results.Where(r=>r.AppId==appId).Take(2).ToArray()??[];
        bool ambiguous=plans.Length>1||results.Length>1;
        return ambiguous?(null,null,true):(plans.SingleOrDefault(),results.SingleOrDefault(),false);
    }

    internal static bool IsResidualPartial(ResidualBatchResult? batch,string appId)
    {
        var evidence=EvidenceFor(batch,appId);
        return evidence.Ambiguous||evidence.Plan is null||!evidence.Plan.Conclusive||
            (batch?.Declined!=true&&(evidence.Result is {Verified:false}||
                evidence.Result is {Cancelled:true}||
                (evidence.Plan.Eligible>0&&evidence.Result is null)));
    }

    internal static string Status(IReadOnlyList<UninstallOutcome> outcomes, ResidualBatchResult? cleanup, bool consent)
    {
        if (!consent) return "Operação cancelada — confira o resumo.";
        // Cancelar a limpeza/espera não cancela o fornecedor já iniciado.
        if (outcomes.Any(o => o.State == UninstallState.Pending)) return "Conclusão pendente — confira o resumo.";
        if (cleanup?.Cancelled == true || outcomes.Any(o => o.State is UninstallState.Cancelled or UninstallState.Refused))
            return "Operação cancelada — confira o resumo.";
        if (outcomes.Count == 0 || outcomes.Any(o => o.State != UninstallState.RegistrationAbsent))
            return outcomes.Any(o => o.State == UninstallState.RegistrationAbsent)
                ? "Operação parcialmente concluída — confira o resumo."
                : "Desinstalação não concluída — confira o resumo.";
        if (cleanup is null || cleanup.Unavailable > 0 || cleanup.Inspections is null ||
            outcomes.Any(o => IsResidualPartial(cleanup,ResidualAppIdentity.From(o.Request.Original).TechnicalId)) ||
            cleanup.Results.GroupBy(r=>r.AppId,StringComparer.Ordinal).Any(g=>g.Count()>1) ||
            cleanup.Inspections.Any(p => !p.Conclusive) ||
            !cleanup.Declined && (cleanup.Results.Any(r => !r.Verified) || cleanup.Inspections.Any(p => p.Eligible > 0 &&
                !cleanup.Results.Any(r => r.AppId == p.Context.App.TechnicalId))))
            return "Verificação ou limpeza de resíduos parcial — confira o resumo.";
        return cleanup.Declined ? "Desinstalação finalizada — resíduos preservados por sua escolha."
            : "Desinstalação finalizada — confira o resumo.";
    }

    internal static string Problem(ResidualProblem problem) =>
        (problem.Location.Length == 0 ? "" : problem.Location + ": ") + Explanation(problem);
    private static string Explanation(ResidualProblem problem) => problem.Reason switch
    {
        "registry_unreadable" or "registry_unverifiable" => ResidualCoverageSummary.RegistryProblem(problem),
        "personal_or_shared_root" or "shared_root" => "Pasta pessoal ou compartilhada preservada.",
        "personal_folder_preserved" => "Pastas de dados pessoais preservadas.",
        "personal_or_unknown_file" => "Arquivos pessoais ou de tipo não reconhecido preservados.",
        "link_preserved" => "Atalhos e vínculos de arquivos preservados por segurança.",
        "ownership_not_proven" => "Local encontrado sem comprovação de pertencer exclusivamente ao aplicativo; preservado.",
        "root_without_preuninstall_identity" => "Pasta encontrada sem identidade anterior comprovada; preservada.",
        "coverage_unsupported" => "Este aplicativo ainda não tem locais de resíduos comprovados. A ausência de resíduos não foi confirmada.",
        "application_running" => "O aplicativo ou um processo auxiliar ainda está aberto.",
        "application_present_or_unknown" => "A remoção ou o inventário ainda não pôde ser confirmado.",
        "scan_budget" or "scan_depth" => "A verificação atingiu seu limite e ficou parcial.",
        _ => problem.Error is 32 or 33 ? "Um arquivo ainda está em uso pelo Windows ou por outro programa."
            : problem.Error == 5 ? "Um local não pôde ser acessado (erro 5). As permissões foram preservadas."
            : "Um local não pôde ser conferido com segurança; verificação parcial."
    };

    internal static string Describe(IReadOnlyList<UninstallOutcome> outcomes, ResidualBatchResult? batch,
        IReadOnlyList<UninstallRequest>? selection = null)
    {
        var lines = new List<string>();
        foreach (var outcome in outcomes)
        {
            var app = ResidualAppIdentity.From(outcome.Request.Original);
            lines.Add(app.Name);
            if (outcome.State != UninstallState.RegistrationAbsent)
            {
                lines.Add(outcome.State switch
                {
                    UninstallState.Refused or UninstallState.Cancelled => "Desinstalação cancelada. Nenhuma limpeza foi autorizada.",
                    UninstallState.Pending => "Conclusão da desinstalação pendente. O fornecedor pode continuar trabalhando. Não repita a operação agora.",
                    _ => "A desinstalação não foi concluída. Nenhuma limpeza foi autorizada."
                });
                if (outcome.Reason.Length > 0) lines.Add(outcome.Reason);
                if (outcome.Code is int code) lines.Add("Código informado: " + code);
                lines.Add(""); continue;
            }
            lines.Add("Desinstalação confirmada.");
            var evidence=EvidenceFor(batch,app.TechnicalId);
            if(evidence.Ambiguous)
            {
                lines.Add("Evidências de resíduos ambíguas: não foi possível confirmar um resultado único. Verificação parcial.");
                lines.Add("");continue;
            }
            var plan=evidence.Plan;
            var result=evidence.Result;
            if (result is not null)
            {
                lines.Add(batch!.Declined ? "Você escolheu NÃO. Os resíduos foram preservados."
                    : $"Limpeza: {result.Files} arquivo(s), {result.Directories} pasta(s) e {result.Keys} chave(s) removidos.");
                if (!batch.Declined && !result.Verified) lines.Add("Limpeza parcial ou interrompida. Alguns alvos não foram removidos.");
                if (result.Preserved > 0) lines.Add($"Itens preservados: {result.Preserved}.");
                lines.AddRange(result.Problems.Select(Problem).Distinct());
                foreach (var failure in result.Items.Where(i => i.Error != 0).DistinctBy(i => i.Error))
                    lines.Add(Problem(new("delete", failure.Reason, failure.Error)));
            }
            if (plan is null) lines.Add("Verificação de resíduos indisponível ou interrompida; ausência não comprovada.");
            else
            {
                lines.Add(ResidualCoverageSummary.Describe(plan));
                if (!plan.Conclusive) lines.Add("Verificação parcial ou inconclusiva. Isso não significa ausência de resíduos.");
                else if (plan.Assessment == ResidualAssessment.None) lines.Add("Nenhum resíduo encontrado nos locais verificados.");
                else if (result is null && plan.Assessment == ResidualAssessment.Preserved)
                    lines.Add($"Resíduos encontrados e preservados por segurança: {plan.Preserved}.");
                else if (result is null) lines.Add(batch?.Declined==true
                    ? $"Resíduos removíveis encontrados: {plan.Eligible}. Limpeza não autorizada."
                    : $"Resíduos removíveis encontrados: {plan.Eligible}. Não há recibo que confirme a limpeza.");
                lines.AddRange(plan.Problems.Select(Problem).Distinct());
            }
            lines.Add("");
        }
        if (selection is not null)
        {
            var reported = outcomes.Select(outcome => outcome.Request.Original.InventoryId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var request in selection)
            {
                var app = request.Original;
                if (!reported.Add(app.InventoryId)) continue;
                lines.Add(app.Name);
                lines.Add("Desinstalação não iniciada. O lote foi interrompido antes deste aplicativo.");
                lines.Add("");
            }
        }
        if (batch?.Cancelled == true) lines.Add("Verificação ou limpeza interrompida pelo cancelamento.");
        lines.Add("Detalhes técnicos registrados no diagnóstico.");
        return string.Join(Environment.NewLine, lines);
    }
}
