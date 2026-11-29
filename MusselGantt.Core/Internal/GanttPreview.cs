namespace MusselGantt.Internal;

internal sealed record GanttPreview(GanttSnapshot Before, GanttSnapshot After, ChangeSet Changes)
{
    public bool HasChanges => Changes.HasChanges;

    public GanttChangedEventArgs ToArgs(GanttChangeOrigin origin) => Changes.ToArgs(Before, After, origin, null);
}
