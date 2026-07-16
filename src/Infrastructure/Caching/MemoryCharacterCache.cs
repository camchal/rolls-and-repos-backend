using System.Diagnostics.CodeAnalysis;
using Application;
using Application.Ports;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Infrastructure.Caching;

/// <summary>
/// BE-8 — the <see cref="ICharacterCache"/> adapter over <see cref="IMemoryCache"/>
/// (NFR-003/008, SEC-005). It owns a bounded in-memory cache: a <c>SizeLimit</c>
/// with each entry counting as <c>Size = 1</c> caps the entry count (memory-DoS
/// guard), and every entry carries a 30-minute absolute TTL. Keyed by the already
/// normalized login; no subject data outlives the TTL (Constitution II).
/// </summary>
public sealed class MemoryCharacterCache : ICharacterCache, IDisposable
{
    private readonly MemoryCache _cache;
    private readonly TimeSpan _ttl;

    public MemoryCharacterCache(IOptions<MemoryCharacterCacheOptions> options)
    {
        var settings = options.Value;
        _cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = settings.SizeLimit });
        _ttl = settings.Ttl;
    }

    public bool TryGet(string normalizedLogin, [NotNullWhen(true)] out CharacterSheetDto? sheet) =>
        _cache.TryGetValue(normalizedLogin, out sheet);

    public void Set(string normalizedLogin, CharacterSheetDto sheet) =>
        _cache.Set(normalizedLogin, sheet, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = _ttl,
            Size = 1,
        });

    public void Dispose() => _cache.Dispose();
}
