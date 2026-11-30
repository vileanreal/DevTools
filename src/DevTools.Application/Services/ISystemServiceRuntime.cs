using DevTools.Shared.Models;

namespace DevTools.Application.Services;

public interface ISystemServiceRuntime
{
    Task<ServiceRuntimeStatus> GetStatusAsync(string kind, string targetName, CancellationToken cancellationToken);
    /// <summary>
    /// Starts, stops or restarts a service or app pool and waits until it reaches the new state.
    /// <paramref name="timeout"/>: null uses the default (30 seconds); <see cref="Timeout.InfiniteTimeSpan"/> waits until it
    /// gets there or <paramref name="cancellationToken"/> is cancelled (deployments, which have a Cancel button).
    /// </summary>
    Task<ServiceRuntimeStatus> ExecuteAsync(string kind, string targetName, string action, CancellationToken cancellationToken, TimeSpan? timeout = null);
}
