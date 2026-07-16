using System.Net;
using System.Text.Json;
using Application;
using Application.Ports;
using Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

/// <summary>
/// SEC-T-9 — the opt-out blocklist, wired end-to-end through the real
/// <c>ConfigBlocklist</c>, is authoritative on the <em>resolved numeric id</em>
/// (ADR-0012, SEC-025). A blocked id is refused before any sheet is served or
/// derived — on the cold path <em>and</em> on a warm cache hit — and the refusal is
/// the same generic 404 as a nonexistent user, so a rename cannot evade the opt-out
/// and the endpoint cannot confirm that a specific account opted out.
/// </summary>
public sealed class BlocklistOrderingTests
{
    private static CharacterSheetDto SheetFor(long accountId, string login) =>
        CharacterSheetMapper.ToDto(
            CharacterGenerator.Generate(new ProfileSnapshot { AccountId = accountId, ContributionsLastYear = 100 }),
            accountId,
            login,
            $"https://avatars.example/{login}.png");

    [Fact]
    [Trait("task", "SEC-T-9")]
    public async Task A_blocked_id_is_refused_on_the_cold_path_before_a_sheet_is_derived()
    {
        const long blockedId = 999001;
        // The subject may have renamed: the typed login is irrelevant, only the id matters.
        var provider = new FakeGitHubProfileProvider(Outcomes.User(blockedId, "renamed-login"));
        using var factory = new CharacterApiFactory(provider, blockedAccountIds: [blockedId]);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/character/renamed-login");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(1, provider.FetchCount);                       // resolved once to learn the id...
        Assert.Contains("No such user", body, StringComparison.Ordinal);
        Assert.DoesNotContain("\"accountId\"", body, StringComparison.Ordinal); // ...but no sheet served
    }

    [Fact]
    [Trait("task", "SEC-T-9")]
    public async Task The_blocklist_is_authoritative_even_on_a_warm_cache_hit()
    {
        const long blockedId = 4242;
        // If the provider is ever called, the warm-path gate failed.
        var provider = new FakeGitHubProfileProvider(
            _ => throw new InvalidOperationException("provider must not be called on a warm hit"));
        using var factory = new CharacterApiFactory(provider, blockedAccountIds: [blockedId]);
        using var client = factory.CreateClient();

        // Seed the real singleton cache with a sheet for the blocked id (as if it had
        // been cached before the opt-out, or under a different-but-cached login).
        var cache = factory.Services.GetRequiredService<ICharacterCache>();
        cache.Set("cachedlogin", SheetFor(blockedId, "cachedlogin"));

        var response = await client.GetAsync("/api/character/cachedlogin");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, provider.FetchCount);                       // warm hit skipped GitHub
        Assert.Contains("No such user", body, StringComparison.Ordinal);
        Assert.DoesNotContain("\"accountId\"", body, StringComparison.Ordinal); // cached sheet NOT served
    }

    [Fact]
    [Trait("task", "SEC-T-9")]
    [Trait("task", "SEC-025")]
    public async Task A_blocked_user_is_indistinguishable_from_a_nonexistent_one()
    {
        const long blockedId = 555;

        var blocked = new FakeGitHubProfileProvider(Outcomes.User(blockedId, "blockeduser"));
        using var blockedFactory = new CharacterApiFactory(blocked, blockedAccountIds: [blockedId]);
        using var blockedClient = blockedFactory.CreateClient();
        var blockedResponse = await blockedClient.GetAsync("/api/character/blockeduser");

        var missing = new FakeGitHubProfileProvider(Outcomes.NotFound);
        using var missingFactory = new CharacterApiFactory(missing);
        using var missingClient = missingFactory.CreateClient();
        var missingResponse = await missingClient.GetAsync("/api/character/ghost");

        Assert.Equal(HttpStatusCode.NotFound, blockedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);

        // The meaningful ProblemDetails fields are identical; only a per-request
        // traceId may differ, which reveals nothing about the subject.
        Assert.Equal(await ProblemFieldsAsync(missingResponse), await ProblemFieldsAsync(blockedResponse));
    }

    private static async Task<(string? Title, string? Detail, int Status)> ProblemFieldsAsync(
        HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        return (
            root.GetProperty("title").GetString(),
            root.GetProperty("detail").GetString(),
            root.GetProperty("status").GetInt32());
    }
}
