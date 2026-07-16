namespace Infrastructure.Blocklist;

/// <summary>
/// The opt-out configuration (NFR-004, ADR-0003): GitHub numeric account ids that
/// must never be rendered. Empty by default — nothing is blocked until an id is
/// explicitly added.
/// </summary>
public sealed class BlocklistOptions
{
    public const string SectionName = "Blocklist";

    public long[] BlockedAccountIds { get; set; } = [];
}
