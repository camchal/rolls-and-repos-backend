using Domain;

namespace Application.Ports;

/// <summary>
/// BE-2 - the outbound port that resolves a GitHub login to a time-resolved
/// <see cref="ProfileSnapshot"/> (DR-001). Framework-free: the Application layer
/// depends only on this abstraction, while the GraphQL/HTTP mechanism, rate-limit
/// citizenship and retries live in an Infrastructure adapter (ADR-0001, NFR-008).
/// The handler only ever sees the resolved <see cref="ProfileFetchOutcome"/>.
/// </summary>
public interface IGitHubProfileProvider
{
    Task<ProfileFetchOutcome> FetchAsync(string login, CancellationToken cancellationToken = default);
}

/// <summary>
/// The closed set of provider outcomes (ADR-0004 applied at the port). A private
/// constructor plus nested sealed cases keep it exhaustively switchable and closed
/// to outside extension. The not-a-person <em>policy</em> is not modelled here -
/// the provider reports the <see cref="FetchedProfile.AccountType"/> as a fact and
/// the handler decides (ADR-0005), keeping outcome policy in the Application layer.
/// </summary>
public abstract record ProfileFetchOutcome
{
    private ProfileFetchOutcome()
    {
    }

    /// <summary>The login resolved to a real account.</summary>
    public sealed record Found(FetchedProfile Profile) : ProfileFetchOutcome;

    /// <summary>No such login (FR-002).</summary>
    public sealed record NotFound : ProfileFetchOutcome
    {
        public static readonly NotFound Instance = new();
    }

    /// <summary>GitHub rate-limited or errored; no data could be resolved (FR-040, NFR-008).</summary>
    public sealed record Unavailable : ProfileFetchOutcome
    {
        public static readonly Unavailable Instance = new();
    }
}

/// <summary>
/// A resolved GitHub account: the pure, numeric <see cref="ProfileSnapshot"/> that
/// feeds derivation, plus the subject display fields (login, avatar, bio) joined in
/// at the DTO boundary and the <see cref="AccountType"/> used for the personal-profile
/// policy. None of the non-snapshot fields are ever passed into the pure Domain.
/// <see cref="Bio"/> is nullable - GitHub returns null (or empty) for a profile with
/// no bio, and the empty-state copy is a frontend presentation concern (ADR-0011).
/// </summary>
public sealed record FetchedProfile(
    ProfileSnapshot Snapshot,
    GitHubAccountType AccountType,
    string Login,
    string AvatarUrl,
    string? Bio = null);

/// <summary>
/// The GitHub account kinds we distinguish. Only <see cref="User"/> yields a
/// character; every other kind takes the friendly "personal profiles only" path
/// (FR-005, ADR-0005). Adapters MUST map any unrecognized kind to a non-User value
/// so an unknown type can never be mistaken for a person.
/// </summary>
public enum GitHubAccountType
{
    User,
    Organization,
    Bot,
}
