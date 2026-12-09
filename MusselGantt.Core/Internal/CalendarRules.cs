namespace MusselGantt.Internal;

using System.Collections.Immutable;

internal static class CalendarRules
{
    public static GanttCalendar Normalize(GanttCalendar value) =>
        value.WorkingTimes.IsDefault || value.WeekDays.IsDefault || value.Days.IsDefault ||
        value.WeekDays.Any(static x => x.WorkingTimes.IsDefault) || value.Days.Any(static x => x.WorkingTimes.IsDefault)
            ? value with
            {
                WorkingTimes = value.WorkingTimes.IsDefault ? [] : value.WorkingTimes,
                WeekDays = value.WeekDays.IsDefault ? [] : [.. value.WeekDays.Select(static x => x.WorkingTimes.IsDefault ? x with { WorkingTimes = [] } : x)],
                Days = value.Days.IsDefault ? [] : [.. value.Days.Select(static x => x.WorkingTimes.IsDefault ? x with { WorkingTimes = [] } : x)]
            }
            : value;

    public static string? Problem(ImmutableArray<GanttCalendar> calendars, string projectId)
    {
        var byId = new Dictionary<string, GanttCalendar>(calendars.Length, StringComparer.Ordinal);
        foreach (var calendar in calendars)
        {
            if (String.IsNullOrEmpty(calendar.Id))
            {
                return "The ID of a calendar is empty.";
            }

            if (!byId.TryAdd(calendar.Id, calendar))
            {
                return $"The calendar '{calendar.Id}' is given more than once.";
            }
        }

        if (!byId.ContainsKey(projectId))
        {
            return $"The project calendar '{projectId}' is not in the calendars.";
        }

        foreach (var calendar in calendars)
        {
            GanttCalendar? baseCalendar = null;
            if (calendar.BaseCalendarId is { } baseId)
            {
                if (!byId.TryGetValue(baseId, out baseCalendar))
                {
                    return $"The base calendar '{baseId}' of the calendar '{calendar.Id}' does not exist.";
                }

                if (baseCalendar.BaseCalendarId is not null)
                {
                    return $"The calendar '{baseId}' has a base, so it cannot be the base of the calendar '{calendar.Id}'.";
                }
            }

            if (Problem(calendar, false) is { } problem)
            {
                return problem;
            }

            if (Problem(Flatten(calendar, baseCalendar), true) is { } flattened)
            {
                return flattened;
            }
        }

        return null;
    }

    public static string? Problem(GanttCalendar value, bool working)
    {
        if (TimesProblem(value.WorkingTimes) is { } times)
        {
            return $"The working times of the calendar '{value.Id}' {times}.";
        }

        var workingDays = new bool[7];
        Array.Fill(workingDays, value.WorkingTimes.Length > 0);
        var weekdays = new HashSet<DayOfWeek>();
        foreach (var weekDay in value.WeekDays)
        {
            if (weekDay.Day is < DayOfWeek.Sunday or > DayOfWeek.Saturday)
            {
                return $"The day of the week {(int)weekDay.Day} is not defined.";
            }

            if (!weekdays.Add(weekDay.Day))
            {
                return $"The day of the week {weekDay.Day} is given more than once in the calendar '{value.Id}'.";
            }

            if (TimesProblem(weekDay.WorkingTimes) is { } dayTimes)
            {
                return $"The working times of {weekDay.Day} {dayTimes}.";
            }

            workingDays[(int)weekDay.Day] = weekDay.WorkingTimes.Length > 0;
        }

        if (working && !workingDays.Contains(true))
        {
            return $"The calendar '{value.Id}' has no working day of the week.";
        }

        var dates = new HashSet<DateOnly>();
        foreach (var day in value.Days)
        {
            if (!dates.Add(day.Date))
            {
                return $"The date {day.Date:yyyy-MM-dd} is given more than once in the calendar '{value.Id}'.";
            }

            if (!Enum.IsDefined(day.Kind))
            {
                return $"The kind of the date {day.Date:yyyy-MM-dd} is not defined.";
            }

            if ((day.Color is { } color) && !ColorValues.IsColor(color))
            {
                return $"The color '{color}' of the date {day.Date:yyyy-MM-dd} is not a CSS color.";
            }

            if ((day.WorkingTimes.Length > 0) && (day.Kind != GanttDayKind.Working))
            {
                return $"The date {day.Date:yyyy-MM-dd} has working times but is not a working day.";
            }

            if (TimesProblem(day.WorkingTimes) is { } dateTimes)
            {
                return $"The working times of the date {day.Date:yyyy-MM-dd} {dateTimes}.";
            }
        }

        return null;
    }

