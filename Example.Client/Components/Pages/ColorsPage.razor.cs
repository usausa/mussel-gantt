namespace Example.Client.Components.Pages;

public sealed partial class ColorsPage
{
    private readonly Gantt gantt = SampleSchedules.Colored(DateOnly.FromDateTime(DateTime.Today));

    private MusselGanttView? view;

    private GanttColorMode mode;

    private IReadOnlyList<GanttLegendItem> legend = [];

    protected override void OnAfterRender(bool firstRender)
    {
        if (view is null)
        {
            return;
        }

        var next = view.GetLegend();
        if (!next.SequenceEqual(legend))
        {
            legend = next;
            StateHasChanged();
        }
    }
}
