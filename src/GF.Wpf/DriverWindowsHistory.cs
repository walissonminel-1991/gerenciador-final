using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GerenciadorAplicativos;

internal enum DriverInstallOutcome { Succeeded, Failed, Unknown }
internal sealed record DriverWindowsEvent(string DeviceId, string InfName, DateTime Started,
    DriverInstallOutcome Outcome);
internal sealed record DriverWindowsHistoryResult(IReadOnlyList<DriverWindowsEvent> Events,
    bool Partial, bool Unavailable, bool TailOnly, int RejectedSections)
{
    internal string Summary => Unavailable ? "Histórico Windows indisponível; preservar."
        : $"Histórico Windows: {Events.Count} vínculos explícitos" +
            (Partial ? " (leitura parcial)." : ".") +
            " Registro de instalação não comprova uso atual nem autoriza exclusão.";
}

// Somente leitura de setupapi.dev.log. Não procura nomes semelhantes, não
// reconstrói versões e não persiste IDs, nomes ou linhas do log em diagnóstico.
internal static class DriverWindowsHistory
{
    private static readonly TimeSpan RegexLimit = TimeSpan.FromMilliseconds(100);
    private static Regex Rule(string pattern) =>
        new(pattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, RegexLimit);

    private static readonly Regex HeaderRule = Rule(@"^>>>\s+\[Device Install(?:\s+\([^\r\n)]{1,120}\))?\s+-\s+([^\[\]\r\n]+)\]$");
    private static readonly Regex InstallRule = Rule(@"^>>>\s+\[Device Install\b");
    private static readonly Regex StartRule = Rule(@"^>>>\s+(?:Section start\s+)?(\d{4}/\d{2}/\d{2} \d{2}:\d{2}:\d{2}\.\d{3})(?:: Section start)?$");
    private static readonly Regex InfRule = Rule(@"^(?:inf:\s+Published Inf Path:\s+|(?:dvi|ndv):\s+InfPath\s*=\s*|ndv:\s+Driver INF Path:\s*)(.+)$");
    private static readonly Regex EndRule = Rule(@"^<<<\s+(?:Section end\s+(\d{4}/\d{2}/\d{2} \d{2}:\d{2}:\d{2}\.\d{3})|\[(\d{4}/\d{2}/\d{2} \d{2}:\d{2}:\d{2}\.\d{3}): Section end\])$");
    private static readonly Regex ExitRule = Rule(@"^<<<\s+\[Exit(?: status:\s*(SUCCESS|FAILURE(?:\(0x[0-9a-f]{8}\))?)| Status\((0x[0-9a-f]{8})\))?\]$");

    internal static DriverWindowsHistoryResult Parse(string text, string windows,
        CancellationToken token = default, bool tailOnly = false, int maximumEvents = 2000)
        => ParseContent(text.AsSpan(), windows, token, tailOnly, maximumEvents);

    private static DriverWindowsHistoryResult ParseContent(ReadOnlySpan<char> text, string windows,
        CancellationToken token, bool tailOnly, int maximumEvents = 2000)
    {
        if (text.Length > 4_194_304 || maximumEvents is < 1 or > 4000)
            return new([], true, false, tailOnly, 1);
        var parser = new HistoryParser(windows, tailOnly, maximumEvents, token);
        // StringReader.ReadLine allocates a string for every line, including
        // millions of irrelevant characters. Walk the same CR/LF/CRLF
        // boundaries over the existing decoded buffer without copies.
        while (!text.IsEmpty)
        {
            int endOfLine = text.IndexOfAny('\r', '\n');
            ReadOnlySpan<char> raw = endOfLine < 0 ? text : text[..endOfLine];
            if (endOfLine < 0) text = default;
            else
            {
                int next = endOfLine + 1;
                if (text[endOfLine] == '\r' && next < text.Length && text[next] == '\n') next++;
                text = text[next..];
            }
            if (!parser.Consume(raw)) break;
        }
        return parser.Finish();
    }

