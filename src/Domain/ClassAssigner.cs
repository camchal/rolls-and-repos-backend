namespace Domain;

/// <summary>
/// DOM-7 + DOM-10 — the one-to-one ability→class map (FR-020) and class assignment: the class of
/// the single highest ability score, ties broken by the fixed priority
/// INT &gt; WIS &gt; DEX &gt; CHA &gt; CON &gt; STR (FR-021).
/// </summary>
public static class ClassAssigner
{
    /// <summary>Tie-break priority (FR-021): earlier wins when values are equal.</summary>
    private static readonly Ability[] TieBreak =
        { Ability.INT, Ability.WIS, Ability.DEX, Ability.CHA, Ability.CON, Ability.STR };

    /// <summary>The one-to-one ability→class map (FR-020).</summary>
    public static CharacterClass ClassFor(Ability ability) => ability switch
    {
        Ability.STR => CharacterClass.Fighter,
        Ability.DEX => CharacterClass.Rogue,
        Ability.CON => CharacterClass.Barbarian,
        Ability.INT => CharacterClass.Wizard,
        Ability.WIS => CharacterClass.Cleric,
        Ability.CHA => CharacterClass.Bard,
        _ => CharacterClass.Fighter,
    };

    /// <summary>The ability that determines class and overall rank: highest value, then tie-break (FR-021, FR-051).</summary>
    public static Ability HighestAbility(IReadOnlyList<AbilityScore> scores)
    {
        var max = int.MinValue;
        foreach (var s in scores)
        {
            if (s.Value > max) max = s.Value;
        }

        foreach (var ability in TieBreak)
        {
            foreach (var s in scores)
            {
                if (s.Ability == ability && s.Value == max) return ability;
            }
        }

        return TieBreak[0];   // unreachable when all six abilities are present
    }

    public static CharacterClass Assign(IReadOnlyList<AbilityScore> scores) => ClassFor(HighestAbility(scores));
}
