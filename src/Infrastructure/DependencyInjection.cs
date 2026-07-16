using System.Net;
using Application.Ports;
using Infrastructure.Blocklist;
using Infrastructure.Caching;
using Infrastructure.GitHub;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace Infrastructure;

/// <summary>
/// BE-12/BE-13 — the Infrastructure composition module. The Api composition root
/// calls this to wire the outbound adapters behind their Application ports without
/// naming any concrete type itself. The GitHub token is bound from configuration
/// (user-secrets in dev, the <c>GitHub__Token</c> env var in prod) and
/// <em>fails fast at startup</em> if missing — it is never sourced from appsettings
/// and never logged (SEC-002). The GitHub client is a typed <see cref="HttpClient"/>
/// from the factory, wrapped in a Polly pipeline that retries only the transient
/// subset and honours <c>Retry-After</c>, never a 404 (SEC-011, NFR-008, FR-040).
/// </summary>
public static class DependencyInjection
{
    private const int MaxResponseBytes = 2 * 1024 * 1024; // 2 MiB fail-safe (SEC-011)

    public static IServiceCollection AddCharacterSheetInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        // Fail-fast on a missing PAT (SEC-002): startup throws rather than serving a
        // stream of Unavailable responses from an unauthenticated GraphQL endpoint.
        services.AddOptions<GitHubOptions>()
            .BindConfiguration(GitHubOptions.SectionName)
            .Validate(
                static o => !string.IsNullOrWhiteSpace(o.Token),
                "GitHub token is missing. Set it via user-secrets (dev) or the GitHub__Token "
                + "environment variable (prod) — never appsettings (SEC-002).")
            .ValidateOnStart();

        services.Configure<MemoryCharacterCacheOptions>(
            configuration.GetSection(MemoryCharacterCacheOptions.SectionName));
        services.Configure<BlocklistOptions>(
            configuration.GetSection(BlocklistOptions.SectionName));
        services.Configure<GitHubBudgetOptions>(
            configuration.GetSection(GitHubBudgetOptions.SectionName));

        // The Domain is time-free (ADR-0006); the one real clock lives here and is
        // injected into the adapter that stamps time-derived quantities.
        services.TryAddSingleton(TimeProvider.System);

        // Both hold process-lifetime state (the cache owns a MemoryCache; the
        // blocklist materializes its id set once) → singletons.
        services.AddSingleton<ICharacterCache, MemoryCharacterCache>();
        services.AddSingleton<IBlocklist, ConfigBlocklist>();

        // The scarce shared token quota is capped by a single process-wide guard
        // (ADR-0007); per-IP rotation can't push past it.
        services.AddSingleton<GitHubBudget>();

        services
            .AddHttpClient<GitHubGraphQlClient>(static client =>
            {
                // An overall cap across all retries; a fired timeout surfaces as a
                // TaskCanceledException the client already maps to Unavailable (FR-040).
                client.Timeout = TimeSpan.FromSeconds(15);
                client.MaxResponseContentBufferSize = MaxResponseBytes;
            })
            .AddResilienceHandler("github-graphql", static pipeline =>
                pipeline.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = 3,
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true,
                    // Retry only the transient subset: 5xx, 429, or a transport fault.
                    // 404 and every other 4xx are terminal — never retried (SEC-011).
                    ShouldHandle = static args => ValueTask.FromResult(IsTransient(args.Outcome)),
                    // Left at its default (true): the delay honours a Retry-After header
                    // when GitHub sends one (SEC-011, NFR-008).
                }));

        // The port the handler sees is the budget-guarded decorator around the client.
        services.AddTransient<IGitHubProfileProvider>(static sp => new BudgetedGitHubProfileProvider(
            sp.GetRequiredService<GitHubGraphQlClient>(),
            sp.GetRequiredService<GitHubBudget>()));

        return services;
    }

    private static bool IsTransient(Outcome<HttpResponseMessage> outcome)
    {
        if (outcome.Exception is HttpRequestException)
        {
            return true;
        }

        var status = (int?)outcome.Result?.StatusCode;
        return status is (int)HttpStatusCode.TooManyRequests or (>= 500 and <= 599);
    }
}
