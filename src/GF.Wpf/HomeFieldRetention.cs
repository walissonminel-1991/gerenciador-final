namespace GerenciadorAplicativos;

// Presentation only: retain previously observed data, never feed it back into
// diagnostics, actions, GPU selection or sensor freshness checks.
internal sealed class HomeFieldRetention
{
    private readonly Dictionary<string,(HomeField Field,long At)> last = new();
    private string? gpuTopology, gpuSelection;
    private static bool Valid(HomeField field) => field.Text is not ("N/D" or "Lendo." or "Falha") && !string.IsNullOrWhiteSpace(field.Text);
    internal HomeField Resolve(string id,HomeField next,long now,int lifetimeMs)
    {
        if(Valid(next)){last[id]=(next,now);return next;}
        if(last.TryGetValue(id,out var previous)&&now>=previous.At&&now-previous.At<=lifetimeMs)
            return new(previous.Field.Text+" *", "Última leitura válida; atualização pendente ou fonte temporariamente indisponível. "+previous.Field.Detail);
        last.Remove(id);return next;
    }
    internal void ObserveGpu(string? topology,string? selection)
    {
        // Null means unconfirmed (e.g. expired or failed capture), not removal.
        if(topology is null)return;
        if((gpuTopology is not null&&gpuTopology!=topology)||(selection is not null&&gpuSelection is not null&&gpuSelection!=selection))
        {
            last.Remove("Model1");for(int i=0;i<9;i++)last.Remove("Metric1_"+i);
            gpuSelection=null;
        }
        gpuTopology=topology;
        if(selection is not null)gpuSelection=selection;
    }
}
