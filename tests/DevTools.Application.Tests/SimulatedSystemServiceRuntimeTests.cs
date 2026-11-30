using DevTools.Application.Services;

namespace DevTools.Application.Tests;

public sealed class SimulatedSystemServiceRuntimeTests
{
    private readonly SimulatedSystemServiceRuntime _runtime = new();

    [Fact]
    public async Task SlowStop_TakesTheNamedTime_AndEndsStopped()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = await _runtime.ExecuteAsync("app-pool", "slow-stop-1", "stop", CancellationToken.None, Timeout.InfiniteTimeSpan);

        Assert.Equal("Stopped", result.Status);
        Assert.InRange(watch.Elapsed.TotalSeconds, 0.9, 5);
    }

    [Fact]
    public async Task CancelledStop_KeepsStopping_AndAStartWaitsForItThenStarts()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _runtime.ExecuteAsync("app-pool", "slow-stop-1", "stop", cancel.Token, Timeout.InfiniteTimeSpan));

        Assert.Equal("Stopping", (await _runtime.GetStatusAsync("app-pool", "slow-stop-1", CancellationToken.None)).Status);
        var started = await _runtime.ExecuteAsync("app-pool", "slow-stop-1", "start", CancellationToken.None);
        Assert.Equal("Running", started.Status);
    }

    [Fact]
    public async Task DefaultTimeLimit_StillApplies_WhenNoTimeoutIsGiven()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _runtime.ExecuteAsync("windows-service", "slow-stop-1", "stop", CancellationToken.None, TimeSpan.FromMilliseconds(100)));

        Assert.Contains("did not reach Stopped", error.Message);
    }

    [Theory]
    [InlineData("fail-stop", "stop")]
    [InlineData("fail-start", "start")]
    public async Task FailNames_Refuse(string name, string action)
    {
        if (action == "start") await _runtime.ExecuteAsync("app-pool", name, "stop", CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _runtime.ExecuteAsync("app-pool", name, action, CancellationToken.None));
    }

    [Fact]
    public async Task Missing_IsUnavailable()
    {
        Assert.Equal("Unavailable", (await _runtime.GetStatusAsync("app-pool", "missing-pool", CancellationToken.None)).Status);
    }
}
