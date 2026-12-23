using System.Net.Security;

namespace ServiceLib.Services;

/// <summary>
/// Finds CDN edge addresses that are reachable from this network. An address only counts when the
/// TLS certificate is valid for the host and the edge answers /cdn-cgi/trace.
/// </summary>
public static partial class CdnScanService
{
    public const int MaxSamples = 2000;
    public const int MaxConcurrency = 64;
    private const int MaxResponseBytes = 8192;

    // https://www.cloudflare.com/ips-v4
    public const string CloudflareRanges = """
        173.245.48.0/20
        103.21.244.0/22
        103.22.200.0/22
        103.31.4.0/22
        141.101.64.0/18
        108.162.192.0/18
        190.93.240.0/20
        188.114.96.0/20
        197.234.240.0/22
        198.41.128.0/17
        162.158.0.0/15
        104.16.0.0/13
        104.24.0.0/14
        172.64.0.0/13
        131.0.72.0/22
        """;

    private readonly record struct IpRange(long Start, long Size);

    [GeneratedRegex(@"^colo=([A-Za-z]{3})\r?$", RegexOptions.Multiline)]
    private static partial Regex ColoRegex();

    public static bool IsValidHost(string? host)
    {
        return host.IsNotEmpty() && Uri.CheckHostName(host) == UriHostNameType.Dns;
    }

    public static List<string> GenerateCandidates(string? ranges, int count, Random random)
    {
        var parsed = ParseRanges(ranges);
        count = Math.Clamp(count, 0, MaxSamples);
        if (parsed.Count == 0 || count == 0)
        {
            return [];
        }

        var picked = new HashSet<long>();
        if (parsed.Sum(t => t.Size) <= count)
        {
            foreach (var range in parsed)
            {
                for (var i = 0L; i < range.Size; i++)
                {
                    picked.Add(range.Start + i);
                }
            }
        }
        else
        {
            // Overlapping ranges can hold fewer distinct addresses than requested, so attempts are capped.
            for (var attempt = 0; attempt < count * 20 && picked.Count < count; attempt++)
            {
                var range = parsed[random.Next(parsed.Count)];
                picked.Add(range.Start + random.NextInt64(range.Size));
            }
        }

        return picked.Select(FormatAddress).ToList();
    }

    public static string? ParseColo(string? response)
    {
        if (response.IsNullOrEmpty())
        {
            return null;
        }
        var statusLine = response.Split('\n', 2)[0];
        if (!statusLine.StartsWith("HTTP/1.", StringComparison.Ordinal) || !statusLine.Contains(" 200"))
        {
            return null;
        }
        var match = ColoRegex().Match(response);
        return match.Success ? match.Groups[1].Value.ToUpperInvariant() : null;
    }

    public static async Task ScanAsync(CdnScanOptions options, Action<CdnScanResult> onFound, Action<int, int> onProgress, CancellationToken ct)
    {
        var candidates = GenerateCandidates(options.Ranges, options.SampleCount, Random.Shared);
        var done = 0;
        onProgress(0, candidates.Count);

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Clamp(options.Concurrency, 1, MaxConcurrency),
            CancellationToken = ct,
        };
        await Parallel.ForEachAsync(candidates, parallelOptions, async (ip, innerCt) =>
        {
            var result = await ProbeAsync(ip, options, innerCt);
            if (result != null)
            {
                onFound(result);
            }
            onProgress(Interlocked.Increment(ref done), candidates.Count);
        });
    }

    private static async Task<CdnScanResult?> ProbeAsync(string ip, CdnScanOptions options, CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(Math.Clamp(options.TimeoutMs, 500, 15000));
        var token = timeoutCts.Token;
        try
        {
            using var tcp = new TcpClient(AddressFamily.InterNetwork);
            var timer = Stopwatch.StartNew();
            await tcp.ConnectAsync(IPAddress.Parse(ip), options.Port, token);
            var tcpMs = (int)timer.ElapsedMilliseconds;

            await using var ssl = new SslStream(tcp.GetStream(), false);
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = options.Host }, token);

            var request = $"GET /cdn-cgi/trace HTTP/1.1\r\nHost: {options.Host}\r\nUser-Agent: Mozilla/5.0\r\nConnection: close\r\n\r\n";
            await ssl.WriteAsync(Encoding.ASCII.GetBytes(request), token);

            var buffer = new byte[MaxResponseBytes];
            var length = 0;
            string? colo = null;
            while (length < buffer.Length && colo is null)
            {
                var read = await ssl.ReadAsync(buffer.AsMemory(length), token);
                if (read == 0)
                {
                    break;
                }
                length += read;
                colo = ParseColo(Encoding.ASCII.GetString(buffer, 0, length));
            }

            return colo is null ? null : new CdnScanResult(ip, tcpMs, (int)timer.ElapsedMilliseconds, colo);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Unreachable, filtered or not a CDN edge: simply not a result.
            return null;
        }
    }

    private static List<IpRange> ParseRanges(string? ranges)
    {
        var result = new List<IpRange>();
        foreach (var entry in (ranges ?? string.Empty).Split([' ', '\t', '\r', '\n', ',', ';'], StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = entry.Split('/');
            var prefix = 32;
            if (parts.Length > 2
                || !IPAddress.TryParse(parts[0], out var address)
                || address.AddressFamily != AddressFamily.InterNetwork
                || (parts.Length == 2 && (!int.TryParse(parts[1], out prefix) || prefix is < 8 or > 32)))
            {
                continue;
            }

            var bytes = address.GetAddressBytes();
            var value = ((long)bytes[0] << 24) | ((long)bytes[1] << 16) | ((long)bytes[2] << 8) | bytes[3];
            var size = 1L << (32 - prefix);
            result.Add(new IpRange(value - (value % size), size));
        }
        return result;
    }

    private static string FormatAddress(long value)
    {
        return $"{(value >> 24) & 255}.{(value >> 16) & 255}.{(value >> 8) & 255}.{value & 255}";
    }
}
