namespace MusselGantt;

using System.Globalization;
using System.Text;
using System.Text.Json;

using MusselGantt.Internal;

public sealed class ScheduleParityTests
{
    private static readonly string[] Cultures = ["ja-JP", "en-US", "en-GB", "de-DE", "fr-FR", "zh-CN", "ko-KR", "th-TH", "ar-SA", string.Empty];

    private static readonly DateOnly[] Samples =
    [
        new(2026, 11, 2), new(2026, 1, 9), new(1999, 12, 31), new(2000, 2, 29), new(987, 6, 5), new(1, 1, 1), new(9999, 12, 31)
    ];

    public static string FixturePath => Path.Combine(TestPaths.Root, "MusselGantt.Tests", "js", "fixtures", "schedule.json");

    [Fact]
    public void TheScheduleFixtureMatchesTheCode()
    {
        var expected = BuildFixture();
        if (Environment.GetEnvironmentVariable("MUSSELGANTT_UPDATE_FIXTURES") == "1")
        {
            File.WriteAllText(FixturePath, expected.Replace("\n", "\r\n", StringComparison.Ordinal), new UTF8Encoding(false));
        }

        Assert.True(File.Exists(FixturePath), "Run the tests once with MUSSELGANTT_UPDATE_FIXTURES=1 to write the fixture.");
        Assert.Equal(expected, File.ReadAllText(FixturePath).Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    private static IEnumerable<(string Name, GanttCalendar Calendar)> Calendars()
    {
        yield return ("weekdays", new GanttCalendar());
        yield return ("holidays", new GanttCalendar
        {
            Days =
            [
                new GanttCalendarDay { Date = new DateOnly(2026, 11, 3), Kind = GanttDayKind.NonWorking },
                new GanttCalendarDay { Date = new DateOnly(2026, 11, 7), Kind = GanttDayKind.Working },
                new GanttCalendarDay { Date = new DateOnly(2026, 11, 23), Kind = GanttDayKind.NonWorking }
            ]
        });
        yield return ("sixdays", new GanttCalendar { NonWorkingDays = [DayOfWeek.Sunday] });
    }

    private static string BuildFixture()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, NewLine = "\n", Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            var first = new DateOnly(2026, 10, 26).DayNumber;
            writer.WriteStartObject();
            writer.WriteStartArray("calendars");
            foreach (var (name, calendar) in Calendars())
            {
                var work = WorkCalendar.For(calendar);
                writer.WriteStartObject();
                writer.WriteString("name", name);
                writer.WriteStartArray("off");
                foreach (var day in calendar.NonWorkingDays)
                {
                    writer.WriteNumberValue((int)day);
                }

                writer.WriteEndArray();
                writer.WriteStartArray("days");
                foreach (var day in calendar.Days)
                {
                    writer.WriteNumberValue(day.Date.DayNumber);
                    writer.WriteNumberValue(day.Kind == GanttDayKind.Working ? 2 : 1);
                }

                writer.WriteEndArray();
                writer.WriteStartArray("working");
                for (var day = first; day < first + 42; day++)
                {
                    writer.WriteBooleanValue(work.IsWorking(DateOnly.FromDayNumber(day)));
                }

                writer.WriteEndArray();
                writer.WriteStartArray("adds");
                foreach (var start in new[] { first, first + 5, first + 8, first + 12, first + 27 })
                {
                    foreach (var count in new[] { -6, -1, 0, 1, 2, 9 })
                    {
                        writer.WriteStartArray();
                        writer.WriteNumberValue(start);
                        writer.WriteNumberValue(count);
                        writer.WriteNumberValue(work.Add(DateOnly.FromDayNumber(start), count).DayNumber);
                        writer.WriteEndArray();
                    }
                }

                writer.WriteEndArray();
                writer.WriteStartArray("moves");
                foreach (var (start, finish) in new[] { (first + 2, first + 4), (first + 9, first + 15), (first + 5, first + 6), (first + 12, first + 12) })
                {
                    foreach (var to in new[] { first + 1, first + 7, first + 8, first + 20 })
                    {
                        var task = new GanttTask { Id = "t", Name = "t", Start = DateOnly.FromDayNumber(start), Finish = DateOnly.FromDayNumber(finish) };
                        var (_, moved) = ScheduleRules.MoveTo(work, task, DateOnly.FromDayNumber(to));
                        writer.WriteStartArray();
                        writer.WriteNumberValue(start);
                        writer.WriteNumberValue(finish);
                        writer.WriteNumberValue(to);
                        writer.WriteNumberValue(moved.DayNumber);
                        writer.WriteEndArray();
                    }
                }

                writer.WriteEndArray();
                writer.WriteStartArray("done");
                foreach (var (start, finish) in new[] { (first + 2, first + 4), (first + 4, first + 15), (first + 12, first + 13), (first + 5, first + 6) })
                {
                    var snapshot = Snapshot(calendar, start, finish);
                    foreach (var progress in new[] { 0, 1, 33, 50, 67, 99, 100 })
                    {
                        var task = snapshot.Tasks[0] with { Progress = progress };
                        var axis = new TimeAxis(DateOnly.FromDayNumber(first), 60, 1);
                        var left = axis.X(task.Start);
                        var right = axis.XEnd(task.Finish);
                        writer.WriteStartArray();
                        writer.WriteNumberValue(start);
                        writer.WriteNumberValue(finish);
                        writer.WriteNumberValue(progress);
                        writer.WriteNumberValue(Math.Round(first + Geometry.DoneRight(snapshot, task, snapshot.GetDuration("t"), left, right, axis), 6));
                        writer.WriteEndArray();
                    }
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray("dates");
            foreach (var name in Cultures)
            {
                var language = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo(name));
                var format = language.Culture.DateTimeFormat;
                writer.WriteStartObject();
                writer.WriteString("culture", name);
                writer.WriteStartObject("texts");
                writer.WriteString("datePattern", format.ShortDatePattern);
                writer.WriteString("editDatePattern", language.EditDateFormat);
                writer.WriteString("dateSeparator", format.DateSeparator);
                WriteList(writer, "dayNames", format.AbbreviatedDayNames);
                WriteList(writer, "monthNames", format.MonthNames.Take(12));
                WriteList(writer, "abbreviatedMonthNames", format.AbbreviatedMonthNames.Take(12));
                writer.WriteString("eraName", format.GetEraName(1));
                writer.WriteString("dateWithDay", language.DateWithDayFormat);
                writer.WriteEndObject();
                writer.WriteStartArray("samples");
                foreach (var date in Samples)
                {
                    writer.WriteStartArray();
                    writer.WriteNumberValue(date.DayNumber);
                    writer.WriteStringValue(TextFormats.DateWithDay(date, language));
                    writer.WriteEndArray();
                }

                writer.WriteEndArray();
                writer.WriteStartArray("edits");
                foreach (var date in Samples)
                {
                    writer.WriteStartArray();
                    writer.WriteNumberValue(date.DayNumber);
                    writer.WriteStringValue(TextFormats.EditDate(date, language));
                    writer.WriteEndArray();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static GanttSnapshot Snapshot(GanttCalendar calendar, int start, int finish)
    {
        var gantt = new Gantt();
        gantt.SetCalendar(calendar);
        gantt.Add(new GanttTask { Id = "t", Name = "t", Start = DateOnly.FromDayNumber(start), Finish = DateOnly.FromDayNumber(finish), Mode = GanttTaskMode.Manual });
        return gantt.Snapshot;
    }

    private static void WriteList(Utf8JsonWriter writer, string name, IEnumerable<string> values)
    {
        writer.WriteStartArray(name);
        foreach (var value in values)
        {
            writer.WriteStringValue(value);
        }

        writer.WriteEndArray();
    }
}
