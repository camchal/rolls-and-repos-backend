namespace Api.Configuration;

/// <summary>
/// Per-IP rate-limit + global concurrency config (NFR-010, SEC-003, ADR-0007). The
/// per-IP fixed window stops a single-source abuser; the global concurrency cap
/// bounds total in-flight work. The scarce shared token quota is capped separately
/// by the outbound-budget guard (Infrastructure), so IP rotation can't drain it.
/// </summary>
public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimit";

    public const string PerIpPolicy = "per-ip";

    /// <summary>Requests permitted per IP per <see cref="Window"/>.</summary>
    public int PermitPerWindow { get; set; } = 30;

    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Requests queued once the per-IP permit is spent (0 = reject immediately).</summary>
    public int QueueLimit { get; set; }

    /// <summary>Max concurrent in-flight requests across all callers.</summary>
    public int GlobalConcurrencyLimit { get; set; } = 100;
}
