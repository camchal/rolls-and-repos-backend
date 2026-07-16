namespace Domain;

/// <summary>
/// DOM-12 — assigns each ability a tierIndex by bucketing its score through the versioned
/// threshold table (FR-050), and the overall rank as the tier of the highest ability score — the
/// same ability that determines the class (FR-051). Emits only tierIndex + rankVersion (FR-052, FR-055).
/// </summary>
public sealed class RankCalculator
{
    private readonly RankThresholdTable _table;

    public RankCalculator(RankThresholdTable table) => _table = table;

    /// <summary>Returns the scores with <see cref="AbilityScore.TierIndex"/> populated, plus the overall rank tier.</summary>
    public (IReadOnlyList<AbilityScore> Scores, int OverallTierIndex) Rank(IReadOnlyList<AbilityScore> scores)
    {
        var tiered = new AbilityScore[scores.Count];
        for (var i = 0; i < scores.Count; i++)
        {
            tiered[i] = scores[i] with { TierIndex = _table.TierFor(scores[i].Value) };
        }

        var highest = ClassAssigner.HighestAbility(scores);
        var overall = 0;
        foreach (var s in scores)
        {
            if (s.Ability == highest) { overall = _table.TierFor(s.Value); break; }
        }

        return (tiered, overall);
    }
}
