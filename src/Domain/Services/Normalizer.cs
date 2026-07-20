namespace Domain.Services;

/// <summary>
/// DOM-5 - the single logarithmic normalization used by every derivation (FR-013).
///
/// <para>
/// <c>f(v)   = log10(1 + v) / log10(1 + Cmax)</c>, clamped to [0, 1] so a value at
/// or beyond its ceiling is "maxed" and blends stay bounded and monotonic.
/// A <c>null</c>/negative metric maps to <c>0</c> (FR-013c).
/// </para>
///
/// <para>
/// Rounding is stated <b>once, here</b>, and is <see cref="MidpointRounding.AwayFromZero"/>
/// (FR-013a). Scores span 3–20; Level spans 1–20 (a lower floor, FR-022). Callers
/// that blend two metrics (CON, Level) blend the continuous <c>f</c> values first
/// and round exactly once via <see cref="ScoreFromFraction"/> / <see cref="LevelFromFraction"/> -
/// they never average already-rounded results (FR-013b).
/// </para>
/// </summary>
public static class Normalizer
{
    /// <summary>The continuous, clamped normalized position of <paramref name="value"/> in [0, 1].</summary>
    public static double Fraction(int? value, int cmax)
    {
        if (cmax <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cmax), cmax, "Cmax must be positive.");
        }

        var v = value is > 0 ? value.Value : 0; // FR-013c: null / negative → 0
        var f = Math.Log10(1 + v) / Math.Log10(1 + cmax);
        return Math.Clamp(f, 0.0, 1.0);
    }

    /// <summary>An ability score in [3, 20] for a single-metric ability (FR-013): v=0→3, v=Cmax→20.</summary>
    public static int Score(int? value, int cmax) => ScoreFromFraction(Fraction(value, cmax));

    /// <summary>Map an already-blended fraction to an ability score in [3, 20], rounding once.</summary>
    public static int ScoreFromFraction(double fraction) => RoundClamp(3, 20, 3 + 17 * fraction);

    /// <summary>Map an already-blended fraction to a character level in [1, 20], rounding once (FR-022).</summary>
    public static int LevelFromFraction(double fraction) => RoundClamp(1, 20, 1 + 19 * fraction);

    private static int RoundClamp(int floor, int ceiling, double raw) =>
        (int)Math.Clamp(Math.Round(raw, MidpointRounding.AwayFromZero), floor, ceiling);
}
