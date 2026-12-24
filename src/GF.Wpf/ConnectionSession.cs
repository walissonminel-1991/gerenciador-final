using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;

namespace Gf.ConnectionQuality;

/// <summary>Immutable snapshot of endpoints explicitly authorized by the trusted product configuration.
/// IDs are stable, non-secret UUIDs, never reused for a different URI across configuration versions.
/// The registry does not discover, contact, or approve hosts by itself.</summary>
public sealed class ApprovedEndpointRegistry
{
    private readonly IReadOnlyDictionary<Guid,TestEndpoint> _endpoints;
    public ApprovedEndpointRegistry(IEnumerable<(Guid Id,Uri Address)> authorized)
    {
        ArgumentNullException.ThrowIfNull(authorized);
        var endpoints=new Dictionary<Guid,TestEndpoint>();
        var uris=new HashSet<Uri>();
        foreach(var (id,address) in authorized)
        {
            var validated=TestEndpoint.ApprovedHttps(address,id.ToString("D"));
            // Bind history to both the registration ID and canonical URI. Do not persist
            // or export the actual address or source registry ID. Reusing a registration
            // with a different URI yields a different history key across process restarts.
            byte[] hash=SHA256.HashData(Encoding.UTF8.GetBytes("GF-ENDPOINT-V1|"+id.ToString("D")+"|"+validated.BaseUri.AbsoluteUri));
            var boundId=new Guid(hash.AsSpan(0,16));
            var endpoint=TestEndpoint.ApprovedHttps(validated.BaseUri,boundId.ToString("D"));
            if(!endpoints.TryAdd(id,endpoint)||!uris.Add(endpoint.BaseUri))
                throw new ArgumentException("Duplicate endpoint identity or address.");
        }
        _endpoints=new ReadOnlyDictionary<Guid,TestEndpoint>(endpoints);
    }
    public TestEndpoint Resolve(Guid id)=>_endpoints.TryGetValue(id,out var endpoint)?endpoint:
        throw new KeyNotFoundException("The requested server is not in the approved endpoint registry.");
}
public enum HistorySaveStatus { Saved, NotRetained, NotStarted, Unavailable }
public sealed record ConnectionSessionResult(MeasurementResult Measurement,HistorySaveStatus HistoryStatus,HistoryAppendResult? History);

/// <summary>One explicit product action. Measurement is not discarded if local persistence fails;
/// history is not rewritten on error. Engine and history are isolated from the graphical layer.</summary>
public sealed class ConnectionSession : IDisposable
{
    private readonly ApprovedEndpointRegistry _registry;
    private readonly ConnectionHistoryStore _history;
    private readonly ConnectionQualityEngine _engine=new();
    private int _state;
    public ConnectionSession(ApprovedEndpointRegistry registry,ConnectionHistoryStore history)
    {
        _registry=registry??throw new ArgumentNullException(nameof(registry));
        _history=history??throw new ArgumentNullException(nameof(history));
    }
    public async Task<ConnectionSessionResult> RunAsync(Guid serverId,CancellationToken token=default)
    {
        var endpoint=_registry.Resolve(serverId); // reject before traffic
        int prior=Interlocked.CompareExchange(ref _state,1,0);
        if(prior==2)throw new ObjectDisposedException(nameof(ConnectionSession));
        if(prior!=0)throw new InvalidOperationException("A connection session is already active.");
        try
        {
            var measurement=await _engine.RunAutomaticAsync(endpoint,token).ConfigureAwait(false);
            if(measurement.WarmupProbe is null&&measurement.Cancelled)
                return new(measurement,HistorySaveStatus.NotStarted,null);
            try
            {
                // Cancellation of network work is itself a history event. It does not
                // cancel the short independent local write of an already returned result.
                var saved=await _history.AppendAsync(measurement).ConfigureAwait(false);
                return new(measurement,saved.Stored?HistorySaveStatus.Saved:HistorySaveStatus.NotRetained,saved);
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
            {
                return new(measurement,HistorySaveStatus.Unavailable,null);
            }
        }
        finally{Interlocked.CompareExchange(ref _state,0,1);}
    }
    public void Dispose()
    {
        int prior=Interlocked.CompareExchange(ref _state,2,0);
        if(prior==1)throw new InvalidOperationException("Wait for the active session to stop.");
        if(prior==0)_engine.Dispose();
    }
}
