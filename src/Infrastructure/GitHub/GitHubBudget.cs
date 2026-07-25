using Microsoft.Extensions.Options;

namespace Infrastructure.GitHub;

/// <summary>
/// BE-14 - the global outbound-GitHub-budget guard (ADR-0007, SEC-003). A single
/// process-wide <em>token bucket</em> over <em>outbound</em> GitHub calls: the scarce
/// resource (shared token quota) is capped directly, so per-IP rotation cannot push
/// past the sustained ceiling. Tokens refill continuously at <c>Limit / Window</c> and
/// the bucket holds at most <see cref="GitHubBudgetOptions.BurstCapacity"/> of them.
/// <see cref="TryAcquire"/> is atomic - under contention exactly the available tokens
/// are handed out and the rest are refused (no oversell, SEC-T-4). Time comes from an
/// injected <see cref="TimeProvider"/> so refill is deterministic under test.
///
/// <para>Continuous refill is deliberate (see <see cref="GitHubBudgetOptions"/>): a
/// drained bucket recovers within a second or two, so a single cache-busting burst can
/// no longer black out first-time (uncached) users for the rest of a fixed window.</para>
/// </summary>
public sealed class GitHubBudget
{
    private readonly TimeProvider _clock;
    private readonly double _capacity;
    private readonly double _refillPerSecond;
    private readonly Lock _gate = new();

    private double _tokens;
    private DateTimeOffset _lastRefill;

    public GitHubBudget(TimeProvider clock, IOptions<GitHubBudgetOptions> options)
    {
        _clock = clock;

        var limit = Math.Max(1, options.Value.Limit);
        var windowSeconds = Math.Max(1, options.Value.Window.TotalSeconds);
        _refillPerSecond = limit / windowSeconds;

        // Default the bucket to the sustained ceiling if no explicit burst is configured
        // (a non-positive value); never let it be smaller than a single token.
        var burst = options.Value.BurstCapacity;
        _capacity = Math.Max(1, burst > 0 ? burst : limit);

        // Start full: the first burst after a cold start gets the whole bucket.
        _tokens = _capacity;
        _lastRefill = clock.GetUtcNow();
    }

    /// <summary>Reserve one outbound call; <c>false</c> when the bucket is momentarily empty.</summary>
    public bool TryAcquire()
    {
        lock (_gate)
        {
            Refill();

            if (_tokens < 1.0)
            {
                return false;
            }

            _tokens -= 1.0;
            return true;
        }
    }

    // Add the tokens that have accrued since the last check, capped at the bucket size.
    // Called under _gate.
    private void Refill()
    {
        var now = _clock.GetUtcNow();
        var elapsed = (now - _lastRefill).TotalSeconds;
        if (elapsed <= 0)
        {
            return;
        }

        _tokens = Math.Min(_capacity, _tokens + (elapsed * _refillPerSecond));
        _lastRefill = now;
    }
}
