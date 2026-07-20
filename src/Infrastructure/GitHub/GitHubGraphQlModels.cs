using System.Text.Json.Serialization;

namespace Infrastructure.GitHub;

/// <summary>
/// BE-5 - the GitHub GraphQL response shape. These types are <c>internal</c> and
/// never leak past the mapper (DR-001/002/004): the outward contract is the pure
/// <see cref="Domain.ProfileSnapshot"/>. The User and Organization inline fragments
/// flatten onto <see cref="GraphQlRepositoryOwner"/>, so the User-only fields are
/// simply <c>null</c> for an Organization and <c>__typename</c> discriminates.
/// </summary>
internal sealed record GraphQlResponse(
    [property: JsonPropertyName("data")] GraphQlData? Data,
    [property: JsonPropertyName("errors")] IReadOnlyList<GraphQlError>? Errors);

internal sealed record GraphQlError(
    [property: JsonPropertyName("message")] string? Message,
    [property: JsonPropertyName("type")] string? Type);

internal sealed record GraphQlData(
    [property: JsonPropertyName("repositoryOwner")] GraphQlRepositoryOwner? RepositoryOwner);

internal sealed record GraphQlRepositoryOwner(
    [property: JsonPropertyName("__typename")] string? TypeName,
    [property: JsonPropertyName("login")] string? Login,
    [property: JsonPropertyName("databaseId")] long? DatabaseId,
    [property: JsonPropertyName("avatarUrl")] string? AvatarUrl,
    [property: JsonPropertyName("createdAt")] DateTimeOffset? CreatedAt,
    [property: JsonPropertyName("followers")] GraphQlFollowers? Followers,
    [property: JsonPropertyName("contributionsCollection")] GraphQlContributions? ContributionsCollection,
    [property: JsonPropertyName("repositories")] GraphQlRepositoryConnection? Repositories,
    // Subject-controlled display string (User only; an Organization has no bio). Carried to the
    // DTO boundary alongside login/avatar for presentation; never enters the pure Domain (ADR-0001).
    [property: JsonPropertyName("bio")] string? Bio = null);

internal sealed record GraphQlFollowers(
    [property: JsonPropertyName("totalCount")] int TotalCount);

internal sealed record GraphQlContributions(
    [property: JsonPropertyName("totalPullRequestContributions")] int TotalPullRequestContributions,
    [property: JsonPropertyName("totalPullRequestReviewContributions")] int TotalPullRequestReviewContributions,
    [property: JsonPropertyName("totalIssueContributions")] int TotalIssueContributions,
    [property: JsonPropertyName("contributionCalendar")] GraphQlContributionCalendar? ContributionCalendar);

internal sealed record GraphQlContributionCalendar(
    [property: JsonPropertyName("totalContributions")] int TotalContributions,
    [property: JsonPropertyName("weeks")] IReadOnlyList<GraphQlContributionWeek>? Weeks);

internal sealed record GraphQlContributionWeek(
    [property: JsonPropertyName("contributionDays")] IReadOnlyList<GraphQlContributionDay>? ContributionDays);

internal sealed record GraphQlContributionDay(
    [property: JsonPropertyName("date")] string? Date,
    [property: JsonPropertyName("contributionCount")] int ContributionCount);

internal sealed record GraphQlRepositoryConnection(
    [property: JsonPropertyName("nodes")] IReadOnlyList<GraphQlRepository>? Nodes);

internal sealed record GraphQlRepository(
    [property: JsonPropertyName("stargazerCount")] int StargazerCount,
    [property: JsonPropertyName("primaryLanguage")] GraphQlPrimaryLanguage? PrimaryLanguage);

internal sealed record GraphQlPrimaryLanguage(
    [property: JsonPropertyName("name")] string? Name);
