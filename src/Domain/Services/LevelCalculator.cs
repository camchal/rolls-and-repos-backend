using Domain.Calibration;

namespace Domain.Services;

/// <summary>
/// DOM-11 - character level 1–20 from an "experience" composite of
/// <b>70% last-12-month contributions + 30% account tenure</b> (FR-022).
///
/// The two inputs are normalized with the same log formula as ability scores,
/// their continuous <c>f</c> values are blended 70/30, and the result is rounded
/// exactly once with a floor of 1 (FR-013b, FR-022). A brand-new or inactive
/// account therefore yields Level 1, never 0 and never an error (FR-023).
/// </summary>
public static class LevelCalculator
{
    private const double ContributionsWeight = 0.7;
    private const double TenureWeight = 0.3;

    public static int Calculate(ProfileSnapshot snapshot, CalibrationTable calibration)
    {
        var fContributions = Normalizer.Fraction(
            snapshot.ContributionsLastYear, calibration.CeilingFor(Metric.Contributions));
        var fTenure = Normalizer.Fraction(
            snapshot.AccountAgeDays, calibration.CeilingFor(Metric.AccountAgeDays));

        return Normalizer.LevelFromFraction(ContributionsWeight * fContributions + TenureWeight * fTenure);
    }
}
