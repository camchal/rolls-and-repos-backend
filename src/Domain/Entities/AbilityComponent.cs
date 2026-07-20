namespace Domain.Entities;

/// <summary>
/// DOM-6b - one measurable ingredient of a blended ability. CON is the only blend today
/// (account age + longest streak, FR-013b): its averaged score has no single value→tier
/// mapping, so instead of a bare tier scale (FR-030) each ingredient carries its own raw
/// <see cref="Value"/> and its own tier value bands (the inverse score curve for that one
/// metric, <see cref="Services.TierValueBreakpoints.ForMetric"/>). That lets the sheet
/// draw a range bar per ingredient - "your account age is here, your streak is here".
/// </summary>
public sealed record AbilityComponent(
    Metric Metric,
    int Value,
    EquatableArray<int> TierValueThresholds);
