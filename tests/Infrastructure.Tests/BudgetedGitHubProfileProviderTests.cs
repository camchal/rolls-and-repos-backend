using Application.Ports;
using Domain;
using Infrastructure.GitHub;
using Microsoft.Extensions.Options;

namespace Infrastructure.Tests;

/// <summary>
/// BE-14 — the budget decorator reserves a slot before spending any token quota. When
/// the budget is spent it returns Unavailable <em>without touching the inner client</em>,
/// so the handler degrades to cache-or-503 (ADR-0007, FR-040, NFR-010).
/// </summary>
public sealed class BudgetedGitHubProfileProviderTests
{
    private sealed class RecordingProvider : IGitHubProfileProvider
    {
        private readonly ProfileFetchOutcome _outcome;

        public RecordingProvider(ProfileFetchOutcome outcome) => _outcome = outcome;

        public int Calls { get; private set; }

        public Task<ProfileFetchOutcome> FetchAsync(string login, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(_outcome);
        }
    }

    private static GitHubBudget Budget(int limit) =>
        new(new TestTimeProvider(DateTimeOffset.UnixEpoch),
            Options.Create(new GitHubBudgetOptions { Limit = limit }));

    private static ProfileFetchOutcome Found =>
        new ProfileFetchOutcome.Found(new FetchedProfile(
            new ProfileSnapshot { AccountId = 1 }, GitHubAccountType.User, "octocat", "https://a/octocat.png"));

    [Fact]
    [Trait("task", "BE-14")]
    public async Task Delegates_to_the_inner_client_while_budget_remains()
    {
        var inner = new RecordingProvider(Found);
        var decorated = new BudgetedGitHubProfileProvider(inner, Budget(limit: 5));

        var outcome = await decorated.FetchAsync("octocat");

        Assert.IsType<ProfileFetchOutcome.Found>(outcome);
        Assert.Equal(1, inner.Calls);
    }

    [Fact]
    [Trait("task", "BE-14")]
    public async Task Returns_unavailable_without_calling_the_inner_client_when_budget_spent()
    {
        var inner = new RecordingProvider(Found);
        var decorated = new BudgetedGitHubProfileProvider(inner, Budget(limit: 0));

        var outcome = await decorated.FetchAsync("octocat");

        Assert.IsType<ProfileFetchOutcome.Unavailable>(outcome);
        Assert.Equal(0, inner.Calls); // no token quota spent
    }
}
