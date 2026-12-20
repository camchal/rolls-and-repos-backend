using System.Diagnostics.CodeAnalysis;

namespace Application.Ports;

/// <summary>
/// BE-2 - the rendered-sheet cache port (NFR-003, NFR-008). Keyed by the
/// normalized (lowercased) login so warm requests skip GitHub; the concrete
/// adapter owns the 30-min TTL and the size/entry-count caps (an Infrastructure
/// detail). The cached DTO carries the numeric account id, so a warm hit can still
/// be re-checked against the opt-out blocklist before it is served (ADR-0012).
/// </summary>
public interface ICharacterCache
{
    bool TryGet(string normalizedLogin, [NotNullWhen(true)] out CharacterSheetDto? sheet);

    void Set(string normalizedLogin, CharacterSheetDto sheet);

    /// <summary>
    /// SEC-003 (negative caching): replay a recently-resolved <em>miss</em> - no such
    /// user, or not a personal profile - without another outbound call. Without it a
    /// flood of distinct, well-formed-but-bogus logins each spends one GitHub budget
    /// slot and can drain the hourly quota, 503-ing every uncached lookup. Kept on a
    /// short TTL (an Infrastructure detail) so a login that later starts existing
    /// recovers quickly. Transient <c>Unavailable</c> is never cached, and a
    /// <c>Blocked</c> opt-out is never cached (the blocklist stays authoritative on
    /// every request, ADR-0012).
    /// </summary>
    bool TryGetMiss(string normalizedLogin, [NotNullWhen(true)] out CachedMiss? miss);

    void SetMiss(string normalizedLogin, CachedMiss miss);
}

/// <summary>The cacheable negative outcomes of a lookup (see <see cref="ICharacterCache.SetMiss"/>).</summary>
public enum CachedMiss
{
    NotFound,
    NotAPerson,
}
