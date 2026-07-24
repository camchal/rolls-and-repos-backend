using Application;
using Application.Ports;
using Domain;
using Infrastructure.Caching;
using Microsoft.Extensions.Options;

namespace Infrastructure.Tests;

/// <summary>
/// BE-8 - the in-memory cache adapter (NFR-003/008, SEC-005). Basic round-trip and
/// miss semantics keyed by normalized login; the entry is stored with a bounded size
/// so the cache cannot grow unbounded. (Eviction-under-pressure and TTL expiry are
/// verified end-to-end by SEC-T-8 in the Api phase.)
/// </summary>
public sealed class MemoryCharacterCacheTests
{
    private static MemoryCharacterCache NewCache(long sizeLimit = 100) =>
        new(Options.Create(new MemoryCharacterCacheOptions { SizeLimit = sizeLimit, Ttl = TimeSpan.FromMinutes(30) }));

    private static CharacterSheetDto Dto(long id) =>
        CharacterSheetMapper.ToDto(
            CharacterGenerator.Generate(new ProfileSnapshot { AccountId = id, ContributionsLastYear = 100 }),
            id,
            "octocat",
            "https://avatars/octocat.png");

    [Fact]
    [Trait("task", "BE-8")]
    public void Set_then_get_returns_the_same_sheet()
    {
        using var cache = NewCache();
        cache.Set("octocat", Dto(7));

        Assert.True(cache.TryGet("octocat", out var sheet));
        Assert.Equal(7, sheet.AccountId);
    }

    [Fact]
    [Trait("task", "BE-8")]
    public void A_missing_key_is_a_miss()
    {
        using var cache = NewCache();

        Assert.False(cache.TryGet("ghost", out var sheet));
        Assert.Null(sheet);
    }

    [Fact]
    [Trait("task", "BE-8")]
    public void Set_overwrites_an_existing_entry()
    {
        using var cache = NewCache();
        cache.Set("octocat", Dto(1));
        cache.Set("octocat", Dto(2));

        Assert.True(cache.TryGet("octocat", out var sheet));
        Assert.Equal(2, sheet.AccountId);
    }

    [Fact]
    [Trait("task", "SEC-005")]
    public void Entries_declare_a_size_so_a_size_limited_cache_accepts_them()
    {
        // A MemoryCache with SizeLimit throws on Set unless every entry declares a Size.
        // That this Set succeeds proves the adapter sets Size = 1 - the basis for the
        // entry cap (deterministic eviction under pressure is covered by SEC-T-8).
        using var cache = NewCache(sizeLimit: 5);

        var exception = Record.Exception(() => cache.Set("octocat", Dto(1)));

        Assert.Null(exception);
        Assert.True(cache.TryGet("octocat", out _));
    }

    [Fact]
    [Trait("task", "SEC-003")]
    public void Negative_entries_round_trip_and_share_no_key_with_sheets()
    {
        using var cache = NewCache();
        cache.SetMiss("ghost", CachedMiss.NotFound);
        cache.SetMiss("acme", CachedMiss.NotAPerson);

        Assert.True(cache.TryGetMiss("ghost", out var ghost));
        Assert.Equal(CachedMiss.NotFound, ghost);
        Assert.True(cache.TryGetMiss("acme", out var acme));
        Assert.Equal(CachedMiss.NotAPerson, acme);

        // A negative entry is not readable as a sheet, and vice versa (separate namespaces).
        Assert.False(cache.TryGet("ghost", out _));
        cache.Set("octocat", Dto(7));
        Assert.False(cache.TryGetMiss("octocat", out _));
    }

    [Fact]
    [Trait("task", "SEC-003")]
    public void A_missing_negative_key_is_a_miss()
    {
        using var cache = NewCache();

        Assert.False(cache.TryGetMiss("ghost", out var miss));
        Assert.Null(miss);
    }
}
