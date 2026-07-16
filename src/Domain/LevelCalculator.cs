namespace Domain;

/// <summary>
/// DOM-11 — character level 1–20 (FR-022, FR-023). Experience = 70% last-12-mo contributions +
/// 30% account tenure, blended on the continuous normalization curves and rounded once (FR-013b),
/// floored at 1. A brand-new or inactive account yields Level 1 (FR-023).
/// </summary>
public sealed class LevelCalculator
{
    private const double ContributionWeight = 0.70;
    private const double TenureWeight = 0.30;

    private readonly CalibrationTable _c;

    public LevelCalculator(CalibrationTable calibration) => _c = calibration;

    public int Calculate(ProfileSnapshot s)
    {
        var contributionCurve = Normalizer.Curve(s.ContributionsLast12Months, _c.Contributions);
        var tenureCurve = Normalizer.Curve(s.AccountAgeDays, _c.AccountAgeDays);
        var blended = ContributionWeight * contributionCurve + TenureWeight * tenureCurve;
        return Normalizer.ToLevel(blended);
    }
}
