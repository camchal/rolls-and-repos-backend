using Application;
using Domain;
using Infrastructure.Caching;
using Microsoft.Extensions.Options;

namespace Infrastructure.Tests;

/// <summary>
/// SEC-T-8 (cache-cap) - the cache honours its absolute TTL: no subject data outlives
/// the window (SEC-005, NFR-003). (The entry-count cap is covered by the Size-declared
/// test in <c>MemoryCharacterCacheTests</c>.)
/// </summary>
public sealed class MemoryCharacterCacheTtlTests
{
    private static CharacterSheetDto Dto(long id) =>
        CharacterSheetMapper.ToDto(
            CharacterGenerator.Generate(new ProfileSnapshot { AccountId = id, ContributionsLastYear = 100 }),
            id,
            "octocat",
            "https://avatars/octocat.png");

    [Fact]
    [Trait("task", "SEC-T-8")]
    public async Task An_entry_is_gone_after_its_ttl_elapses()
    {
        using var cache = new MemoryCharacterCache(Options.Create(new MemoryCharacterCacheOptions
        {
            SizeLimit = 100,
            Ttl = TimeSpan.FromMilliseconds(200),
        }));

        cache.Set("octocat", Dto(7));
        Assert.True(cache.TryGet("octocat", out _)); // present within the TTL

        await Task.Delay(TimeSpan.FromMilliseconds(400)); // past the TTL

        Assert.False(cache.TryGet("octocat", out var expired));
        Assert.Null(expired);
    }
}
