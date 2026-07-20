namespace Domain.Services;

/// <summary>
/// DOM-10 - assigns the single class of the highest ability score (FR-020), with
/// ties broken by the fixed priority order <c>INT &gt; WIS &gt; DEX &gt; CHA &gt; CON &gt; STR</c>
/// (FR-021). The chosen ability is also the one that determines the overall rank
/// (FR-051), so <see cref="HighestAbility"/> is exposed for reuse.
///
/// Unmeasurable abilities (FR-017, FR-024) are excluded from contention: the maximum is
/// taken over measurable abilities ONLY, so a "beyond measure" WIS can neither win the
/// class (which would collapse every mega-account into one Cleric bucket) nor set the
/// overall rank. At least five abilities (STR, DEX, CON, INT, CHA) are always measurable,
/// so a winner always exists.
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

        // Take the max over MEASURABLE abilities only (FR-024). Computing a global max first
        // and then skipping unmeasurable abilities in the tie-walk would leave no candidate
        // equal to that max if an unmeasurable ability held it - so filter before max.
        var measurable = scores.Where(a => !a.Unmeasurable).ToList();
        if (measurable.Count == 0)
        {
            throw new InvalidOperationException("No measurable ability is available to determine the class.");
        }

        var max = measurable.Max(a => a.Value);
        foreach (var ability in TieBreakOrder)
        {
            var candidate = measurable.FirstOrDefault(a => a.Ability == ability);
            if (candidate is not null && candidate.Value == max)
            {
                return ability;
            }
        }

        // Unreachable: some measurable ability holds the max, and all six appear in TieBreakOrder.
        throw new InvalidOperationException("No ability held the maximum score.");
    }

    public static CharacterClass Assign(IReadOnlyList<ScoredAbility> scores) =>
        AbilityClasses.ForAbility(HighestAbility(scores));
}
