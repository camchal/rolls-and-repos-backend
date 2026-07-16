namespace Domain;

/// <summary>
/// DOM-13 — the single pure entry point: <see cref="ProfileSnapshot"/> → <see cref="CharacterSheet"/>.
/// Composes the derivation services (scores → class → level → ranks) around a calibration table
/// and a rank table. Deterministic and time-free (NFR-005): identical snapshot ⇒ identical sheet (FR-041).
/// </summary>
public sealed class CharacterGenerator
{
    private readonly AbilityScoreCalculator _scores;
    private readonly LevelCalculator _level;
    private readonly RankCalculator _ranks;
    private readonly string _calibrationVersion;
    private readonly string _rankVersion;

    public CharacterGenerator(CalibrationTable calibration, RankThresholdTable rankTable)
    {
        _scores = new AbilityScoreCalculator(calibration);
        _level = new LevelCalculator(calibration);
        _ranks = new RankCalculator(rankTable);
        _calibrationVersion = calibration.Version;
        _rankVersion = rankTable.Version;
    }

    /// <summary>A generator wired with the current default (uncalibrated) tables.</summary>
    public static CharacterGenerator Default { get; } = new(CalibrationTable.Default, RankThresholdTable.Default);

    public CharacterSheet Generate(ProfileSnapshot snapshot)
    {
        var abilities = _scores.Calculate(snapshot);
        var characterClass = ClassAssigner.Assign(abilities);
        var level = _level.Calculate(snapshot);
        var (ranked, overallTier) = _ranks.Rank(abilities);
        return new CharacterSheet(ranked, characterClass, level, overallTier, _calibrationVersion, _rankVersion);
    }
}
