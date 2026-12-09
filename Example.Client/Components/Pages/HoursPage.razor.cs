namespace Example.Client.Components.Pages;

public sealed partial class HoursPage
{
    private readonly Gantt gantt = SampleSchedules.Hours(DateOnly.FromDateTime(DateTime.Today));
}
