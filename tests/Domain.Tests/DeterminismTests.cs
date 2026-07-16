using System.Text.Json;
using System.Text.Json.Serialization;

namespace Domain.Tests;

public sealed class DeterminismTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    // FR-041 / US-4: the same snapshot yields a byte-identical sheet.
    [Fact]
    [Trait("task", "QA-5")]
    public void Same_snapshot_yields_byte_identical_sheet()
    {
        var snapshot = new ProfileSnapshot(12345, 1200, 7, 900, 45, 3400, 210, 130, 60, 480);
        var first = JsonSerializer.SerializeToUtf8Bytes(CharacterGenerator.Default.Generate(snapshot), Json);
        var second = JsonSerializer.SerializeToUtf8Bytes(CharacterGenerator.Default.Generate(snapshot), Json);
        Assert.Equal(first, second);
    }

    // NFR-005: no hidden state — two independently-built generators agree.
    [Fact]
    [Trait("task", "QA-5")]
    public void Independently_constructed_generators_agree()
    {
        var snapshot = new ProfileSnapshot(999, 50, 3, 400, 10, 120, 8, 5, 2, 15);
        var a = new CharacterGenerator(CalibrationTable.Default, RankThresholdTable.Default).Generate(snapshot);
        var b = new CharacterGenerator(CalibrationTable.Default, RankThresholdTable.Default).Generate(snapshot);
        Assert.Equal(JsonSerializer.Serialize(a, Json), JsonSerializer.Serialize(b, Json));
    }
}
