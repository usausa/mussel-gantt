namespace MusselGantt;

using System.Globalization;

using Microsoft.AspNetCore.Components.Rendering;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private const int LoadCacheLimit = 50_000;

    private const double LoadTextGap = 4;

    private readonly Dictionary<(string Id, DateTime Start), GanttResourceLoad> loads = [];

    private object? loadsKey;

    private void AddLoads(RenderTreeBuilder builder, ChartFrame frame, DateOnly first, DateOnly last)
    {
        PrepareLoads();
        var cells = TimeScale.TimeCells(TimeScale.Lower(band), first, last, FirstDayOfWeek).ToList();
        for (var block = frame.FirstRow / BlockSize; block <= frame.LastRow / BlockSize; block++)
        {
            var start = block * BlockSize;
            var end = Math.Min(frame.LastRow, start + BlockSize - 1);
            var items = new List<LoadItem>();
            for (var index = start; index <= end; index++)
            {
                if (layout[index] == RowLayout.ResourceRow)
                {
                    AddLoadItems(items, index, cells, last);
                }
            }

            builder.OpenComponent<GanttLoadBlock>(900);
            builder.SetKey(block);
            builder.AddComponentParameter(901, nameof(GanttLoadBlock.Items), items);
            builder.AddComponentParameter(902, nameof(GanttLoadBlock.RowHeight), RowHeight);
            builder.CloseComponent();
        }
    }

    private void AddLoadItems(List<LoadItem> items, int index, List<(DateTime Start, DateTime? End)> cells, DateOnly last)
    {
        var resource = snapshot.Resources[layout.ResourceAt(index)];
        var mark = LoadMarked(index, resource);
        var top = RowTop(index);
        foreach (var (start, end) in cells)
        {
            var load = LoadOf(resource.Id, start, end ?? DateTime.MaxValue);
            if (!LoadDrawn(load, mark))
            {
                continue;
            }

            var left = Axis.X(start);
            var right = end is { } next ? Axis.X(next) : Axis.XEnd(last);
            var percent = load.Capacity > TimeSpan.Zero ? (int)Math.Round(100.0 * load.Work.Ticks / load.Capacity.Ticks) : 0;
            var label = percent.ToString(CultureInfo.InvariantCulture) + "%";
            var text = !mark && (load.Capacity > TimeSpan.Zero) && (TimeScale.TextWidth(label, textSize) <= right - left - LoadTextGap);
            items.Add(new LoadItem(left, right - left, top, percent, load.Overallocated, mark, text, LoadTooltip(resource, load, label)));
        }
    }

    private static bool LoadDrawn(GanttResourceLoad load, bool mark) => (load.Work > TimeSpan.Zero) && (!mark || load.Overallocated);

    private void PrepareLoads()
    {
        var key = (snapshot, band, FirstDayOfWeek);
        if (!Equals(key, loadsKey) || (loads.Count > LoadCacheLimit))
        {
            loadsKey = key;
            loads.Clear();
        }
    }

    private bool LoadMarked(int index, GanttResource resource) =>
        layout.IsParentAt(index) && !snapshot.HasChildResources(resource.Id) && collapsedResources.Contains(resource.Id);

    private GanttResourceLoad LoadOf(string resourceId, DateTime start, DateTime end)
    {
        if (!loads.TryGetValue((resourceId, start), out var load))
        {
            load = snapshot.GetResourceLoad(resourceId, start, end);
            loads[(resourceId, start)] = load;
        }

        return load;
    }

    private string LoadTooltip(GanttResource resource, GanttResourceLoad load, string label)
    {
        var work = TextFormats.Duration(load.Work.TotalHours, GanttDurationUnit.WorkingHours, language);
        var capacity = TextFormats.Duration(load.Capacity.TotalHours, GanttDurationUnit.WorkingHours, language);
        return load.Capacity > TimeSpan.Zero ? $"{resource.Name}\n{work} / {capacity} ({label})" : $"{resource.Name}\n{work} / {capacity}";
    }
}
