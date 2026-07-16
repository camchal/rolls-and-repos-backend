namespace Domain.Tests;

public sealed class SchemaGuardTests
{
    // QA-1 / NFR-006: the Domain input is numeric-only, so no PII can ever enter the Domain.
    // Enforced structurally — every ProfileSnapshot property must be an integer type.
    [Fact]
    [Trait("task", "QA-1")]
    public void ProfileSnapshot_is_numeric_only()
    {
        Type[] allowed = { typeof(long), typeof(long?), typeof(int), typeof(int?) };
        foreach (var property in typeof(ProfileSnapshot).GetProperties())
        {
            Assert.True(Array.IndexOf(allowed, property.PropertyType) >= 0,
                $"ProfileSnapshot.{property.Name} is {property.PropertyType.Name}; only numeric types are allowed (no PII in the Domain).");
        }
    }

    // DOM-3 / FR-015: the calibration set is pinned to its version. Changing a value forces a
    // change here — the moment to bump CalibrationTable.Version, never silent drift.
    [Fact]
    [Trait("task", "DOM-3")]
    public void Calibration_values_are_pinned_to_their_version()
    {
        var c = CalibrationTable.Default;
        Assert.Equal("v0-uncalibrated", c.Version);
        Assert.Equal(5000, c.Contributions);
        Assert.Equal(15, c.DistinctLanguages);
        Assert.Equal(5475, c.AccountAgeDays);
        Assert.Equal(365, c.LongestStreakDays);
        Assert.Equal(10000, c.Stars);
        Assert.Equal(2000, c.WisActivity);
        Assert.Equal(5000, c.Followers);
    }
}
