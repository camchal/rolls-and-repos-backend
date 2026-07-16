namespace Domain.Services;

/// <summary>
/// DOM-10 — assigns the single class of the highest ability score (FR-020), with
/// ties broken by the fixed priority order <c>INT &gt; WIS &gt; DEX &gt; CHA &gt; CON &gt; STR</c>
/// (FR-021). The chosen ability is also the one that determines the overall rank
/// (FR-051), so <see cref="HighestAbility"/> is exposed for reuse.
/// </summary>
public static class ClassAssigner
{
    private static readonly Ability[] TieBreakOrder =
    [
        Ability.Int, Ability.Wis, Ability.Dex, Ability.Cha, Ability.Con, Ability.Str,
    ];

    public static Ability HighestAbility(IReadOnlyList<ScoredAbility> scores)
    {
        if (scores.Count == 0)
        {
            throw new ArgumentException("At least one ability score is required.", nameof(scores));
        }

        var max = scores.Max(a => a.Value);
        foreach (var ability in TieBreakOrder)
        {
            if (scores.First(a => a.Ability == ability).Value == max)
            {
                return ability;
            }
        }

        // Unreachable: some ability holds the max, and all six appear in TieBreakOrder.
        throw new InvalidOperationException("No ability held the maximum score.");
    }

    public static CharacterClass Assign(IReadOnlyList<ScoredAbility> scores) =>
        AbilityClasses.ForAbility(HighestAbility(scores));
}
