namespace Domain;

/// <summary>The six signature classes, one per ability (FR-020, spec §7).</summary>
public enum CharacterClass
{
    Fighter,
    Rogue,
    Barbarian,
    Wizard,
    Cleric,
    Bard,
}

/// <summary>
/// The total (all-six) ability → class map (FR-020, DOM-7):
/// STR→Fighter, DEX→Rogue, CON→Barbarian, INT→Wizard, WIS→Cleric, CHA→Bard.
/// </summary>
public static class AbilityClasses
{
    public static CharacterClass ForAbility(Ability ability) => ability switch
    {
        Ability.Str => CharacterClass.Fighter,
        Ability.Dex => CharacterClass.Rogue,
        Ability.Con => CharacterClass.Barbarian,
        Ability.Int => CharacterClass.Wizard,
        Ability.Wis => CharacterClass.Cleric,
        Ability.Cha => CharacterClass.Bard,
        _ => throw new ArgumentOutOfRangeException(nameof(ability), ability, "Unknown ability."),
    };
}
