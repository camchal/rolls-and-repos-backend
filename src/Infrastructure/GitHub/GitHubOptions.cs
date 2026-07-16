namespace Infrastructure.GitHub;

/// <summary>
/// The GitHub client's configuration: the service token (NFR-002 — authenticates
/// the service only, never reaches the client) and the required User-Agent. The
/// token is bound from user-secrets/env by the composition root and fails fast if
/// missing (BE-12, SEC-002); it is never read from appsettings and never logged.
/// </summary>
public sealed class GitHubOptions
{
    public const string SectionName = "GitHub";

    public string Token { get; set; } = string.Empty;

    public string UserAgent { get; set; } = "rolls-and-repos";
}
