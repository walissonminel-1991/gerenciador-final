namespace GerenciadorAplicativos;

// UI-thread token. A confirmation is consumed even on a mismatch.
internal sealed class ProductActionTicket
{
    (string Verb,string Target,int Page,DateTimeOffset At)? pending;
    internal void Arm(string verb,string target,int page,DateTimeOffset now)=>pending=(verb,target,page,now);
    internal void Cancel()=>pending=null;
    internal bool Take(string verb,string target,int page,DateTimeOffset now)
    {
        var old=pending;pending=null;
        return old is { } value&&value.Verb==verb&&value.Target==target&&value.Page==page&&
            value.At<=now&&now-value.At<=TimeSpan.FromMinutes(5);
    }
}
