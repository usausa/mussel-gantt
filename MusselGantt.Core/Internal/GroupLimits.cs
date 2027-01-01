namespace MusselGantt.Internal;

internal sealed class GroupLimits(TaskTable tasks, CalendarIndex calendars, bool backward, TaskTable? last)
{
    private const int SearchLimit = 64;

    private const int RoundLimit = 128;

    private const int FreeRoundLimit = 6;

    private const long LongestStep = 1L << 22;

    private readonly WorkCalendar work = calendars.ProjectWork;

    private readonly Dictionary<int, DateTime> latestFinishes = [];

    private readonly Dictionary<int, DateTime> earliestStarts = [];

    public HashSet<int> Groups { get; } = [];

    public static bool IsPercent(GanttLink link) => link.Dependency.Lag is { Unit: GanttLagUnit.Percent, Value: not 0 };

    public static List<int> Find(TaskTable tasks, bool backward)
    {
        var result = new List<int>();
        var open = new Stack<int>([TaskTable.Root]);
        while (open.TryPop(out var slot))
        {
            foreach (var child in tasks[slot].Children.Items)
            {
                var node = tasks[child];
                if (!node.IsGroup || (!backward && (node.Totals.Late == 0)))
                {
                    continue;
                }

                open.Push(child);
                foreach (var link in node.Outgoing.Items)
                {
                    if (IsPercent(link) && (!backward || ScheduleRules.IsFromFinish(link.Dependency.Type)))
                    {
                        result.Add(child);
                        break;
                    }
                }
            }
        }

        return result;
    }

    public void Add(int group) => Groups.Add(group);

    public bool Covers(GanttLink link) =>
        IsPercent(link) && Groups.Contains(link.From) && (!backward || ScheduleRules.IsFromFinish(link.Dependency.Type));

    public DateTime? LatestFinish(int group) => latestFinishes.TryGetValue(group, out var value) ? value : null;

    public TaskSpan? LastSpanOf(GanttLink link) => (last is not null) && IsPercent(link) ? TaskSpan.Of(last[link.From].Task) : null;

    public TaskTable? LastOf(int group) => (last is not null) && (CoveredOf(group).Max(RateOf) < 0) ? last : null;

    public DateTime? EarliestStart(int group) => earliestStarts.TryGetValue(group, out var value) ? value : null;

    public void SettleFinishes(Func<TaskBounds> place)
    {
        int[] ordered = [.. Groups.OrderByDescending(x => tasks[x].Out)];
        for (var round = 0; round < RoundLimit; round++)
        {
            var changed = false;
            foreach (var group in ordered)
            {
                var before = LatestFinish(group);
                SettleFinish(group, place, round >= FreeRoundLimit);
                changed |= LatestFinish(group) != before;
            }

            if (!changed || (ordered.Length == 1))
            {
                return;
            }
        }
    }

    public void SettleStarts(Func<TaskBounds> place)
    {
        int[] ordered = [.. Groups.Where(x => (tasks[x].Totals.Early > 0) && CoveredOf(x).Any(static y => y.Dependency.Lag.Value > 0)).OrderBy(x => tasks[x].Out)];
        for (var round = 0; round < RoundLimit; round++)
        {
            var changed = false;
            foreach (var group in ordered)
            {
                var before = EarliestStart(group);
                SettleStart(group, place);
                changed |= EarliestStart(group) != before;
            }

            if (!changed || (ordered.Length == 1))
            {
                return;
            }
        }
    }

    private static long Minutes(long ticks) => (long)Math.Floor(ticks / (double)TimeSpan.TicksPerMinute);

    public static double RateOf(GanttLink link) => (link.Dependency.Lag.Value / 100) - (ScheduleRules.IsFromFinish(link.Dependency.Type) ? 0 : 1);

    private void SettleFinish(int group, Func<TaskBounds> place, bool kept)
    {
        GanttLink[] links = [.. CoveredOf(group)];
        var highest = links.Max(RateOf);
        var increasing = links.Min(RateOf) >= 0;
        if (!kept)
        {
            latestFinishes.Remove(group);
        }

        var bounds = place();
        var fits = (kept || (highest <= -1)) && (GapOf(bounds, group, links) >= 0);
        if (fits && (kept || FitsLater(bounds, group, links)))
        {
            return;
        }

        if (links.Select(x => bounds.LimitOf(x, default)).Aggregate(ScheduleRules.Min) is not { } end)
        {
            return;
        }

        var top = Minutes(work.Ticks(end));
        var lowest = LowestOf(bounds, group);
        var bottom = lowest is { } value ? Minutes(work.Ticks(value)) : (long?)null;
        var current = Math.Max(top, bottom ?? top);
        var fitted = default(TaskSpan);
        long? good = null;
        long? bad = fits ? top + LongestStep : null;
        var step = 1L;
        for (var i = 0; i < SearchLimit; i++)
        {
            bounds = Place(current);
            var span = bounds.SpanOf(group, !backward)!.Value;
            var gap = GapOf(bounds, span, links);
            if (gap >= 0)
            {
                good = current;
                fitted = span;
                if (increasing ? (gap == 0) || (current >= top) : (bad is null) && (work.Ticks(span.Finish) < current * TimeSpan.TicksPerMinute))
                {
                    break;
                }
            }
            else
            {
                bad = current;
                if (current <= bottom)
                {
                    break;
                }

                var reached = Minutes(work.Ticks(span.Finish));
                if (increasing && (reached > current) && (good is null))
                {
                    bottom = Math.Max(bottom ?? reached, reached);
                    lowest = span.Finish;
                    current = bottom.Value;
                    if (current >= bad)
                    {
                        break;
                    }

                    continue;
                }
            }

            if ((good is { } low) && (bad is { } high))
            {
                if (high - low <= 1)
                {
                    break;
                }

                var guess = i % 3 == 2 ? (low + high) / 2 : current + (gap < 0 ? gap : Math.Max(1, (long)(gap / (1 + Math.Max(highest, 0)))));
                current = Math.Clamp(guess, low + 1, high - 1);
                continue;
            }

            step = Math.Min(step * 4, LongestStep);
            if (good is not null)
            {
                if (step == LongestStep)
                {
                    break;
                }

                current += Math.Max(step, gap);
                if (increasing)
                {
                    current = Math.Min(current, top);
                }
            }
            else
            {
                current = Math.Max(Math.Min(current + gap, current - step), bottom ?? Int64.MinValue);
            }
        }

        var latest = DateOf(good ?? bottom ?? top);
        latestFinishes[group] = backward && (good is not null) ? FinishOf(bounds, fitted, latest, links) : latest;

        TaskBounds Place(long minutes)
        {
            latestFinishes[group] = DateOf(minutes);
            return place();
        }

        DateTime DateOf(long minutes) => (minutes == bottom) && (lowest is { } date) ? date : At(minutes);
    }

