using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
namespace GerenciadorAplicativos;

internal static class V269AppOrdering
{
    // A source-declared installation/service date is not a file timestamp.
    // Do not let invalid or future dates sort ahead of real inventory.
    internal static DateOnly? ParseRegistryDate(object? value,DateOnly? today=null) =>
        value is string s && s.Length == 8 &&
        DateOnly.TryParseExact(s, "yyyyMMdd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) && Plausible(date,today) ? date : null;
    internal static bool Plausible(DateOnly date,DateOnly? today=null) =>
        date.Year>=1980&&date<=(today??DateOnly.FromDateTime(DateTime.Today));
    internal static DateOnly? NormalizePackageDate(DateTimeOffset observed,DateOnly? today=null)
    {
        var date=DateOnly.FromDateTime(observed.LocalDateTime);
        return Plausible(date,today)?date:null;
    }

    // Query ONLY the registry row's MSI context (machine or current user).
    // MsiGetProductInfoExW is consultative, unlike Win32_Product.
    internal static DateOnly? ResolveScopedMsiDate(string productCode,string scope,string name,string version,string publisher,
        Func<string,uint,string,(uint Status,string? Value)> query,DateOnly? today=null)
    {
        if(!Guid.TryParseExact(productCode,"B",out var product)||product==Guid.Empty||
           scope is not ("machine" or "user")||string.IsNullOrWhiteSpace(name)||string.IsNullOrWhiteSpace(version))return null;
        string code=product.ToString("B").ToUpperInvariant();
        uint[] contexts=scope=="machine"?[4u]:[1u,2u];
        uint? context=null;
        foreach(uint c in contexts)
        {
            var state=query(code,c,"State");
            if(state.Status==1605)continue; // ERROR_UNKNOWN_PRODUCT in this exact context.
            if(state.Status!=0||state.Value is not ("1" or "5"))return null;
            if(state.Value=="1")continue; // advertised, not installed
            if(context.HasValue)return null; // multiple installed instances: do not select one by name.
            context=c;
        }
        if(context is not uint selected)return null;
        string? Get(string property){var value=query(code,selected,property);return value.Status==0?value.Value:null;}
        bool Match(string? a,string b)=>!string.IsNullOrWhiteSpace(a)&&a.Trim().Equals(b.Trim(),StringComparison.OrdinalIgnoreCase);
        if(!Match(Get("InstalledProductName"),name)||!Match(Get("VersionString"),version)||
           (!string.IsNullOrWhiteSpace(publisher)&&!Match(Get("Publisher"),publisher)))return null;
        return ParseRegistryDate(Get("InstallDate"),today);
    }

    [DllImport("msi.dll",EntryPoint="MsiGetProductInfoExW",ExactSpelling=true,CharSet=CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint MsiGetProductInfoEx(string product,string? userSid,uint context,string property,StringBuilder value,ref uint length);
    internal static DateOnly? ReadScopedMsiDate(string code,string scope,string name,string version,string publisher)
    {
        if(!OperatingSystem.IsWindows())return null;
        try
        {
            return ResolveScopedMsiDate(code,scope,name,version,publisher,(product,context,property)=>{
                var value=new StringBuilder(1024);uint length=1023;
                uint status=MsiGetProductInfoEx(product,null,context,property,value,ref length);
                return (status,status==0?value.ToString():null);
            });
        }
        catch(Exception ex) when(ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or
            UnauthorizedAccessException or System.Security.SecurityException){return null;}
    }
}
