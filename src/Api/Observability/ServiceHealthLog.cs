using Microsoft.Extensions.Logging;

namespace Api.Observability;

/// <summary>
/// A tiny, rate-limited "is the service degraded?" signal, and the <em>only</em>
/// request-driven log the API emits on the hot path.
///
/// <para>Normal request outcomes are deliberately NOT logged. Cloud Run already exposes
/// request count, per-status-code counts and latency as metrics, so a per-request log
/// line adds ingestion cost for no operational gain - and under a bot flood that cost is
/// unbounded (an attacker spraying cache-busting or invalid usernames would otherwise
/// mint one log line each, the SEC-003 log-amplification vector). Health/rate/latency are
/// answered by metrics; this class answers only "are we currently failing?".</para>
///
/// <para>It logs a single Warning the moment the API starts returning 503s for uncached
/// lookups, then at most once per <see cref="Throttle"/> while that continues, each with a
/// count of how many 503s occurred since the last notice. When the 503s stop, the Warnings
/// simply stop (recovery is visible there and in Cloud Run metrics). A sustained flood
/// therefore costs a handful of log lines per hour, not one per request.</para>
///
/// <para>No per-user field is ever recorded here, so the subject login is structurally
/// absent from these logs (SEC-010).</para>
/// </summary>
public sealed class ServiceHealthLog
{
    /// <summary>The most often a degraded notice is written while 503s keep occurring.</summary>
    private static readonly TimeSpan Throttle = TimeSpan.FromMinutes(5);

    private readonly TimeProvider _clock;
    private readonly ILogger<ServiceHealthLog> _logger;
    private readonly Lock _gate = new();

    private DateTimeOffset? _lastNotice;
    private long _sinceLastNotice;

    public ServiceHealthLog(TimeProvider clock, ILogger<ServiceHealthLog> logger)
    {
        _clock = clock;
        _logger = logger;
    }

    /// <summary>
    /// Record that a request degraded to 503 (outbound-GitHub budget exhausted, or GitHub
    /// unavailable). Emits a Warning on the first such event and at most once per throttle
    /// window thereafter; otherwise it only bumps a counter and returns.
    /// </summary>
    public void RecordDegraded()
    {
        long count;
        lock (_gate)
        {
            _sinceLastNotice++;
            var now = _clock.GetUtcNow();
            if (_lastNotice is { } last && now - last < Throttle)
            {
                return; // inside the throttle window - stay quiet, just keep counting
            }

            count = _sinceLastNotice;
            _sinceLastNotice = 0;
            _lastNotice = now;
        }

        _logger.LogWarning(
            "Serving 503 for uncached lookups ({Count} since the last notice). Likely cause: the "
            + "outbound-GitHub budget is exhausted (high load or abuse) or GitHub is unavailable. "
            + "Check the Cloud Run request metrics and GitHub status.",
            count);
    }
}
