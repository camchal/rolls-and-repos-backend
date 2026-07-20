using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Infrastructure.GitHub;

/// <summary>
/// BE-7 / SEC-001 / SEC-014 - builds the single outbound GraphQL request. The
/// endpoint is a compile-time constant (SSRF designed out) and each query is a
/// constant embedded document; the login is injected <em>only</em> as the
/// STJ-escaped <c>$login</c> variable, never interpolated into the query text. The
/// 12-month window (DR-003) is passed as server-computed <c>$from</c>/<c>$to</c>
/// variables - also bound, never string-built. The reduced document (DR-005) is the
/// resource-limit fallback: a strict subset selected by a flag, still a constant.
/// </summary>
internal static class GitHubGraphQlRequest
{
    /// <summary>The only host this service ever calls (SEC-014). Never user-derived.</summary>
    public const string Endpoint = "https://api.github.com/graphql";

    /// <summary>The full constant query document, loaded once from the embedded resource.</summary>
    public static readonly string Document = LoadDocument("ProfileByLogin.graphql");

    /// <summary>The reduced constant query document (DR-005) - drops the engagement totals
    /// and the daily calendar that trip GitHub's per-query resource limit on hyper-active
    /// accounts; keeps identity, followers, repos+stars, and the calendar total.</summary>
    public static readonly string ReducedDocument = LoadDocument("ProfileByLoginReduced.graphql");

    private static readonly JsonSerializerOptions Json = new();

    public static HttpRequestMessage Build(
        string login, GitHubOptions options, DateTimeOffset from, DateTimeOffset to, bool reduced)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new ByteArrayContent(SerializeBody(login, from, to, reduced)),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {options.Token}");
        request.Headers.UserAgent.ParseAdd(options.UserAgent);
        request.Headers.Accept.ParseAdd("application/json");
        return request;
    }

    /// <summary>Serialize the request body. Exposed for the parameterization test (SEC-T-2).</summary>
    public static byte[] SerializeBody(string login, DateTimeOffset from, DateTimeOffset to, bool reduced = false) =>
        JsonSerializer.SerializeToUtf8Bytes(
            new Body(reduced ? ReducedDocument : Document, new Variables(login, from, to)), Json);

    private static string LoadDocument(string fileName)
    {
        var assembly = typeof(GitHubGraphQlRequest).Assembly;
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith(fileName, StringComparison.Ordinal));

        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Embedded GraphQL query document '{fileName}' is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal sealed record Body(
        [property: JsonPropertyName("query")] string Query,
        [property: JsonPropertyName("variables")] Variables Variables);

    internal sealed record Variables(
        [property: JsonPropertyName("login")] string Login,
        [property: JsonPropertyName("from")] DateTimeOffset From,
        [property: JsonPropertyName("to")] DateTimeOffset To);
}
