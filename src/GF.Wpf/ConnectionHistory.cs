using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gf.ConnectionQuality;

// Only compact derived results; no endpoint URI, IP, user agent, headers, raw response or secrets.
public sealed record HistoryLatency(double? MedianMs,double? JitterMs,int Successful,int Failed,int Interrupted,int JitterPairs)
{
    internal static HistoryLatency From(LatencyResult x)=>new(x.MedianMs,x.JitterMs,x.Successful,x.Failed,x.Interrupted,x.JitterPairs);
    internal void Validate()
    {
        if(Successful<0||Failed<0||Interrupted<0||Successful>122||Failed>122||Interrupted>122||
            Successful+Failed+Interrupted>122||JitterPairs<0||JitterPairs>Math.Max(0,Successful-1)||
            !ValidMetric(MedianMs,60000)||!ValidMetric(JitterMs,60000)||
            (MedianMs.HasValue!=(Successful>0))||(JitterMs.HasValue!=(JitterPairs>0)))
            throw new InvalidDataException("Invalid latency summary.");
    }
    private static bool ValidMetric(double? x,double max)=>!x.HasValue||(double.IsFinite(x.Value)&&x.Value>=0&&x.Value<=max);
}
public sealed record HistoryPhase(PhaseOutcome Outcome,PhaseStopReason StopReason,long ConfirmedBytes,long TransferredBytes,
    long AttemptedBytes,long AllocatedBytes,long BudgetBytes,double ElapsedSeconds,double? GoodputMbps,HistoryLatency Latency)
{
    internal static HistoryPhase From(PhaseResult x)=>new(x.Outcome,x.StopReason,x.ConfirmedBytes,x.TransferredBytes,x.AttemptedBytes,
        x.AllocatedBytes,x.BudgetBytes,x.ElapsedSeconds,x.ObservedGoodputMbps,HistoryLatency.From(x.Latency));
    internal void Validate()
    {
        if(!Enum.IsDefined(Outcome)||!Enum.IsDefined(StopReason)||ConfirmedBytes<0||ConfirmedBytes>TransferredBytes||
            TransferredBytes>AttemptedBytes||AttemptedBytes>AllocatedBytes||AllocatedBytes>BudgetBytes||
            BudgetBytes<MeasurementOptions.MiB||BudgetBytes>512L*MeasurementOptions.MiB||ConfirmedBytes%MeasurementOptions.MiB!=0||
            !double.IsFinite(ElapsedSeconds)||ElapsedSeconds<0||ElapsedSeconds>120||Latency is null)
            throw new InvalidDataException("Invalid transfer summary.");
        Latency.Validate();
        bool valid=Outcome is PhaseOutcome.Complete or PhaseOutcome.Bounded;
        if(valid!=(GoodputMbps.HasValue)||valid&&(ConfirmedBytes==0||ElapsedSeconds<=0)||
            GoodputMbps is double mbps&&(!double.IsFinite(mbps)||mbps<=0||Math.Abs(mbps-ConfirmedBytes*8d/(ElapsedSeconds*1e6))>Math.Max(1e-9,mbps*1e-10)))
            throw new InvalidDataException("Invalid goodput.");
        bool reasonValid=Outcome switch {
            PhaseOutcome.Complete=>StopReason is PhaseStopReason.BudgetExhausted or PhaseStopReason.AdaptiveTargetReached,
            PhaseOutcome.Bounded=>StopReason==PhaseStopReason.DurationLimit,
            PhaseOutcome.Cancelled=>StopReason==PhaseStopReason.ExternalCancellation,
            PhaseOutcome.NotRun=>StopReason==PhaseStopReason.NotStarted,
            _=>StopReason is PhaseStopReason.RequestTimeout or PhaseStopReason.ProtocolOrTransportFailure or PhaseStopReason.DurationLimit
        };
        if(!reasonValid||((Outcome==PhaseOutcome.NotRun)&&(AllocatedBytes!=0||ElapsedSeconds!=0)))throw new InvalidDataException("Invalid transfer status.");
    }
}
public sealed record HistoryEntry(Guid Id,DateTimeOffset TimestampUtc,Guid ServerKey,int MethodVersion,string ProfileKey,
    bool Automatic,bool Cancelled,HistoryLatency Idle,HistoryPhase Download,HistoryPhase Upload)
{
    // Increment when sampling or selection semantics change; historical comparison is exact by method/profile/server.
    public const int CurrentMethodVersion=3;
    public static HistoryEntry FromMeasurement(MeasurementResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        // The approved endpoint registry must supply a generated, non-secret opaque UUID.
        // A host name, address, URL or arbitrary label is never serialized. Fixture IDs are rejected.
        if(!Guid.TryParseExact(result.ServerId,"D",out Guid key)||key==Guid.Empty)
            throw new ArgumentException("History requires an opaque server UUID from the approved endpoint registry.");
        result.Options.Validate();
        var o=result.Options;
        string profile=FormattableString.Invariant($"{(o.Adaptive?1:0)}|{o.DownloadMiB}|{o.UploadMiB}|{o.ChunkMiB}|{o.Streams}|{o.PhaseSeconds}|{o.RequestTimeoutSeconds}|{o.IdleProbes}|{o.ProbeIntervalMs}");
        string hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(profile)));
        var entry=new HistoryEntry(Guid.NewGuid(),result.StartedAt.ToUniversalTime(),key,CurrentMethodVersion,hash,o.Adaptive,result.Cancelled,
            HistoryLatency.From(result.IdleLatency),HistoryPhase.From(result.Download),HistoryPhase.From(result.Upload));
        entry.Validate();return entry;
    }
    [JsonIgnore] public bool Comparable=>!Cancelled&&Download.Outcome==PhaseOutcome.Complete&&Upload.Outcome==PhaseOutcome.Complete&&
        Idle.Successful>=3&&Idle.Failed==0&&Idle.Interrupted==0;
    internal void Validate()
    {
        if(Id==Guid.Empty||ServerKey==Guid.Empty||MethodVersion<1||MethodVersion>10000||
            TimestampUtc.Offset!=TimeSpan.Zero||TimestampUtc.Year<2000||
            ProfileKey is null||ProfileKey.Length!=64||!ProfileKey.All(c=>c is >= '0' and <= '9' or >= 'A' and <= 'F')||
            Idle is null||Download is null||Upload is null)
            throw new InvalidDataException("Invalid history entry.");
        Idle.Validate();Download.Validate();Upload.Validate();
        if(!Cancelled&&(Download.Outcome==PhaseOutcome.Cancelled||Upload.Outcome==PhaseOutcome.Cancelled))
            throw new InvalidDataException("Inconsistent cancellation.");
    }
}
public sealed record HistoryComparison(HistoryEntry Previous,HistoryEntry Current)
{
    public double DownloadDeltaMbps=>Current.Download.GoodputMbps!.Value-Previous.Download.GoodputMbps!.Value;
    public double UploadDeltaMbps=>Current.Upload.GoodputMbps!.Value-Previous.Upload.GoodputMbps!.Value;
    public double? IdleDeltaMs=>Current.Idle.MedianMs-Previous.Idle.MedianMs;
}
public sealed record HistoryAppendResult(HistoryEntry Entry,HistoryComparison? Comparison,int Count,bool Stored);

