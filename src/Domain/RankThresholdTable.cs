namespace Domain;

/// <summary>
/// DOM-4 — versioned, ascending score thresholds that bucket a 3–20 score into a tierIndex
/// (FR-050, ADR-0011). Each entry is the minimum score for that tier; the number of tiers is the
/// table length (FR-056). The Domain emits only the numeric tierIndex and <see cref="Version"/> —
/// never names, colors, or effects (FR-052); those live entirely in the frontend (FR-057). The
/// lowest tier carries no shaming — it is simply tier 0 (FR-054).
/// </summary>
public sealed class RankThresholdTable
{
    private readonly int[] _minScores;

    /// <param name="version">Identifier stamped onto every sheet (FR-055).</param>
    /// <param name="ascendingMinScores">Ascending minimum scores; the first should be ≤ 3 so every valid score maps.</param>
    public RankThresholdTable(string version, params int[] ascendingMinScores)
    {
        Version = version;
        _minScores = ascendingMinScores;
    }

    public string Version { get; }

    /// <summary>Number of tiers = table length (FR-056).</summary>
    public int TierCount => _minScores.Length;

    /// <summary>
    /// The tierIndex (0…N-1) for a score: the highest tier whose minimum the score meets.
    /// Monotonic non-decreasing in the score (FR-053).
    /// </summary>
    public int TierFor(int score)
    {
        var tier = 0;
        for (var i = 0; i < _minScores.Length; i++)
        {
            if (score >= _minScores[i]) tier = i;
            else break;
        }
        return tier;
    }

    /// <summary>Default v0 table: six evenly-spaced tiers across the 3–20 range.</summary>
    public static RankThresholdTable Default { get; } = new("v0", 3, 6, 9, 12, 15, 18);
}
