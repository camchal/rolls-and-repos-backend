using System.IO;
using System.Text.Json;
using Domain;

namespace Domain.Tests;

/// <summary>
/// QA-1 — the golden-fixture schema and loader (NFR-006). A fixture is an
/// anonymized, numeric-only, version-tagged <see cref="ProfileSnapshot"/> paired
/// with the exact expected derived facts. Fixtures live as JSON beside the test
/// assembly so they read as data, and a PII-guard test asserts they stay
/// numeric-only.
/// </summary>
public sealed record GoldenFixture
{
    public required string Name { get; init; }

    public string? Description { get; init; }

    public required string CalibrationVersion { get; init; }

    public required string RankVersion { get; init; }

    public required ProfileSnapshot Snapshot { get; init; }

    public required ExpectedSheet Expected { get; init; }
}

public sealed record ExpectedSheet
{
    public required string Class { get; init; }

    public required int Level { get; init; }

    public required int OverallRank { get; init; }

    public required IReadOnlyDictionary<string, ExpectedAbility> Abilities { get; init; }
}

public sealed record ExpectedAbility
{
    public required int Value { get; init; }

    public required int TierIndex { get; init; }

    /// <summary>Beyond measure (FR-017). Optional — defaults false, so existing fixtures are unchanged.</summary>
    public bool Unmeasurable { get; init; }

    /// <summary>Measured from a subset of metrics, e.g. CON from age alone (FR-018). Optional, defaults false.</summary>
    public bool Partial { get; init; }

    /// <summary>Streak filled the window so its true length is unmeasurable (FR-019). Optional, defaults false.</summary>
    public bool Eternal { get; init; }
}

public static class GoldenFixtures
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static string Directory => Path.Combine(AppContext.BaseDirectory, "Fixtures");

    public static IEnumerable<string> FilePaths() =>
        System.IO.Directory.EnumerateFiles(Directory, "*.json", SearchOption.AllDirectories);

    /// <summary>xUnit member data: one row per fixture file, keyed by file name for readable test output.</summary>
    public static IEnumerable<object[]> All() =>
        FilePaths().Select(path => new object[] { Path.GetFileName(path) });

    public static GoldenFixture Load(string fileName)
    {
        var path = Path.Combine(Directory, fileName);
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<GoldenFixture>(json, Options)
            ?? throw new InvalidOperationException($"Fixture '{fileName}' deserialized to null.");
    }
}
