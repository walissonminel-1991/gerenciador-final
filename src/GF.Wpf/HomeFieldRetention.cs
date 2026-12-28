namespace GerenciadorAplicativos;

// Presentation only: retain previously observed data, never feed it back into
// diagnostics, actions, GPU selection or sensor freshness checks.
internal sealed class HomeFieldRetention
{
    private readonly Dictionary<string,(HomeField Field,long At)> last = new();
    private string? gpuTopology, gpuSelection;
    private static bool Valid(HomeField field) => !string.IsNullOrWhiteSpace(field.Text) && field.Text!=HomeField.Pending.Text &&
        field.Text!=HomeField.Absent.Text && field.Text!=HomeField.Failed.Text;
    // Model and physical capacity are identity, not live telemetry. Keep the
    // last confirmed identity through a paused/failed capture, explicitly stale.
    // A newly confirmed topology/selection invalidates both identity and metrics.
    private static bool StableGpuIdentity(string id) => id is "Model1" or "Metric1_0";
    internal HomeField Resolve(string id,HomeField next,long now,int lifetimeMs)
    {
        if(Valid(next)){last[id]=(next,now);return next;}
        if(last.TryGetValue(id,out var previous)&&now>=previous.At&&
            (now-previous.At<=lifetimeMs||StableGpuIdentity(id)))
        {
            var age=TimeSpan.FromMilliseconds(now-previous.At);
            return previous.Field with { Text=previous.Field.Text+" *", Detail=
                $"Último valor apresentado como válido ({age.TotalSeconds:0} s atrás); atualização pendente ou fonte temporariamente indisponível. "+previous.Field.Detail };
        }
        last.Remove(id);return next;
    }
    internal void ObserveGpu(string? topology,string? selection,bool confirmedAmbiguous=false,bool capacityAmbiguous=false)
    {
        // Null topology is unconfirmed (e.g. expired/failed capture), not removal.
        if(topology is null)return;
        // A fresh inventory that proves selection ambiguity is different from
        // a missing sample. Never retain another adapter's model or counters.
        if(confirmedAmbiguous||(gpuTopology is not null&&gpuTopology!=topology)||
           (selection is not null&&gpuSelection is not null&&gpuSelection!=selection))
        {
            last.Remove("Model1");for(int i=0;i<9;i++)last.Remove("Metric1_"+i);
            gpuSelection=null;
        }
        if(capacityAmbiguous)last.Remove("Metric1_0");
        gpuTopology=topology;
        if(selection is not null)gpuSelection=selection;
    }
}