    private sealed class HistoryParser
    {
        private readonly List<DriverWindowsEvent> found = new();
        private string? device;
        private DateTime? started;
        private readonly HashSet<string> infs = new(StringComparer.OrdinalIgnoreCase);
        private bool ended, invalid, partial;
        private int rejected;
        private readonly string expectedPrefix;
        private readonly bool tailOnly;
        private readonly int maximumEvents;
        private readonly CancellationToken token;
        internal HistoryParser(string windows, bool tailOnly, int maximumEvents, CancellationToken token)
        {
            expectedPrefix = windows.TrimEnd('\\', '/') + "\\INF\\";
            this.tailOnly = partial = tailOnly;
            this.maximumEvents = maximumEvents;
            this.token = token;
        }
        private void Reset() { device = null; started = null; infs.Clear(); ended = false; invalid = false; }
        internal bool Consume(ReadOnlySpan<char> raw)
        {
            token.ThrowIfCancellationRequested();
            if (raw.Length > 8192) { partial = true; invalid = true; return true; }
            ReadOnlySpan<char> line = raw.Trim();
            if (line.StartsWith(">>>", StringComparison.Ordinal) && line.Contains('['))
            {
                if (device is not null) { rejected++; partial = true; }
                Reset();
                var header = HeaderRule.Match(line.ToString());
                if (header.Success)
                {
                    string id = header.Groups[1].Value;
                    if (id.Length is > 0 and <= 4000 && id == id.Trim() &&
                        id.Count(c => c == '\\') >= 2 && !id.Any(char.IsControl)) device = id;
                    else { rejected++; partial = true; }
                }
                else if (InstallRule.IsMatch(line))
                {
                    // Formato de instalação não compreendido não equivale a
                    // nenhuma instalação encontrada numa leitura completa.
                    rejected++; partial = true;
                }
                return true;
            }
            if (device is null) return true;
            if (line.StartsWith(">>>", StringComparison.Ordinal) && line.Contains("Section start", StringComparison.OrdinalIgnoreCase))
            {
                var stamp = StartRule.Match(line.ToString());
                if (started.HasValue || !stamp.Success || !DateTime.TryParseExact(stamp.Groups[1].Value,
                    "yyyy/MM/dd HH:mm:ss.fff", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)) invalid = true;
                else started = DateTime.SpecifyKind(at, DateTimeKind.Unspecified); // Local do log, sem inventar fuso.
            }
            // Apenas campos explícitos de INF publicado/selecionado. Um INF
            // citado num comando, erro ou diretório de origem não é associação.
            if (InfRule.IsMatch(line))
            {
                var inf = InfRule.Match(line.ToString());
                string path = inf.Groups[1].Value.Trim().Trim('\'');
                string name = path.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase)
                    ? path[expectedPrefix.Length..] : path;
                if (DriverPackageLinks.IsValidInf(name)) infs.Add(name);
                else invalid = true;
            }
            if (line.StartsWith("<<<", StringComparison.Ordinal) && line.Contains("Section end", StringComparison.OrdinalIgnoreCase))
            {
                var end = EndRule.Match(line.ToString());
                string stamp = end.Groups[1].Success ? end.Groups[1].Value : end.Groups[2].Value;
                ended = end.Success && DateTime.TryParseExact(stamp, "yyyy/MM/dd HH:mm:ss.fff",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var endAt) && started.HasValue && endAt >= started.Value;
                if (!ended) invalid = true;
            }
            if (!ExitRule.IsMatch(line)) return true;
            var exit = ExitRule.Match(line.ToString());
            if (!invalid && ended && started.HasValue && infs.Count == 1)
            {
                string status = exit.Groups[1].Success ? exit.Groups[1].Value : exit.Groups[2].Value;
                var outcome = status.Equals("SUCCESS", StringComparison.OrdinalIgnoreCase) || status.Equals("0x00000000", StringComparison.OrdinalIgnoreCase)
                    ? DriverInstallOutcome.Succeeded : status.Length > 0 ? DriverInstallOutcome.Failed : DriverInstallOutcome.Unknown;
                found.Add(new(device, infs.Single(), started.Value, outcome));
                if (found.Count >= maximumEvents) { partial = true; Reset(); return false; }
            }
            else { rejected++; partial = true; }
            Reset();
            return true;
        }
        internal DriverWindowsHistoryResult Finish()
        {
            if (device is not null) { rejected++; partial = true; }
            return new(found.Distinct().ToArray(), partial, false, tailOnly, rejected);
        }
    }

    // Validate the entire captured byte snapshot before returning results,
    // including bytes after the event cap and the discarded Unicode tail line.
    // Decode in bounded chunks; never materialize a multi-MiB UTF-16 string.
    // The captured byte snapshot remains authoritative for the strict ACP retry.
    private static DriverWindowsHistoryResult DecodeSnapshot(ReadOnlySpan<byte> input,
        Encoding encoding, string windows, CancellationToken token, bool tail)
    {
        _ = encoding.GetCharCount(input); // Strict validation before any parser side effects.
        var parser = new HistoryParser(windows, tail, 2000, token);
        var decoder = encoding.GetDecoder();
        Span<char> chunk = stackalloc char[4096];
        // The 8193rd character is an overlong-line sentinel. No content from
        // an overlong line is used by Consume.
        var carry = new char[8193];
        int count = 0;
        bool beginning = true, skipTail = tail && encoding is UnicodeEncoding;
        bool skipLf = false, accepting = true, hasNull = false;
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? pendingTimeout = null;
        bool Consume(ReadOnlySpan<char> line)
        {
            try { return parser.Consume(line); }
            catch (RegexMatchTimeoutException ex)
            {
                // Former full-string read rejected NUL before attempting any
                // regex. Keep that precedence even if a timeout comes first.
                pendingTimeout = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex);
                return false;
            }
        }
        do
        {
            token.ThrowIfCancellationRequested();
            decoder.Convert(input, chunk, true, out int bytesUsed, out int charsUsed, out bool completed);
            input = input[bytesUsed..];
            ReadOnlySpan<char> decoded = chunk[..charsUsed];
            if (decoded.Contains('\0')) { hasNull = true; accepting = false; }
            if (beginning)
            {
                decoded = decoded.TrimStart('\uFEFF');
                beginning = decoded.IsEmpty;
            }
            if (skipTail)
            {
                int nl = decoded.IndexOf('\n');
                if (nl >= 0) { decoded = decoded[(nl + 1)..]; skipTail = false; }
                else decoded = default;
            }
            while (accepting && !decoded.IsEmpty)
            {
                if (skipLf)
                {
                    if (decoded[0] == '\n') decoded = decoded[1..];
                    skipLf = false;
                    if (decoded.IsEmpty) break;
                }
                int end = decoded.IndexOfAny('\r', '\n');
                ReadOnlySpan<char> part = end < 0 ? decoded : decoded[..end];
                if (end >= 0 && count == 0)
                    accepting = Consume(part);
                else
                {
                    int copy = Math.Min(carry.Length - count, part.Length);
                    part[..copy].CopyTo(carry.AsSpan(count));
                    count += copy;
                    if (end >= 0)
                    {
                        accepting = Consume(carry.AsSpan(0, count));
                        count = 0;
                    }
                }
                if (end < 0) break;
                skipLf = decoded[end] == '\r';
                decoded = decoded[(end + 1)..];
            }
            if (completed) break;
            if (bytesUsed == 0 && charsUsed == 0) throw new DecoderFallbackException();
        } while (true);
        if (hasNull) return new([], true, true, tail, 1);
        if (accepting && count > 0) Consume(carry.AsSpan(0, count));
        pendingTimeout?.Throw();
        return parser.Finish();
    }

    internal static DriverWindowsHistoryResult Capture(CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) return new([], true, true, false, 0);
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return Read(Path.Combine(windows, "INF", "setupapi.dev.log"), windows, token);
    }

    internal static DriverWindowsHistoryResult Read(string path, string windows, CancellationToken token)
    {
        try
        {
            // Não seguir junções ou links para dados pessoais.
            for (FileSystemInfo? item = new FileInfo(path); item is not null;
                item = item is FileInfo file ? file.Directory : ((DirectoryInfo)item).Parent)
                if ((item.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException();
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            const int limit = 4_194_304;
            long length = stream.Length;
            byte[] prefix = new byte[3];
            int bytes = stream.Read(prefix);
            Encoding encoding = bytes >= 2 && prefix[0] == 0xff && prefix[1] == 0xfe ? new UnicodeEncoding(false, false, true)
                : bytes >= 2 && prefix[0] == 0xfe && prefix[1] == 0xff ? new UnicodeEncoding(true, false, true)
                : new UTF8Encoding(false, true);
            bool tail = length > limit;
            long start = tail ? length - limit : 0;
            if (encoding is UnicodeEncoding && start % 2 != 0) start++;
            stream.Position = start;
            var buffer = new byte[checked((int)(length - start))];
            stream.ReadExactly(buffer);
            token.ThrowIfCancellationRequested();
            // Descartar a linha inicial cortada ANTES de decodificar UTF-8.
            ReadOnlySpan<byte> input = buffer;
            if (tail && encoding is UTF8Encoding)
            {
                int nl = Array.IndexOf(buffer, (byte)'\n');
                if (nl < 0) return new([], true, false, true, 1);
                input = input[(nl + 1)..];
            }
            // SetupAPI logs are plain ANSI text (Microsoft SetupAPI Text Logs).
            // Honor explicitly declared Unicode and keep strict UTF-8 for old
            // fixtures; only a BOM-less failure may use the actual Windows ACP.
            bool utf8Bom = bytes >= 3 && prefix[0] == 0xef && prefix[1] == 0xbb && prefix[2] == 0xbf;
            DriverWindowsHistoryResult result;
            try { result = DecodeSnapshot(input, encoding, windows, token, tail); }
            catch (DecoderFallbackException) when (encoding is UTF8Encoding && !utf8Bom && OperatingSystem.IsWindows())
            {
                // Do not register a process-wide provider or guess a codepage.
                // CodePagesEncodingProvider returns the active Windows ACP for 0.
                var ansi = CodePagesEncodingProvider.Instance.GetEncoding(0);
                if (ansi is null || ansi.CodePage == 65001) throw;
                var strictAnsi = (Encoding)ansi.Clone();
                strictAnsi.DecoderFallback = DecoderFallback.ExceptionFallback;
                strictAnsi.EncoderFallback = EncoderFallback.ExceptionFallback;
                result = DecodeSnapshot(input, strictAnsi, windows, token, tail);
            }
            return result.Unavailable ? result : result with { Partial = result.Partial || stream.Length != length };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            System.Security.SecurityException or ArgumentException or NotSupportedException)
        { return new([], true, true, false, 0); }
    }

    internal static DriverWindowsEvent[] Correlate(DriverInventoryEntry device, DriverWindowsHistoryResult history) =>
        history.Events.Where(e => e.DeviceId.Equals(device.DeviceId.Trim(), StringComparison.OrdinalIgnoreCase) &&
            e.InfName.Equals(device.InfName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.Started).Take(20).ToArray();
}
