using Domain;
using Domain.Services;

namespace Domain.Tests;

/// <summary>
/// DOM-7 / DOM-10 — the <em>total</em> ability→class map (FR-020) and the fixed
/// tie-break precedence <c>INT &gt; WIS &gt; DEX &gt; CHA &gt; CON &gt; STR</c>
/// (FR-021). The golden fixtures only land on three classes end-to-end, so these
/// tests prove the map is total (all six classes reachable and distinct) and that
/// every step of the precedence order is honoured — a swapped mapping or a
/// mis-ordered tie-break would otherwise slip through.
/// </summary>
public sealed class ClassAssignerTests
{
    [Theory]
    [Trait("task", "DOM-7")]
    [InlineData(Ability.Str, CharacterClass.Fighter)]
    [InlineData(Ability.Dex, CharacterClass.Rogue)]
    [InlineData(Ability.Con, CharacterClass.Barbarian)]
    [InlineData(Ability.Int, CharacterClass.Wizard)]
    [InlineData(Ability.Wis, CharacterClass.Cleric)]
    [InlineData(Ability.Cha, CharacterClass.Bard)]
    public void Every_ability_maps_to_its_signature_class(Ability ability, CharacterClass expected)
    {
        Assert.Equal(expected, AbilityClasses.ForAbility(ability));
    }

    [Fact]
    [Trait("task", "DOM-7")]
    public void The_map_is_total_and_the_six_classes_are_distinct()
    {
        var classes = Enum.GetValues<Ability>().Select(AbilityClasses.ForAbility).ToArray();

        Assert.Equal(6, classes.Length);
        Assert.Equal(6, classes.Distinct().Count());
    }

    [Theory]
    [Trait("task", "DOM-10")]
    [InlineData(Ability.Str, CharacterClass.Fighter)]
    [InlineData(Ability.Dex, CharacterClass.Rogue)]
    [InlineData(Ability.Con, CharacterClass.Barbarian)]
    [InlineData(Ability.Int, CharacterClass.Wizard)]
    [InlineData(Ability.Wis, CharacterClass.Cleric)]
    [InlineData(Ability.Cha, CharacterClass.Bard)]
    public void A_clear_top_ability_selects_its_class(Ability winner, CharacterClass expected)
    {
        var scores = Enum.GetValues<Ability>()
            .Select(a => Score(a, a == winner ? 20 : 10))
            .ToArray();

        Assert.Equal(winner, ClassAssigner.HighestAbility(scores));
        Assert.Equal(expected, ClassAssigner.Assign(scores));
    }

    [Fact]
    [Trait("task", "DOM-10")]
    public void Ties_are_broken_in_the_order_int_wis_dex_cha_con_str()
    {
        // Walk the whole precedence: everyone from position i onward is tied at the
        // max, the already-eliminated abilities sit strictly lower, and the winner
        // must be exactly the i-th entry of INT>WIS>DEX>CHA>CON>STR.
        var order = new[] { Ability.Int, Ability.Wis, Ability.Dex, Ability.Cha, Ability.Con, Ability.Str };
        var expectedClasses = new[]
        {
            CharacterClass.Wizard, CharacterClass.Cleric, CharacterClass.Rogue,
            CharacterClass.Bard, CharacterClass.Barbarian, CharacterClass.Fighter,
        };

        for (var i = 0; i < order.Length; i++)
        {
            var contenders = order.Skip(i).ToHashSet();
            var scores = Enum.GetValues<Ability>()
                .Select(a => Score(a, contenders.Contains(a) ? 20 : 10))
                .ToArray();

            Assert.Equal(order[i], ClassAssigner.HighestAbility(scores));
            Assert.Equal(expectedClasses[i], ClassAssigner.Assign(scores));
        }
    }

    [Fact]
    [Trait("task", "DOM-10")]
    public void An_empty_score_set_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => ClassAssigner.HighestAbility([]));
    }

    private static ScoredAbility Score(Ability ability, int value) =>
        new(ability, value, Metric.Followers, Explanation: string.Empty);
}
