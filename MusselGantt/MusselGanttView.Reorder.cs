namespace MusselGantt;

using System.Collections.Immutable;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private bool? sentMovable;

    [Parameter]
    public EventCallback<GanttTaskReorderingEventArgs> TaskReordering { get; set; }

    [Parameter]
    public EventCallback<GanttTaskReorderedEventArgs> TaskReordered { get; set; }

    internal ScriptReorder ReorderTargets(GanttSelection? selection)
    {
        var current = Gantt.Snapshot;
        var roots = Roots((selection ?? Selection).TaskIds);
        if (MoveRefusal(roots) is { } refusal)
        {
            return new ScriptReorder(roots.Count, Gantt.EffectiveOptions.Localize(refusal).Message, []);
        }

        var check = new MoveCheck(current, roots);
        var texts = new Dictionary<string, string?>(StringComparer.Ordinal);
        var refused = new List<ScriptRefusal>();
        for (var row = 0; row < layout.Count; row++)
        {
            var task = layout[row];
            if (task == RowLayout.EmptyRow)
            {
                break;
            }

            if ((task < 0) || (DropParent(current, task) is not { } parentId))
            {
                continue;
            }

            if (!texts.TryGetValue(parentId, out var text))
            {
                text = DropRefusal(check, current, parentId) is { } reason ? Gantt.EffectiveOptions.Localize(reason).Message : null;
                texts[parentId] = text;
            }

            if (text is null)
            {
                continue;
            }

            if ((refused.Count > 0) && (refused[^1].To == row - 1) && String.Equals(refused[^1].Reason, text, StringComparison.Ordinal))
            {
                refused[^1] = refused[^1] with { To = row };
            }
            else
            {
                refused.Add(new ScriptRefusal(row, row, text));
            }
        }

        return new ScriptReorder(roots.Count, null, refused);
    }

    internal async Task<ScriptCommitResult> CommitReorderAsync(string? aboveId, long startVersion, int rejectionsSeen, GanttSelection? selection)
    {
        List<string> roots = [];
        string? parentId = null;
        string? beforeId = null;
        var moved = false;
        var result = await CommitAsync(
            GanttOperation.Reorder,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                var current = Gantt.Snapshot;
                roots = Roots(Selection.TaskIds);
                var reason = MoveRefusal(roots);
                if ((reason is null) && (((aboveId is not null) && (layout.IndexOf(aboveId) < 0)) || stamps.StructureChanged(startVersion)))
                {
                    reason = Reason(GanttReasonKind.Changed);
                }

                if (reason is not null)
                {
                    return Plan(reason, static _ => { });
                }

                (parentId, beforeId) = DropTarget(current, aboveId, roots);
                reason = parentId is null ? null : DropRefusal(new MoveCheck(current, roots), current, parentId);
                if ((reason is not null) || Unmoved(current, roots, parentId, beforeId))
                {
                    return Plan(reason, static _ => { });
                }

                return Plan(null, editor => KeepLinks(editor, roots, () =>
                {
                    editor.MoveTasks(roots, parentId, beforeId);
                    return roots;
                }));
            },
            async changes =>
            {
                var args = new GanttTaskReorderingEventArgs(roots, parentId, beforeId, changes);
                await TaskReordering.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes =>
            {
                moved = true;
                return TaskReordered.InvokeAsync(new GanttTaskReorderedEventArgs(roots, parentId, beforeId, changes));
            }).ConfigureAwait(true);
        if (moved && !IsDisposed)
        {
            Prepare();
            await PushSelectionAsync(Selection.ActiveTaskId is { } active ? layout.IndexOf(active) : -1).ConfigureAwait(true);
        }

        return result;
    }

    private async Task PushMovableAsync()
    {
        if (controller is null)
        {
            return;
        }

        var movable = Selection.WholeRows && (MoveRefusal(Roots(Selection.TaskIds)) is null);
        if (movable == sentMovable)
        {
            return;
        }

        sentMovable = movable;
        await RunScriptAsync("setMovable", movable).ConfigureAwait(true);
    }

    private GanttReason? MoveRefusal(List<string> roots)
    {
        if (roots.Count == 0)
        {
            return Reason(GanttReasonKind.Changed);
        }

        return ReadOnly || ByResource || Arranged || !roots.SelectMany(Family).All(id => Allows(id, GanttTaskPermissions.Other)) ? Reason(GanttReasonKind.NotAllowed) : null;
    }

    private GanttReason? DropRefusal(MoveCheck check, GanttSnapshot current, string parentId) =>
        check.Check(parentId, id => TextFormats.Number(current, id, TaskNumbers)) ?? (Allows(parentId, GanttTaskPermissions.Other) ? null : Reason(GanttReasonKind.NotAllowed));

    private string? DropParent(GanttSnapshot current, int row)
    {
        var task = current.Tasks[row];
        return (current.SizeAt(row) > 1) && !collapsed.Contains(task.Id) ? task.Id : task.ParentId;
    }

    private (string? ParentId, string? BeforeId) DropTarget(GanttSnapshot current, string? aboveId, IEnumerable<string> roots)
    {
        var moved = new HashSet<string>(roots, StringComparer.Ordinal);
        if ((aboveId is null) || (current.RowOf(aboveId) is not (>= 0 and var row)))
        {
            return (null, FirstUnmoved(Siblings(current, null), null, moved));
        }

        var parentId = DropParent(current, row);
        return (parentId, FirstUnmoved(Siblings(current, parentId), String.Equals(parentId, aboveId, StringComparison.Ordinal) ? null : aboveId, moved));
    }

    private ImmutableArray<GanttTask> Siblings(GanttSnapshot current, string? parentId)
    {
        var siblings = parentId is null ? current.TopLevel : current.GetChildren(parentId);
        if ((sort is null) || Grouped)
        {
            return siblings;
        }

        var shown = ShownLayout(current);
        return [.. siblings.Where(x => shown.AnchorOf(x.Id) >= 0).OrderBy(x => shown.AnchorOf(x.Id))];
    }

    private static string? FirstUnmoved(ImmutableArray<GanttTask> siblings, string? afterId, HashSet<string> moved)
    {
        var passed = afterId is null;
        foreach (var sibling in siblings)
        {
            if (!passed)
            {
                passed = String.Equals(sibling.Id, afterId, StringComparison.Ordinal);
                continue;
            }

            if (!moved.Contains(sibling.Id))
            {
                return sibling.Id;
            }
        }

        return null;
    }

    private static bool Unmoved(GanttSnapshot current, List<string> roots, string? parentId, string? beforeId)
    {
        var siblings = parentId is null ? current.TopLevel : current.GetChildren(parentId);
        var moved = new HashSet<string>(roots, StringComparer.Ordinal);
        var order = new List<string>(siblings.Length + roots.Count);
        foreach (var sibling in siblings)
        {
            if (String.Equals(sibling.Id, beforeId, StringComparison.Ordinal))
            {
                order.AddRange(roots);
            }

            if (!moved.Contains(sibling.Id))
            {
                order.Add(sibling.Id);
            }
        }

        if (beforeId is null)
        {
            order.AddRange(roots);
        }

        return order.SequenceEqual(siblings.Select(static x => x.Id), StringComparer.Ordinal);
    }
}
