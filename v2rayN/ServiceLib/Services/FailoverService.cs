namespace ServiceLib.Services;

/// <summary>
/// Watches the active connection and moves to the fastest working server when it stops responding.
/// </summary>
public class FailoverService(Config config, Func<bool> isActive, Func<string, Task> switchServer)
{
    private const int MaxCandidates = 30;
    private static readonly string _tag = "FailoverService";
    private readonly FailoverPolicy _policy = new();

    public async Task RunAsync(CancellationToken ct = default)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var interval = Math.Clamp(config.FailoverItem?.IntervalSeconds ?? 30, 10, 600);
                await Task.Delay(TimeSpan.FromSeconds(interval), ct);
                await CheckAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                Logging.SaveLog(_tag, ex);
            }
        }
    }

    private async Task CheckAsync(CancellationToken ct)
    {
        var item = config.FailoverItem;
        // Without any network no server can work, so switching would be pointless.
        // Psiphon alone finds another of its servers by itself.
        if (item is not { Enabled: true } || PsiphonHandler.IsAlone(config) || !isActive() || !NetworkInterface.GetIsNetworkAvailable())
        {
            _policy.Reset();
            return;
        }

        var currentId = config.IndexId;
        var healthy = CoreManager.Instance.IsRunning
            && await ConnectionHandler.GetRealPingTime(true, ct) > 0;

        if (currentId != config.IndexId)
        {
            _policy.Reset();
            return;
        }
        if (!_policy.Report(healthy, DateTimeOffset.UtcNow, item.FailureThreshold, TimeSpan.FromSeconds(item.CooldownSeconds)))
        {
            return;
        }

        NoticeManager.Instance.SendMessageAndEnqueue(ResUI.GbFailoverSearching);
        var bestId = await FindBestAsync(currentId, ct);

        // The user may have disconnected or picked a server while the candidates were tested.
        if (!isActive() || currentId != config.IndexId)
        {
            return;
        }
        if (bestId is null)
        {
            NoticeManager.Instance.SendMessageAndEnqueue(ResUI.GbFailoverNone);
            return;
        }

        await switchServer(bestId);
        NoticeManager.Instance.SendMessageAndEnqueue(ResUI.GbFailoverSwitched);
    }

    private async Task<string?> FindBestAsync(string? currentId, CancellationToken ct)
    {
        var knownDelays = new Dictionary<string, int>();
        foreach (var ex in await ProfileExManager.Instance.GetProfileExs())
        {
            knownDelays[ex.IndexId] = ex.Delay;
        }

        // The entry of a two-stage connection cannot be its exit as well.
        var chainEntryId = ProxyChainHandler.IsEnabled(config) ? ProxyChainHandler.GetEntryId(config) : null;
        var needsTcp = PsiphonHandler.IsChained(config);

        // Servers that worked before come first, fastest first; untested ones follow, known failures last.
        var candidates = (await ConfigDbQuery.ProfileItems(config.SubIndexId) ?? [])
            // Notices of a subscription look like servers but have port 1.
            .Where(t => t.IndexId != currentId && t.IndexId != chainEntryId && !t.IsComplex() && t.Port > 1
                && !(needsTcp && PsiphonHandler.NeedsUdp(t)))
            .OrderBy(t => knownDelays.GetValueOrDefault(t.IndexId) switch
            {
                > 0 => 0,
                0 => 1,
                _ => 2
            })
            .ThenBy(t => knownDelays.GetValueOrDefault(t.IndexId))
            .Take(MaxCandidates)
            .ToList();
        if (candidates.Count == 0)
        {
            return null;
        }

        var results = new ConcurrentDictionary<string, int>();
        var tester = new SpeedtestService(config, result =>
        {
            if (result.IndexId.IsNotEmpty() && int.TryParse(result.Delay, out var delay))
            {
                results[result.IndexId] = delay;
            }
            return Task.CompletedTask;
        });
        KillSwitchHandler.OpenDns();
        try
        {
            await tester.RunLoop(ESpeedActionType.Realping, candidates, ct);
        }
        finally
        {
            KillSwitchHandler.CloseDns();
        }

        return FailoverPolicy.PickBest(results, currentId);
    }
}
