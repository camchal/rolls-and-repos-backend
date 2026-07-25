using Infrastructure.GitHub;
using Microsoft.Extensions.Options;

namespace Infrastructure.Tests;

/// <summary>
/// BE-14 / SEC-T-4 - the global outbound-GitHub-budget guard (ADR-0007, SEC-003).
/// It caps the scarce shared token quota directly, so the ceiling holds no matter
/// who calls (there is no per-IP dimension - IP rotation cannot beat it). Modelled
/// as a token bucket: a full bucket is spent burst-first, then <em>refills
/// continuously</em> at the sustained rate (so a drain recovers within seconds, not
/// at the end of a fixed window), and it is atomic - under contention exactly the
/// available tokens are handed out and the rest are refused (no oversell).
/// </summary>
public sealed class GitHubBudgetTests
{
    // A bucket whose capacity equals the sustained ceiling: with a static clock (no
    // refill) it behaves like "N then refuse", which the ceiling tests below rely on.
    private static GitHubBudget Budget(int limit, TimeProvider clock, TimeSpan? window = null) =>
        new(clock, Options.Create(new GitHubBudgetOptions
        {
            Limit = limit,
            BurstCapacity = limit,
            Window = window ?? TimeSpan.FromHours(1),
        }));

    [Fact]
    [Trait("task", "BE-14")]
    public void Allows_up_to_the_burst_then_refuses()
    {
        // Static clock => no refill, so the bucket is exactly its capacity.
        var budget = Budget(3, new TestTimeProvider(DateTimeOffset.UnixEpoch));

        Assert.True(budget.TryAcquire());
        Assert.True(budget.TryAcquire());
        Assert.True(budget.TryAcquire());
        Assert.False(budget.TryAcquire()); // 4th over the ceiling
        Assert.False(budget.TryAcquire()); // stays refused until tokens refill
    }

    [Fact]
    [Trait("task", "BE-14")]
    public void Refills_continuously_at_the_sustained_rate()
    {
        // 3,600 per hour == 1 token/second; a small bucket so drain/refill is easy to see.
        var clock = new TestTimeProvider(DateTimeOffset.UnixEpoch);
        var budget = new GitHubBudget(clock, Options.Create(new GitHubBudgetOptions
        {
            Limit = 3600,
            Window = TimeSpan.FromHours(1),
            BurstCapacity = 5,
        }));

        for (var i = 0; i < 5; i++)
        {
            Assert.True(budget.TryAcquire()); // spend the whole burst
        }

        Assert.False(budget.TryAcquire()); // empty

        clock.Advance(TimeSpan.FromSeconds(1)); // one token back - NOT a whole window
        Assert.True(budget.TryAcquire());
        Assert.False(budget.TryAcquire());

        clock.Advance(TimeSpan.FromSeconds(3)); // three more
        Assert.True(budget.TryAcquire());
        Assert.True(budget.TryAcquire());
        Assert.True(budget.TryAcquire());
        Assert.False(budget.TryAcquire());
    }

    [Fact]
    [Trait("task", "BE-14")]
    public void Refill_is_capped_at_the_bucket_size()
    {
        var clock = new TestTimeProvider(DateTimeOffset.UnixEpoch);
        var budget = Budget(2, clock, TimeSpan.FromMinutes(60));

        Assert.True(budget.TryAcquire());
        Assert.True(budget.TryAcquire());
        Assert.False(budget.TryAcquire()); // spent

        clock.Advance(TimeSpan.FromMinutes(61)); // long idle refills, but only up to capacity

        Assert.True(budget.TryAcquire());
        Assert.True(budget.TryAcquire());
        Assert.False(budget.TryAcquire()); // capacity was 2, not "everything that accrued"
    }

    [Fact]
    [Trait("task", "SEC-T-4")]
    public async Task Is_atomic_under_concurrency_with_no_oversell()
    {
        const int capacity = 100;
        const int contenders = 1000;
        // Static clock => no refill mid-run, so the bucket is exactly its capacity.
        var budget = Budget(capacity, new TestTimeProvider(DateTimeOffset.UnixEpoch));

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

        // Exactly the bucket is granted - never more (no oversell), never fewer.
        Assert.Equal(capacity, granted);
    }
}
