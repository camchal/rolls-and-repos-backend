using System.Text.Json;
using Application.Ports;
using Microsoft.Extensions.Options;

namespace Infrastructure.GitHub;

/// <summary>
/// BE-7 — the <see cref="IGitHubProfileProvider"/> adapter (DR-001/002/003). It
/// makes exactly one POST to the constant GraphQL endpoint (SEC-014), sending the
/// login only as the <c>$login</c> variable (SEC-001) with the service token and a
/// User-Agent. Control-flow outcomes (NotFound / non-User / Unavailable) are
/// returned, never thrown (ADR-0004, FR-040): any transport failure, non-success
/// status, over-sized or over-deep body, or GraphQL <c>errors[]</c> maps to
/// Unavailable. The token is never logged. The response is read behind a byte cap
/// and parsed with a bounded JSON depth (SEC-006/SEC-011).
/// </summary>
public sealed class GitHubGraphQlClient : IGitHubProfileProvider
{
    private const int MaxResponseBytes = 2 * 1024 * 1024; // 2 MiB fail-safe (SEC-011)
    private const int MaxJsonDepth = 32;                  // bounded depth (SEC-006)

    private static readonly JsonSerializerOptions ResponseJson = new() { MaxDepth = MaxJsonDepth };

    private readonly HttpClient _http;
    private readonly TimeProvider _clock;
    private readonly GitHubOptions _options;

    public GitHubGraphQlClient(HttpClient http, TimeProvider clock, IOptions<GitHubOptions> options)
    {
        _http = http;
        _clock = clock;
        _options = options.Value;
    }

    public async Task<ProfileFetchOutcome> FetchAsync(string login, CancellationToken cancellationToken = default)
    {
        using var request = GitHubGraphQlRequest.Build(login, _options);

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
            return ProfileFetchOutcome.Unavailable.Instance;
        }
        catch (TaskCanceledException)
        {
            return ProfileFetchOutcome.Unavailable.Instance; // HttpClient timeout
        }

        using (response)
        {
            // 5xx / 429 / 403 / 401 alike: never crash the request (FR-040); Polly (BE-13)
            // owns retry/backoff on the retryable subset.
            if (!response.IsSuccessStatusCode)
            {
                return ProfileFetchOutcome.Unavailable.Instance;
            }

            var payload = await ReadCappedAsync(response, cancellationToken).ConfigureAwait(false);
            if (payload is null)
            {
                return ProfileFetchOutcome.Unavailable.Instance; // over-sized body
            }

            GraphQlResponse? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<GraphQlResponse>(payload, ResponseJson);
            }
            catch (JsonException)
            {
                return ProfileFetchOutcome.Unavailable.Instance; // malformed or over-deep (SEC-006)
            }

            return parsed is null
                ? ProfileFetchOutcome.Unavailable.Instance
                : GitHubResponseMapper.Map(parsed, _clock.GetUtcNow());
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
}
