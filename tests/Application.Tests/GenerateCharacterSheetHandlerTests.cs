using Application;
using Application.Ports;
using Domain;

namespace Application.Tests;

/// <summary>
/// QA-7 - the use-case lifecycle against fake ports (FR-002/005/040, NFR-004,
/// ADR-0004/0005/0012). Each branch of <see cref="GenerateResult"/> is exercised,
/// plus the ordering guarantees: cache before fetch, and the opt-out blocklist
/// authoritative on the resolved numeric id on both the warm and the cold path.
/// </summary>
public sealed class GenerateCharacterSheetHandlerTests
{
    private static FetchedProfile User(long id, string login = "octocat") =>
        new(
            new ProfileSnapshot { AccountId = id, ContributionsLastYear = 100 },
            GitHubAccountType.User,
            login,
            $"https://avatars/{login}.png");

    private static CharacterSheetDto SheetDto(long id, string login = "octocat")
    {
        var sheet = CharacterGenerator.Generate(new ProfileSnapshot { AccountId = id, ContributionsLastYear = 100 });
        return CharacterSheetMapper.ToDto(sheet, id, login, $"https://avatars/{login}.png");
    }

    private static GenerateCharacterSheetHandler Handler(
        ProfileFetchOutcome outcome, FakeCharacterCache? cache = null, FakeBlocklist? blocklist = null) =>
        new(new FakeGitHubProfileProvider(outcome), cache ?? new FakeCharacterCache(), blocklist ?? new FakeBlocklist());

    [Fact]
    [Trait("task", "QA-7")]
    public async Task Blocked_id_is_refused_and_no_sheet_is_derived_or_cached()
    {
        var cache = new FakeCharacterCache();
        var handler = Handler(new ProfileFetchOutcome.Found(User(7)), cache, new FakeBlocklist(7));

        var result = await handler.HandleAsync("octocat");

        Assert.IsType<GenerateResult.Blocked>(result);
        Assert.Equal(0, cache.SetCount);
    }

    [Fact]
    [Trait("task", "QA-7")]
    public async Task Warm_cache_hit_is_served_without_calling_github()
    {
        var cache = new FakeCharacterCache();
        cache.Seed("octocat", SheetDto(7));
        var provider = new FakeGitHubProfileProvider(ProfileFetchOutcome.NotFound.Instance); // would 404 if reached
        var handler = new GenerateCharacterSheetHandler(provider, cache, new FakeBlocklist());

        var result = await handler.HandleAsync("OctoCat"); // mixed case resolves to the same entry

        var success = Assert.IsType<GenerateResult.Success>(result);
        Assert.Equal(7, success.Sheet.AccountId);
        Assert.Equal(0, provider.FetchCount);
    }

    [Fact]
    [Trait("task", "QA-7")]
    public async Task Unknown_login_is_not_found()
    {
        var result = await Handler(ProfileFetchOutcome.NotFound.Instance).HandleAsync("ghost");

        Assert.IsType<GenerateResult.NotFound>(result);
    }

    [Theory]
    [Trait("task", "QA-7")]
    [InlineData(GitHubAccountType.Organization)]
    [InlineData(GitHubAccountType.Bot)]
    public async Task Non_user_accounts_are_personal_profiles_only(GitHubAccountType type)
    {
        var cache = new FakeCharacterCache();
        var profile = new FetchedProfile(new ProfileSnapshot { AccountId = 9 }, type, "acme", "https://avatars/acme.png");
        var handler = Handler(new ProfileFetchOutcome.Found(profile), cache);

        var result = await handler.HandleAsync("acme");

        Assert.IsType<GenerateResult.NotAPerson>(result);
        Assert.Equal(0, cache.SetCount); // no fabricated sheet is cached
    }

    [Fact]
    [Trait("task", "QA-7")]
    public async Task Upstream_unavailable_with_no_cache_is_unavailable()
    {
        var result = await Handler(ProfileFetchOutcome.Unavailable.Instance).HandleAsync("octocat");

        Assert.IsType<GenerateResult.Unavailable>(result);
    }

    [Fact]
    [Trait("task", "QA-7")]
    public async Task Success_writes_through_cache_and_the_next_call_is_warm()
    {
        var provider = new FakeGitHubProfileProvider(new ProfileFetchOutcome.Found(User(42)));
        var cache = new FakeCharacterCache();
        var handler = new GenerateCharacterSheetHandler(provider, cache, new FakeBlocklist());

        var first = await handler.HandleAsync("octocat");
        var second = await handler.HandleAsync("octocat");

        var s1 = Assert.IsType<GenerateResult.Success>(first);
        var s2 = Assert.IsType<GenerateResult.Success>(second);
        Assert.Equal(42, s1.Sheet.AccountId);
        Assert.Equal(6, s1.Sheet.Abilities.Count);
        Assert.Equal(1, cache.SetCount);      // written exactly once
        Assert.Equal(1, provider.FetchCount); // the second call was served warm
        Assert.True(cache.Entries.ContainsKey("octocat"));
        Assert.Equal(s1.Sheet, s2.Sheet);     // identical cached DTO (determinism, FR-041)
    }

