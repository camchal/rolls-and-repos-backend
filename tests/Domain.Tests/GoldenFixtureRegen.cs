using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Domain;

namespace Domain.Tests;

/// <summary>
/// QA-2 - golden-fixture regenerator. Recomputes every fixture's expected sheet from the
/// current <see cref="CharacterGenerator"/> (i.e. the current calibration + rank tables)
/// and rewrites it in place, preserving the fixture's name, description and snapshot. It
/// is a no-op unless <c>UPDATE_GOLDEN=1</c>, so it lives beside the pinning tests: after
/// an intentional ceiling/rank change, run
/// <c>UPDATE_GOLDEN=1 dotnet test --filter GoldenFixtureRegen</c>, review the diff, and
/// commit. Mirrors the <c>UPDATE_CONTRACT</c> flow for the OpenAPI contract.
/// </summary>
public sealed class GoldenFixtureRegen
{
    private static readonly JsonSerializerOptions Read = new() { PropertyNameCaseInsensitive = true };

    [Fact]
    [Trait("task", "QA-2")]
    public void Regenerate_expected_sheets_when_requested()
    {
        if (Environment.GetEnvironmentVariable("UPDATE_GOLDEN") != "1")
        {
            return;
        }

        foreach (var path in Directory.EnumerateFiles(SourceFixtureDirectory(), "*.json"))
        {
            var text = File.ReadAllText(path);
            var fixture = JsonSerializer.Deserialize<GoldenFixture>(text, Read)!;
            var sheet = CharacterGenerator.Generate(fixture.Snapshot);

            var root = JsonNode.Parse(text)!.AsObject();
            root["calibrationVersion"] = sheet.CalibrationVersion;
            root["rankVersion"] = sheet.RankVersion;

            var abilities = new JsonObject();
            foreach (var a in sheet.Abilities)
            {
                var node = new JsonObject { ["value"] = a.Value, ["tierIndex"] = a.TierIndex };
                if (a.Unmeasurable) node["unmeasurable"] = true;
                if (a.Partial) node["partial"] = true;
                if (a.Eternal) node["eternal"] = true;
                abilities[a.Ability.ToString()] = node;
            }

            root["expected"] = new JsonObject
            {
                ["class"] = sheet.Class.ToString(),
                ["level"] = sheet.Level,
                ["overallRank"] = sheet.OverallRank,
                ["abilities"] = abilities,
            };

            File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
        }
    }

    private static string SourceFixtureDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RollsAndRepos.slnx")))
        {
            dir = dir.Parent;
        }

        var root = dir?.FullName ?? throw new InvalidOperationException("Could not locate the repository root.");
        return Path.Combine(root, "tests", "Domain.Tests", "Fixtures");
    }
}
