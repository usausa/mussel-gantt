namespace MusselGantt;

using System.Text;
using System.Text.Json;

using MusselGantt.Internal;

public sealed class ParityTests
{
    private static readonly double[] Widths = [0.1, 0.5, 1.49, 1.5, 3, 5.99, 6, 12, 19.99, 20, 24, 64];

    public static string FixturePath => Path.Combine(TestPaths.Root, "MusselGantt.Tests", "js", "fixtures", "scale.json");

    [Fact]
    public void TheScaleFixtureMatchesTheCode()
    {
        var expected = BuildFixture();
        if (Environment.GetEnvironmentVariable("MUSSELGANTT_UPDATE_FIXTURES") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FixturePath)!);
            File.WriteAllText(FixturePath, expected.Replace("\n", "\r\n", StringComparison.Ordinal), new UTF8Encoding(false));
        }

        Assert.True(File.Exists(FixturePath), "Run the tests once with MUSSELGANTT_UPDATE_FIXTURES=1 to write the fixture.");
        Assert.Equal(expected, File.ReadAllText(FixturePath).Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    private static string BuildFixture()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, NewLine = "\n" }))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("limits");
            foreach (var limit in TimeScale.BandLimits)
            {
                writer.WriteNumberValue(limit);
            }

            writer.WriteEndArray();
            writer.WriteStartArray("bands");
            foreach (var width in Widths)
            {
                writer.WriteStartObject();
                writer.WriteNumber("width", width);
                writer.WriteNumber("band", TimeScale.Band(width));
                writer.WriteString("upper", TimeScale.Upper(TimeScale.Band(width)).ToString());
                writer.WriteString("lower", TimeScale.Lower(TimeScale.Band(width)).ToString());
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }
}