    [Fact]
    [Trait("task", "QA-7")]
    [Trait("task", "SEC-025")]
    public async Task Blocklist_is_authoritative_even_on_a_warm_cache_hit()
    {
        // A subject cached before opting out must still be refused, without a fetch,
        // keyed on the numeric id carried by the cached DTO (ADR-0012).
        var cache = new FakeCharacterCache();
        cache.Seed("octocat", SheetDto(7));
        var provider = new FakeGitHubProfileProvider(ProfileFetchOutcome.NotFound.Instance);
        var handler = new GenerateCharacterSheetHandler(provider, cache, new FakeBlocklist(7));

        var result = await handler.HandleAsync("octocat");

        Assert.IsType<GenerateResult.Blocked>(result);
        Assert.Equal(0, provider.FetchCount);
    }

    [Fact]
    [Trait("task", "SEC-003")]
    public async Task NotFound_is_negative_cached_so_a_repeat_lookup_skips_github()
    {
        var provider = new FakeGitHubProfileProvider(ProfileFetchOutcome.NotFound.Instance);
        var cache = new FakeCharacterCache();
        var handler = new GenerateCharacterSheetHandler(provider, cache, new FakeBlocklist());

        var first = await handler.HandleAsync("ghost");
        var second = await handler.HandleAsync("ghost");

        Assert.IsType<GenerateResult.NotFound>(first);
        Assert.IsType<GenerateResult.NotFound>(second);
        Assert.Equal(1, provider.FetchCount); // the second lookup was served from the negative cache
        Assert.Equal(1, cache.MissSetCount);
    }

    [Fact]
    [Trait("task", "SEC-003")]
    public async Task NotAPerson_is_negative_cached_so_a_repeat_lookup_skips_github()
    {
        var profile = new FetchedProfile(
            new ProfileSnapshot { AccountId = 9 }, GitHubAccountType.Organization, "acme", "https://avatars/acme.png");
        var provider = new FakeGitHubProfileProvider(new ProfileFetchOutcome.Found(profile));
        var cache = new FakeCharacterCache();
        var handler = new GenerateCharacterSheetHandler(provider, cache, new FakeBlocklist());

        var first = await handler.HandleAsync("acme");
        var second = await handler.HandleAsync("acme");

        Assert.IsType<GenerateResult.NotAPerson>(first);
        Assert.IsType<GenerateResult.NotAPerson>(second);
        Assert.Equal(1, provider.FetchCount);
        Assert.Equal(0, cache.SetCount);      // no fabricated sheet is cached
        Assert.Equal(1, cache.MissSetCount);  // but the miss is
    }

    [Fact]
    [Trait("task", "SEC-003")]
    public async Task Unavailable_is_not_cached_so_recovery_is_immediate()
    {
        var provider = new FakeGitHubProfileProvider(ProfileFetchOutcome.Unavailable.Instance);
        var cache = new FakeCharacterCache();
        var handler = new GenerateCharacterSheetHandler(provider, cache, new FakeBlocklist());

        await handler.HandleAsync("octocat");
        await handler.HandleAsync("octocat");

        Assert.Equal(2, provider.FetchCount); // transient: each call re-fetches
        Assert.Equal(0, cache.MissSetCount);
    }

    [Fact]
    [Trait("task", "SEC-025")]
    public async Task Blocked_is_not_negative_cached_so_the_blocklist_stays_authoritative()
    {
        // A blocked cold-path result must not be cached: the opt-out list is re-checked
        // every request, so it can never be defeated by a stale negative entry.
        var provider = new FakeGitHubProfileProvider(new ProfileFetchOutcome.Found(User(7)));
        var cache = new FakeCharacterCache();
        var handler = new GenerateCharacterSheetHandler(provider, cache, new FakeBlocklist(7));

        await handler.HandleAsync("octocat");
        await handler.HandleAsync("octocat");

        Assert.Equal(2, provider.FetchCount);
        Assert.Equal(0, cache.MissSetCount);
        Assert.Equal(0, cache.SetCount);
    }

    [Fact]
    [Trait("task", "BE-4")]
    public async Task Login_is_normalized_once_for_both_cache_key_and_upstream()
    {
        var provider = new FakeGitHubProfileProvider(new ProfileFetchOutcome.Found(User(1)));
        var cache = new FakeCharacterCache();
        var handler = new GenerateCharacterSheetHandler(provider, cache, new FakeBlocklist());

        await handler.HandleAsync("  OctoCat  ");

        Assert.Equal("octocat", provider.LastLogin);
        Assert.True(cache.Entries.ContainsKey("octocat"));
    }
}
