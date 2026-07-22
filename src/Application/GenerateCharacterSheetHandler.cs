using Application.Ports;
using Domain;

namespace Application;

/// <summary>
/// BE-4 - the use case: turn a typed GitHub login into a character-sheet outcome
/// (FR-006/040/041). It owns the <em>order</em> of steps, not the mechanisms
/// (ADR-0001): normalize the login once, serve a warm cache hit, otherwise resolve
/// the profile, then gate and derive.
///
/// Every gate that could refuse or render is applied to the <em>resolved numeric
/// identity</em>, so the opt-out blocklist is authoritative on both the warm and
/// the cold path and a rename cannot evade it (SEC-025, ADR-0003, ADR-0012).
/// Checking the cache before the fetch also gives FR-040 for free: any cached copy
/// is returned before we ever call GitHub.
/// </summary>
public sealed class GenerateCharacterSheetHandler
{
    private readonly IGitHubProfileProvider _provider;
    private readonly ICharacterCache _cache;
    private readonly IBlocklist _blocklist;

    public GenerateCharacterSheetHandler(
        IGitHubProfileProvider provider, ICharacterCache cache, IBlocklist blocklist)
    {
        _provider = provider;
        _cache = cache;
        _blocklist = blocklist;
    }

    public async Task<GenerateResult> HandleAsync(string login, CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(login);

        // Warm path: the cached DTO carries the numeric id, so the opt-out list stays
        // authoritative even though GitHub is skipped (FR-040, ADR-0012).
        if (_cache.TryGet(normalized, out var cached))
        {
            return _blocklist.IsBlocked(cached.AccountId)
                ? GenerateResult.Blocked.Instance
                : new GenerateResult.Success(cached);
        }

        var outcome = await _provider.FetchAsync(normalized, cancellationToken).ConfigureAwait(false);

        return outcome switch
        {
            ProfileFetchOutcome.NotFound => GenerateResult.NotFound.Instance,
            ProfileFetchOutcome.Unavailable => GenerateResult.Unavailable.Instance,
            ProfileFetchOutcome.Found found => Resolve(normalized, found.Profile),
            _ => throw new InvalidOperationException($"Unhandled provider outcome: {outcome.GetType().Name}."),
        };
    }

    private GenerateResult Resolve(string normalized, FetchedProfile profile)
    {
        // Blocklist first among identity gates (SEC-025): refuse an opt-out before
        // deriving or caching anything, keyed on the immutable numeric id.
        if (_blocklist.IsBlocked(profile.Snapshot.AccountId))
        {
            return GenerateResult.Blocked.Instance;
        }

        // Personal profiles only - never fabricate a sheet from absent org/bot data
        // (FR-005, ADR-0005).
        if (profile.AccountType != GitHubAccountType.User)
        {
            return GenerateResult.NotAPerson.Instance;
        }

        var sheet = CharacterGenerator.Generate(profile.Snapshot);
        var dto = CharacterSheetMapper.ToDto(
            sheet, profile.Snapshot.AccountId, profile.Login, profile.AvatarUrl, profile.Bio);
        _cache.Set(normalized, dto);
        return new GenerateResult.Success(dto);
    }

    /// <summary>
    /// One normalization for both the cache key and the upstream lookup. GitHub
    /// logins are case-insensitive and ASCII-only (FR-004), so trimming and
    /// invariant-culture lowercasing is safe and rules out culture-specific (e.g.
    /// Turkish-i) or Unicode cache-key tricks (NFR-003).
    /// </summary>
    private static string Normalize(string login) => login.Trim().ToLowerInvariant();
}
