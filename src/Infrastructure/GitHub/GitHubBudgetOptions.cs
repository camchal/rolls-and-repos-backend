namespace Infrastructure.GitHub;

/// <summary>
/// Bounds for the global outbound-GitHub-budget guard (NFR-008/010, SEC-003,
/// ADR-0007). <see cref="Limit"/> outbound calls are allowed per <see cref="Window"/>;
/// once spent, uncached lookups degrade to 503 until the window rolls over. The
/// default (4,500/hour) sits safely under GitHub's 5,000 points/hour primary limit.
/// </summary>
public sealed class GitHubBudgetOptions
{
    public const string SectionName = "GitHubBudget";

    public int Limit { get; set; } = 4500;

    public TimeSpan Window { get; set; } = TimeSpan.FromHours(1);
}
