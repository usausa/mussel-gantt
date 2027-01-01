namespace MusselGantt;

using System.Text;
using System.Text.Json;

using static MusselGantt.ViewTestData;

public sealed class SnapTests : BunitContext
{
    private static readonly (GanttSnap Snap, DayOfWeek WeekStart)[] Snaps =
    [
        (new(15, GanttSnapUnit.Minutes), DayOfWeek.Monday), (new(50, GanttSnapUnit.Minutes), DayOfWeek.Monday), (new(1, GanttSnapUnit.Hours), DayOfWeek.Monday), (new(5, GanttSnapUnit.Hours), DayOfWeek.Monday), (new(36, GanttSnapUnit.Hours), DayOfWeek.Monday),
        (new(1, GanttSnapUnit.Days), DayOfWeek.Monday), (new(3, GanttSnapUnit.Days), DayOfWeek.Monday), (new(10, GanttSnapUnit.Days), DayOfWeek.Sunday),
        (new(1, GanttSnapUnit.Weeks), DayOfWeek.Monday), (new(1, GanttSnapUnit.Weeks), DayOfWeek.Sunday), (new(2, GanttSnapUnit.Weeks), DayOfWeek.Saturday), (new(4, GanttSnapUnit.Weeks), DayOfWeek.Thursday),
        (new(1, GanttSnapUnit.Months), DayOfWeek.Monday), (new(3, GanttSnapUnit.Months), DayOfWeek.Monday), (new(5, GanttSnapUnit.Months), DayOfWeek.Monday), (new(12, GanttSnapUnit.Months), DayOfWeek.Monday)
    ];

    private static readonly DateOnly[] Days = [new(1, 1, 1), new(1999, 12, 31), new(2000, 1, 1), new(2024, 2, 29), new(2026, 10, 31), new(2026, 11, 1), new(2026, 11, 2), new(2026, 11, 8), new(2026, 12, 31), new(2027, 3, 31), new(9999, 12, 31)];

    private static readonly int[] Times = [0, 14, 15, 490, 779, 1199, 1200, 1439];

    private readonly BunitJSModuleInterop module;

    public SnapTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    private static string FixturePath => Path.Combine(TestPaths.Root, "MusselGantt.Tests", "js", "fixtures", "snap.json");

    [Fact]
    public void TheSnapFixtureMatchesTheCalendar()
    {
        var expected = BuildFixture();
        if (Environment.GetEnvironmentVariable("MUSSELGANTT_UPDATE_FIXTURES") == "1")
        {
            File.WriteAllText(FixturePath, expected.Replace("\n", "\r\n", StringComparison.Ordinal), new UTF8Encoding(false));
        }

        Assert.True(File.Exists(FixturePath), "Run the tests once with MUSSELGANTT_UPDATE_FIXTURES=1 to write the fixture.");
        Assert.Equal(expected, File.ReadAllText(FixturePath).Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(GanttPrecision.Day, 0, GanttSnapUnit.Auto, 0, GanttSnapUnit.Auto)]
    [InlineData(GanttPrecision.Hour, 7, GanttSnapUnit.Auto, 0, GanttSnapUnit.Auto)]
    [InlineData(GanttPrecision.Hour, 30, GanttSnapUnit.Minutes, 30, GanttSnapUnit.Minutes)]
    [InlineData(GanttPrecision.Hour, 0, GanttSnapUnit.Hours, 1, GanttSnapUnit.Hours)]
    [InlineData(GanttPrecision.Hour, 2, GanttSnapUnit.Days, 2, GanttSnapUnit.Days)]
    [InlineData(GanttPrecision.Day, 30, GanttSnapUnit.Minutes, 1, GanttSnapUnit.Days)]
    [InlineData(GanttPrecision.Day, 4, GanttSnapUnit.Hours, 1, GanttSnapUnit.Days)]
    [InlineData(GanttPrecision.Day, -3, GanttSnapUnit.Weeks, 1, GanttSnapUnit.Weeks)]
    [InlineData(GanttPrecision.Day, 3, GanttSnapUnit.Months, 3, GanttSnapUnit.Months)]
    public void TheScriptGetsASnapItCanUse(GanttPrecision precision, int count, GanttSnapUnit unit, int shownCount, GanttSnapUnit shownUnit)
    {
        Render<MusselGanttView>(parameters => parameters.Add(static p => p.Gantt, Sample()).Add(static p => p.Precision, precision).Add(static p => p.Snap, new GanttSnap(count, unit)));

        var state = ((JsonElement)module.Invocations["attach"][0].Arguments[3]!).GetProperty("state");
        Assert.Equal((shownCount, (int)shownUnit), (state.GetProperty("snapCount").GetInt32(), state.GetProperty("snapUnit").GetInt32()));
    }

    [Fact]
    public void AChangedSnapGoesToTheScriptOnce()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var view = Render<MusselGanttView>(static parameters => parameters.Add(static p => p.Gantt, Sample()));
        Assert.Empty(controller.Invocations["setState"]);

        view.Render(static parameters => parameters.Add(static p => p.Snap, new GanttSnap(1, GanttSnapUnit.Weeks)));
        view.Render(static parameters => parameters.Add(static p => p.Snap, new GanttSnap(0, GanttSnapUnit.Weeks)));

        var state = (JsonElement)Assert.Single(controller.Invocations["setState"]).Arguments[0]!;
        Assert.Equal((1, (int)GanttSnapUnit.Weeks), (state.GetProperty("snapCount").GetInt32(), state.GetProperty("snapUnit").GetInt32()));
    }

