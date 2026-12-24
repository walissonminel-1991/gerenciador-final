namespace GerenciadorAplicativos;

// One owner calls CaptureAsync. Consumers read the same immutable sample; reading
// Latest never starts work. A late tick is dropped, not queued behind a slow read.
internal sealed class SharedHardwareCapture(Func<LiveHardwareSample> capture)
{
    private int running;
    private LiveHardwareSample? latest;

    internal LiveHardwareSample? Latest => Volatile.Read(ref latest);

    internal async Task<LiveHardwareSample?> CaptureAsync(CancellationToken token)
    {
        if (token.IsCancellationRequested || Interlocked.CompareExchange(ref running, 1, 0) != 0)
            return null;
        try
        {
            var sample = await Task.Run(capture).ConfigureAwait(false);
            if (token.IsCancellationRequested) return null;
            Volatile.Write(ref latest, sample);
            return sample;
        }
        finally { Volatile.Write(ref running, 0); }
    }
}
