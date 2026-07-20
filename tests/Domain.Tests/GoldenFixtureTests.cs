using System.IO;
using System.Text.Json;
using Domain;
using Domain.Entities;

namespace Domain.Tests;

/// <summary>
/// QA-1 / QA-2 / QA-3 - the golden-fixture harness. Every fixture's numeric-only
/// snapshot is run through <see cref="CharacterGenerator"/> and asserted against
/// its expected scores, tiers, class, level, overall rank, and version stamps.
/// </summary>
public sealed class GoldenFixtureTests
{
    private static readonly Ability[] CanonicalOrder =
        [Ability.Str, Ability.Dex, Ability.Con, Ability.Int, Ability.Wis, Ability.Cha];

    [Theory]
    [Trait("task", "QA-2")]
    [Trait("task", "QA-3")]
    [MemberData(nameof(GoldenFixtures.All), MemberType = typeof(GoldenFixtures))]
    public void Fixture_derives_the_expected_sheet(string fileName)
    {
        var fixture = GoldenFixtures.Load(fileName);

        var sheet = CharacterGenerator.Generate(fixture.Snapshot);

        Assert.Equal(fixture.Expected.Class, sheet.Class.ToString());
        Assert.Equal(fixture.Expected.Level, sheet.Level);
        Assert.Equal(fixture.Expected.OverallRank, sheet.OverallRank);

        // Version stamps must match the fixture's tags - a silent table/version drift fails here.
        Assert.Equal(fixture.CalibrationVersion, sheet.CalibrationVersion);
        Assert.Equal(fixture.RankVersion, sheet.RankVersion);

        // Abilities appear in canonical STR, DEX, CON, INT, WIS, CHA order.
        Assert.Equal(CanonicalOrder, sheet.Abilities.Select(a => a.Ability).ToArray());

        foreach (var ability in sheet.Abilities)
        {
            Assert.True(
                fixture.Expected.Abilities.TryGetValue(ability.Ability.ToString(), out var expected),
                $"Fixture '{fixture.Name}' is missing an expectation for {ability.Ability}.");

            Assert.Equal(expected!.Value, ability.Value);
            Assert.Equal(expected.TierIndex, ability.TierIndex);
            Assert.Equal(expected.Unmeasurable, ability.Unmeasurable); // FR-017
            Assert.Equal(expected.Partial, ability.Partial); // FR-018
            Assert.Equal(expected.Eternal, ability.Eternal); // FR-019
            Assert.InRange(ability.Value, 3, 20); // FR-011 - the sentinel keeps even unmeasurable in range
            Assert.False(string.IsNullOrWhiteSpace(ability.Explanation)); // FR-030 (honest even when unmeasurable)
        }
    }

    [Fact]
    [Trait("task", "QA-3")]
    public void Zero_activity_account_is_a_dignified_level_one_never_an_error()
    {
        // FR-003 / FR-013c / FR-023 / FR-054: an empty account is a valid, humble
        // adventurer - every score at the floor, Level 1, and the lowest tier (0),
        // which the backend labels with no shaming text (it emits only the index).
        var sheet = CharacterGenerator.Generate(new ProfileSnapshot { AccountId = 42 });

        Assert.All(sheet.Abilities, a => Assert.Equal(3, a.Value));
        Assert.All(sheet.Abilities, a => Assert.Equal(0, a.TierIndex));
        Assert.Equal(1, sheet.Level);
        Assert.Equal(0, sheet.OverallRank);
    }

    // NOTE: the Organization / bot → "personal profiles only" outcome (FR-005) is an
    // Application/Infrastructure boundary (BE-6 / the handler return a NotAPerson
    // result); such accounts never reach the pure Domain, so there is no Domain
    // fixture for it. The Domain's fairness obligation is the empty/floor case above.

    [Theory]
    [Trait("task", "QA-1")]
    [MemberData(nameof(GoldenFixtures.All), MemberType = typeof(GoldenFixtures))]
    public void Fixture_snapshot_is_anonymized_numeric_only(string fileName)
    {
        // PII-guard: a golden snapshot must contain only the numeric account id and
        // numeric metrics - no logins, names, avatars, emails, or any string that
        // could carry personal data (NFR-006, Constitution II). Booleans are permitted:
        // the only one is the `engagementUnmeasurable` measurability flag (FR-017/018),
        // which carries no PII. A string or object here still fails - which is exactly
        // why the "unmeasurable" state is a flag, not a value-object.
        string[] forbiddenKeys =
            ["login", "name", "avatar", "avatarurl", "email", "url", "bio", "company", "location"];

        var json = File.ReadAllText(Path.Combine(GoldenFixtures.Directory, fileName));
        using var document = JsonDocument.Parse(json);
        var snapshot = document.RootElement.GetProperty("snapshot");

        foreach (var property in snapshot.EnumerateObject())
        {
            Assert.DoesNotContain(property.Name.ToLowerInvariant(), forbiddenKeys);
            Assert.True(
                property.Value.ValueKind is JsonValueKind.Number or JsonValueKind.Null
                    or JsonValueKind.True or JsonValueKind.False,
                $"Fixture '{fileName}' snapshot field '{property.Name}' is {property.Value.ValueKind}; "
                + "snapshots must be numeric (with the boolean measurability flag as the only exception).");
        }
    }
}
