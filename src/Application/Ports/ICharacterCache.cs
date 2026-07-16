using System.Diagnostics.CodeAnalysis;

namespace Application.Ports;

/// <summary>
/// BE-2 — the rendered-sheet cache port (NFR-003, NFR-008). Keyed by the
/// normalized (lowercased) login so warm requests skip GitHub; the concrete
/// adapter owns the 30-min TTL and the size/entry-count caps (an Infrastructure
/// detail). The cached DTO carries the numeric account id, so a warm hit can still
/// be re-checked against the opt-out blocklist before it is served (ADR-0012).
/// </summary>
public interface ICharacterCache
{
    bool TryGet(string normalizedLogin, [NotNullWhen(true)] out CharacterSheetDto? sheet);

    void Set(string normalizedLogin, CharacterSheetDto sheet);
}
