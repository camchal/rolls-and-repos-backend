namespace Domain;

/// <summary>
/// DOM-5 — logarithmic normalization (FR-013). <see cref="Curve"/> maps a raw metric onto a
/// 0..1 curve against a per-metric ceiling (Cmax); <see cref="ToScore"/>/<see cref="ToLevel"/>
/// scale a curve to an ability score (3–20) or a level (1–20). Rounding is stated exactly once
/// here, <see cref="MidpointRounding.AwayFromZero"/> (FR-013a). Blended metrics (CON, Level)
/// combine the continuous curve values first and round once (FR-013b): callers add the curves,
/// then scale. Pure — no clock, randomness, or IO (NFR-005).
/// </summary>
public static class Normalizer
{
    private const int ScoreFloor = 3;
    private const int ScoreCeiling = 20;
    private const int ScoreSpan = ScoreCeiling - ScoreFloor;  // 17
    private const int LevelFloor = 1;
    private const int LevelCeiling = 20;
    private const int LevelSpan = LevelCeiling - LevelFloor;   // 19

    /// <summary>
    /// The 0..1 (unclamped) normalization curve f(v) = log10(1+v) / log10(1+Cmax).
    /// A null, absent, or non-positive value counts as 0 (FR-013c) → f = 0 → the floor.
    /// </summary>
    public static double Curve(long? value, long cMax)
    {
        var v = value is > 0 ? value.Value : 0L;
        if (cMax <= 0) return 0d;   // guard: a non-positive ceiling degrades to the floor
        return Math.Log10(1d + v) / Math.Log10(1d + cMax);
    }

    /// <summary>Scale a curve value to an ability score in [3, 20] (FR-013), rounding once.</summary>
    public static int ToScore(double curve) => RoundClamp(ScoreFloor + ScoreSpan * curve, ScoreFloor, ScoreCeiling);

    /// <summary>Scale a curve value to a level in [1, 20] (FR-022), rounding once.</summary>
    public static int ToLevel(double curve) => RoundClamp(LevelFloor + LevelSpan * curve, LevelFloor, LevelCeiling);

    /// <summary>Convenience: normalize a single metric straight to an ability score.</summary>
    public static int Score(long? value, long cMax) => ToScore(Curve(value, cMax));

    private static int RoundClamp(double value, int min, int max)
    {
        var rounded = (int)Math.Round(value, MidpointRounding.AwayFromZero);
        return rounded < min ? min : rounded > max ? max : rounded;
    }
}