/// <summary>Explicit local I/O only; same-volume replacement, bounded JSON, no network or timers.
/// All cooperating instances acquire the same exclusive lock file. Keep the directory private to the user.
/// Flushes the new file before atomic replacement; no promise of power-loss durability for directory metadata.</summary>
public sealed class ConnectionHistoryStore
{
    public const int MaxEntries=100;
    public const int MaxFileBytes=256*1024;
    private const int SchemaVersion=1;
    private static readonly SemaphoreSlim ProcessGate=new(1,1);
    private readonly string _directory,_file,_lock;
    private sealed record Document(int Schema,List<HistoryEntry> Entries);
    private static readonly JsonSerializerOptions JsonOptions=new()
    {
        PropertyNamingPolicy=JsonNamingPolicy.CamelCase,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters=true,AllowDuplicateProperties=false,MaxDepth=16,WriteIndented=false
    };
    public ConnectionHistoryStore(string privateDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(privateDirectory);
        if(!Path.IsPathFullyQualified(privateDirectory))throw new ArgumentException("Private absolute directory required.");
        _directory=Path.GetFullPath(privateDirectory);_file=Path.Combine(_directory,"connection-history.json");_lock=Path.Combine(_directory,"connection-history.lock");
    }
    public Task<IReadOnlyList<HistoryEntry>> ReadAsync(CancellationToken token=default)=>
        Task.Run<IReadOnlyList<HistoryEntry>>(()=>WithLock(()=>new ReadOnlyCollection<HistoryEntry>(ReadCore()),token),token);
    public Task<HistoryAppendResult> AppendAsync(MeasurementResult result,CancellationToken token=default)=>
        AppendAsync(HistoryEntry.FromMeasurement(result),token);
    public Task<HistoryAppendResult> AppendAsync(HistoryEntry entry,CancellationToken token=default)
    {
        ArgumentNullException.ThrowIfNull(entry);entry.Validate();
        return Task.Run(()=>WithLock(()=>{
            var records=ReadCore(); // corrupted/future schema fails closed, never overwritten.
            if(records.Any(x=>x.Id==entry.Id))throw new InvalidOperationException("Duplicate measurement ID.");
            HistoryEntry? previous=entry.Comparable?records.Where(x=>x.Comparable&&Equivalent(x,entry)&&x.TimestampUtc<=entry.TimestampUtc)
                .OrderBy(x=>x.TimestampUtc).LastOrDefault():null;
            records.Add(entry);
            if(records.Count>MaxEntries)
            {
                // Keep last valid references in preference to failed/cancelled/bounded runs.
                // If all retained profiles are valid and distinct, the oldest must eventually
                // be evicted to maintain a finite cap. Never evict a valid reference for a failure.
                int evict=records.FindIndex(x=>!x.Comparable);
                if(evict<0)
                {
                    var candidate=records.Where(x=>records.Any(y=>y.Id!=x.Id&&Equivalent(x,y)&&
                        (y.TimestampUtc>x.TimestampUtc||y.TimestampUtc==x.TimestampUtc&&records.IndexOf(y)>records.IndexOf(x))))
                        .MinBy(x=>x.TimestampUtc);
                    if(candidate is not null)evict=records.IndexOf(candidate);
                }
                if(evict<0)evict=records.IndexOf(records.MinBy(x=>x.TimestampUtc)!);
                records.RemoveAt(evict);
            }
            WriteCore(records,token);
            return new HistoryAppendResult(entry,previous is null?null:new(previous,entry),records.Count,records.Any(x=>x.Id==entry.Id));
        },token),token);
    }
    public Task<byte[]> ExportAsync(CancellationToken token=default)=>
        Task.Run(()=>WithLock(()=>Serialize(ReadCore()),token),token);
    private static bool Equivalent(HistoryEntry a,HistoryEntry b)=>
        a.ServerKey==b.ServerKey&&a.MethodVersion==b.MethodVersion&&a.ProfileKey==b.ProfileKey&&a.Automatic==b.Automatic;
    private T WithLock<T>(Func<T> operation,CancellationToken token)
    {
        ProcessGate.Wait(token);
        try
        {
            RejectLink(_directory);
            Directory.CreateDirectory(_directory);
            RejectLink(_directory);
            var clock=System.Diagnostics.Stopwatch.StartNew();
            while(true)
            {
                token.ThrowIfCancellationRequested();
                FileStream? lease=null;
                RejectLink(_lock);
                try {lease=new FileStream(_lock,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
                catch(IOException) when(clock.ElapsedMilliseconds<3000)
                {if(token.WaitHandle.WaitOne(25))token.ThrowIfCancellationRequested();continue;}
                using(lease)return operation();
            }
        }
        finally{ProcessGate.Release();}
    }
    // Defense for a trusted private directory against accidental/pre-existing links.
    // Not a claim of race-free handling against hostile writers who control its parents.
    private static void RejectLink(string path)
    {
        try
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("History path is a link/reparse point; preserved.");
        }
        catch(FileNotFoundException){}
        catch(DirectoryNotFoundException){}
    }
    private List<HistoryEntry> ReadCore()
    {
        RejectLink(_file);
        FileStream stream;
        try{stream=new FileStream(_file,FileMode.Open,FileAccess.Read,FileShare.Read);}
        catch(FileNotFoundException){return new();}
        using(stream)
        {
            if(stream.Length<=0||stream.Length>MaxFileBytes)throw new InvalidDataException("History file size invalid; preserved.");
            byte[] bytes=new byte[(int)stream.Length];stream.ReadExactly(bytes);
            if(stream.ReadByte()!=-1)throw new InvalidDataException("History file changed while reading.");
            Document? doc;
            try{doc=JsonSerializer.Deserialize<Document>(bytes,JsonOptions);}
            catch(JsonException ex){throw new InvalidDataException("History format invalid; preserved.",ex);}
            if(doc is null||doc.Schema!=SchemaVersion||doc.Entries is null||doc.Entries.Count>MaxEntries)
                throw new InvalidDataException("Unsupported history schema or entry count; preserved.");
            var ids=new HashSet<Guid>();
            foreach(var entry in doc.Entries)
            {
                if(entry is null||!ids.Add(entry.Id))throw new InvalidDataException("Missing or duplicate history entry.");
                entry.Validate();
            }
            return doc.Entries;
        }
    }
    private static byte[] Serialize(List<HistoryEntry> records)
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new Document(SchemaVersion,records),JsonOptions);
        if(bytes.Length>MaxFileBytes)throw new InvalidDataException("History size cap.");
        return bytes;
    }
    private void WriteCore(List<HistoryEntry> records,CancellationToken token)
    {
        byte[] bytes=Serialize(records);
        string temp=Path.Combine(_directory,".connection-history-"+Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {stream.Write(bytes);stream.Flush(flushToDisk:true);}
            token.ThrowIfCancellationRequested();
            RejectLink(_file);
            File.Move(temp,_file,overwrite:true);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}

