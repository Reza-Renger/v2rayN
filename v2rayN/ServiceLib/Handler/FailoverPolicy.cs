namespace ServiceLib.Handler;

/// <summary>
/// Decides when a dead connection justifies switching servers. A single failed probe is never
/// enough, and attempts are spaced out so a general outage does not cause constant switching.
/// </summary>
public sealed class FailoverPolicy
{
    private int _failures;
    private DateTimeOffset? _lastAttempt;

    public void Reset()
    {
        _failures = 0;
    }

    /// <returns>true when a switch should be attempted now</returns>
    public bool Report(bool healthy, DateTimeOffset now, int failureThreshold, TimeSpan cooldown)
    {
        if (healthy)
        {
            _failures = 0;
            return false;
        }

        _failures++;
        if (_failures < Math.Max(1, failureThreshold))
        {
            return false;
        }
        if (_lastAttempt is { } last && now - last < cooldown)
        {
            return false;
        }

        _lastAttempt = now;
        _failures = 0;
        return true;
    }

    public static string? PickBest(IEnumerable<KeyValuePair<string, int>> delays, string? currentId)
    {
        string? bestId = null;
        var bestDelay = int.MaxValue;
        foreach (var (id, delay) in delays)
        {
            if (delay > 0 && delay < bestDelay && id != currentId)
            {
                bestId = id;
                bestDelay = delay;
            }
        }
        return bestId;
    }
}
