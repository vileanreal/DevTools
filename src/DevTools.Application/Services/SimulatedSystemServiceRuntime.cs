using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using DevTools.Shared.Models;

namespace DevTools.Application.Services;

/// <summary>
/// A stand-in for Windows services and IIS app pools, for trying deployments on macOS/Linux during development.
/// It is registered only in Development, on a non-Windows machine, when <c>Development:SimulateServices</c> is true —
/// never on a server. State lives in memory and every target starts as Running.
///
/// The target name controls how it behaves:
/// <list type="bullet">
/// <item><c>slow-stop-90</c> takes 90 seconds to stop; <c>slow-start-60</c> takes 60 seconds to start;
/// <c>slow-30</c> takes 30 seconds for both. Anything else takes 2 seconds.</item>
/// <item><c>fail-stop</c> / <c>fail-start</c> refuse to stop / start; <c>missing</c> doesn't exist.</item>
/// </list>
/// Like the real thing, a stop or start keeps going after the caller stops waiting (cancel only ends the wait).
/// </summary>
public sealed partial class SimulatedSystemServiceRuntime : ISystemServiceRuntime
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DefaultDuration = TimeSpan.FromSeconds(2);
    private readonly ConcurrentDictionary<string, string> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Task> _transitions = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.OrdinalIgnoreCase);

    public Task<ServiceRuntimeStatus> GetStatusAsync(string kind, string targetName, CancellationToken cancellationToken)
    {
        if (Contains(targetName, "missing")) return Task.FromResult(Status("Unavailable", $"Simulated: {targetName} does not exist."));
        return Task.FromResult(Status(State(kind, targetName), "Simulated"));
    }

    public async Task<ServiceRuntimeStatus> ExecuteAsync(string kind, string targetName, string action, CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        if (Contains(targetName, "missing")) throw new InvalidOperationException($"Simulated: {targetName} does not exist.");
        var gate = _locks.GetOrAdd(Key(kind, targetName), _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            var limit = timeout ?? DefaultTimeout;
            var started = DateTime.UtcNow;
            if (action is "stop" or "restart") await ChangeAsync(kind, targetName, stop: true, started, limit, cancellationToken);
            if (action is "start" or "restart") await ChangeAsync(kind, targetName, stop: false, started, limit, cancellationToken);
            if (action is not ("start" or "stop" or "restart")) throw new InvalidOperationException("Unsupported service action.");
            return Status(State(kind, targetName), $"Simulated {action} completed.");
        }
        finally { gate.Release(); }
    }

    private async Task ChangeAsync(string kind, string name, bool stop, DateTime started, TimeSpan limit, CancellationToken cancellationToken)
    {
        var key = Key(kind, name);
        var target = stop ? "Stopped" : "Running";
        var moving = stop ? "Stopping" : "Starting";
        if (Contains(name, stop ? "fail-stop" : "fail-start"))
            throw new InvalidOperationException($"Simulated: {name} refused to {(stop ? "stop" : "start")}.");

        // Finish a transition the other way first (for example a stop that was still running when its wait was cancelled).
        var state = State(kind, name);
        if (state is "Stopping" or "Starting" && state != moving && _transitions.TryGetValue(key, out var other))
            await WaitAsync(other, name, state == "Stopping" ? "Stopped" : "Running", started, limit, cancellationToken);
        if (State(kind, name) == target) return;

        if (State(kind, name) != moving)
        {
            _states[key] = moving;
            var duration = Duration(name, stop);
            _transitions[key] = Task.Run(async () =>
            {
                await Task.Delay(duration, CancellationToken.None);
                _states[key] = target;
            }, CancellationToken.None);
        }
        await WaitAsync(_transitions[key], name, target, started, limit, cancellationToken);
    }

    private static async Task WaitAsync(Task transition, string name, string target, DateTime started, TimeSpan limit, CancellationToken cancellationToken)
    {
        if (limit == Timeout.InfiniteTimeSpan)
        {
            await transition.WaitAsync(cancellationToken);
            return;
        }
        var remaining = limit - (DateTime.UtcNow - started);
        try { await transition.WaitAsync(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero, cancellationToken); }
        catch (TimeoutException) { throw new InvalidOperationException($"Simulated: {name} did not reach {target} within {limit.TotalSeconds:0} seconds."); }
    }

    private static TimeSpan Duration(string name, bool stop)
    {
        var specific = (stop ? SlowStop() : SlowStart()).Match(name);
        if (specific.Success) return TimeSpan.FromSeconds(int.Parse(specific.Groups[1].Value));
        var both = SlowBoth().Match(name);
        return both.Success ? TimeSpan.FromSeconds(int.Parse(both.Groups[1].Value)) : DefaultDuration;
    }

    private string State(string kind, string name) => _states.GetOrAdd(Key(kind, name), "Running");
    private static string Key(string kind, string name) => $"{kind}:{name}";
    private static bool Contains(string name, string value) => name.Contains(value, StringComparison.OrdinalIgnoreCase);
    private static ServiceRuntimeStatus Status(string status, string? detail) => new(status, detail, DateTimeOffset.UtcNow);

    [GeneratedRegex(@"slow-stop-(\d{1,5})", RegexOptions.IgnoreCase)] private static partial Regex SlowStop();
    [GeneratedRegex(@"slow-start-(\d{1,5})", RegexOptions.IgnoreCase)] private static partial Regex SlowStart();
    [GeneratedRegex(@"slow-(\d{1,5})", RegexOptions.IgnoreCase)] private static partial Regex SlowBoth();
}
