namespace GerenciadorAplicativos;
internal enum UpdateStage
{
    Preparing, Downloading, VerifyingIntegrity, ValidatingSignature, ValidatingIdentity, Revalidating,
    Installing, Confirming, Confirmed, Failed, Pending, Blocked, Cancelled, AuthorizationDeclined
}

// Download em azul mede bytes; somente versão confirmada recebe resultado verde e 100%.
internal sealed record UpdateProgress(UpdateStage Stage, long Bytes = 0, long? Total = null, bool DownloadCompleted = false)
{
    internal int? Percent => Stage == UpdateStage.Confirmed ? 100 :
        Stage == UpdateStage.Downloading && Total is > 0 && Bytes >= 0
            ? (int)Math.Min(100, (decimal)Bytes * 100 / Total.Value) : null;
}

