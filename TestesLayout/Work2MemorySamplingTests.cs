using GerenciadorAplicativos;

internal static class Work2MemorySamplingTests
{
    internal static void Run(Action<bool, string> check)
    {
        var session = new MemoryRamSamplingSession();
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        int reads = 0, notifications = 0;
        check(!session.IsSampling && session.History.Samples.Count == 0, "Sessão inicia sem amostras e sem view.");
        for (int i = 0; i < 120; i++)
        {
            var sample = new MemoryRamSample(start.AddSeconds(i), 100, (ulong)(i % 100));
            session.Collect(() => { reads++; return sample; }, value =>
            {
                notifications++;
                check(session.IsSampling && ReferenceEquals(value, session.History.Samples.Last()),
                    "Histórico atualizado antes de notificar o observador.");
                session.Collect(() => { reads++; return sample; }, _ => notifications++);
            });
            check(!session.IsSampling && session.History.Samples.Count == Math.Min(i + 1, MemoryRamHistory.Capacity),
                "Coleta termina e preserva histórico limitado mesmo sem apresentação.");
        }
        check(reads == 120 && notifications == 120, "Reentrada não duplica coleta ou notificação.");
        check(session.History.Samples.First().At == start.AddSeconds(30), "Capacidade descarta apenas as mais antigas.");
        var latest = session.History.Samples.Last();
        foreach (MemoryRamSample? invalid in new MemoryRamSample?[] { null, new(start, 0, 0), new(start, 100, 101) })
        {
            session.Collect(() => invalid, _ => notifications++);
            check(!session.IsSampling && ReferenceEquals(latest, session.History.Samples.Last()) && notifications == 120,
                "Leitura inválida não altera histórico nem dispara ações.");
        }
        bool readFailure = false;
        try { session.Collect(() => throw new InvalidOperationException("synthetic-read"), _ => notifications++); }
        catch (InvalidOperationException ex) when (ex.Message == "synthetic-read") { readFailure = true; }
        check(readFailure && !session.IsSampling && ReferenceEquals(latest, session.History.Samples.Last()),
            "Falha da coleta libera a sessão sem publicar leitura falsa.");
        var next = new MemoryRamSample(start.AddSeconds(120), 100, 20);
        bool observerFailure = false;
        try { session.Collect(() => next, _ => throw new InvalidOperationException("synthetic-observer")); }
        catch (InvalidOperationException ex) when (ex.Message == "synthetic-observer") { observerFailure = true; }
        check(observerFailure && !session.IsSampling && ReferenceEquals(next, session.History.Samples.Last()),
            "Falha de apresentação não perde amostra nem trava coleta.");
        var final = new MemoryRamSample(start.AddSeconds(121), 100, 30);
        session.Collect(() => final, _ => notifications++);
        check(notifications == 121 && ReferenceEquals(final, session.History.Samples.Last()) && !session.IsSampling,
            "Sessão recupera coleta normalmente após falhas.");
    }
}
