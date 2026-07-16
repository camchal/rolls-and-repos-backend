using System.Globalization;
using Application.Ports;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Api.Tests;

/// <summary>
/// Hosts the <em>real</em> composition root (<c>Program</c>) in-memory and swaps only
/// the GitHub port for a controllable fake — the blocklist, cache, handler, options
/// binding, ProblemDetails and status mapping are all the production wiring. A test
/// token is supplied so the fail-fast PAT check (SEC-002) is satisfied, and any
/// blocked ids are injected through configuration so the real <c>ConfigBlocklist</c>
/// is exercised (SEC-T-9).
/// </summary>
internal sealed class CharacterApiFactory : WebApplicationFactory<Program>
{
    private readonly IGitHubProfileProvider _provider;
    private readonly long[] _blockedAccountIds;
    private readonly string _environment;
    private readonly string _token;
    private readonly IReadOnlyDictionary<string, string?>? _settings;
    private readonly ILoggerProvider? _loggerProvider;

    public CharacterApiFactory(
        IGitHubProfileProvider provider,
        long[]? blockedAccountIds = null,
        string environment = "Development", // == Environments.Development (not a const, so inlined)
        string token = "test-token",        // "" forces the fail-fast PAT path (SEC-002)
        IReadOnlyDictionary<string, string?>? settings = null, // extra config (Cors/RateLimit/…)
        ILoggerProvider? loggerProvider = null)                // capture logs (SEC-T-1)
    {
        _provider = provider;
        _blockedAccountIds = blockedAccountIds ?? [];
        _environment = environment;
        _token = token;
        _settings = settings;
        _loggerProvider = loggerProvider;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);

        builder.ConfigureAppConfiguration((_, config) =>
        {
            // Added last, so it overrides any machine user-secret/env var — the token
            // seen by the app is exactly what the test declares (deterministic SEC-002).
            var settings = new Dictionary<string, string?>
            {
                ["GitHub:Token"] = _token,
            };

            for (var i = 0; i < _blockedAccountIds.Length; i++)
            {
                settings[$"Blocklist:BlockedAccountIds:{i}"] =
                    _blockedAccountIds[i].ToString(CultureInfo.InvariantCulture);
            }

            if (_settings is not null)
            {
                foreach (var (key, value) in _settings)
                {
                    settings[key] = value;
                }
            }

            config.AddInMemoryCollection(settings);
        });

        if (_loggerProvider is not null)
        {
            builder.ConfigureLogging(logging => logging.AddProvider(_loggerProvider));
        }

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IGitHubProfileProvider>();
            services.AddSingleton(_provider);
        });
    }
}
