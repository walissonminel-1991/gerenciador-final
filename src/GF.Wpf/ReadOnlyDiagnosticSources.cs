using System.Globalization;using System.Runtime.InteropServices;namespace GerenciadorAplicativos;
internal static class DetailedHardware
{
    internal static List<Dictionary<string, string>>? ReadLocalWmi(string query, params string[] columns)
    {
        if (!OperatingSystem.IsWindows()) return null;
        var result = new List<Dictionary<string, string>>();
        Type? type = Type.GetTypeFromProgID("WbemScripting.SWbemLocator");
        if (type is null) return null;
        object? locator = null, services = null, rows = null;
        try
        {
            locator = Activator.CreateInstance(type);
            dynamic connection = locator!;
            services = connection.ConnectServer(".", @"root\cimv2");
            dynamic scope = services;
            rows = scope.ExecQuery(query);
            if (rows is null) return null;
            foreach (object item in (System.Collections.IEnumerable)rows)
            {
                try
                {
                    dynamic entry = item;
                    var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string col in columns)
                    {
                        try
                        {
                            object? val = entry.Properties_.Item(col).Value;
                            dict[col] = val is null ? "" : Convert.ToString(val, CultureInfo.CurrentCulture) ?? "";
                        }
                        catch { dict[col] = ""; }
                    }
                    result.Add(dict);
                    if (result.Count >= 16) break;
                }
                finally { if (Marshal.IsComObject(item)) Marshal.FinalReleaseComObject(item); }
            }
        }
        finally
        {
            if (rows is not null && Marshal.IsComObject(rows)) Marshal.FinalReleaseComObject(rows);
            if (services is not null && Marshal.IsComObject(services)) Marshal.FinalReleaseComObject(services);
            if (locator is not null && Marshal.IsComObject(locator)) Marshal.FinalReleaseComObject(locator);
        }
        return result;
    }

    }
