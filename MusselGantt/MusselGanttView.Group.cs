namespace MusselGantt;

using System.Collections.Immutable;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private static readonly object HeadingKey = new();

    private Func<GanttTask, string?>? groupParameter;

    private RowGroups? groups;

    private IReadOnlyCollection<string>? collapsedGroupsParameter;

    private ImmutableHashSet<string> collapsedGroups = ImmutableHashSet.Create<string>(StringComparer.Ordinal);

    [Parameter]
    public Func<GanttTask, string?>? GroupBy { get; set; }

    [Parameter]
    public IReadOnlyCollection<string>? CollapsedGroups { get; set; }

    [Parameter]
    public EventCallback<IReadOnlyCollection<string>> CollapsedGroupsChanged { get; set; }

    private bool Grouped => (groups is not null) && !ByResource;

    internal Task OnToggleGroupAsync(string name) =>
        Grouped ? SetCollapsedGroupsAsync(collapsedGroups.SymmetricExcept([name])) : Task.CompletedTask;

    private void UpdateGroups(bool load)
    {
        if (!ReferenceEquals(CollapsedGroups, collapsedGroupsParameter))
        {
            collapsedGroupsParameter = CollapsedGroups;
            collapsedGroups = CollapsedGroups is null ? ImmutableHashSet.Create<string>(StringComparer.Ordinal) : ImmutableHashSet.CreateRange(StringComparer.Ordinal, CollapsedGroups);
        }

        if (!load && ReferenceEquals(GroupBy, groupParameter))
        {
            return;
        }

        if (!load)
        {
            HoldAnchor();
        }

        groupParameter = GroupBy;
        ApplyGroups(Gantt.Snapshot);
        filterChanged = true;
    }

    private void ApplyGroups(GanttSnapshot target) => groups = GroupBy is { } groupOf ? RowGroups.Of(target, groupOf) : null;

    private async Task SetCollapsedGroupsAsync(IEnumerable<string> names)
    {
        var next = names.ToImmutableHashSet(StringComparer.Ordinal);
        if (next.SetEquals(collapsedGroups))
        {
            return;
        }

        collapsedGroups = next;
        StateHasChanged();
        if (IsBound(CollapsedGroupsChanged, nameof(CollapsedGroups)))
        {
            collapsedGroupsParameter = collapsedGroups;
        }

        await NotifyAsync(CollapsedGroupsChanged, collapsedGroups).ConfigureAwait(true);
        await ShowFilteredAsync().ConfigureAwait(true);
    }

    private string HeadingText(RowGroup group) => group.Name.Length > 0 ? group.Name : Gantt.EffectiveOptions.UngroupedRowName(uiCulture);

    private TableRowData HeadingRow(int index)
    {
        var group = layout.GroupAt(index)!;
        return Variant(KeyOf(index), new TableRowData(RowKind.Heading, null, 0, true, HeadingText(group)) { Toggle = true, Heading = group.Name, Count = group.Rows.Length });
    }

    private BarRowData HeadingBar(int index)
    {
        var group = layout.GroupAt(index)!;
        var start = DateTime.MaxValue;
        var finish = DateTime.MinValue;
        foreach (var row in group.Rows)
        {
            var task = snapshot.Tasks[row];
            start = task.Start < start ? task.Start : start;
            finish = task.Finish > finish ? task.Finish : finish;
        }

        var (left, right) = Place.Span(start, finish);
        return new BarRowData(string.Empty, BarShape.Line, left, right, right) { Group = true, Tooltip = HeadingText(group) };
    }
}
