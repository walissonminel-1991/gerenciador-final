namespace GerenciadorAplicativos;

// Coleta e histórico pertencem à sessão, não a uma árvore WinForms.
// Chamado na thread do host; o guard também cobre callbacks reentrantes.
internal sealed class MemoryRamSamplingSession
{
    internal MemoryRamHistory History { get; } = new();
    internal bool IsSampling { get; private set; }

    internal void Collect(Func<MemoryRamSample?> read, Action<MemoryRamSample> observed)
    {
        if (IsSampling) return;
        IsSampling = true;
        try
        {
            if (read() is not { TotalBytes: > 0 } sample || sample.AvailableBytes > sample.TotalBytes) return;
            History.Add(sample);
            observed(sample);
        }
        finally { IsSampling = false; }
    }
}
