namespace Domain.Tests;

public sealed class NormalizerTests
{
    // FR-013: v=0 -> floor (3), v=Cmax -> ceiling (20). Null counts as 0 (FR-013c).
    [Fact]
    [Trait("task", "QA-2")]
    public void Score_floors_at_zero_and_peaks_at_cmax()
    {
        Assert.Equal(3, Normalizer.Score(0, 5000));
        Assert.Equal(3, Normalizer.Score(null, 5000));
        Assert.Equal(20, Normalizer.Score(5000, 5000));
    }

    [Fact]
    [Trait("task", "QA-2")]
    public void Score_clamps_outside_the_curve()
    {
        Assert.Equal(3, Normalizer.ToScore(0.0));
        Assert.Equal(20, Normalizer.ToScore(1.0));
        Assert.Equal(20, Normalizer.ToScore(2.0));    // curve > 1
        Assert.Equal(3, Normalizer.ToScore(-1.0));    // curve < 0
    }

    [Fact]
    [Trait("task", "QA-2")]
    public void Level_floors_at_one_and_peaks_at_twenty()
    {
        Assert.Equal(1, Normalizer.ToLevel(0.0));
        Assert.Equal(20, Normalizer.ToLevel(1.0));
    }

    // FR-013a: rounding is AwayFromZero, not banker's rounding. ToLevel(0.5) = 1 + 19*0.5 = 10.5
    // (FP-exact); AwayFromZero -> 11, whereas ToEven (the C# default) would give 10.
    [Fact]
    [Trait("task", "QA-2")]
    public void Rounding_is_away_from_zero_not_bankers()
    {
        Assert.Equal(11, Normalizer.ToLevel(0.5));
    }
}
