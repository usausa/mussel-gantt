namespace MusselGantt.Internal;

using System.Collections.Immutable;

internal static class GanttColors
{
    public static ImmutableDictionary<string, GanttTaskColor> Resolve(GanttSnapshot snapshot, GanttColorMode mode, int autoLevel, int paletteSize)
    {
        var size = Math.Max(1, paletteSize);
        var builder = ImmutableDictionary.CreateBuilder<string, GanttTaskColor>(StringComparer.Ordinal);
        if (mode == GanttColorMode.Resource)
        {
            var resourceColors = ResourceColors(snapshot, size);
            foreach (var task in snapshot.Tasks)
            {
                builder[task.Id] = task switch
                {
                    { Color: { } color } => new GanttTaskColor(GanttColorKind.Color, color),
                    _ when snapshot.HasChildren(task.Id) => new GanttTaskColor(GanttColorKind.GroupDefault),
                    { Assignments: [var first, ..] } when resourceColors.TryGetValue(first.ResourceId, out var resourceColor) => resourceColor,
                    _ => new GanttTaskColor(GanttColorKind.TaskDefault)
                };
            }

            return builder.ToImmutable();
        }

        var next = 0;
        foreach (var task in snapshot.Tasks)
        {
            var group = snapshot.HasChildren(task.Id);
            if (task.Color is { } color)
            {
                builder[task.Id] = new GanttTaskColor(GanttColorKind.Color, color);
            }
            else if ((mode == GanttColorMode.Group) && group && (snapshot.GetLevel(task.Id) == autoLevel))
            {
                builder[task.Id] = new GanttTaskColor(GanttColorKind.Palette, null, next++ % size);
            }
            else if ((task.ParentId is { } parentId) && builder.TryGetValue(parentId, out var inherited) && (inherited.Kind is GanttColorKind.Color or GanttColorKind.Palette))
            {
                builder[task.Id] = inherited;
            }
            else
            {
                builder[task.Id] = new GanttTaskColor(group ? GanttColorKind.GroupDefault : GanttColorKind.TaskDefault);
            }
        }

        return builder.ToImmutable();
    }

    public static ImmutableDictionary<string, GanttTaskColor> ResourceColors(GanttSnapshot snapshot, int paletteSize)
    {
        var size = Math.Max(1, paletteSize);
        var builder = ImmutableDictionary.CreateBuilder<string, GanttTaskColor>(StringComparer.Ordinal);
        var next = 0;
        foreach (var resource in snapshot.Resources)
        {
            builder[resource.Id] = resource.Color is { } color
                ? new GanttTaskColor(GanttColorKind.Color, color)
                : new GanttTaskColor(GanttColorKind.Palette, null, next++ % size);
        }

        return builder.ToImmutable();
    }
}
