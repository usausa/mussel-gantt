namespace MusselGantt.Internal;

internal sealed record GanttPreview(GanttSnapshot Before, GanttSnapshot After, ChangeSet Changes, int Pushed)
{
    public GanttReason? Refusal { get; init; }

    public bool HasChanges => Changes.HasChanges;

    public GanttChangedEventArgs ToArgs(GanttChangeOrigin origin) => Changes.ToArgs(Before, After, origin, null);
}
