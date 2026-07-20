using Infrastructure.GitHub;
using Microsoft.Extensions.Options;

namespace Infrastructure.Tests;

/// <summary>
/// BE-14 / SEC-T-4 - the global outbound-GitHub-budget guard (ADR-0007, SEC-003).
/// It caps the scarce shared token quota directly, so the ceiling holds no matter
/// who calls (there is no per-IP dimension - IP rotation cannot beat it), the count
/// rolls over each window, and it is atomic: under contention exactly <c>Limit</c>
/// callers win and the rest are refused (no oversell).
/// </summary>
public sealed class GitHubBudgetTests
{
    private static GitHubBudget Budget(int limit, TimeProvider clock, TimeSpan? window = null) =>
        new(clock, Options.Create(new GitHubBudgetOptions
        {
            Limit = limit,
            Window = window ?? TimeSpan.FromHours(1),
        }));

    [Fact]
    [Trait("task", "BE-14")]
    public void Allows_up_to_the_limit_then_refuses()
    {
        var budget = Budget(3, new TestTimeProvider(DateTimeOffset.UnixEpoch));

        Assert.True(budget.TryAcquire());
        Assert.True(budget.TryAcquire());
        Assert.True(budget.TryAcquire());
        Assert.False(budget.TryAcquire()); // 4th over the ceiling
        Assert.False(budget.TryAcquire()); // stays refused within the window
    }

    [Fact]
    [Trait("task", "BE-14")]
    public void The_budget_rolls_over_after_the_window()
    {
        var clock = new TestTimeProvider(DateTimeOffset.UnixEpoch);
        var budget = Budget(2, clock, TimeSpan.FromMinutes(60));

        Assert.True(budget.TryAcquire());
        Assert.True(budget.TryAcquire());
        Assert.False(budget.TryAcquire()); // spent

        clock.Advance(TimeSpan.FromMinutes(61)); // new window

        Assert.True(budget.TryAcquire());
    }

    [Fact]
    [Trait("task", "SEC-T-4")]
    public async Task Is_atomic_under_concurrency_with_no_oversell()
    {
        const int limit = 100;
        const int contenders = 1000;
        var budget = Budget(limit, new TestTimeProvider(DateTimeOffset.UnixEpoch));

        var granted = 0;
        await Parallel.ForEachAsync(
            Enumerable.Range(0, contenders),
            (_, _) =>
            {
                if (budget.TryAcquire())
                {
                    Interlocked.Increment(ref granted);
                }

                return ValueTask.CompletedTask;
            });

        // Exactly the ceiling is granted - never more (no oversell), never fewer.
        Assert.Equal(limit, granted);
    }
}
