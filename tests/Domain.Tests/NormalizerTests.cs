using Domain.Services;

namespace Domain.Tests;

/// <summary>
/// DOM-5 / QA-2 — the log normalization and its single rounding rule (FR-013,
/// FR-013a, FR-013c).
/// </summary>
public sealed class NormalizerTests
{
    private const int Cmax = 10_000;

    [Fact]
    [Trait("task", "DOM-5")]
    public void Score_at_zero_is_the_floor_of_three()
    {
        Assert.Equal(3, Normalizer.Score(0, Cmax));
    }

    [Fact]
    [Trait("task", "DOM-5")]
    public void Score_at_the_ceiling_is_twenty()
    {
        Assert.Equal(20, Normalizer.Score(Cmax, Cmax));
    }

    [Fact]
    [Trait("task", "DOM-5")]
    public void Null_metric_maps_to_zero_which_yields_the_floor()
    {
        // FR-013c: a null / absent metric is treated as 0.
        Assert.Equal(0.0, Normalizer.Fraction(null, Cmax));
        Assert.Equal(3, Normalizer.Score(null, Cmax));
    }

    [Fact]
    [Trait("task", "DOM-5")]
    public void Negative_metric_is_clamped_to_zero()
    {
        Assert.Equal(3, Normalizer.Score(-100, Cmax));
    }

    [Fact]
    [Trait("task", "DOM-5")]
    public void Fraction_is_clamped_to_the_unit_interval_beyond_the_ceiling()
    {
        Assert.Equal(1.0, Normalizer.Fraction(Cmax * 100, Cmax));
        Assert.Equal(20, Normalizer.Score(Cmax * 100, Cmax));
    }

    [Fact]
    [Trait("task", "QA-2")]
    public void Rounds_to_nearest_at_the_midpoint_not_truncating()
    {
        // 3 + 17 * 0.5 = 11.5 → rounds up to 12 (round-to-nearest, not floor/truncate). FR-013a.
        Assert.Equal(12, Normalizer.ScoreFromFraction(0.5));
    }

    [Fact]
    [Trait("task", "QA-2")]
    public void Level_floor_is_one_and_ceiling_is_twenty()
    {
        // FR-022: Level spans 1–20, not 3–20.
        Assert.Equal(1, Normalizer.LevelFromFraction(0.0));
        Assert.Equal(20, Normalizer.LevelFromFraction(1.0));
    }

    [Fact]
    [Trait("task", "DOM-5")]
    public void A_nonpositive_ceiling_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Normalizer.Fraction(1, 0));
    }
}
