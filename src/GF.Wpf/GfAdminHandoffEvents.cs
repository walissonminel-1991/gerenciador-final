using System.Diagnostics;
using System.Security.Principal;
namespace GerenciadorAplicativos;

internal sealed class GfAdminHandoffEvents : IDisposable
{
    const string ArgPrefix="--gf-admin-handoff=";
    readonly EventWaitHandle ready,commit,cancel;
    readonly Guid nonce;
    readonly bool parent;
    bool committed;
    GfAdminHandoffEvents(Guid id,bool owner,EventWaitHandle r,EventWaitHandle c,EventWaitHandle x)
    {nonce=id;parent=owner;ready=r;commit=c;cancel=x;}
    internal string Argument=>ArgPrefix+nonce.ToString("N");
    static string Name(Guid id,string phase)
    {
        using var identity=WindowsIdentity.GetCurrent();
        string sid=identity.User?.Value??throw new InvalidOperationException("Usuário não confirmado.");
        return @"Local\GerenciadorFinal.R272.Admin."+sid+"."+id.ToString("N")+"."+phase;
    }
    internal static bool Requested(string[] args)=>args.Any(x=>x.StartsWith(ArgPrefix,StringComparison.Ordinal));
    internal static bool TryParse(string[] args,out Guid nonce)
    {
        nonce=default;var values=args.Where(x=>x.StartsWith(ArgPrefix,StringComparison.Ordinal)).ToArray();
        return values.Length==1&&Guid.TryParseExact(values[0][ArgPrefix.Length..],"N",out nonce)&&nonce!=Guid.Empty&&
            args.All(x=>x==values[0]||V269AdminSessionLauncher.SelectPresentationArguments([x]).Length==1);
    }
    internal static GfAdminHandoffEvents Create()
    {
        var id=Guid.NewGuid();EventWaitHandle? r=null,c=null,x=null;
        try
        {
            r=new(false,EventResetMode.ManualReset,Name(id,"Ready"),out bool createdR);
            c=new(false,EventResetMode.ManualReset,Name(id,"Commit"),out bool createdC);
            x=new(false,EventResetMode.ManualReset,Name(id,"Cancel"),out bool createdX);
            if(!createdR||!createdC||!createdX)throw new InvalidOperationException("Identidade de sessão não exclusiva.");
            var result=new GfAdminHandoffEvents(id,true,r,c,x);r=c=x=null;return result;
        }
        finally{r?.Dispose();c?.Dispose();x?.Dispose();}
    }
    internal static GfAdminHandoffEvents? Open(string[] args)
    {
        if(PortableGeneralSettings.ReadElevation()!=true||!TryParse(args,out Guid id))return null;
        EventWaitHandle? r=null,c=null,x=null;
        try
        {
            if(!EventWaitHandle.TryOpenExisting(Name(id,"Ready"),out r)||
                !EventWaitHandle.TryOpenExisting(Name(id,"Commit"),out c)||
                !EventWaitHandle.TryOpenExisting(Name(id,"Cancel"),out x))return null;
            if(r.WaitOne(0)||c.WaitOne(0)||x.WaitOne(0))return null;
            var result=new GfAdminHandoffEvents(id,false,r,c,x);r=c=x=null;return result;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException)
        {return null;}
        finally{r?.Dispose();c?.Dispose();x?.Dispose();}
    }
    internal bool WaitForReadyAndCommit(Process process)
    {
        if(!parent)return false;
        var watch=Stopwatch.StartNew();
        while(watch.Elapsed<TimeSpan.FromSeconds(30))
        {
            if(process.HasExited)return false;
            if(ready.WaitOne(100))
            {
                process.Refresh();
                if(process.HasExited||process.MainWindowHandle==IntPtr.Zero)return false;
                committed=commit.Set();return committed;
            }
        }
        return false;
    }
    internal bool SignalRendered()=>!parent&&!Canceled&&ready.Set();
    internal bool Canceled=>cancel.WaitOne(0);
    internal bool Committed=>!parent&&commit.WaitOne(0)&&!Canceled;
    public void Dispose()
    {
        try{if(parent&&!committed)cancel.Set();}
        finally{cancel.Dispose();commit.Dispose();ready.Dispose();}
    }
}
