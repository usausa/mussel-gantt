namespace MusselGantt;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    [Parameter]
    public bool AutoLinkEnabled { get; set; }

    private void KeepLinks(SnapshotEditor editor, IEnumerable<string> leaving, Func<IReadOnlyList<string>> edit)
    {
        var autoLinks = AutoLinkEnabled && Gantt.CanChangeDependencies && AllowsType(GanttDependencyType.FinishToStart) ? new AutoLinks(editor, CanLink, leaving) : null;
        var arrived = edit();
        autoLinks?.Settle(arrived);
    }

    private void AddLinked(SnapshotEditor editor, GanttTask task, string? beforeId) =>
        KeepLinks(editor, [], () =>
        {
            editor.AddTask(task, beforeId);
            return [task.Id];
        });

    private bool CanLink(string id) => Gantt.CanLink(id) && (!Gantt.Snapshot.Contains(id) || Allows(id, GanttTaskPermissions.Dependencies));
}
