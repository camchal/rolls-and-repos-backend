namespace Api.Configuration;

/// <summary>
/// Trusted-proxy allowlist for <c>X-Forwarded-*</c> resolution (NFR-012, SEC-004).
/// Empty by default: no proxy is trusted, so a spoofed <c>X-Forwarded-For</c> can't
/// masquerade as the client IP and defeat per-IP limiting or poison logs. When
/// deployed behind a CDN/proxy the operator lists its addresses/CIDRs here.
/// </summary>
public sealed class ForwardedHeadersConfig
{
    public const string SectionName = "ForwardedHeaders";

    /// <summary>
    /// Trusted proxy IP addresses (e.g. the CDN egress IPs). Empty ⇒ trust nobody.
    /// (Trusted CIDR networks can be added here when a concrete deploy topology exists.)
    /// </summary>
    public string[] KnownProxies { get; set; } = [];

    /// <summary>
    /// Number of upstream proxy hops to trust <em>without</em> pinning their IPs, for
    /// managed-edge hosts (e.g. Cloud Run) whose front-end addresses are dynamic but
    /// where the container is only reachable through that front end. 0 (default) ⇒
    /// strict: only the explicit <see cref="KnownProxies"/> allowlist is honoured
    /// (SEC-004). &gt;0 ⇒ trust that many immediate hops so <c>X-Forwarded-Proto</c>
    /// (fixes the HTTPS redirect behind edge TLS) and <c>X-Forwarded-For</c> (real
    /// client IP for per-IP limiting, SEC-003) are applied. Set to 1 on Cloud Run, 2
    /// if another proxy (e.g. Cloudflare) also fronts the API. Opt-in per deployment.
    /// </summary>
    public int TrustedProxyHops { get; set; }
}
