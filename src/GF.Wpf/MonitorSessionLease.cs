using System.Security.Principal;
namespace GerenciadorAplicativos;
internal sealed class GfMonitorSessionLease : IDisposable
{
    private static readonly Lazy<string> Prefix = new(() =>
    {
        using var identity = WindowsIdentity.GetCurrent();
        var sid = identity.User ?? throw new InvalidOperationException("Usuário do Monitor GF indisponível.");
        return @"Local\GerenciadorFinal.V269.Monitor." + sid.Value + ".";
    });
    internal const string Shell = "Shell", Monitor = "Window", Autonomous = "Autonomous";
    private readonly Mutex _mutex;

    private GfMonitorSessionLease(Mutex mutex) => _mutex = mutex;

    private static bool Wait(Mutex mutex, int milliseconds)
    {
        try { return mutex.WaitOne(milliseconds); }
        catch (AbandonedMutexException) { return true; }
    }

    internal static GfMonitorSessionLease? TryTake(string role)
    {
        Mutex? mutex = null;
        try
        {
            mutex = new Mutex(false, Prefix.Value + role);
            if (!Wait(mutex, 0)) return null;
            var lease = new GfMonitorSessionLease(mutex);
            mutex = null;
            return lease;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            System.Security.SecurityException or InvalidOperationException or
            System.ComponentModel.Win32Exception) { return null; }
        finally { mutex?.Dispose(); }
    }

    internal static bool IsPresent(string role)
    {
        // Só a janela principal cria este objeto. A consulta autônoma não
        // toma posse dele, portanto não disputa a abertura do GF.
        try
        {
            if (!Mutex.TryOpenExisting(Prefix.Value + role, out var marker)) return false;
            marker.Dispose();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            System.Security.SecurityException or InvalidOperationException or
            System.ComponentModel.Win32Exception) { return true; }
    }

    internal static EventWaitHandle RequestLaunch()
    {
        var launch = new EventWaitHandle(false, EventResetMode.AutoReset, Prefix.Value + "Launch");
        try { launch.Set(); return launch; }
        catch { launch.Dispose(); throw; }
    }

    internal static bool ConsumeLaunch()
    {
        if (!EventWaitHandle.TryOpenExisting(Prefix.Value + "Launch", out var launch)) return false;
        using (launch) return launch.WaitOne(0);
    }

    // Protege inclusive uma captura nativa que estiver terminando depois
    // do cancelamento da UI. Cada thread libera o mutex que ela adquiriu.
    internal static T Capture<T>(Func<T> read, CancellationToken token)
    {
        using var mutex = new Mutex(false, Prefix.Value + "Capture");
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (Wait(mutex, 25)) break;
        }
        try { token.ThrowIfCancellationRequested(); return read(); }
        finally { mutex.ReleaseMutex(); }
    }

    public void Dispose()
    {
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}

