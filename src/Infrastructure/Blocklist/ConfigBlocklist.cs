using Application.Ports;
using Microsoft.Extensions.Options;

namespace Infrastructure.Blocklist;

/// <summary>
/// BE-9 - the <see cref="IBlocklist"/> adapter backed by a configured set of GitHub
/// numeric account ids (NFR-004, SEC-025, ADR-0003). Matching is by numeric id only
/// - never login - so a rename cannot evade an opt-out. An empty (or absent) config
/// blocks nobody. The set is materialized once at construction.
/// </summary>
public sealed class ConfigBlocklist : IBlocklist
{
    private readonly HashSet<long> _blockedAccountIds;

    public ConfigBlocklist(IOptions<BlocklistOptions> options) =>
        _blockedAccountIds = [.. options.Value.BlockedAccountIds];

    public bool IsBlocked(long accountId) => _blockedAccountIds.Contains(accountId);
}
