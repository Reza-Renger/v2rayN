namespace ServiceLib.Services;

/// <summary>
/// Measures download and upload throughput of the active connection through the local proxy.
/// </summary>
public static class ActiveSpeedTestService
{
    public const int DownloadBytes = 10_000_000;
    public const int UploadBytes = 5_000_000;
    private const string DownloadUrl = "https://speed.cloudflare.com/__down?bytes=";
    private const string UploadUrl = "https://speed.cloudflare.com/__up";
    private static readonly string _tag = "ActiveSpeedTestService";
    private static readonly TimeSpan _limit = TimeSpan.FromSeconds(20);

    public static double ToMbps(long bytes, TimeSpan elapsed)
    {
        return elapsed.TotalSeconds <= 0 ? 0 : bytes * 8d / 1_000_000d / elapsed.TotalSeconds;
    }

    /// <returns>Mbps, or null when the test failed</returns>
    public static async Task<double?> DownloadAsync(CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(_limit);
        var total = 0L;
        var timer = new Stopwatch();
        try
        {
            using var client = CreateClient();
            using var response = await client.GetAsync(DownloadUrl + DownloadBytes, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
            timer.Start();
            var buffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(buffer, timeoutCts.Token)) > 0)
            {
                total += read;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Slow links hit the time limit; what arrived until then is still a valid measurement.
            Logging.SaveLog(_tag, ex);
        }
        return total > 0 ? ToMbps(total, timer.Elapsed) : null;
    }

    /// <returns>Mbps, or null when the test failed</returns>
    public static async Task<double?> UploadAsync(CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(_limit);
        try
        {
            var data = new byte[UploadBytes];
            Random.Shared.NextBytes(data);
            using var client = CreateClient();
            using var content = new ByteArrayContent(data);
            var timer = Stopwatch.StartNew();
            using var response = await client.PostAsync(UploadUrl, content, timeoutCts.Token);
            response.EnsureSuccessStatusCode();
            return ToMbps(UploadBytes, timer.Elapsed);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            return null;
        }
    }

    private static HttpClient CreateClient()
    {
        return new HttpClient(HttpClientHelper.CreateSocketsHttpHandler(true))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }
}
