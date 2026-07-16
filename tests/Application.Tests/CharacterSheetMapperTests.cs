using System.Reflection;
using Application;
using Domain;

namespace Application.Tests;

/// <summary>
/// BE-3 — the hand-written DTO projection and the wire contract's presentation
/// boundary (FR-030, FR-052, ADR-0011). ToDto must join the subject identity and
/// carry every derived field, and the DTO must never grow rank-presentation fields
/// (names, colors, effects) — those belong to the frontend theme map.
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

        var dto = CharacterSheetMapper.ToDto(sheet, 42, "octocat", "https://a/o.png");

        Assert.Equal(42, dto.AccountId);
        Assert.Equal("octocat", dto.Login);
        Assert.Equal("https://a/o.png", dto.AvatarUrl);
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
    }

    [Fact]
    [Trait("task", "BE-3")]
    public void Dto_emits_no_rank_presentation_fields()
    {
        // FR-052 / ADR-0011: the wire contract carries only tierIndex + versions —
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
