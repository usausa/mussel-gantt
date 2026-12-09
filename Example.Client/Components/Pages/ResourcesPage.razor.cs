namespace Example.Client.Components.Pages;

public sealed partial class ResourcesPage
{
    private readonly Gantt gantt = SampleSchedules.Staffed(DateOnly.FromDateTime(DateTime.Today));

    private GanttViewMode mode = GanttViewMode.Resources;
}
