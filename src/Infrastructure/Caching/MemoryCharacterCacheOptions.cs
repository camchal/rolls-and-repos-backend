namespace Infrastructure.Caching;

/// <summary>
/// Bounds for <see cref="MemoryCharacterCache"/> (SEC-005). <see cref="SizeLimit"/>
/// caps the number of cached sheets (each entry has <c>Size = 1</c>); <see cref="Ttl"/>
/// is the absolute time a sheet may live (NFR-003 - 30 minutes by default).
/// </summary>
public sealed class MemoryCharacterCacheOptions
{
    public const string SectionName = "CharacterCache";

    public long SizeLimit { get; set; } = 1000;

    public TimeSpan Ttl { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// How long a resolved <em>miss</em> (no such user / not a person) is remembered
    /// so repeated bogus lookups don't each spend a GitHub budget slot (SEC-003).
    /// Deliberately short - a login created after a NotFound recovers within this
    /// window. Kept well under <see cref="Ttl"/>.
    /// </summary>
    public TimeSpan NegativeTtl { get; set; } = TimeSpan.FromMinutes(2);
}