    private void SettleStart(int group, Func<TaskBounds> place)
    {
        GanttLink[] links = [.. CoveredOf(group)];
        earliestStarts.Remove(group);
        var bounds = place();
        var gap = GapOf(bounds, group, links, true);
        if (gap >= 0)
        {
            return;
        }

        var starts = tasks.Leaves(group).Where(bounds.IsFollowing).Select(x => bounds.Expected(x)?.Start).ToArray();
        if (starts.Aggregate(ScheduleRules.Max) is not { } latest)
        {
            return;
        }

        var bad = Minutes(work.Ticks(bounds.SpanOf(group, true)!.Value.Start));
        var good = Math.Max(bad + 1, Minutes(work.Ticks(latest)));
        var rate = links.Max(RateOf);
        for (var i = 0; (i < SearchLimit) && (good - bad > 1); i++)
        {
            var middle = i % 2 == 0 ? Math.Clamp(bad + (long)(-gap / rate), bad + 1, good - 1) : (bad + good) / 2;
            earliestStarts[group] = At(middle);
            var next = GapOf(place(), group, links, true);
            if (next >= 0)
            {
                good = middle;
            }
            else
            {
                bad = middle;
                gap = next;
            }
        }

        earliestStarts[group] = At(good);
    }

    private DateTime FinishOf(TaskBounds bounds, TaskSpan span, DateTime latest, ReadOnlySpan<GanttLink> links)
    {
        var end = work.Snap(latest, TimeSide.Finish);
        var finish = span.Finish > end ? span.Finish : end;
        return (finish != latest) && (GapOf(bounds, span with { Finish = latest }, links) < 0) ? finish : latest;
    }

    private bool FitsLater(TaskBounds bounds, int group, ReadOnlySpan<GanttLink> links)
    {
        if (!backward || !bounds.HasFollowing(group))
        {
            return true;
        }

        TaskSpan? span = null;
        foreach (var leaf in tasks.Leaves(group))
        {
            if (!bounds.IsFollowing(leaf) || (bounds.Expected(leaf) is not null))
            {
                span = bounds.With(span, leaf, false);
            }
        }

        return (span is { } others) && (GapOf(bounds, others with { Finish = At(Minutes(work.Ticks(others.Finish)) + LongestStep) }, links) >= 0);
    }

    private IEnumerable<GanttLink> CoveredOf(int group) => tasks[group].Outgoing.Items.ToArray().Where(Covers);

    private DateTime At(long minutes) => work.At(minutes * TimeSpan.TicksPerMinute, TimeSide.Start);

    private long GapOf(TaskBounds bounds, int group, ReadOnlySpan<GanttLink> links, bool settled = false) =>
        GapOf(bounds, bounds.SpanOf(group, settled || !backward)!.Value, links);

    private long GapOf(TaskBounds bounds, TaskSpan span, ReadOnlySpan<GanttLink> links)
    {
        var duration = work.Days(span.Start, span.Finish);
        var result = Int64.MaxValue;
        foreach (var link in links)
        {
            if (bounds.LimitOf(link, CalendarIndex.PercentOf(link.Dependency.Lag, duration)) is { } limit)
            {
                var end = ScheduleRules.IsFromFinish(link.Dependency.Type) ? span.Finish : span.Start;
                var gap = Minutes(work.Ticks(limit) - work.Ticks(end));
                result = Math.Min(result, end > limit ? Math.Min(gap, -1) : Math.Max(gap, 0));
            }
        }

        return result;
    }

    private DateTime? LowestOf(TaskBounds bounds, int group) => backward
        ? tasks.Leaves(group).Where(x => !ConstraintRules.IsMoving(tasks[x].Task)).Select(x => (DateTime?)tasks[x].Task.Finish).DefaultIfEmpty().Aggregate(ScheduleRules.Max)
        : bounds.FirstFinishOf(group);
}
