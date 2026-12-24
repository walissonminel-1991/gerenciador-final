using System.Diagnostics;using System.Buffers;using System.Net.Http;namespace GerenciadorAplicativos;
internal static class UpdateDownloadTransfer
{
    // Usado pelos dois motores e por respostas HTTP sintéticas; não autoriza URLs nem instaladores.
    internal static async Task CopyAsync(HttpResponseMessage response, Stream output, long minimum, long maximum,
        CancellationToken token, Action<UpdateProgress>? report = null)
    {
        response.EnsureSuccessStatusCode();
        long? expected = response.Content.Headers.ContentLength;
        if (expected is long length && (length < minimum || length > maximum))
            throw new InvalidDataException("Tamanho do instalador fora do limite autorizado.");
        report?.Invoke(new(UpdateStage.Downloading, 0, expected));
        await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        const int bufferSize = 128 * 1024;
        byte[] buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
        try
        {
        long bytes = 0, lastReport = 0;
        var clock = Stopwatch.StartNew();
        int count;
        while ((count = await input.ReadAsync(buffer.AsMemory(0, bufferSize), token).ConfigureAwait(false)) > 0)
        {
            bytes += count;
            if (bytes > maximum || expected is long size && bytes > size)
                throw new InvalidDataException("Download excede o tamanho autorizado.");
            await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
            if (clock.ElapsedMilliseconds - lastReport >= 120)
            {
                lastReport = clock.ElapsedMilliseconds;
                report?.Invoke(new(UpdateStage.Downloading, bytes, expected));
            }
        }
        token.ThrowIfCancellationRequested();
        if (bytes < minimum || expected is long total && total != bytes)
            throw new InvalidDataException("Download incompleto.");
        report?.Invoke(new(UpdateStage.Downloading, bytes, expected, DownloadCompleted: true));
        }
        finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
    }
}
