using Application.Ports;

namespace Infrastructure.GitHub;

/// <summary>
/// BE-14 — decorates the real <see cref="IGitHubProfileProvider"/> with the global
/// budget guard (ADR-0007, SEC-003). It reserves a budget slot <em>before</em>
/// spending any shared token quota; when the budget is spent it returns
/// <see cref="ProfileFetchOutcome.Unavailable"/> without touching GitHub, so the
/// handler degrades to cache-or-503 (FR-040, NFR-010). The guard is checked only on
/// a cache miss, because the handler consults the cache first.
/// </summary>
public sealed class BudgetedGitHubProfileProvider : IGitHubProfileProvider
{
    private readonly IGitHubProfileProvider _inner;
    private readonly GitHubBudget _budget;

    public BudgetedGitHubProfileProvider(IGitHubProfileProvider inner, GitHubBudget budget)
    {
        _inner = inner;
        _budget = budget;
    }

    public Task<ProfileFetchOutcome> FetchAsync(string login, CancellationToken cancellationToken = default) =>
        _budget.TryAcquire()
            ? _inner.FetchAsync(login, cancellationToken)
            : Task.FromResult<ProfileFetchOutcome>(ProfileFetchOutcome.Unavailable.Instance);
}
