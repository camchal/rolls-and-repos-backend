using System.Globalization;

namespace Domain.Tests;

public sealed class ExplanationCultureTests
{
    // DOM-9 / FR-016: explanations are byte-identical regardless of the ambient culture, because
    // numbers are formatted with InvariantCulture. Exercise cultures that format numbers very
    // differently (German uses '.' as the thousands separator; Turkish has the dotless-i; Arabic
    // uses different digits) and confirm the output never changes.
    [Theory]
    [Trait("task", "QA-2")]
    [InlineData("de-DE")]
    [InlineData("tr-TR")]
    [InlineData("ar-SA")]
    public void Explanations_are_identical_under_any_culture(string culture)
    {
        var snapshot = new ProfileSnapshot(1, 12400, 7, 900, 45, 12400, 210, 130, 60, 4800);

        var invariant = ExplanationsFor(snapshot, CultureInfo.InvariantCulture);
        var foreign = ExplanationsFor(snapshot, new CultureInfo(culture));

        Assert.Equal(invariant[Ability.STR], foreign[Ability.STR]);
        Assert.Equal(invariant[Ability.CON], foreign[Ability.CON]);
        Assert.Equal(invariant[Ability.CHA], foreign[Ability.CHA]);
        // Sanity: the invariant thousands separator is used, not the culture's.
        Assert.Contains("12,400", foreign[Ability.STR]);
    }

    private static Dictionary<Ability, string> ExplanationsFor(ProfileSnapshot s, CultureInfo culture)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = culture;
            return new AbilityScoreCalculator(CalibrationTable.Default)
                .Calculate(s)
                .ToDictionary(score => score.Ability, score => score.Explanation);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
