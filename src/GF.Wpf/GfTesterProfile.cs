namespace GerenciadorAplicativos;

// A build-time profile of the same GF: no runtime switch or saved preference
// can grant a tester build the restricted features. The full profile is default.
internal static class GfTesterProfile
{
    internal static bool Enabled
    {
        get
        {
#if GF_TESTER
            return true;
#else
            return false;
#endif
        }
    }
    internal static string Name=>Enabled?"testadores":"completo";
    internal const string RestrictedMessage="Disponível somente na edição completa do GF.";
    internal static bool MonitorAllowed=>!Enabled;
    internal static bool NetworkDiagnosticsAllowed=>!Enabled;
    internal static bool DriverInterventionsAllowed=>!Enabled;
    internal static bool AutomaticMemoryAllowed=>!Enabled;
    internal static bool AdvancedRepairAllowed=>!Enabled;
    internal static bool AdvancedCleanupAllowed=>!Enabled;
    internal static int Theme(int requested)=>Enabled?0:requested;
    internal static bool ThemeChangesAllowed=>!Enabled;
    internal static bool PageAllowed(int page)=>page is >=0 and <=7;
    internal static bool AllowsCommand(string id)
    {
        if(!Enabled)return true;
        // Stable command identities, shared by authored and dynamic controls.
        // Read-only inventory, local diagnostics and ordinary confirmation
        // contracts remain usable; no independent monitor or network testing.
        if(id.StartsWith("V269Monitor",StringComparison.Ordinal)||
           id.StartsWith("GFMonitor",StringComparison.Ordinal)||
           id.StartsWith("GFDriver",StringComparison.Ordinal)||
           id.StartsWith("GFNetwork",StringComparison.Ordinal)||
           id.StartsWith("V269Network",StringComparison.Ordinal)||
           id.StartsWith("GFConnectionQuality",StringComparison.Ordinal))return false;
        return id is not ("V269RepairCommand1" or "V269RepairCommand2" or
            "V269RepairCommand3" or "V269RepairCommand9" or "V269RepairCommand10" or
            "V269RepairCommand11" or "V269CleanupCommand4" or "GFRamAuto");
    }
}
