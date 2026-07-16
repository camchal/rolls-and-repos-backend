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
}
