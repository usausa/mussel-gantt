namespace MusselGantt;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private readonly Dictionary<string, Rollup?> rollups = new(StringComparer.Ordinal);

    private object? rollupOptionsKey;

    private GanttSnapshot? rollupSnapshot;

    [Parameter]
    public bool ShowRollup { get; set; }

    private bool RollupShown => ShowRollup && !ByResource && !Grouped;

    private void FollowRollups(IReadOnlyList<int>? differing, bool keepsOthers)
    {
        if (!RollupShown)
        {
            rollups.Clear();
            rollupOptionsKey = null;
            return;
        }

        var options = ((Axis.Origin, Axis.DayWidth, Axis.Shown, Hourly), filtered, TaskClass, progressAsOf, showCriticalPath ? (CriticalSlackLimit, MultipleCriticalPaths) : ((int, bool)?)null);
        var everyVersion = showCriticalPath || (TaskClass is not null);
        if (!keepsOthers || (differing is null) || (everyVersion && !ReferenceEquals(rollupSnapshot, snapshot)) || !Equals(options, rollupOptionsKey))
        {
            rollups.Clear();
        }
        else
        {
            foreach (var slot in differing)
            {
                Forget(slot);
            }
        }

        rollupOptionsKey = options;
        rollupSnapshot = snapshot;
    }

    private void Forget(int slot)
    {
        var tasks = snapshot.Index.Tasks;
        for (var current = slot; (current != TaskTable.Root) && (tasks.At(current) is { } node); current = node.Parent)
        {
            rollups.Remove(node.Task.Id);
        }
    }

    private Rollup?[]? RollupsOf(RowBlock block)
    {
        if (!RollupShown)
        {
            return null;
        }

        var key = new RollupKey(block.Rows, StampFor(block, barRows, AsksEveryVersion), layout.Options);
        if (block.Rollups.Has(key))
        {
            return block.Rollups.Value;
        }

        var items = new Rollup?[block.Count];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = RollupAt(block.First + i);
        }

        return block.Rollups.Set(key, BlockItems.Merge(block.Rollups.Value, items));
    }

    private Rollup? RollupAt(int index)
    {
        if ((layout[index] is not (>= 0 and var row)) || !IsClosed(index, row))
        {
            return null;
        }

        var id = snapshot.Tasks[row].Id;
        if (!rollups.TryGetValue(id, out var rollup))
        {
            rollup = CreateRollup(row);
            rollups[id] = rollup;
        }

        return rollup;
    }

    private bool IsClosed(int index, int row)
    {
        var end = row + snapshot.SizeAt(row);
        for (var member = row + 1; member < end; member++)
        {
            if (layout.AnchorOf(member) is >= 0 and var anchor)
            {
                return anchor == index;
            }
        }

        return false;
    }

    private Rollup CreateRollup(int row)
    {
        var rollup = new Rollup();
        var place = Place;
        var end = row + snapshot.SizeAt(row);
        for (var member = row + 1; member < end; member++)
        {
            if ((snapshot.SizeAt(member) > 1) || (layout.AnchorOf(member) < 0))
            {
                continue;
            }

            var task = snapshot.Tasks[member];
            var look = new RollupLook(
                colors.At(member),
                task.Progress >= 100 ? 100 : Math.Min(task.Progress, 1),
                progressAsOf is { } asOf ? snapshot.ScheduleAt(member, asOf).State : null,
                showCriticalPath && Critical.StateOf(snapshot.Index.Rows.SlotAt(member)).IsCritical,
                TaskClass?.Invoke(task));
            if (task.Kind == GanttTaskKind.Milestone)
            {
                rollup.AddMark(look, place.Point(task));
            }
            else
            {
                var (left, right) = place.Span(task.Start, task.Finish);
                rollup.AddBar(look, left, right);
            }
        }

        rollup.Settle();
        return rollup;
    }
}
