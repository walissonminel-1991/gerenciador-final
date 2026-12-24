namespace GerenciadorAplicativos;
internal enum UninstallStage { Preparing, AwaitingConsent, Working, Confirming, Inspecting, AwaitingCleanup, Cleaning, Finished, Partial, Pending, Failed, Cancelled }
internal sealed record UninstallOperationSnapshot(UninstallStage Stage, string Text, string Details)
{
    internal bool Active => Stage < UninstallStage.Finished;
    internal bool PreventRetry => Active || Stage == UninstallStage.Pending;
}