    public static GanttCalendar Flatten(GanttCalendar calendar, GanttCalendar? baseCalendar)
    {
        if (baseCalendar is null)
        {
            return calendar;
        }

        var weekDays = baseCalendar.WeekDays.ToDictionary(static x => x.Day);
        foreach (var weekDay in calendar.WeekDays)
        {
            weekDays[weekDay.Day] = weekDay;
        }

        var days = baseCalendar.Days.ToDictionary(static x => x.Date);
        foreach (var day in calendar.Days)
        {
            days[day.Date] = day;
        }

        return calendar with
        {
            BaseCalendarId = null,
            WorkingTimes = baseCalendar.WorkingTimes,
            WeekDays = [.. weekDays.Values.OrderBy(static x => x.Day)],
            Days = [.. days.Values.OrderBy(static x => x.Date)]
        };
    }

    public static GanttCalendar? Overlap(WorkCalendar own, IReadOnlyList<WorkCalendar> others)
    {
        var weekly = new ImmutableArray<GanttWorkingTime>[7];
        var any = false;
        for (var day = DayOfWeek.Sunday; day <= DayOfWeek.Saturday; day++)
        {
            ImmutableArray<GanttWorkingTime> union = [];
            foreach (var other in others)
            {
                union = Union(union, other.WeekTimes(day));
            }

            weekly[(int)day] = Intersect(own.WeekTimes(day), union);
            any |= weekly[(int)day].Length > 0;
        }

        if (!any)
        {
            return null;
        }

        var numbers = new SortedSet<int>(own.ExceptionDays.ToArray());
        foreach (var other in others)
        {
            numbers.UnionWith(other.ExceptionDays.ToArray());
        }

        var days = new List<GanttCalendarDay>();
        foreach (var number in numbers)
        {
            var date = DateOnly.FromDayNumber(number);
            ImmutableArray<GanttWorkingTime> union = [];
            foreach (var other in others)
            {
                union = Union(union, other.WorkingTimesOf(date));
            }

            var times = Intersect(own.WorkingTimesOf(date), union);
            if (!times.AsSpan().SequenceEqual(weekly[(int)date.DayOfWeek].AsSpan()))
            {
                days.Add(new GanttCalendarDay { Date = date, Kind = times.IsEmpty ? GanttDayKind.NonWorking : GanttDayKind.Working, WorkingTimes = times });
            }
        }

        return new GanttCalendar
        {
            Id = String.Empty,
            WorkingTimes = own.NominalTimes,
            WeekDays = [.. Enumerable.Range(0, 7).Select(x => new GanttCalendarWeekDay { Day = (DayOfWeek)x, WorkingTimes = weekly[x] })],
            Days = [.. days]
        };
    }

    public static string? TimesProblem(ImmutableArray<GanttWorkingTime> times)
    {
        var end = TimeSpan.MinValue;
        foreach (var time in times.OrderBy(static x => x.Start))
        {
            if ((time.Start < TimeSpan.Zero) || (time.End > TimeSpan.FromDays(1)) || (time.Start >= time.End))
            {
                return "must be from 0:00 to 24:00 with the start before the end";
            }

            if ((time.Start.Ticks % TimeSpan.TicksPerMinute != 0) || (time.End.Ticks % TimeSpan.TicksPerMinute != 0))
            {
                return "must be in whole minutes";
            }

            if (time.Start < end)
            {
                return "must not overlap";
            }

            end = time.End;
        }

        return null;
    }

    private static ImmutableArray<GanttWorkingTime> Union(ImmutableArray<GanttWorkingTime> x, ImmutableArray<GanttWorkingTime> y)
    {
        if (x.IsEmpty)
        {
            return y;
        }

        if (y.IsEmpty)
        {
            return x;
        }

        var builder = ImmutableArray.CreateBuilder<GanttWorkingTime>(x.Length + y.Length);
        foreach (var time in x.Concat(y).OrderBy(static t => t.Start))
        {
            if ((builder.Count > 0) && (time.Start <= builder[^1].End))
            {
                builder[^1] = builder[^1] with { End = time.End > builder[^1].End ? time.End : builder[^1].End };
            }
            else
            {
                builder.Add(time);
            }
        }

        return builder.ToImmutable();
    }

    private static ImmutableArray<GanttWorkingTime> Intersect(ImmutableArray<GanttWorkingTime> x, ImmutableArray<GanttWorkingTime> y)
    {
        var builder = ImmutableArray.CreateBuilder<GanttWorkingTime>();
        var i = 0;
        var j = 0;
        while ((i < x.Length) && (j < y.Length))
        {
            var start = x[i].Start > y[j].Start ? x[i].Start : y[j].Start;
            var end = x[i].End < y[j].End ? x[i].End : y[j].End;
            if (start < end)
            {
                builder.Add(new GanttWorkingTime(start, end));
            }

            if (x[i].End < y[j].End)
            {
                i++;
            }
            else
            {
                j++;
            }
        }

        return builder.ToImmutable();
    }
}
