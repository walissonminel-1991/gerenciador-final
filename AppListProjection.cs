namespace GerenciadorAplicativos;

// Coalesce somente a projeção visual. O inventário e as permissões
// continuam sob propriedade dos motores existentes, na thread do host.
internal sealed class AppListProjection
{
    private bool _dirty;
    private bool _applying;

    internal void MarkDirty() => _dirty = true;

    internal bool Flush(bool eligible, Action project)
    {
        if (!eligible || !_dirty || _applying) return false;
        _dirty = false;
        _applying = true;
        try { project(); return true; }
        catch { _dirty = true; throw; }
        finally { _applying = false; }
    }
}
