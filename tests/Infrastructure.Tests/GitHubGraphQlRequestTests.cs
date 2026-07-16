using System.Text;
using System.Text.Json;
using Infrastructure.GitHub;

namespace Infrastructure.Tests;

/// <summary>
/// SEC-T-2 — GraphQL parameterization (SEC-001). A hostile login must appear only as
/// the JSON-escaped <c>$login</c> variable; the query document is a byte-identical
/// constant, never rebuilt from input.
/// </summary>
public sealed class GitHubGraphQlRequestTests
{
    [Fact]
    [Trait("task", "SEC-T-2")]
    public void Login_appears_only_as_an_escaped_variable_never_in_the_query()
    {
        const string malicious = "\"} evil { injectedField __typename } #";

        var json = Encoding.UTF8.GetString(GitHubGraphQlRequest.SerializeBody(malicious));
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        // The query is exactly the constant document, unchanged by the input.
        Assert.Equal(GitHubGraphQlRequest.Document, root.GetProperty("query").GetString());

        // The login round-trips only inside variables, JSON-escaped.
        Assert.Equal(malicious, root.GetProperty("variables").GetProperty("login").GetString());

        // The injection payload never reaches the query text.
        Assert.DoesNotContain("injectedField", root.GetProperty("query").GetString());
        Assert.DoesNotContain("evil", GitHubGraphQlRequest.Document);
    }

    [Fact]
    [Trait("task", "SEC-T-2")]
    public void The_query_is_the_constant_embedded_operation()
    {
        Assert.StartsWith("query ProfileByLogin($login: String!)", GitHubGraphQlRequest.Document.TrimStart());
    }

    [Fact]
    [Trait("task", "SEC-T-13")]
    public void The_endpoint_is_a_constant_github_graphql_url()
    {
        Assert.Equal("https://api.github.com/graphql", GitHubGraphQlRequest.Endpoint);
    }
}
