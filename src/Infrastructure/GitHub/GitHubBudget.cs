using Microsoft.Extensions.Options;

namespace Infrastructure.GitHub;

/// <summary>
/// BE-14 - the global outbound-GitHub-budget guard (ADR-0007, SEC-003). A single
/// process-wide fixed-window counter over <em>outbound</em> GitHub calls: the scarce
/// resource (shared token quota) is capped directly, so per-IP rotation cannot push
/// past the ceiling. <see cref="TryAcquire"/> is atomic - under contention exactly
/// <c>Limit</c> callers win per window and the rest are refused (no oversell,
/// SEC-T-4). Time comes from an injected <see cref="TimeProvider"/> so the window is
/// deterministic under test.
/// </summary>
public sealed class GitHubBudget
{
    private readonly TimeProvider _clock;
    private readonly int _limit;
    private readonly TimeSpan _window;
    private readonly Lock _gate = new();

    private DateTimeOffset _windowStart;
    private int _used;

    public GitHubBudget(TimeProvider clock, IOptions<GitHubBudgetOptions> options)
    {
        _clock = clock;
        _limit = options.Value.Limit;
        _window = options.Value.Window;
        _windowStart = clock.GetUtcNow();
    }

    /// <summary>Reserve one outbound call; <c>false</c> when the window's budget is spent.</summary>
    public bool TryAcquire()
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            if (now - _windowStart >= _window)
            {
                _windowStart = now;
                _used = 0;
            }

            if (_used >= _limit)
            {
                return false;
            }

            _used++;
            return true;
        }
    }
}
