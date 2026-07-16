namespace Api.Configuration;

/// <summary>
/// CORS policy config (NFR-011, SEC-009). An explicit origin allowlist, empty by
/// default — no browser origin is allowed until one is configured, and credentials
/// are never enabled. Populated from the <c>Cors</c> section (dev origins live in
/// appsettings.Development.json; the deployed frontend origin comes from prod config).
/// </summary>
public sealed class CorsOptions
{
    public const string SectionName = "Cors";

    public const string PolicyName = "frontend";

    public string[] AllowedOrigins { get; set; } = [];
}
