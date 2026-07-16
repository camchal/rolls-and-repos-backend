using Infrastructure.Blocklist;
using Microsoft.Extensions.Options;

namespace Infrastructure.Tests;

/// <summary>
/// BE-9 — the config-backed opt-out list (NFR-004, SEC-025, ADR-0003). Matching is
/// by numeric id only; an empty config blocks nobody.
/// </summary>
public sealed class ConfigBlocklistTests
{
    private static ConfigBlocklist Blocklist(params long[] blockedAccountIds) =>
        new(Options.Create(new BlocklistOptions { BlockedAccountIds = blockedAccountIds }));

    [Fact]
    [Trait("task", "BE-9")]
    public void Blocks_only_the_configured_numeric_ids()
    {
        var blocklist = Blocklist(7, 42);

        Assert.True(blocklist.IsBlocked(7));
        Assert.True(blocklist.IsBlocked(42));
        Assert.False(blocklist.IsBlocked(8));
    }

    [Fact]
    [Trait("task", "BE-9")]
    public void An_empty_config_blocks_nobody()
    {
        var blocklist = Blocklist();

        Assert.False(blocklist.IsBlocked(7));
        Assert.False(blocklist.IsBlocked(0));
    }
}
