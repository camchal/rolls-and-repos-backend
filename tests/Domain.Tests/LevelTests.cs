namespace Domain.Tests;

public sealed class LevelTests
{
    private static readonly CalibrationTable C = CalibrationTable.Default;
    private static readonly LevelCalculator Level = new(C);

    // FR-023: a brand-new or inactive account is Level 1 (never 0, never an error).
    [Fact]
    [Trait("task", "QA-3")]
    public void Inactive_account_is_level_one()
    {
        Assert.Equal(1, Level.Calculate(new(1, 0, 0, 0, 0, 0, 0, 0, 0, 0)));
        Assert.Equal(1, Level.Calculate(new(1, null, null, null, null, null, null, null, null, null)));
    }

    // FR-022: contributions + tenure at their Cmax -> Level 20.
    [Fact]
    [Trait("task", "QA-2")]
    public void Maxed_experience_is_level_twenty()
    {
        Assert.Equal(20, Level.Calculate(new(1, (int)C.Contributions, 0, (int)C.AccountAgeDays, 0, 0, 0, 0, 0, 0)));
    }

    // FR-022: experience is 70% contributions + 30% tenure, so contributions dominate.
    [Fact]
    [Trait("task", "QA-2")]
    public void Contributions_outweigh_tenure()
    {
        var contributionsOnly = Level.Calculate(new(1, (int)C.Contributions, 0, 0, 0, 0, 0, 0, 0, 0));
        var tenureOnly = Level.Calculate(new(1, 0, 0, (int)C.AccountAgeDays, 0, 0, 0, 0, 0, 0));
        Assert.True(contributionsOnly > tenureOnly,
            $"max contributions (70%, got {contributionsOnly}) should out-level max tenure (30%, got {tenureOnly})");
    }
}
