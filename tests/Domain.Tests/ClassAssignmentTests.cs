namespace Domain.Tests;

public sealed class ClassAssignmentTests
{
    private static readonly CalibrationTable C = CalibrationTable.Default;
    private static readonly AbilityScoreCalculator Calc = new(C);

    // FR-020: the one-to-one ability -> class map.
    [Theory]
    [Trait("task", "QA-2")]
    [InlineData(Ability.STR, CharacterClass.Fighter)]
    [InlineData(Ability.DEX, CharacterClass.Rogue)]
    [InlineData(Ability.CON, CharacterClass.Barbarian)]
    [InlineData(Ability.INT, CharacterClass.Wizard)]
    [InlineData(Ability.WIS, CharacterClass.Cleric)]
    [InlineData(Ability.CHA, CharacterClass.Bard)]
    public void Maps_each_ability_to_its_class(Ability ability, CharacterClass expected)
    {
        Assert.Equal(expected, ClassAssigner.ClassFor(ability));
    }

    // FR-020: class = the single highest ability's class.
    [Fact]
    [Trait("task", "QA-2")]
    public void Class_follows_the_single_highest_ability()
    {
        var scores = Calc.Calculate(Zero() with { Followers = (int)C.Followers });   // CHA highest
        Assert.Equal(Ability.CHA, ClassAssigner.HighestAbility(scores));
        Assert.Equal(CharacterClass.Bard, ClassAssigner.Assign(scores));
    }

    // FR-021: ties broken INT > WIS > DEX > CHA > CON > STR. INT wins over DEX.
    [Fact]
    [Trait("task", "QA-2")]
    public void Ties_break_toward_int_first()
    {
        var scores = Calc.Calculate(Zero() with
        {
            DistinctLanguageCount = (int)C.DistinctLanguages,   // DEX -> 20
            TopRepoStarSum = C.Stars,                           // INT -> 20
        });
        Assert.Equal(Ability.INT, ClassAssigner.HighestAbility(scores));
        Assert.Equal(CharacterClass.Wizard, ClassAssigner.Assign(scores));
    }

    // FR-021: WIS outranks DEX when they tie.
    [Fact]
    [Trait("task", "QA-2")]
    public void Tie_break_prefers_wis_over_dex()
    {
        var scores = Calc.Calculate(Zero() with
        {
            DistinctLanguageCount = (int)C.DistinctLanguages,   // DEX -> 20
            PullRequestsLast12Months = (int)C.WisActivity,      // WIS -> 20
        });
        Assert.Equal(Ability.WIS, ClassAssigner.HighestAbility(scores));
        Assert.Equal(CharacterClass.Cleric, ClassAssigner.Assign(scores));
    }

    // FR-021 + Constitution IV: an all-equal (floor) profile resolves deterministically to INT.
    [Fact]
    [Trait("task", "QA-3")]
    public void All_equal_scores_resolve_to_wizard()
    {
        Assert.Equal(CharacterClass.Wizard, ClassAssigner.Assign(Calc.Calculate(Zero())));
    }

    private static ProfileSnapshot Zero() => new(1, 0, 0, 0, 0, 0, 0, 0, 0, 0);
}
