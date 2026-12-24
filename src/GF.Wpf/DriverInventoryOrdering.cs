namespace GerenciadorAplicativos;
internal enum DriverInventorySort{ NameAscending,NameDescending,Category,Publisher,UpdatesFirst,OnlyUpdates,ReadOnly,ReviewAvailable }
internal static class DriverInventoryOrdering
{
    internal static readonly string[] Labels=["Nome (A–Z)","Nome (Z–A)","Categoria","Fornecedor","Atualizações primeiro","Somente com atualização confirmada","Somente leitura","Revisão disponível"];
    internal static bool IsOffer(DriverInventorySort sort)=>sort is DriverInventorySort.UpdatesFirst or DriverInventorySort.OnlyUpdates;
    internal static bool HasNewer(GfNativeData.Row row)=>!row.IsStale&&row.CanReview&&Matching.CompareVersions(row.Version,row.AvailableVersion) is <0;
    internal static GfNativeData.Row[] Apply(IEnumerable<GfNativeData.Row> rows,DriverInventorySort sort)
    {
        var cmp=StringComparer.CurrentCultureIgnoreCase;
        var source=sort switch{DriverInventorySort.OnlyUpdates=>rows.Where(HasNewer),DriverInventorySort.ReadOnly=>rows.Where(x=>!x.CanReview||x.IsStale),DriverInventorySort.ReviewAvailable=>rows.Where(x=>x.CanReview&&!x.IsStale),_=>rows};
        IOrderedEnumerable<GfNativeData.Row> ordered=sort switch{
            DriverInventorySort.NameDescending=>source.OrderByDescending(x=>x.Name,cmp),
            DriverInventorySort.Category=>source.OrderBy(x=>string.IsNullOrWhiteSpace(x.Category)).ThenBy(x=>x.Category,cmp).ThenBy(x=>x.Name,cmp),
            DriverInventorySort.Publisher=>source.OrderBy(x=>string.IsNullOrWhiteSpace(x.Publisher)).ThenBy(x=>x.Publisher,cmp).ThenBy(x=>x.Name,cmp),
            DriverInventorySort.UpdatesFirst=>source.OrderByDescending(HasNewer).ThenBy(x=>x.Name,cmp),_=>source.OrderBy(x=>x.Name,cmp)};
        return ordered.ThenBy(x=>x.Version,cmp).ThenBy(x=>x.Identity,StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
