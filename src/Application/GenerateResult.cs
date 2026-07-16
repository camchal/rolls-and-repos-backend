namespace Application;

/// <summary>
/// BE-3 / ADR-0004 — the closed set of use-case outcomes returned by
/// <see cref="GenerateCharacterSheetHandler"/>. Ordinary control-flow outcomes are
/// modelled as data, not exceptions; the Api is the <em>only</em> layer that maps
/// them to HTTP status codes (Success→200; NotFound/Blocked/NotAPerson→404;
/// Unavailable→503). The private constructor plus nested sealed cases make the
/// union exhaustively switchable and closed to outside extension.
/// </summary>
public abstract record GenerateResult
{
    private GenerateResult()
    {
    }

    /// <summary>A character sheet was derived (or served warm from cache).</summary>
    public sealed record Success(CharacterSheetDto Sheet) : GenerateResult;

    /// <summary>No such GitHub login (FR-002).</summary>
    public sealed record NotFound : GenerateResult
    {
        public static readonly NotFound Instance = new();
    }

    /// <summary>The subject opted out; refused on the numeric id (NFR-004, SEC-025).</summary>
    public sealed record Blocked : GenerateResult
    {
        public static readonly Blocked Instance = new();
    }

    /// <summary>GitHub unavailable and nothing cached; a friendly retry (FR-040).</summary>
    public sealed record Unavailable : GenerateResult
    {
        public static readonly Unavailable Instance = new();
    }

    /// <summary>An Organization or bot login — personal profiles only (FR-005, ADR-0005).</summary>
    public sealed record NotAPerson : GenerateResult
    {
        public static readonly NotAPerson Instance = new();
    }
}
