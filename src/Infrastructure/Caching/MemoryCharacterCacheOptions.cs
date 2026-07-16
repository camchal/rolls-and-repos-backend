namespace Infrastructure.Caching;

/// <summary>
/// Bounds for <see cref="MemoryCharacterCache"/> (SEC-005). <see cref="SizeLimit"/>
/// caps the number of cached sheets (each entry has <c>Size = 1</c>); <see cref="Ttl"/>
/// is the absolute time a sheet may live (NFR-003 — 30 minutes by default).
/// </summary>
public sealed class MemoryCharacterCacheOptions
{
    public const string SectionName = "CharacterCache";

    public long SizeLimit { get; set; } = 1000;

    public TimeSpan Ttl { get; set; } = TimeSpan.FromMinutes(30);
}
