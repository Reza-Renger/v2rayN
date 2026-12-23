namespace ServiceLib.Tests.Handler;

public class FailoverPolicyTests
{
    private static readonly DateTimeOffset _start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _cooldown = TimeSpan.FromSeconds(60);

    [Test]
    public async Task SwitchesOnlyAfterConsecutiveFailures()
    {
        var policy = new FailoverPolicy();

        await policy.Report(false, _start, 2, _cooldown).Should().BeFalse();
        await policy.Report(true, _start, 2, _cooldown).Should().BeFalse();
        await policy.Report(false, _start, 2, _cooldown).Should().BeFalse();
        await policy.Report(false, _start, 2, _cooldown).Should().BeTrue();
    }

    [Test]
    public async Task WaitsForTheCooldownBeforeTryingAgain()
    {
        var policy = new FailoverPolicy();

        await policy.Report(false, _start, 1, _cooldown).Should().BeTrue();
        await policy.Report(false, _start.AddSeconds(59), 1, _cooldown).Should().BeFalse();
        await policy.Report(false, _start.AddSeconds(60), 1, _cooldown).Should().BeTrue();
    }

    [Test]
    public async Task PicksTheFastestWorkingServerOtherThanTheCurrentOne()
    {
        var delays = new Dictionary<string, int> { ["current"] = 10, ["dead"] = -1, ["slow"] = 400, ["fast"] = 90 };

        await FailoverPolicy.PickBest(delays, "current").Should().BeEqualTo("fast");
    }

    [Test]
    public async Task PicksNothingWhenEveryServerFailed()
    {
        var delays = new Dictionary<string, int> { ["a"] = -1, ["b"] = 0 };

        await FailoverPolicy.PickBest(delays, null).Should().BeNull();
    }
}