    [Fact]
    public void AChangedLimitOfTheDayWidthGoesToTheScript()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var view = Render<MusselGanttView>(static parameters => parameters.Add(static p => p.Gantt, Sample()));

        view.Render(static parameters => parameters.Add(static p => p.MinDayWidth, 30));
        Assert.Equal((30, 64, 30), Limits());

        view.Render(static parameters => parameters.Add(static p => p.MinDayWidth, 0.5).Add(static p => p.MaxDayWidth, 20));
        Assert.Equal((0.5, 20, 20), Limits());

        (double Min, double Max, double Standard) Limits()
        {
            var state = (JsonElement)controller.Invocations["setState"][^1].Arguments[0]!;
            return (state.GetProperty("minDayWidth").GetDouble(), state.GetProperty("maxDayWidth").GetDouble(), state.GetProperty("defaultDayWidth").GetDouble());
        }
    }

    private static string BuildFixture()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, NewLine = "\n" }))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("cells");
            foreach (var (snap, weekStart) in Snaps)
            {
                foreach (var date in Days)
                {
                    if (snap.Unit >= GanttSnapUnit.Days)
                    {
                        var (start, finish) = DaysOf(snap, weekStart, date.DayNumber);
                        Write(writer, snap, weekStart, 0, date.DayNumber, start, finish);
                        Write(writer, snap, weekStart, 1, (date.DayNumber * 1440L) + 779, start * 1440L, finish * 1440L);
                        continue;
                    }

                    foreach (var time in Times)
                    {
                        var (start, finish) = MinutesOf(snap, time);
                        Write(writer, snap, weekStart, 1, (date.DayNumber * 1440L) + time, (date.DayNumber * 1440L) + start, (date.DayNumber * 1440L) + finish);
                    }
                }
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static void Write(Utf8JsonWriter writer, GanttSnap snap, DayOfWeek weekStart, params long[] values)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue((int)snap.Unit);
        writer.WriteNumberValue(snap.Count);
        writer.WriteNumberValue((int)weekStart);
        foreach (var value in values)
        {
            writer.WriteNumberValue(value);
        }

        writer.WriteEndArray();
    }

    private static (int Start, int Finish) MinutesOf(GanttSnap snap, int time)
    {
        var step = snap.Unit == GanttSnapUnit.Hours ? TimeSpan.FromHours(snap.Count) : TimeSpan.FromMinutes(snap.Count);
        var start = TimeSpan.Zero;
        while (start + step <= TimeSpan.FromMinutes(time))
        {
            start += step;
        }

        var finish = start + step;
        return ((int)start.TotalMinutes, (int)(finish < TimeSpan.FromDays(1) ? finish : TimeSpan.FromDays(1)).TotalMinutes);
    }

    private static (long Start, long Finish) DaysOf(GanttSnap snap, DayOfWeek weekStart, int day)
    {
        long start = 0;
        if (snap.Unit == GanttSnapUnit.Weeks)
        {
            while ((DayOfWeek)((start + 8) % 7) != weekStart)
            {
                start--;
            }
        }

        for (var index = 0; ; index++)
        {
            var finish = snap.Unit switch
            {
                GanttSnapUnit.Days => start + snap.Count,
                GanttSnapUnit.Weeks => start + (snap.Count * 7L),
                _ => MonthStart((index + 1) * snap.Count)
            };
            if (day < finish)
            {
                return (start, finish);
            }

            start = finish;
        }
    }

    private static long MonthStart(int months) =>
        months < 9999 * 12 ? new DateOnly(1, 1, 1).AddMonths(months).DayNumber : DateOnly.MaxValue.DayNumber + 1L + Enumerable.Range(1, months - (9999 * 12)).Sum(static x => DateTime.DaysInMonth(2000, x));
}
