namespace Domain.Tests;

/// <summary>
/// QA-1/QA-2 — golden fixtures: fully-specified, numeric-only inputs mapped to an expected,
/// version-tagged sheet. The floor and ceiling cases have independently hand-verifiable
/// expectations (v=0 -> score 3 / Level 1; v=Cmax -> score 20 / Level 20).
/// </summary>
public sealed class GoldenFixtureTests
{
    private static readonly Ability[] Order =
        { Ability.STR, Ability.DEX, Ability.CON, Ability.INT, Ability.WIS, Ability.CHA };

    // An empty account: humble but valid (Constitution IV) — all 3s, Level 1, lowest tier.
    [Fact]
    [Trait("task", "QA-1")]
    public void Golden_floor_empty_account()
    {
        var sheet = CharacterGenerator.Default.Generate(new ProfileSnapshot(1000, 0, 0, 0, 0, 0, 0, 0, 0, 0));
        AssertSheet(sheet, new[] { 3, 3, 3, 3, 3, 3 }, CharacterClass.Wizard, level: 1, overallTier: 0);
    }

    // Every metric at its Cmax: all 20s, Level 20, top tier.
    [Fact]
    [Trait("task", "QA-2")]
    public void Golden_ceiling_maxed_account()
    {
        var c = CalibrationTable.Default;
        var snapshot = new ProfileSnapshot(2000,
            (int)c.Contributions, (int)c.DistinctLanguages, (int)c.AccountAgeDays,
            (int)c.LongestStreakDays, c.Stars, (int)c.WisActivity, 0, 0, (int)c.Followers);
        AssertSheet(CharacterGenerator.Default.Generate(snapshot), new[] { 20, 20, 20, 20, 20, 20 },
            CharacterClass.Wizard, level: 20, overallTier: 5);
    }

    private static void AssertSheet(CharacterSheet sheet, int[] expectedScores,
        CharacterClass expectedClass, int level, int overallTier)
    {
        Assert.Equal(expectedClass, sheet.Class);
        Assert.Equal(level, sheet.Level);
        Assert.Equal(overallTier, sheet.OverallTierIndex);
        Assert.Equal("v0-uncalibrated", sheet.CalibrationVersion);
        Assert.Equal("v0", sheet.RankVersion);
        for (var i = 0; i < Order.Length; i++)
        {
            Assert.Equal(expectedScores[i], sheet.Abilities.First(a => a.Ability == Order[i]).Value);
        }
    }
}
