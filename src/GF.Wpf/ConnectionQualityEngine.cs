using System.Buffers;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace Gf.ConnectionQuality;

public enum PhaseOutcome { Complete, Partial, Failed, Cancelled, NotRun, Bounded }
public enum PhaseStopReason { NotStarted, BudgetExhausted, DurationLimit, RequestTimeout, ProtocolOrTransportFailure, ExternalCancellation, AdaptiveTargetReached }
public enum Direction { Download, Upload }

/// <summary>An explicit server selected and authorized by the caller. No discovery or default WAN provider.</summary>
public sealed class TestEndpoint
{
    public Uri BaseUri { get; }
    public string ServerId { get; }
    public bool IsFixture { get; }
    private TestEndpoint(Uri uri, string serverId, bool fixture)
    {
        ArgumentNullException.ThrowIfNull(uri);
        ArgumentException.ThrowIfNullOrWhiteSpace(serverId);
        if (!uri.IsAbsoluteUri || !uri.IsWellFormedOriginalString() || string.IsNullOrEmpty(uri.Host) || uri.Port==0 || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new ArgumentException("Endpoint must be an absolute base URI without credentials, query or fragment.");
        if (serverId.Length > 128) throw new ArgumentException("Server identity too long.");
        if (fixture)
        {
            if (uri.Scheme != Uri.UriSchemeHttp ||
                !IPAddress.TryParse(uri.Host.Trim('[', ']'), out var ip) || !IPAddress.IsLoopback(ip))
                throw new ArgumentException("Fixture must be literal HTTP loopback.");
        }
        else
        {
            if(uri.Scheme != Uri.UriSchemeHttps)throw new ArgumentException("Production endpoint requires HTTPS.");
            if(!Guid.TryParseExact(serverId,"D",out var id)||id==Guid.Empty)throw new ArgumentException("Approved endpoint requires an opaque UUID.");
            serverId=id.ToString("D");
        }
        BaseUri = new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
        ServerId = serverId;
        IsFixture = fixture;
    }
    public static TestEndpoint ApprovedHttps(Uri uri, string id) => new(uri, id, false);
    public static TestEndpoint LoopbackFixture(Uri uri) => new(uri, "fixture-loopback", true);
    internal Uri Resource(string name) => new(BaseUri, name);
}

/// <summary>Strict bounds; all traffic is initiated on explicit RunAsync only.</summary>
public sealed record MeasurementOptions
{
    public const int MiB = 1024 * 1024;
    public bool Adaptive { get; init; }
    // Product's single-button profile. Explicit options remain unchanged for controlled tests.
    public static MeasurementOptions Automatic => new() { Adaptive=true,DownloadMiB=160,UploadMiB=96,ChunkMiB=8,Streams=4,PhaseSeconds=20,RequestTimeoutSeconds=15,IdleProbes=5,ProbeIntervalMs=250 };
    public int DownloadMiB { get; init; } = 32;
    public int UploadMiB { get; init; } = 16;
    public int ChunkMiB { get; init; } = 2;
    public int Streams { get; init; } = 2;
    public int RequestTimeoutSeconds { get; init; } = 15;
    public int PhaseSeconds { get; init; } = 10;
    public int IdleProbes { get; init; } = 5;
    public int ProbeIntervalMs { get; init; } = 500;
    public void Validate()
    {
        Check(DownloadMiB, 2, 512, nameof(DownloadMiB));
        Check(UploadMiB, 1, 512, nameof(UploadMiB));
        Check(ChunkMiB, 1, 8, nameof(ChunkMiB));
        Check(Streams, 1, 4, nameof(Streams));
        Check(RequestTimeoutSeconds, 1, 30, nameof(RequestTimeoutSeconds));
        Check(PhaseSeconds, 1, 30, nameof(PhaseSeconds));
        Check(IdleProbes, 3, 20, nameof(IdleProbes));
        Check(ProbeIntervalMs, 250, 2000, nameof(ProbeIntervalMs));
    }
    private static void Check(int value,int min,int max,string name)
    { if (value < min || value > max) throw new ArgumentOutOfRangeException(name); }
}

public enum ProbeStatus { Success, HttpOrTransportFailure, Timeout, Interrupted }
public sealed record LatencySample(ProbeStatus Status,double? RoundTripMs);
public sealed record LatencyResult(double? MedianMs, double? JitterMs, int Successful, int Attempted,
    int Failed,int Interrupted,int JitterPairs,IReadOnlyList<LatencySample> Samples)
{
    public int Completed => Successful+Failed;
    public double? HttpFailurePercent => Completed == 0 ? null : 100d * Failed / Completed;
    public double? PacketLossPercent => null; // HTTP failure is not packet loss.
}
public sealed record ThroughputSample(double ElapsedSeconds, long ConfirmedBytes, long TransferredBytes);
public sealed record AdaptivePlan(double? PilotMbps,int Streams,int ChunkMiB,long TargetPayloadBytes);
public sealed record PhaseResult(Direction Direction, PhaseOutcome Outcome, long BudgetBytes, long AllocatedBytes,
    long ConfirmedBytes, long TransferredBytes, long AttemptedBytes, double ElapsedSeconds, LatencyResult Latency,
    IReadOnlyList<ThroughputSample> Samples, string? Note, PhaseStopReason StopReason, AdaptivePlan? Plan=null)
{
    // An intentionally duration-bounded result is a conservative observation: only fully
    // confirmed chunks divided by the entire measured window, including incomplete tail.
    // It is not a claim of link capacity and must not be compared with full-budget samples.
    public double? ObservedGoodputMbps => Outcome == PhaseOutcome.Bounded && ConfirmedBytes > 0 && ElapsedSeconds > 0
        ? ConfirmedBytes * 8d / (ElapsedSeconds * 1_000_000d) : ConfirmedMbps;
    // Partial/cancelled/failure are deliberately not speed claims.
    public double? ConfirmedMbps => Outcome == PhaseOutcome.Complete && ConfirmedBytes > 0 && ElapsedSeconds > 0
        ? ConfirmedBytes * 8d / (ElapsedSeconds * 1_000_000d) : null;
}
public sealed record MeasurementResult(string ServerId, DateTimeOffset StartedAt, MeasurementOptions Options,
    LatencyResult IdleLatency, PhaseResult Download, PhaseResult Upload, bool Cancelled,LatencySample? WarmupProbe);

internal sealed class ByteBudget(long limit)
{
    private long _allocated, _transferred, _confirmed, _attempted;
    public long Limit { get; } = limit;
    public long Allocated => Interlocked.Read(ref _allocated);
    public long Transferred => Interlocked.Read(ref _transferred);
    public long Confirmed => Interlocked.Read(ref _confirmed);
    public long Attempted => Interlocked.Read(ref _attempted);
    // Reserve full requests before opening the connection. Extra read sentinel uses one byte too.
    public int Reserve(int maxPayload, bool sentinel,long reserveLimit)
    {
        while (true)
        {
            long old = Allocated, available = Math.Min(Limit,reserveLimit) - old - (sentinel ? 1 : 0);
            int payload = (int)Math.Min(maxPayload, Math.Max(0, available));
            payload = payload / MeasurementOptions.MiB * MeasurementOptions.MiB;
            if (payload <= 0) return 0;
            long next = old + payload + (sentinel ? 1L : 0L);
            if (Interlocked.CompareExchange(ref _allocated, next, old) == old) return payload;
        }
    }
    public void Count(int bytes) => Interlocked.Add(ref _transferred, bytes);
    public void Attempt(int bytes) => Interlocked.Add(ref _attempted,bytes);
    public void Confirm(int bytes) => Interlocked.Add(ref _confirmed, bytes);
}

public sealed class ConnectionQualityEngine : IDisposable
{
    private int _state; // Idle=0, Running=1, Disposed=2.
    private readonly HttpClient _network = BuildClient(false);
    private readonly HttpClient _fixture = BuildClient(true);
    private static readonly LatencyResult EmptyLatency = new(null, null, 0, 0,0,0,0,Array.Empty<LatencySample>());
    private static HttpClient BuildClient(bool fixture)
    {
        var handler = new SocketsHttpHandler {
            AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = DecompressionMethods.None,
            UseProxy = !fixture, ConnectTimeout = TimeSpan.FromSeconds(10), MaxConnectionsPerServer = 6,
            PooledConnectionIdleTimeout = TimeSpan.FromSeconds(30), MaxResponseHeadersLength=16, MaxResponseDrainSize = 0, ResponseDrainTimeout = TimeSpan.Zero
        };
        return new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
    }
    public Task<MeasurementResult> RunAutomaticAsync(TestEndpoint endpoint,CancellationToken token=default) => RunAsync(endpoint,MeasurementOptions.Automatic,token);
    public async Task<MeasurementResult> RunAsync(TestEndpoint endpoint, MeasurementOptions options, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(endpoint); ArgumentNullException.ThrowIfNull(options); options.Validate();
        int prior = Interlocked.CompareExchange(ref _state, 1, 0);
        if (prior == 2) throw new ObjectDisposedException(nameof(ConnectionQualityEngine));
        if (prior != 0) throw new InvalidOperationException("A measurement is already running.");
        var started = DateTimeOffset.UtcNow;
        var client = endpoint.IsFixture ? _fixture : _network;
        try
        {
            // Keep the connection-establishment observation separate from repeated RTT.
            // Warm-up has its own status, never silently discarded as a failed measurement.
            LatencySample? warmup=token.IsCancellationRequested?null:await ProbeAsync(client,endpoint,options,token).ConfigureAwait(false);
            var idle = new List<LatencySample>();
            for (int i = 0; i < options.IdleProbes && !token.IsCancellationRequested; i++)
            {
                idle.Add(await ProbeAsync(client, endpoint, options, token).ConfigureAwait(false));
                if (i+1 < options.IdleProbes && !token.IsCancellationRequested)
                    try { await Task.Delay(options.ProbeIntervalMs,token).ConfigureAwait(false); } catch (OperationCanceledException) { break; }
            }
            PhaseResult down = NotRun(Direction.Download, options.DownloadMiB, token.IsCancellationRequested);
            PhaseResult up = NotRun(Direction.Upload, options.UploadMiB, token.IsCancellationRequested);
            if (!token.IsCancellationRequested)
                down = await PhaseAsync(client, endpoint, options, Direction.Download, token, Summarize(idle).MedianMs).ConfigureAwait(false);
            if (!token.IsCancellationRequested)
                up = await PhaseAsync(client, endpoint, options, Direction.Upload, token, Summarize(idle).MedianMs).ConfigureAwait(false);
            return new(endpoint.ServerId, started, options, Summarize(idle), down, up, token.IsCancellationRequested,warmup);
        }
        finally { Interlocked.CompareExchange(ref _state, 0, 1); }
    }
    private static PhaseResult NotRun(Direction d,int budgetMiB,bool cancelled) =>
        new(d, cancelled ? PhaseOutcome.Cancelled : PhaseOutcome.NotRun, (long)budgetMiB * MeasurementOptions.MiB,
            0,0,0,0,0,EmptyLatency,Array.Empty<ThroughputSample>(),cancelled?"Cancelled before phase":null,cancelled?PhaseStopReason.ExternalCancellation:PhaseStopReason.NotStarted);
    private static async Task<LatencySample> ProbeAsync(HttpClient client, TestEndpoint ep, MeasurementOptions opt, CancellationToken token)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(opt.RequestTimeoutSeconds));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token,timeout.Token);
        var watch = Stopwatch.StartNew();
        try
        {
            using var req = NewRequest(HttpMethod.Get, ep.Resource("empty.php?r=" + Guid.NewGuid().ToString("N")));
            using var response = await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,deadline.Token).ConfigureAwait(false);
            if(token.IsCancellationRequested)return new(ProbeStatus.Interrupted,null);
            if(timeout.IsCancellationRequested)return new(ProbeStatus.Timeout,null);
            return ValidResponse(response)
                ? new(ProbeStatus.Success,watch.Elapsed.TotalMilliseconds):new(ProbeStatus.HttpOrTransportFailure,null);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException)
        {
            // End-of-phase and explicit cancellation are not a network failure.
            if(token.IsCancellationRequested)return new(ProbeStatus.Interrupted,null);
            return new(timeout.IsCancellationRequested?ProbeStatus.Timeout:ProbeStatus.HttpOrTransportFailure,null);
        }
    }
    private static LatencyResult Summarize(List<LatencySample> values)
    {
        var successful=new List<double>(values.Count); int failed=0,interrupted=0,pairs=0;
        double? previous=null; double differences=0;
        foreach(var sample in values)
        {
            if(sample.Status==ProbeStatus.Success&&sample.RoundTripMs is double ms)
            {
                successful.Add(ms);
                if(previous.HasValue){differences+=Math.Abs(previous.Value-ms);pairs++;}
                previous=ms;
            }
            else
            {
                previous=null; // never interpolate through a failed or interrupted probe
                if(sample.Status==ProbeStatus.Interrupted)interrupted++;else failed++;
            }
        }
        successful.Sort();
        double? median=successful.Count==0?null:(successful[(successful.Count-1)/2]+successful[successful.Count/2])/2;
        return new(median,pairs==0?null:differences/pairs,successful.Count,values.Count,failed,interrupted,pairs,
            new ReadOnlyCollection<LatencySample>(values));
    }
    private static async Task<PhaseResult> PhaseAsync(HttpClient client,TestEndpoint ep,MeasurementOptions opt,Direction direction,CancellationToken external,double? idleMedianMs)
    {
        var budget = new ByteBudget((long)(direction==Direction.Download?opt.DownloadMiB:opt.UploadMiB)*MeasurementOptions.MiB);
        using var duration = new CancellationTokenSource(TimeSpan.FromSeconds(opt.PhaseSeconds));
        using var abortWorkers = new CancellationTokenSource();
        using var phase = CancellationTokenSource.CreateLinkedTokenSource(external,duration.Token,abortWorkers.Token);
        using var stopSampling = CancellationTokenSource.CreateLinkedTokenSource(phase.Token);
        var watch = Stopwatch.StartNew();
        var readings = new List<LatencySample>(); var samples = new List<ThroughputSample>(); int completed=0; int failure=(int)PhaseStopReason.NotStarted;
        long reserveLimit=budget.Limit; AdaptivePlan? adaptivePlan=null;
        async Task ProbeLoop()
        {
            while (!stopSampling.IsCancellationRequested)
            {
                // Wait for transfer work before the first probe; never label an idle
                // pre-transfer request as loaded latency. Very short phases can have no sample.
                try { await Task.Delay(opt.ProbeIntervalMs,stopSampling.Token).ConfigureAwait(false); }
                catch(OperationCanceledException) { break; }
                if(stopSampling.IsCancellationRequested)break;
                readings.Add(await ProbeAsync(client,ep,opt,stopSampling.Token).ConfigureAwait(false));
            }
        }
        async Task SampleLoop()
        {
            while (!stopSampling.IsCancellationRequested)
            {
                try { await Task.Delay(250,stopSampling.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
                samples.Add(new(watch.Elapsed.TotalSeconds,budget.Confirmed,budget.Transferred));
            }
        }
        async Task Worker(int chunkMiB,bool single=false)
        {
            while(!phase.IsCancellationRequested)
            {
                int size=budget.Reserve(chunkMiB*MeasurementOptions.MiB,direction==Direction.Download,reserveLimit);
                if(size==0) return;
                using var requestTimeout=new CancellationTokenSource(TimeSpan.FromSeconds(opt.RequestTimeoutSeconds));
                using var request=CancellationTokenSource.CreateLinkedTokenSource(phase.Token,requestTimeout.Token);
                try
                {
                    if(direction==Direction.Download) await DownloadChunk(client,ep,budget,size,request.Token).ConfigureAwait(false);
                    else await UploadChunk(client,ep,budget,size,request.Token).ConfigureAwait(false);
                    Interlocked.Increment(ref completed);
                    if(single)return;
                }
                catch(OperationCanceledException) when(request.IsCancellationRequested)
                {
                    // A sibling shutdown or the planned duration cutoff is not a request failure.
                    // If an individual timeout fired, record it, even if a duration token also fired.
                    if(requestTimeout.IsCancellationRequested&&!external.IsCancellationRequested)
                    {
                        Interlocked.CompareExchange(ref failure,(int)PhaseStopReason.RequestTimeout,(int)PhaseStopReason.NotStarted);
                        abortWorkers.Cancel();
                    }
                    return;
                }
                catch(Exception ex) when(ex is HttpRequestException or IOException or OperationCanceledException or InvalidDataException)
                {
                    Interlocked.CompareExchange(ref failure,(int)PhaseStopReason.ProtocolOrTransportFailure,(int)PhaseStopReason.NotStarted);
                    abortWorkers.Cancel();
                    return;
                } // no silent retry
            }
        }
        async Task TransferAsync()
        {
            if(!opt.Adaptive)
            {
                await Task.WhenAll(Enumerable.Range(0,opt.Streams).Select(_=>Worker(opt.ChunkMiB))).ConfigureAwait(false);
                return;
            }
            // Same phase, same cap and same stopwatch: the confirmed pilot is never
            // repeated, discarded or counted twice. One stream for potentially slow links.
            await Worker(1,true).ConfigureAwait(false);
            if(completed==0||phase.IsCancellationRequested)return;
            double pilotMbps=budget.Confirmed*8d/(Math.Max(.000001,watch.Elapsed.TotalSeconds)*1e6);
            int maxPayloadMiB=(int)(budget.Limit/MeasurementOptions.MiB)-(direction==Direction.Download?1:0);
            // A small pilot is sensitive to application RTT. When the first confirmed
            // sample is fast enough and the measured idle RTT is substantial, make
            // one bounded parallel exploration. Keep all bytes and time in the result.
            double planningMbps=pilotMbps;
            bool explored=false;
            if(idleMedianMs is >=25 && pilotMbps>=10 && opt.Streams>=2 && opt.ChunkMiB>=2 && maxPayloadMiB>=5)
            {
                long before=budget.Confirmed;double start=watch.Elapsed.TotalSeconds;
                await Task.WhenAll(Worker(2,true),Worker(2,true)).ConfigureAwait(false);
                if(phase.IsCancellationRequested || budget.Confirmed-before!=4L*MeasurementOptions.MiB)return;
                double measured=(budget.Confirmed-before)*8d/(Math.Max(.000001,watch.Elapsed.TotalSeconds-start)*1e6);
                planningMbps=Math.Max(pilotMbps,measured); explored=measured>pilotMbps*1.15;
            }
            int targetMiB=(int)Math.Clamp(Math.Ceiling(planningMbps*2.5*1e6/8/MeasurementOptions.MiB),Math.Max(1,(int)(budget.Confirmed/MeasurementOptions.MiB)),maxPayloadMiB);
            int selectedChunk=Math.Min(opt.ChunkMiB,planningMbps<25?1:planningMbps<100?2:planningMbps<300?4:8);
            int selectedStreams=Math.Min(opt.Streams,explored?(planningMbps>=100?4:2):planningMbps<100?1:planningMbps<300?2:4);
            if(targetMiB==1){selectedChunk=1;selectedStreams=1;}
            long target=(long)targetMiB*MeasurementOptions.MiB;
            // At most one sentinel per MiB. This bound cannot reserve another whole MiB.
            reserveLimit=Math.Min(budget.Limit,target+(direction==Direction.Download?targetMiB:0));
            adaptivePlan=new(pilotMbps,selectedStreams,selectedChunk,target);
            await Task.WhenAll(Enumerable.Range(0,selectedStreams).Select(_=>Worker(selectedChunk))).ConfigureAwait(false);
        }
        Task workers=TransferAsync();
        Task probes=ProbeLoop(), sampler=SampleLoop();
        await workers.ConfigureAwait(false);
        double elapsed=watch.Elapsed.TotalSeconds;
        bool durationReached=duration.IsCancellationRequested;
        // Classification depends on the actual transfer window, not later probe cleanup.
        stopSampling.Cancel();
        await Task.WhenAll(probes,sampler).ConfigureAwait(false);
        // The sampler can win the scheduler race between the elapsed snapshot and
        // cancellation. Keep the measured transfer window authoritative, not cleanup.
        samples.RemoveAll(x=>x.ElapsedSeconds>=elapsed);
        samples.Add(new(elapsed,budget.Confirmed,budget.Transferred));
        PhaseStopReason reason=external.IsCancellationRequested?PhaseStopReason.ExternalCancellation:
            failure!=(int)PhaseStopReason.NotStarted?(PhaseStopReason)failure:
            durationReached?PhaseStopReason.DurationLimit:opt.Adaptive?PhaseStopReason.AdaptiveTargetReached:PhaseStopReason.BudgetExhausted;
        PhaseOutcome outcome=reason switch
        {
            PhaseStopReason.ExternalCancellation=>PhaseOutcome.Cancelled,
            PhaseStopReason.BudgetExhausted or PhaseStopReason.AdaptiveTargetReached when completed>0=>PhaseOutcome.Complete,
            PhaseStopReason.DurationLimit when completed>0=>PhaseOutcome.Bounded,
            _=>budget.Transferred>0||completed>0?PhaseOutcome.Partial:PhaseOutcome.Failed
        };
        string note=reason switch
        {
            PhaseStopReason.BudgetExhausted=>"Budget-limited sample; not a guarantee of link capacity",
            PhaseStopReason.AdaptiveTargetReached=>"Automatic sampled payload; not a guarantee of link capacity",
            PhaseStopReason.DurationLimit when outcome==PhaseOutcome.Bounded=>"Duration-limited observed goodput; only complete chunks; not link capacity",
            PhaseStopReason.DurationLimit=>"Duration reached before any chunk was confirmed",
            PhaseStopReason.ExternalCancellation=>"Cancelled",
            PhaseStopReason.RequestTimeout=>"Request timeout; no valid speed",
            _=>"Protocol or transport failure; no valid speed"
        };
        return new(direction,outcome,budget.Limit,budget.Allocated,budget.Confirmed,budget.Transferred,budget.Attempted,elapsed,
            Summarize(readings),new ReadOnlyCollection<ThroughputSample>(samples),note,reason,adaptivePlan);
    }
    private static HttpRequestMessage NewRequest(HttpMethod method,Uri uri)
    {
        var request=new HttpRequestMessage(method,uri);
        request.Headers.CacheControl=new CacheControlHeaderValue{NoCache=true,NoStore=true};
        return request;
    }
    private static bool ValidResponse(HttpResponseMessage response)=>
        response.StatusCode==HttpStatusCode.OK&&!response.Content.Headers.Contains("Content-Encoding")&&
        response.Content.Headers.ContentRange is null&&!response.Content.Headers.Contains("Content-Range")&&
        (!response.Headers.Contains("Age")||response.Headers.Age==TimeSpan.Zero);
    private static void RequireResponse(HttpResponseMessage response,int? size=null)
    {
        if (!ValidResponse(response)) throw new InvalidDataException("Unexpected status, encoding, range or cached response");
        if(size.HasValue&&response.Content.Headers.ContentLength is long declared&&declared!=size.Value)
            throw new InvalidDataException("Unexpected content length");
    }
    private static async Task DownloadChunk(HttpClient client,TestEndpoint ep,ByteBudget budget,int size,CancellationToken token)
    {
        using var req=NewRequest(HttpMethod.Get,ep.Resource($"garbage.php?ckSize={size/MeasurementOptions.MiB}&r={Guid.NewGuid():N}"));
        using var response=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
        RequireResponse(response,size);
        using var stream=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        byte[] buffer=ArrayPool<byte>.Shared.Rent(64*1024);
        try
        {
            int received=0;
            while(received<size)
            {
                int n=await stream.ReadAsync(buffer.AsMemory(0,Math.Min(buffer.Length,size-received)),token).ConfigureAwait(false);
                if(n==0) throw new InvalidDataException("Truncated");
                budget.Attempt(n); budget.Count(n); received+=n;
            }
            int extra=await stream.ReadAsync(buffer.AsMemory(0,1),token).ConfigureAwait(false);
            if(extra!=0){budget.Attempt(extra);budget.Count(extra);throw new InvalidDataException("Oversized");}
            budget.Confirm(size);
        }
        finally { ArrayPool<byte>.Shared.Return(buffer); }
    }
    private static async Task UploadChunk(HttpClient client,TestEndpoint ep,ByteBudget budget,int size,CancellationToken token)
    {
        var content=new SyntheticContent(size,budget);
        content.Headers.ContentType=new MediaTypeHeaderValue("application/octet-stream");
        using var req=NewRequest(HttpMethod.Post,ep.Resource($"empty.php?r={Guid.NewGuid():N}"));
        req.Content=content;
        using var response=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
        RequireResponse(response);
        if(!content.FullySerialized) throw new InvalidDataException("Server replied before full payload was serialized");
        // HTTP 200 alone cannot establish that a server consumed the POST body. The
        // approved GF test endpoint must acknowledge its exact read byte count.
        if(!response.Headers.TryGetValues("X-GF-Received-Bytes",out var values)||
            values.Count()!=1||!long.TryParse(values.First(),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out long count)||
            count!=size)throw new InvalidDataException("Missing or invalid server payload acknowledgement");
        budget.Confirm(size);
    }
    private sealed class SyntheticContent(int size,ByteBudget budget):HttpContent
    {
        private int _sent, _fullySerialized;
        public bool FullySerialized => Volatile.Read(ref _fullySerialized)==1;
        protected override bool TryComputeLength(out long length){length=size;return true;}
        protected override Task SerializeToStreamAsync(Stream stream,TransportContext? context)=>
            SerializeToStreamAsync(stream,context,CancellationToken.None);
        protected override async Task SerializeToStreamAsync(Stream stream,TransportContext? context,CancellationToken cancellationToken)
        {
            if(Interlocked.Exchange(ref _sent,1)!=0)throw new InvalidDataException("Repeated serialization");
            byte[] b=ArrayPool<byte>.Shared.Rent(Math.Min(64*1024,size));
            try
            {
                RandomNumberGenerator.Fill(b);
                for(int remaining=size;remaining>0;)
                {
                    int n=Math.Min(remaining,b.Length);
                    // Conservative accounting: reserve attempted bytes before writing, including failed writes.
                    budget.Attempt(n);
                    await stream.WriteAsync(b.AsMemory(0,n),cancellationToken).ConfigureAwait(false);
                    budget.Count(n);
                    remaining-=n;
                }
                Volatile.Write(ref _fullySerialized,1);
            }
            finally{ArrayPool<byte>.Shared.Return(b,clearArray:true);}
        }
    }
    public void Dispose()
    {
        int prior=Interlocked.CompareExchange(ref _state,2,0);
        if(prior==1)throw new InvalidOperationException("Wait for the active measurement to stop before disposing.");
        if(prior==2)return;
        _network.Dispose();_fixture.Dispose();
    }
}

