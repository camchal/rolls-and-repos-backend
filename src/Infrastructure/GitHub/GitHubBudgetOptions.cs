namespace Infrastructure.GitHub;

/// <summary>
/// Bounds for the global outbound-GitHub-budget guard (NFR-008/010, SEC-003,
/// ADR-0007). Modelled as a <em>token bucket</em>: tokens refill continuously at the
/// sustained rate <see cref="Limit"/> per <see cref="Window"/> (the default,
/// 4,500/hour, sits safely under GitHub's 5,000 points/hour primary limit), and the
/// bucket holds at most <see cref="BurstCapacity"/> tokens at once.
///
/// <para>The bucket replaced an earlier fixed-window counter. A fixed window fails
/// all-or-nothing: once the window's budget is spent, <em>every</em> uncached lookup
/// degrades to 503 until the window rolls over - up to a full hour with the default
/// window. A single sub-second cache-busting burst could therefore black out first-time
/// (uncached) users for the rest of the hour. The token bucket keeps the same sustained
/// ceiling but recovers continuously: after a full drain, capacity returns at the refill
/// rate (default 1.25/s), so service resumes within a second or two instead of stalling
/// for a whole window. The burst cap also bounds outbound spend in any short span, which
/// is friendlier to GitHub's secondary (per-minute) limit than a fixed window that can
/// fire its entire allowance in the first instant.</para>
/// </summary>
public sealed class GitHubBudgetOptions
{
    public const string SectionName = "GitHubBudget";

    /// <summary>Sustained ceiling: tokens refilled per <see cref="Window"/> (the average
    /// long-run outbound rate). Default 4,500 per hour.</summary>
    public int Limit { get; set; } = 4500;

    public TimeSpan Window { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Bucket size - the most outbound calls allowed in a single burst, and how deep a
    /// drain can go before refusals begin. Kept well under GitHub's ~2,000 points/minute
    /// secondary limit so a burst can never trip it. A full drain of this many tokens
    /// recovers in <c>BurstCapacity / (Limit / Window)</c> seconds (about 240s at the
    /// defaults), with the first token back after about 1s - versus a fixed window's
    /// up-to-an-hour outage.
    /// </summary>
    public int BurstCapacity { get; set; } = 300;
}
