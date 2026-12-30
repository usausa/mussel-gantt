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

    private static readonly string[] SideNames = ["start", "finish", "point"];

    private static readonly int[] HourDays = [0, 1, 4, 5, 8, 10, 11, 12];

    private static readonly int[] AxisOrigins = [0, 5];

    private static readonly int[] HourMinutes = [0, 450, 480, 720, 750, 1020, 1320];

    private static readonly (double Amount, GanttDurationUnit Unit)[] Durations =
    [
        (0, GanttDurationUnit.WorkingDays), (0.001, GanttDurationUnit.WorkingDays), (1, GanttDurationUnit.WorkingDays), (2.5, GanttDurationUnit.WorkingDays), (3, GanttDurationUnit.WorkingDays),
        (0, GanttDurationUnit.WorkingHours), (1.5, GanttDurationUnit.WorkingHours), (6, GanttDurationUnit.WorkingHours), (90, GanttDurationUnit.WorkingMinutes), (0.4, GanttDurationUnit.WorkingMinutes), (0.7, GanttDurationUnit.WorkingMinutes)
    ];

    public static string FixturePath => Path.Combine(TestPaths.Root, "MusselGantt.Tests", "js", "fixtures", "schedule.json");

    public static string HourFixturePath => Path.Combine(TestPaths.Root, "MusselGantt.Tests", "js", "fixtures", "hours.json");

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

    [Fact]
    public void TheHourFixtureMatchesTheCode()
    {
        var expected = BuildHourFixture();
        if (Environment.GetEnvironmentVariable("MUSSELGANTT_UPDATE_FIXTURES") == "1")
        {
            File.WriteAllText(HourFixturePath, expected.Replace("\n", "\r\n", StringComparison.Ordinal), new UTF8Encoding(false));
        }

        Assert.True(File.Exists(HourFixturePath), "Run the tests once with MUSSELGANTT_UPDATE_FIXTURES=1 to write the fixture.");
        Assert.Equal(expected, File.ReadAllText(HourFixturePath).Replace("\r\n", "\n", StringComparison.Ordinal));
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
        yield return ("sixdays", new GanttCalendar { WeekDays = [new GanttCalendarWeekDay { Day = DayOfWeek.Sunday }] });
    }

    private static IEnumerable<(string Name, GanttCalendar Calendar)> HourCalendars()
    {
        yield return ("standard", new GanttCalendar());
        yield return ("shifts", new GanttCalendar
        {
            WeekDays =
            [
                new GanttCalendarWeekDay { Day = DayOfWeek.Saturday },
                new GanttCalendarWeekDay { Day = DayOfWeek.Sunday },
                new GanttCalendarWeekDay { Day = DayOfWeek.Friday, WorkingTimes = [Range(8, 0, 12, 0)] }
            ],
            Days =
            [
                new GanttCalendarDay { Date = new DateOnly(2026, 11, 3), Kind = GanttDayKind.NonWorking },
                new GanttCalendarDay { Date = new DateOnly(2026, 11, 5), Kind = GanttDayKind.Working, WorkingTimes = [Range(10, 0, 15, 30)] },
                new GanttCalendarDay { Date = new DateOnly(2026, 11, 7), Kind = GanttDayKind.Working }
            ]
        });
        yield return ("nights", new GanttCalendar { WorkingTimes = [Range(0, 0, 6, 0), Range(22, 0, 24, 0)] });
    }

    private static string BuildHourFixture()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, NewLine = "\n", Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            var first = new DateOnly(2026, 10, 26).ToDateTime(TimeOnly.MinValue);
            var samples = HourDays.SelectMany(day => HourMinutes.Select(minute => first.AddDays(day).AddMinutes(minute))).ToList();
            var picks = samples.Where(static (_, index) => index % 5 == 0).ToList();
            var sides = new[] { TimeSide.Start, TimeSide.Finish, TimeSide.Point };
            writer.WriteStartObject();
            writer.WriteStartArray("calendars");
            foreach (var (name, calendar) in HourCalendars())
            {
                var work = WorkCalendar.For(calendar);
                writer.WriteStartObject();
                writer.WriteString("name", name);
                writer.WritePropertyName("calendar");
                ScriptJson.ToElement(MusselGanttView.CalendarOf(work)).WriteTo(writer);
                writer.WriteStartArray("times");
                foreach (var time in samples)
                {
                    WriteRow(writer, Minutes(time), work.Ticks(time) / (double)TimeSpan.TicksPerMinute, Math.Round(work.Days(time), 9), Minutes(work.Snap(time, TimeSide.Start)), Minutes(work.Snap(time, TimeSide.Finish)), Minutes(work.Snap(time, TimeSide.Point)));
                }

                writer.WriteEndArray();
                writer.WriteStartArray("places");
                foreach (var origin in AxisOrigins.Select(day => DateOnly.FromDateTime(first).AddDays(day)))
                {
                    var axis = new TimeAxis(origin, 60, 40, work);
                    foreach (var time in samples)
                    {
                        var day = Dates.Day(time);
                        WriteRow(writer, origin.DayNumber, Minutes(time), axis.Hides(day) ? 1 : 0, Math.Round(axis.X(time), 6), axis.X(day), axis.XEnd(day), axis.X(day, 0.5));
                    }
                }

                writer.WriteEndArray();
                writer.WriteStartArray("shownDays");
                foreach (var origin in AxisOrigins.Select(day => DateOnly.FromDateTime(first).AddDays(day)))
                {
                    for (var index = -4; index <= 12; index++)
                    {
                        WriteRow(writer, origin.DayNumber, index, new TimeAxis(origin, 60, 40, work).DateAt(index).DayNumber);
                    }
                }

                writer.WriteEndArray();
                writer.WriteStartArray("adds");
                foreach (var time in picks)
                {
                    foreach (var days in new[] { -2.5, -1, 0.25, 3 })
                    {
                        foreach (var side in sides)
                        {
                            WriteRow(writer, Minutes(time), days, (int)side, Minutes(work.AddDays(time, days, side)));
                        }
                    }
                }

                writer.WriteEndArray();
                writer.WriteStartArray("works");
                foreach (var time in picks)
                {
                    foreach (var minutes in new[] { -600, -60, 15, 600 })
                    {
                        foreach (var side in sides)
                        {
                            WriteRow(writer, Minutes(time), minutes, (int)side, Minutes(work.AddTime(time, minutes * TimeSpan.TicksPerMinute, side)));
                        }
                    }
                }

                writer.WriteEndArray();
                var tasks = new (DateTime Start, DateTime Finish)[] { (first.AddHours(8), first.AddDays(1).AddHours(12)), (first.AddDays(1).AddHours(13), first.AddDays(3).AddHours(10)), (first.AddDays(2).AddMinutes(615), first.AddDays(2).AddMinutes(1005)), (first.AddDays(4).AddHours(9), first.AddDays(4).AddHours(9)) }
                    .Select(x => (Start: work.Snap(x.Start, TimeSide.Start), Finish: work.Snap(x.Finish, TimeSide.Finish)))
                    .Select(static x => x with { Finish = x.Finish < x.Start ? x.Start : x.Finish })
                    .ToList();
                writer.WriteStartArray("moves");
                foreach (var (start, finish) in tasks)
                {
                    foreach (var target in new[] { first.AddDays(7).AddHours(10), first.AddDays(3).AddHours(16), first.AddDays(5).AddHours(9), first.AddDays(11).AddMinutes(690) })
                    {
                        var to = work.Snap(target, TimeSide.Start);
                        var task = new GanttTask { Id = "t", Name = "t", Start = start, Finish = finish };
                        WriteRow(writer, Minutes(start), Minutes(finish), Minutes(to), Minutes(ScheduleRules.MoveTo(work, task, to).Finish));
                    }
                }

                writer.WriteEndArray();
                writer.WriteStartArray("dayMoves");
                foreach (var (start, finish) in tasks)
                {
                    var task = new GanttTask { Id = "t", Name = "t", Start = start, Finish = finish };
                    foreach (var days in new[] { -1, 1, 3, 4, 7 })
                    {
                        var (movedStart, movedFinish) = ScheduleRules.MoveTo(work, task, Dates.Add(start, TimeSpan.FromDays(days)));
                        WriteRow(writer, Minutes(start), Minutes(finish), days, Minutes(movedStart), Minutes(movedFinish));
                    }
                }

                writer.WriteEndArray();
                writer.WriteStartArray("dayShifts");
                foreach (var (start, finish) in tasks)
                {
                    var task = new GanttTask { Id = "t", Name = "t", Start = start, Finish = finish };
                    foreach (var steps in new[] { -2, -1, 1, 3 })
                    {
                        var (movedStart, movedFinish) = ScheduleRules.MoveTo(work, task, work.AddDays(start, steps, TimeSide.Start));
                        WriteRow(writer, Minutes(start), Minutes(finish), steps, Minutes(movedStart), Minutes(movedFinish));
                    }
                }

                writer.WriteEndArray();
                writer.WriteStartArray("done");
                var place = new TimePlace(new TimeAxis(DateOnly.FromDateTime(first), 60, TimeSpan.MinutesPerDay), true);
                foreach (var (start, finish) in tasks.Where(static x => x.Finish > x.Start))
                {
                    foreach (var progress in new[] { 0, 1, 33, 50, 67, 99, 100 })
                    {
                        var right = Geometry.DoneRight(work, start, progress, work.Days(start, finish), place.Start(start), place.Finish(start, finish), place);
                        WriteRow(writer, Minutes(start), Minutes(finish), progress, Math.Round(Minutes(first) + right, 6));
                    }
                }

                writer.WriteEndArray();
                writer.WriteStartArray("dayDone");
                var dayPlace = new TimePlace(new TimeAxis(DateOnly.FromDateTime(first), 60, 1), false);
                foreach (var (start, finish) in tasks.Where(static x => x.Finish > x.Start))
                {
                    foreach (var progress in new[] { 0, 1, 33, 50, 67, 99, 100 })
                    {
                        var right = Geometry.DoneRight(work, start, progress, work.Days(start, finish), dayPlace.Start(start), dayPlace.Finish(start, finish), dayPlace);
                        WriteRow(writer, Minutes(start), Minutes(finish), progress, Math.Round(DateOnly.FromDateTime(first).DayNumber + right, 6));
                    }
                }

                writer.WriteEndArray();
                writer.WriteStartArray("drops");
                var starts = HourDays.Select(day => (Hourly: false, Value: (long)DateOnly.FromDateTime(first).DayNumber + day)).Concat(picks.Select(static time => (Hourly: true, Value: Minutes(time))));
                foreach (var (hourly, value) in starts)
                {
                    foreach (var (amount, unit) in Durations)
                    {
                        foreach (var alt in new[] { false, true })
                        {
                            var (start, finish, milestone) = MusselGanttView.DropRange(work, hourly, value, amount, unit, alt);
                            WriteRow(writer, hourly ? 1 : 0, value, amount, (int)unit, alt ? 1 : 0, Minutes(start), Minutes(finish), milestone ? 1 : 0);
                        }
                    }
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            WriteRecounts(writer, first);
            writer.WriteStartArray("sides");
            foreach (var name in SideNames)
            {
                writer.WriteStringValue(name);
            }

            writer.WriteEndArray();
            writer.WriteStartArray("texts");
            foreach (var name in Cultures)
            {
                var language = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo(name));
                var format = language.Culture.DateTimeFormat;
                writer.WriteStartObject();
                writer.WriteString("culture", name);
                writer.WriteStartObject("texts");
                writer.WriteString("datePattern", format.ShortDatePattern);
                writer.WriteString("dateSeparator", format.DateSeparator);
                WriteList(writer, "dayNames", format.AbbreviatedDayNames);
                WriteList(writer, "monthNames", format.MonthNames.Take(12));
                WriteList(writer, "abbreviatedMonthNames", format.AbbreviatedMonthNames.Take(12));
                writer.WriteString("eraName", format.GetEraName(1));
                writer.WriteString("dateWithDay", language.DateWithDayFormat);
                writer.WriteString("dateTime", language.DateTimeFormat);
                writer.WriteString("workingDayUnit", language.WorkingDayUnit);
                writer.WriteString("workingHourUnit", language.WorkingHourUnit);
                writer.WriteString("workingMinuteUnit", language.WorkingMinuteUnit);
                writer.WriteEndObject();
                writer.WriteStartArray("clocks");
                foreach (var (time, end) in new[] { (first.AddHours(8), false), (first.AddMinutes(1025), true), (first.AddDays(1), true), (first.AddDays(1), false), (first.AddMinutes(545), false) })
                {
                    writer.WriteStartArray();
                    writer.WriteNumberValue(Minutes(time));
                    writer.WriteBooleanValue(end);
                    writer.WriteStringValue(TextFormats.DateTimeWithDay(time, end, language));
                    writer.WriteEndArray();
                }

                writer.WriteEndArray();
                writer.WriteStartArray("durations");
                foreach (var (value, unit) in new[] { (1.5, GanttDurationUnit.WorkingDays), (0.333333, GanttDurationUnit.WorkingDays), (2.25, GanttDurationUnit.WorkingHours), (90, GanttDurationUnit.WorkingMinutes), (0, GanttDurationUnit.WorkingHours) })
                {
                    writer.WriteStartArray();
                    writer.WriteNumberValue(value);
                    writer.WriteNumberValue((int)unit);
                    writer.WriteStringValue(TextFormats.Duration(value, unit, language));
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
                foreach (var day in calendar.WeekDays.Where(static x => x.WorkingTimes.IsEmpty))
                {
                    writer.WriteNumberValue((int)day.Day);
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
                        var task = new GanttTask { Id = "t", Name = "t", Start = work.DayStart(DateOnly.FromDayNumber(start)), Finish = work.DayEnd(DateOnly.FromDayNumber(finish)) };
                        var (movedStart, movedFinish) = ScheduleRules.MoveTo(work, task, work.DayStart(DateOnly.FromDayNumber(to)));
                        var moved = Dates.FinishDay(movedStart, movedFinish);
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
                        var left = axis.X(Dates.StartDay(task));
                        var right = axis.XEnd(Dates.FinishDay(task));
                        writer.WriteStartArray();
                        writer.WriteNumberValue(start);
                        writer.WriteNumberValue(finish);
                        writer.WriteNumberValue(progress);
                        writer.WriteNumberValue(Math.Round(first + Geometry.DoneRight(snapshot.Work, task, snapshot.GetDuration("t"), left, right, new TimePlace(axis, false)), 6));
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
        var work = WorkCalendar.For(calendar);
        gantt.Add(new GanttTask { Id = "t", Name = "t", Start = work.DayStart(DateOnly.FromDayNumber(start)), Finish = work.DayEnd(DateOnly.FromDayNumber(finish)), Mode = GanttTaskMode.Manual });
        return gantt.Snapshot;
    }

    private static GanttWorkingTime Range(int startHour, int startMinute, int endHour, int endMinute) =>
        new(new TimeSpan(startHour, startMinute, 0), new TimeSpan(endHour, endMinute, 0));

    private static void WriteRecounts(Utf8JsonWriter writer, DateTime first)
    {
        var spans = new (DateTime Start, DateTime Finish)[] { (first.AddHours(8), first.AddDays(1).AddHours(12)), (first.AddDays(1).AddHours(13), first.AddDays(3).AddHours(10)), (first.AddDays(2).AddMinutes(615), first.AddDays(2).AddMinutes(1005)), (first.AddDays(4), first.AddDays(9)), (first.AddDays(4).AddHours(9), first.AddDays(4).AddHours(9)) };
        var calendars = HourCalendars().ToList();
        writer.WriteStartArray("recounts");
        foreach (var (fromName, fromCalendar) in calendars)
        {
            foreach (var (toName, toCalendar) in calendars.Where(x => x.Name != fromName))
            {
                var gantt = new Gantt();
                gantt.SetCalendars([new GanttCalendar { Id = "always", WeekDays = [], WorkingTimes = [Range(0, 0, 24, 0)] }, fromCalendar with { Id = "from" }, toCalendar with { Id = "to" }], "always");
                gantt.Add(new GanttResource { Id = "r1", CalendarId = "from" });
                gantt.Add(new GanttResource { Id = "r2", CalendarId = "to" });
                for (var i = 0; i < spans.Length; i++)
                {
                    gantt.Add(new GanttTask { Id = $"t{i}", Name = "t", Start = spans[i].Start, Finish = spans[i].Finish, Assignments = [new GanttAssignment("r1")] });
                }

                var before = gantt.Snapshot;
                for (var i = 0; i < spans.Length; i++)
                {
                    gantt.Replace(gantt.Find($"t{i}")! with { Assignments = [new GanttAssignment("r2")] });
                }

                var after = gantt.Snapshot;
                writer.WriteStartObject();
                writer.WriteString("name", $"{fromName} {toName}");
                writer.WritePropertyName("before");
                ScriptJson.ToElement(MusselGanttView.CalendarOf(before.WorkOf(before.Find("t0")!))).WriteTo(writer);
                writer.WritePropertyName("after");
                ScriptJson.ToElement(MusselGanttView.CalendarOf(after.WorkOf(after.Find("t0")!))).WriteTo(writer);
                writer.WriteStartArray("rows");
                for (var i = 0; i < spans.Length; i++)
                {
                    var was = before.Find($"t{i}")!;
                    var now = after.Find($"t{i}")!;
                    WriteRow(writer, Minutes(was.Start), Minutes(was.Finish), Minutes(now.Start), Minutes(now.Finish));
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }
        }

        writer.WriteEndArray();
    }

    private static long Minutes(DateTime time) => time.Ticks / TimeSpan.TicksPerMinute;

    private static void WriteRow(Utf8JsonWriter writer, params double[] values)
    {
        writer.WriteStartArray();
        foreach (var value in values)
        {
            writer.WriteNumberValue(value);
        }

        writer.WriteEndArray();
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
