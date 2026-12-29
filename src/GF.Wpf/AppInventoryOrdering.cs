using System.Diagnostics;
using System.Globalization;
namespace GerenciadorAplicativos;

// Sort/filter operates only on an inventory snapshot. Data collection is
// separate, cancellation-aware, and never runs on a navigation dispatch.
internal enum AppInventorySort
{
    NameAscending,NameDescending,DateNewest,DateOldest,SizeLargest,SizeSmallest,
    UpdatesFirst,OnlyUpdates,RemovalBlocked,RemovalEligible
}
internal static class AppInventoryOrdering
{
    internal static readonly string[] Labels=[
        "Nome (A–Z)","Nome (Z–A)","Instalação / atualização mais recente","Instalação / atualização mais antiga",
        "Tamanho (maior → menor)","Tamanho (menor → maior)","Atualizações primeiro","Somente com atualização disponível",
        "Desinstalação bloqueada","Desinstalação desbloqueada"
    ];
    internal static bool HasReviewableUpdate(GfNativeData.Row row)=>row.AppUpdateProven&&!row.IsStale&&row.CanAppUpdateReview;
    internal static bool IsSize(AppInventorySort sort)=>sort is AppInventorySort.SizeLargest or AppInventorySort.SizeSmallest;
    internal static GfNativeData.Row[] Apply(IEnumerable<GfNativeData.Row> rows,AppInventorySort sort)
    {
        var cmp=StringComparer.CurrentCultureIgnoreCase;
        var source=sort switch{
            AppInventorySort.OnlyUpdates=>rows.Where(HasReviewableUpdate),
            AppInventorySort.RemovalBlocked=>rows.Where(x=>!x.CanAppRemoveReview),
            AppInventorySort.RemovalEligible=>rows.Where(x=>x.CanAppRemoveReview),
            _=>rows
        };
        IOrderedEnumerable<GfNativeData.Row> ordered=sort switch{
            AppInventorySort.NameDescending=>source.OrderByDescending(x=>x.Name,cmp),
            AppInventorySort.DateNewest=>source.OrderByDescending(x=>x.AppDeclaredDate.HasValue).ThenByDescending(x=>x.AppDeclaredDate).ThenBy(x=>x.Name,cmp),
            AppInventorySort.DateOldest=>source.OrderByDescending(x=>x.AppDeclaredDate.HasValue).ThenBy(x=>x.AppDeclaredDate).ThenBy(x=>x.Name,cmp),
            AppInventorySort.SizeLargest=>source.OrderByDescending(x=>x.AppSizeBytes.HasValue).ThenByDescending(x=>x.AppSizeBytes).ThenBy(x=>x.Name,cmp),
            AppInventorySort.SizeSmallest=>source.OrderByDescending(x=>x.AppSizeBytes.HasValue).ThenBy(x=>x.AppSizeBytes).ThenBy(x=>x.Name,cmp),
            AppInventorySort.UpdatesFirst=>source.OrderByDescending(HasReviewableUpdate).ThenBy(x=>x.Name,cmp),
            _=>source.OrderBy(x=>x.Name,cmp)
        };
        return ordered.ThenBy(x=>x.Version,cmp).ThenBy(x=>x.Identity,StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
internal static class AppInventoryMetadata
{
    // ARP EstimatedSize is a declared estimate in KiB; no file enumeration.
    internal static long? RegistrySizeBytes(object? raw)
    {
        long? k=raw switch{int n when n>0=>n,uint n when n>0=>n,long n when n>0=>n,_=>null};
        return k is >0 and <=long.MaxValue/1024?k*1024:null;
    }
    internal static string? CanonicalMeasuredRoot(string? location)
    {
        try{
            if(string.IsNullOrWhiteSpace(location))return null;
            var raw=location.Trim().Trim('"');
            if(!Path.IsPathFullyQualified(raw)||raw.StartsWith(@"\\",StringComparison.Ordinal))return null;
            var path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(raw));
            string? drive=Path.GetPathRoot(path);
            if(drive==null||path.Length<=drive.Length||new DriveInfo(drive).DriveType!=DriveType.Fixed)return null;
            if(path[drive.Length..].Split(Path.DirectorySeparatorChar,StringSplitOptions.RemoveEmptyEntries).Length<2)return null;
            // Require a real application subfolder, not a volume or shared system/data root.
            string[] denied=[Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.System),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)];
            foreach(var d in denied.Where(x=>!string.IsNullOrWhiteSpace(x)))if(path.Equals(Path.TrimEndingDirectorySeparator(d),StringComparison.OrdinalIgnoreCase))return null;
            string[] personal=[Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"OneDrive")];
            if(personal.Where(x=>!string.IsNullOrWhiteSpace(x)).Any(x=>path.Equals(x,StringComparison.OrdinalIgnoreCase)||path.StartsWith(Path.TrimEndingDirectorySeparator(x)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))return null;
            var windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if(!string.IsNullOrEmpty(windows)&&path.StartsWith(windows+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return null;
            var leaf=Path.GetFileName(path);
            if(new[]{"Games","SteamLibrary","steamapps","common","Program Files","Program Files (x86)","WindowsApps","Users","AppData","Local","Roaming","Packages","ProgramData","Programs","Downloads","Documents"}.Contains(leaf,StringComparer.OrdinalIgnoreCase))return null;
            // No reparse point at the root or any ancestor.
            for(string? dir=path;dir!=null&&!dir.Equals(drive,StringComparison.OrdinalIgnoreCase);dir=Path.GetDirectoryName(dir))
                if(!Directory.Exists(dir)||File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint))return null;
            return path;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException){return null;}
    }
    internal static long? MeasureLogicalBytes(string root,TimeSpan budget,CancellationToken stop)
    {
        if(CanonicalMeasuredRoot(root) is not {} path)return null;
        var timer=Stopwatch.StartNew();var folders=new Stack<string>();folders.Push(path);
        long bytes=0;int count=0;
        try{
            while(folders.TryPop(out var dir)){
                stop.ThrowIfCancellationRequested();
                if(File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint))return null;
                foreach(var entry in Directory.EnumerateFileSystemEntries(dir)){
                    stop.ThrowIfCancellationRequested();if(++count>50000||timer.Elapsed>budget)return null;
                    var attr=File.GetAttributes(entry);if(attr.HasFlag(FileAttributes.ReparsePoint))return null;
                    if(attr.HasFlag(FileAttributes.Directory))folders.Push(entry);
                    else bytes=checked(bytes+new FileInfo(entry).Length);
                }
            }
            return bytes>0?bytes:null;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or OverflowException or System.Security.SecurityException){return null;}
    }
}
