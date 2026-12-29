using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Security;

namespace GerenciadorAplicativos;

internal static class BlueScreenEventLog
{
    internal static BlueScreenDiagnosis Read()
    {
        if (!OperatingSystem.IsWindows()) return new([], Partial: true);

        var records = new List<string>();
        BlueScreenDiagnosis Finish(bool partial)
        {
            var diagnosis = BlueScreenDiagnostic.Evaluate(records, partial);
            if (diagnosis.Events.Count == 0) return diagnosis;
            string root=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var latest=diagnosis.Events.Where(e=>e.StopCode.HasValue).MaxBy(e=>e.RecordedAt);
            return diagnosis with { DumpEvidence=InspectStandardDumpLocations(root),
                DumpReferenceEvidence=InspectReferencedDump(root,latest) };
        }
        var clock = Stopwatch.StartNew();
        long windowMilliseconds = BlueScreenDiagnostic.LookbackDays * 86_400_000L;
        var filter = FormattableString.Invariant($"""
            *[System[TimeCreated[timediff(@SystemTime) >= 0 and timediff(@SystemTime) <= {windowMilliseconds}]
            and ((Provider[@Name='{BlueScreenDiagnostic.SystemErrorProvider}'] and EventID=1001)
            or (Provider[@Name='{BlueScreenDiagnostic.PowerProvider}'] and EventID=41)
            or (Provider[@Name='{BlueScreenDiagnostic.ShutdownProvider}'] and EventID=6008))]]
            """);
        try
        {
            using var reader = new EventLogReader(new EventLogQuery(BlueScreenDiagnostic.Channel, PathType.LogName, filter)
            { ReverseDirection = true, TolerateQueryErrors = false });
            while (records.Count <= BlueScreenDiagnostic.RecordLimit && clock.Elapsed < TimeSpan.FromSeconds(7))
            {
                using var entry = reader.ReadEvent(TimeSpan.FromSeconds(2));
                if (entry is null) return Finish(false);
                records.Add(entry.ToXml());
            }
        }
        catch (Exception error) when (error is EventLogException or UnauthorizedAccessException or SecurityException or TimeoutException)
        {
            // Preservar evidências anteriores a uma falha sem expor o XML ou mensagens da API.
        }
        return Finish(true);
    }

    // The WER event can name the dump. Only recognize an exact fixed local
    // Windows MEMORY.DMP or a simple filename directly under Minidump; never
    // follow a path prescribed by event data, an alias, UNC, traversal or ADS.
    // Timestamp proximity is corroborating metadata, not memory/dump analysis.
    internal static BlueScreenDumpReferenceEvidence InspectReferencedDump(string windowsRoot,BlueScreenEvent? latest)
    {
        if(latest is not {Source:BlueScreenEventSource.SystemErrorReporting,ReferencedDumpPath:string hint})
            return BlueScreenDumpReferenceEvidence.NotRecorded;
        try
        {
            if(!Path.IsPathFullyQualified(windowsRoot))return BlueScreenDumpReferenceEvidence.Unconfirmed;
            string root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(windowsRoot));
            string? volume=Path.GetPathRoot(root);
            if(volume is null||volume.Length!=3||!char.IsAsciiLetter(volume[0])||volume[1]!=':'||volume[2]!=Path.DirectorySeparatorChar)
                return BlueScreenDumpReferenceEvidence.Unconfirmed;
            string full=Path.Combine(root,"MEMORY.DMP"),small=Path.Combine(root,"Minidump"),prefix=small+Path.DirectorySeparatorChar;
            bool smallDump=false;
            if(!hint.Equals(full,StringComparison.OrdinalIgnoreCase))
            {
                if(!hint.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return BlueScreenDumpReferenceEvidence.OutsideStandardLocations;
                string name=hint[prefix.Length..];
                if(name.Length is <5 or >124||!name.EndsWith(".dmp",StringComparison.OrdinalIgnoreCase)||
                    !name[..^4].All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_'))
                    return BlueScreenDumpReferenceEvidence.OutsideStandardLocations;
                full=Path.Combine(small,name);smallDump=true;
            }
            var rootAttributes=File.GetAttributes(root);
            if((rootAttributes&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=FileAttributes.Directory)
                return BlueScreenDumpReferenceEvidence.Unconfirmed;
            if(smallDump)
            {
                var attributes=File.GetAttributes(small);
                if((attributes&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=FileAttributes.Directory)
                    return BlueScreenDumpReferenceEvidence.Unconfirmed;
            }
            if((File.GetAttributes(full)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)
                return BlueScreenDumpReferenceEvidence.Unconfirmed;
            var file=new FileInfo(full);
            if(file.Length<=0)return BlueScreenDumpReferenceEvidence.Missing;
            return Math.Abs((file.LastWriteTimeUtc-latest.RecordedAt.UtcDateTime).TotalHours)<=24
                ?BlueScreenDumpReferenceEvidence.MetadataCompatible:BlueScreenDumpReferenceEvidence.Stale;
        }
        catch(FileNotFoundException){return BlueScreenDumpReferenceEvidence.Missing;}
        catch(DirectoryNotFoundException){return BlueScreenDumpReferenceEvidence.Missing;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or SecurityException or ArgumentException or NotSupportedException)
        {return BlueScreenDumpReferenceEvidence.Unconfirmed;}
    }

    // Check only metadata at fixed Windows locations; no dump contents, names,
    // timestamps or diagnostic memory are exported. Access errors are unknown.
    internal static BlueScreenDumpEvidence InspectStandardDumpLocations(string windowsRoot)
    {
        if (string.IsNullOrWhiteSpace(windowsRoot) || !Path.IsPathFullyQualified(windowsRoot))
            return BlueScreenDumpEvidence.Unconfirmed;
        bool unknown = false;
        bool UsableFile(string path)
        {
            try
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                { unknown = true; return false; }
                return new FileInfo(path).Length > 0;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            { unknown = true; return false; }
        }
        if (UsableFile(Path.Combine(windowsRoot, "MEMORY.DMP"))) return BlueScreenDumpEvidence.CandidateLocated;
        try
        {
            string small = Path.Combine(windowsRoot, "Minidump");
            if ((File.GetAttributes(small) & FileAttributes.ReparsePoint) != 0)
                return BlueScreenDumpEvidence.Unconfirmed;
            int inspected = 0;
            foreach (string path in Directory.EnumerateFiles(small, "*.dmp", SearchOption.TopDirectoryOnly))
            {
                if (++inspected > BlueScreenDiagnostic.RecordLimit) { unknown = true; break; }
                if (UsableFile(path)) return BlueScreenDumpEvidence.CandidateLocated;
            }
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        { unknown = true; }
        return unknown ? BlueScreenDumpEvidence.Unconfirmed : BlueScreenDumpEvidence.NoneLocated;
    }
}
