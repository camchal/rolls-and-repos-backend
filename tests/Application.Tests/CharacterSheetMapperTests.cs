using System.Reflection;
using Application;
using Domain;

namespace Application.Tests;

/// <summary>
/// BE-3 - the hand-written DTO projection and the wire contract's presentation
/// boundary (FR-030, FR-052, ADR-0011). ToDto must join the subject identity and
/// carry every derived field, and the DTO must never grow rank-presentation fields
/// (names, colors, effects) - those belong to the frontend theme map.
/// </summary>
public sealed class CharacterSheetMapperTests
{
    [Fact]
    [Trait("task", "BE-3")]
    public void ToDto_joins_identity_and_projects_every_field()
    {
        var sheet = CharacterGenerator.Generate(new ProfileSnapshot
        {
            AccountId = 42,
            ContributionsLastYear = 3232,
            DistinctLanguages = 9,
            AccountAgeDays = 3432,
            LongestStreakDays = 127,
            StarsTop100 = 2005,
            PullRequests = 259,
            ReviewsAndIssues = 331,
            Followers = 364,
        });

        var dto = CharacterSheetMapper.ToDto(sheet, 42, "octocat", "https://a/o.png", "Ship it.");

        Assert.Equal(42, dto.AccountId);
        Assert.Equal("octocat", dto.Login);
        Assert.Equal("https://a/o.png", dto.AvatarUrl);
        Assert.Equal("Ship it.", dto.Bio);
        Assert.Equal(sheet.Class.ToString(), dto.Class);
        Assert.Equal(sheet.Level, dto.Level);
        Assert.Equal(sheet.OverallRank, dto.OverallRank);
        Assert.Equal(sheet.CalibrationVersion, dto.CalibrationVersion);
        Assert.Equal(sheet.RankVersion, dto.RankVersion);
        Assert.Equal(6, dto.Abilities.Count);

        // Enum outputs are projected to their stable member names; tierIndex is preserved.
        var strength = dto.Abilities[0];
        Assert.Equal("Str", strength.Ability);
        Assert.Equal(sheet.Abilities[0].Value, strength.Value);
        Assert.Equal(sheet.Abilities[0].DrivingMetric.ToString(), strength.DrivingMetric);
        Assert.Equal(sheet.Abilities[0].TierIndex, strength.TierIndex);
        Assert.False(string.IsNullOrWhiteSpace(strength.Explanation));

        // A single-metric ability has raw tier bands and no per-ingredient breakdown.
        Assert.NotNull(strength.TierValueThresholds);
        Assert.Null(strength.Components);

        // CON is a blend (FR-013b): no single band set, but a per-ingredient breakdown of
        // account age + longest streak, each with its own value and bands (FR-030).
        var con = dto.Abilities.Single(a => a.Ability == "Con");
        Assert.Null(con.TierValueThresholds);
        Assert.NotNull(con.Components);
        Assert.Equal(2, con.Components!.Count);
        Assert.Equal("AccountAgeDays", con.Components[0].Metric);
        Assert.Equal(3432, con.Components[0].Value);
        Assert.Equal(6, con.Components[0].TierValueThresholds.Count);
        Assert.Equal("LongestStreakDays", con.Components[1].Metric);
        Assert.Equal(127, con.Components[1].Value);
    }

    [Fact]
    [Trait("task", "BE-3")]
    public void Bio_is_optional_and_defaults_to_null()
    {
        // A profile with no bio carries null (GitHub returns null/empty); the addition is
        // additive, so omitting it must not fabricate a value. The empty-state copy is a
        // frontend concern (ADR-0011).
        var sheet = CharacterGenerator.Generate(new ProfileSnapshot { AccountId = 1, ContributionsLastYear = 10 });

        var dto = CharacterSheetMapper.ToDto(sheet, 1, "octocat", "https://a/o.png");

        Assert.Null(dto.Bio);
    }

    [Fact]
    [Trait("task", "BE-3")]
    public void Dto_emits_no_rank_presentation_fields()
    {
        // FR-052 / ADR-0011: the wire contract carries only tierIndex + versions -
        // never tier names, colors, gradients, or effects.
        string[] forbidden = ["color", "colour", "gradient", "effect", "theme", "tiername", "rankname"];

        AssertNoForbiddenMembers(typeof(CharacterSheetDto), forbidden);
        AssertNoForbiddenMembers(typeof(AbilityScoreDto), forbidden);
    }

    private static void AssertNoForbiddenMembers(Type type, string[] forbidden)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var lower = property.Name.ToLowerInvariant();
            Assert.DoesNotContain(forbidden, term => lower.Contains(term));
        }
    }
}
