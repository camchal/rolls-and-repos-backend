using Application.Ports;
using Domain;

namespace Api.Tests;

/// <summary>
/// A controllable stand-in for the GitHub port (swapped in place of the real
/// GraphQL client). It records how many times it was called and the login it saw,
/// so tests can prove the edge rejected an invalid username <em>before</em> any
/// upstream call (SEC-T-3) and that a warm cache hit skips the provider entirely.
/// </summary>
internal sealed class FakeGitHubProfileProvider : IGitHubProfileProvider
{
    private readonly Func<string, ProfileFetchOutcome> _responder;

    public FakeGitHubProfileProvider(Func<string, ProfileFetchOutcome> responder) => _responder = responder;

    public FakeGitHubProfileProvider(ProfileFetchOutcome outcome) : this(_ => outcome)
    {
    }

    public int FetchCount { get; private set; }

    public string? LastLogin { get; private set; }

    public Task<ProfileFetchOutcome> FetchAsync(string login, CancellationToken cancellationToken = default)
    {
        FetchCount++;
        LastLogin = login;
        return Task.FromResult(_responder(login));
    }
}

/// <summary>Builders for the provider outcomes the tests drive.</summary>
internal static class Outcomes
{
    public static ProfileFetchOutcome User(long id, string login = "octocat") =>
        new ProfileFetchOutcome.Found(new FetchedProfile(
            new ProfileSnapshot { AccountId = id, ContributionsLastYear = 100 },
            GitHubAccountType.User,
            login,
            $"https://avatars.example/{login}.png"));

    public static ProfileFetchOutcome Organization(long id, string login = "github") =>
        new ProfileFetchOutcome.Found(new FetchedProfile(
            new ProfileSnapshot { AccountId = id },
            GitHubAccountType.Organization,
            login,
            $"https://avatars.example/{login}.png"));

    public static ProfileFetchOutcome NotFound => ProfileFetchOutcome.NotFound.Instance;

    public static ProfileFetchOutcome Unavailable => ProfileFetchOutcome.Unavailable.Instance;
}
