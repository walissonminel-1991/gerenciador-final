namespace GerenciadorAplicativos;

/// <summary>
/// Vincula SOMENTE aparência entre controles WinForms independentes da V2.6.9.
/// Não registra preferências, não altera a MainForm e não aciona motores reais.
/// A integração com a aplicação completa permanece exclusiva do WORK.
/// </summary>
internal sealed class V269AppearanceBinder : IDisposable
{
    private readonly V269Shell _shell;
    private readonly V269AppearancePanel _panel;
    private bool _disposed;

    internal V269AppearanceBinder(V269Shell shell, V269AppearancePanel panel)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(panel);
        if (shell.IsDisposed || shell.Disposing) throw new ObjectDisposedException(nameof(shell));
        if (panel.IsDisposed || panel.Disposing) throw new ObjectDisposedException(nameof(panel));
        _shell = shell;
        _panel = panel;
        _panel.AppearanceChanged += OnAppearanceChanged;
        _panel.Disposed += OnEndpointDisposed;
        _shell.Disposed += OnEndpointDisposed;
        // Se a sincronização inicial falhar, o painel não deve reter uma
        // instância incompleta nem o shell por meio do delegate.
        try { Sync(); }
        catch { Dispose(); throw; }
    }

    internal void SetOptions(V269AppearanceOptions options)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        // SetOptions não emite eventos; a atualização deve ocorrer uma vez.
        _panel.SetOptions(options);
        Sync();
    }

    private void OnAppearanceChanged(object? sender, EventArgs e) => Sync();
    private void OnEndpointDisposed(object? sender, EventArgs e) => Dispose();

    private void Sync()
    {
        if (_disposed || _shell.IsDisposed || _shell.Disposing ||
            _panel.IsDisposed || _panel.Disposing) return;
        V269AppearanceOptions options = _panel.GetOptions().Normalize();
        _shell.ApplyAppearance(options.Theme, options.InterfacePercent, options.TextPercent);
        // AnimationsEnabled é somente preferência: o WORK poderá aplicar a
        // redução de movimento às views reais sem animações fictícias aqui.
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _panel.AppearanceChanged -= OnAppearanceChanged;
        _panel.Disposed -= OnEndpointDisposed;
        _shell.Disposed -= OnEndpointDisposed;
    }
}
