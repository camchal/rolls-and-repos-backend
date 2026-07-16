using Microsoft.Extensions.Options;

namespace Api.Tests;

/// <summary>
/// BE-12 / SEC-002 — the GitHub PAT is required. With no token from any source the
/// composition root fails fast at startup (ValidateOnStart) rather than silently
/// serving a stream of Unavailable responses from an unauthenticated endpoint.
/// </summary>
public sealed class FailFastConfigurationTests
{
    [Fact]
    [Trait("task", "BE-12")]
    [Trait("task", "SEC-002")]
    public void Startup_fails_fast_when_the_github_token_is_missing()
    {
        var provider = new FakeGitHubProfileProvider(Outcomes.NotFound);
        using var factory = new CharacterApiFactory(provider, token: "");

        // Building the server runs the startup validators; a blank token must abort it.
        var exception = Assert.Throws<OptionsValidationException>(() => factory.CreateClient());

        Assert.Contains("GitHub token is missing", exception.Message, StringComparison.Ordinal);
    }
}
