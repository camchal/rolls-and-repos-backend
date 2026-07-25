using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Application.Ports;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.GitHub;

/// <summary>
/// BE-7 - the <see cref="IGitHubProfileProvider"/> adapter (DR-001/002/003). It POSTs to
/// the constant GraphQL endpoint (SEC-014), sending the login only as the <c>$login</c>
/// variable (SEC-001) plus a server-computed 12-month <c>$from</c>/<c>$to</c> window,
/// with the service token and a User-Agent. Control-flow outcomes (NotFound / non-User /
/// Unavailable) are returned, never thrown (ADR-0004, FR-040): any transport failure,
/// non-success status, over-sized or over-deep body, or GraphQL <c>errors[]</c> maps to
/// Unavailable. The token is never logged; the response is read behind a byte cap and a
/// bounded JSON depth (SEC-006/SEC-011).
///
/// <para>DR-005 - resource-limit fallback: hyper-active accounts make GitHub reject the
/// full query with HTTP 200 + <c>RESOURCE_LIMITS_EXCEEDED</c> and null data. On exactly
/// that signal the client issues ONE reduced query (a strict subset) and maps a still-valid,
/// engagement-unmeasurable snapshot. The second call reserves its own budget slot (SEC-003)
/// so per-IP rotation cannot use the fallback to double outbound spend; the reduced response
/// can never itself trigger another fallback (terminal).</para>
/// </summary>
public sealed class GitHubGraphQlClient : IGitHubProfileProvider
{
    private const int MaxResponseBytes = 2 * 1024 * 1024; // 2 MiB fail-safe (SEC-011)
    private const int MaxJsonDepth = 32;                  // bounded depth (SEC-006)

    private static readonly JsonSerializerOptions ResponseJson = new() { MaxDepth = MaxJsonDepth };

    private readonly HttpClient _http;
    private readonly TimeProvider _clock;
    private readonly GitHubOptions _options;
    private readonly GitHubBudget _budget;
    private readonly ILogger<GitHubGraphQlClient> _logger;

    public GitHubGraphQlClient(
        HttpClient http,
        TimeProvider clock,
        IOptions<GitHubOptions> options,
        GitHubBudget budget,
        ILogger<GitHubGraphQlClient> logger)
    {
        _http = http;
        _clock = clock;
        _options = options.Value;
        _budget = budget;
        _logger = logger;
    }

    public async Task<ProfileFetchOutcome> FetchAsync(string login, CancellationToken cancellationToken = default)
    {
        // Capture "now" once (ADR-0006): the same instant builds the 12-month window AND
        // resolves account age in the mapper, so the whole fetch is one reproducible tick.
        var now = _clock.GetUtcNow();
        var from = now.AddYears(-1);

        var primary = await TrySendAsync(login, from, now, reduced: false, cancellationToken).ConfigureAwait(false);
        if (primary is null)
        {
            return ProfileFetchOutcome.Unavailable.Instance;
        }

        if (!GitHubResponseMapper.IsResourceLimited(primary))
        {
            return GitHubResponseMapper.Map(primary, now, reduced: false);
        }

        // DR-005 - the account is too active for the full query. Reserve a second budget
        // slot (SEC-003); if the budget is spent, degrade to Unavailable rather than spend
        // unbudgeted quota. The login is logged only as a short hash (SEC-010).
        var budgeted = _budget.TryAcquire();
        // Debug, not Information: this fires per hyper-active account and is diagnostic
        // detail, not an operational signal - it stays off in Production's Warning-default
        // log level so it can't add per-request volume (SEC-003). The login is only ever a
        // short hash, never cleartext (SEC-010).
        _logger.LogDebug(
            "GitHub resource limit exceeded; using reduced query. user {UserHash} fallbackBudgetAcquired {Acquired}",
            HashLogin(login), budgeted);

        if (!budgeted)
        {
            return ProfileFetchOutcome.Unavailable.Instance;
        }

        var reduced = await TrySendAsync(login, from, now, reduced: true, cancellationToken).ConfigureAwait(false);
        return reduced is null
            ? ProfileFetchOutcome.Unavailable.Instance
            : GitHubResponseMapper.Map(reduced, now, reduced: true);
    }

    /// <summary>
    /// Send one request and parse it. Returns the parsed <see cref="GraphQlResponse"/>, or
    /// <c>null</c> for any outcome the caller should treat as Unavailable (transport failure,
    /// non-success status, over-sized/over-deep/malformed body). A real caller cancellation
    /// is rethrown - it is not a fetch outcome.
    /// </summary>
    private async Task<GraphQlResponse?> TrySendAsync(
        string login, DateTimeOffset from, DateTimeOffset to, bool reduced, CancellationToken cancellationToken)
    {
        using var request = GitHubGraphQlRequest.Build(login, _options, from, to, reduced);

        HttpResponseMessage response;
        try
        {
            response = await _http
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // a real caller cancellation is not an outcome
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException)
        {
            return null; // HttpClient timeout
        }

        using (response)
        {
            // 5xx / 429 / 403 / 401 alike: never crash the request (FR-040); Polly (BE-13)
            // owns retry/backoff on the retryable subset.
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var payload = await ReadCappedAsync(response, cancellationToken).ConfigureAwait(false);
            if (payload is null)
            {
                return null; // over-sized body
            }

            try
            {
                return JsonSerializer.Deserialize<GraphQlResponse>(payload, ResponseJson);
            }
            catch (JsonException)
            {
                return null; // malformed or over-deep (SEC-006)
            }
        }
    }

    /// <summary>Read the body but never buffer more than the cap (SEC-011); over-cap ⇒ null.</summary>
    private static async Task<byte[]?> ReadCappedAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];

        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaxResponseBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    /// <summary>A short, stable correlation hash of the login for logs - never the login
    /// itself, never the token or any payload (SEC-010, NFR-012).</summary>
    private static string HashLogin(string login)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(login.Trim().ToLowerInvariant()));
        return Convert.ToHexString(hash.AsSpan(0, 4));
    }
}
