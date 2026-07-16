using System.Reflection;
using Domain;
using Domain.Entities;
using Domain.Ranking;
using Domain.Services;

namespace Domain.Tests;

/// <summary>
/// DOM-4 / DOM-12 / QA-6 — tier bucketing, the version stamp, and the
/// score/rank/look separation (FR-050, FR-052, FR-055, FR-056, ADR-0011).
/// </summary>
public sealed class RankTests
{
    private static readonly RankThresholdTable Table = RankThresholdTable.Default;

    [Fact]
    [Trait("task", "QA-6")]
    public void Default_table_is_versioned_and_tier_count_equals_its_length()
    {
        Assert.Equal("v0", Table.RankVersion);
        Assert.Equal(Table.LowerBounds.Count, Table.TierCount); // FR-056
        Assert.Equal(6, Table.TierCount);
    }

    [Fact]
    [Trait("task", "QA-6")]
    public void Default_thresholds_are_strictly_ascending()
    {
        for (var i = 1; i < Table.LowerBounds.Count; i++)
        {
            Assert.True(Table.LowerBounds[i] > Table.LowerBounds[i - 1], "Thresholds must strictly ascend.");
        }
    }

    [Theory]
    [Trait("task", "QA-6")]
    [InlineData(3, 0)]
    [InlineData(7, 0)]
    [InlineData(8, 1)]
    [InlineData(10, 1)]
    [InlineData(11, 2)]
    [InlineData(13, 2)]
    [InlineData(14, 3)]
    [InlineData(16, 3)]
    [InlineData(17, 4)]
    [InlineData(19, 4)]
    [InlineData(20, 5)]
    public void Score_buckets_into_the_expected_tier(int score, int expectedTier)
    {
        Assert.Equal(expectedTier, RankCalculator.TierOf(score, Table));
    }

    [Fact]
    [Trait("task", "QA-6")]
    public void Domain_emits_no_presentation_fields_only_tier_index_and_version()
    {
        // FR-052 / ADR-0011: the backend never emits names, colors, gradients, or
        // effects — those live in the frontend rank-theme map. Guard the output
        // types against any such member creeping in.
        string[] forbidden = ["name", "color", "colour", "gradient", "effect", "label", "theme"];

        AssertNoForbiddenMembers(typeof(AbilityScore), forbidden);
        AssertNoForbiddenMembers(typeof(CharacterSheet), forbidden);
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
