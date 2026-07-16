namespace Application.Ports;

/// <summary>
/// BE-2 — the opt-out list (NFR-004, SEC-025, ADR-0003). Keyed strictly on
/// GitHub's immutable numeric account id, never the login, so a rename cannot
/// evade an opt-out. The handler consults it as the first decision applied to a
/// <em>resolved</em> identity — authoritative even over a warm cache hit
/// (ADR-0012). An empty blocklist blocks nobody.
/// </summary>
public interface IBlocklist
{
    bool IsBlocked(long accountId);
}
