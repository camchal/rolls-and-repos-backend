using System.Net;
using System.Threading.RateLimiting;
using Api.Configuration;
using Api.Endpoints;
using Application;
using Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.Options;
using AspNetCorsOptions = Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions;

var builder = WebApplication.CreateBuilder(args);

// Bind the hardening options from configuration. Binding is deferred (read when the
// options are first resolved), so test/host config layered in after this point still
// takes effect.
builder.Services.Configure<CorsOptions>(builder.Configuration.GetSection(CorsOptions.SectionName));
builder.Services.Configure<RateLimitOptions>(builder.Configuration.GetSection(RateLimitOptions.SectionName));
builder.Services.Configure<ForwardedHeadersConfig>(builder.Configuration.GetSection(ForwardedHeadersConfig.SectionName));

// RFC-7807 ProblemDetails for every error path, including the 500 (SEC-007).
builder.Services.AddProblemDetails();

// BE-17: OpenAPI document generation (mapped only outside Production, below — SEC-026).
// The document is the published FE↔BE contract (Phase 6): stable title/version so the
// generated client types have a fixed identity.
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "Rolls & Repos API";
    document.Info.Version = "v1";
    document.Info.Description = "Turns a public GitHub profile into a D&D character sheet.";
    return Task.CompletedTask;
}));

// SEC-004: resolve the real client IP behind a proxy via an explicit allowlist. With
// no known proxies (the default) a spoofed X-Forwarded-For is ignored, so it can't
// defeat per-IP limiting or poison logs.
builder.Services.AddOptions<ForwardedHeadersOptions>().Configure<IOptions<ForwardedHeadersConfig>>((options, allowlist) =>
{
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Clear();

    // Managed-edge mode (Cloud Run et al.): the container is only reachable through the
    // platform's own front end, whose IPs are dynamic. Leaving Known* empty makes the
    // middleware skip the source-IP check and trust exactly TrustedProxyHops immediate
    // hops — enough to honour X-Forwarded-Proto (kills the HTTPS-redirect loop behind
    // edge TLS) and X-Forwarded-For (real client IP for per-IP limiting, SEC-003). A
    // deliberate, bounded relaxation of SEC-004, opt-in per deployment and never on by
    // default (SEC-T-5 still holds when TrustedProxyHops == 0).
    if (allowlist.Value.TrustedProxyHops > 0)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = allowlist.Value.TrustedProxyHops;
        return;
    }

    var trustedProxies = new List<IPAddress>();
    foreach (var proxy in allowlist.Value.KnownProxies)
    {
        if (IPAddress.TryParse(proxy, out var address))
        {
            trustedProxies.Add(address);
        }
    }

    if (trustedProxies.Count == 0)
    {
        // No trusted proxy configured ⇒ never honour X-Forwarded-*. (An *empty*
        // allowlist would otherwise mean "trust every proxy" in this middleware, so a
        // spoofed X-Forwarded-For could masquerade as the client IP — SEC-004.)
        options.ForwardedHeaders = ForwardedHeaders.None;
        return;
    }

    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var address in trustedProxies)
    {
        options.KnownProxies.Add(address);
    }
});

// Deterministic target for HTTPS redirection (so it redirects rather than no-op'ing
// when no server address is known); the middleware itself is wired non-dev only.
builder.Services.Configure<HttpsRedirectionOptions>(options => options.HttpsPort = 443);

// SEC-009: an explicit CORS origin allowlist, no credentials. An empty allowlist
// admits no browser origin. Configured through options so it reads the final config.
builder.Services.AddCors();
builder.Services.AddOptions<AspNetCorsOptions>().Configure<IOptions<CorsOptions>>((cors, allowlist) =>
    cors.AddPolicy(CorsOptions.PolicyName, policy =>
    {
        if (allowlist.Value.AllowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowlist.Value.AllowedOrigins).AllowAnyHeader().AllowAnyMethod();
        }
        // Deliberately never AllowCredentials() (SEC-009).
    }));

// SEC-003 (layer 1): a per-IP fixed window on the endpoint plus a global concurrency
// cap. The scarce shared token quota is capped separately by the outbound-budget
// guard (Infrastructure), so IP rotation can't drain it (ADR-0007).
builder.Services.AddRateLimiter(limiter =>
{
    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    limiter.AddPolicy(RateLimitOptions.PerIpPolicy, context =>
    {
        var options = context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;
        return RateLimitPartition.GetFixedWindowLimiter(
            ClientKey(context),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = options.PermitPerWindow,
                Window = options.Window,
                QueueLimit = options.QueueLimit,
            });
    });

    limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var options = context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;
        return RateLimitPartition.GetConcurrencyLimiter(
            "global",
            _ => new ConcurrencyLimiterOptions
            {
                PermitLimit = options.GlobalConcurrencyLimit,
                QueueLimit = 0,
            });
    });
});

// Infrastructure adapters + fail-fast PAT (SEC-002); Application use case (ADR-0010).
builder.Services.AddCharacterSheetInfrastructure(builder.Configuration);
builder.Services.AddScoped<GenerateCharacterSheetHandler>();

var app = builder.Build();

// Resolve the real client IP before anything (limiter, logging) reads it (SEC-004).
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler();  // generic ProblemDetails 500, no leak (SEC-007)
    app.UseHsts();              // SEC-008
    app.UseHttpsRedirection();  // SEC-008
}

app.UseCors(CorsOptions.PolicyName);
app.UseRateLimiter();

// BE-17: liveness probe (always on) + OpenAPI document (never in Production, SEC-026).
app.MapGet("/health", () => Results.Ok(new { status = "ok" }))
    .WithName("Health")
    .ExcludeFromDescription();

// App version (lockstep with the frontend) from the assembly — set by the single
// <Version> in Directory.Build.props (CONTRIBUTING.md). Public, unauthenticated.
var appVersion = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
app.MapGet("/version", () => Results.Ok(new { version = appVersion }))
    .WithName("Version")
    .ExcludeFromDescription();

if (!app.Environment.IsProduction())
{
    app.MapOpenApi();
}

app.MapCharacterEndpoints();

app.Run();

// Partition per-IP limiting and logging on the resolved connection IP — never a
// client-supplied header (SEC-004).
static string ClientKey(HttpContext context) =>
    context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

// Exposed so the integration tests can host the real composition root
// (WebApplicationFactory<Program>). It carries no behaviour of its own.
public partial class Program;
