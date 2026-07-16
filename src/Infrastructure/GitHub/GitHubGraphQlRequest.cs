using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Infrastructure.GitHub;

/// <summary>
/// BE-7 / SEC-001 / SEC-014 — builds the single outbound GraphQL request. The
/// endpoint is a compile-time constant (SSRF designed out) and the query is a
/// constant embedded document; the login is injected <em>only</em> as the
/// STJ-escaped <c>$login</c> variable, never interpolated into the query text.
/// </summary>
internal static class GitHubGraphQlRequest
{
    /// <summary>The only host this service ever calls (SEC-014). Never user-derived.</summary>
    public const string Endpoint = "https://api.github.com/graphql";

    /// <summary>The constant query document, loaded once from the embedded resource.</summary>
    public static readonly string Document = LoadDocument();

    private static readonly JsonSerializerOptions Json = new();

    public static HttpRequestMessage Build(string login, GitHubOptions options)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new ByteArrayContent(SerializeBody(login)),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {options.Token}");
        request.Headers.UserAgent.ParseAdd(options.UserAgent);
        request.Headers.Accept.ParseAdd("application/json");
        return request;
    }

    /// <summary>Serialize the request body. Exposed for the parameterization test (SEC-T-2).</summary>
    public static byte[] SerializeBody(string login) =>
        JsonSerializer.SerializeToUtf8Bytes(new Body(Document, new Variables(login)), Json);

    private static string LoadDocument()
    {
        var assembly = typeof(GitHubGraphQlRequest).Assembly;
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("ProfileByLogin.graphql", StringComparison.Ordinal));

        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException("Embedded GraphQL query document is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal sealed record Body(
        [property: JsonPropertyName("query")] string Query,
        [property: JsonPropertyName("variables")] Variables Variables);

    internal sealed record Variables(
        [property: JsonPropertyName("login")] string Login);
}
