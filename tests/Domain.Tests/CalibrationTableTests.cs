using Domain;
using Domain.Calibration;

namespace Domain.Tests;

/// <summary>
/// DOM-3 — table-consistency guard (FR-014, FR-015). This test pins the exact
/// version string and every ceiling. If a ceiling changes, this test fails until
/// it is updated — and the convention (documented on <see cref="CalibrationTable"/>)
/// is that the same commit must bump <c>CalibrationVersion</c>, so a Cmax change is
/// always a visible version bump, never silent drift.
/// </summary>
public sealed class CalibrationTableTests
{
    private static readonly IReadOnlyDictionary<Metric, int> ExpectedCeilings = new Dictionary<Metric, int>
    {
        [Metric.Contributions]     = 10_000,
        [Metric.DistinctLanguages] = 15,
        [Metric.AccountAgeDays]    = 5_475,
        [Metric.LongestStreakDays] = 365,
        [Metric.StarsTop100]       = 50_000,
        [Metric.Engagement]        = 5_000,
        [Metric.Followers]         = 25_000,
    };

    [Fact]
    [Trait("task", "DOM-3")]
    public void Default_version_is_the_uncalibrated_placeholder()
    {
        Assert.Equal("v0-uncalibrated", CalibrationTable.Default.CalibrationVersion);
    }

    [Fact]
    [Trait("task", "DOM-3")]
    public void Default_ceilings_match_the_pinned_set_bump_the_version_if_you_change_one()
    {
        var actual = CalibrationTable.Default.Cmax;

        Assert.Equal(ExpectedCeilings.Count, actual.Count);
        Assert.Equal(Enum.GetValues<Metric>().Length, actual.Count); // every metric is calibrated
        foreach (var (metric, ceiling) in ExpectedCeilings)
        {
            Assert.True(actual.TryGetValue(metric, out var value), $"No ceiling for {metric}.");
            Assert.Equal(ceiling, value);
        }
    }

    [Fact]
    [Trait("task", "DOM-3")]
    public void Ceiling_lookup_throws_for_an_uncalibrated_metric()
    {
        var table = new CalibrationTable
        {
            CalibrationVersion = "test",
            Cmax = new Dictionary<Metric, int> { [Metric.Followers] = 10 },
        };

        Assert.Throws<KeyNotFoundException>(() => table.CeilingFor(Metric.Contributions));
    }
}
