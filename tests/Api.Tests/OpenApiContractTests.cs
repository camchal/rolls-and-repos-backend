using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Api.Tests;

/// <summary>
/// CONTRACT (Phase 6) — the published OpenAPI document is the FE↔BE contract. This
/// pins it to a committed artifact (<c>contract/openapi.v1.json</c>) so the frontend
/// can generate its <c>types.ts</c> from a stable file, and fails if the code and the
/// committed contract drift apart. Set <c>UPDATE_CONTRACT=1</c> to refresh the file
/// after an intentional API change (see <c>scripts/update-contract.sh</c>).
/// </summary>
public sealed class OpenApiContractTests
{
    [Fact]
    [Trait("task", "CONTRACT")]
    public async Task The_published_openapi_contract_matches_the_code()
    {
        var live = await FetchLiveDocumentAsync();
        var contractPath = ContractFilePath();

        if (Environment.GetEnvironmentVariable("UPDATE_CONTRACT") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(contractPath)!);
            await File.WriteAllTextAsync(contractPath, live);
            return;
        }

        Assert.True(File.Exists(contractPath),
            $"Missing contract at {contractPath}. Generate it with `UPDATE_CONTRACT=1 dotnet test`.");

        var committed = Canonicalize(await File.ReadAllTextAsync(contractPath));

        Assert.True(
            committed == live,
            "OpenAPI contract drift: the committed contract/openapi.v1.json no longer matches the code. "
            + "Review the change, then refresh it with `UPDATE_CONTRACT=1 dotnet test --filter OpenApiContract` "
            + "(or scripts/update-contract.sh).");
    }

    private static async Task<string> FetchLiveDocumentAsync()
    {
        // Development so the OpenAPI endpoint is mapped (it is 404 in Production, SEC-026).
        var provider = new FakeGitHubProfileProvider(Outcomes.User(1));
        using var factory = new CharacterApiFactory(provider, environment: "Development");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");
        response.EnsureSuccessStatusCode();
        return Canonicalize(await response.Content.ReadAsStringAsync());
    }

    // Re-serialize with stable, indented, human-readable formatting so comparison
    // ignores insignificant whitespace and the committed file stays diff-friendly. The
    // request-derived `servers` block is dropped — it is the host the doc was fetched
    // from (non-deterministic) and is not part of the type contract; the frontend sets
    // its own base URL.
    private static string Canonicalize(string json)
    {
        var node = JsonNode.Parse(json)!;
        if (node is JsonObject document)
        {
            document.Remove("servers");
        }

        return node.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        });
    }

    private static string ContractFilePath() =>
        Path.Combine(RepositoryRoot(), "contract", "openapi.v1.json");

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RollsAndRepos.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Could not locate the repository root.");
    }
}
