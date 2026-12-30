namespace Example.Client.Components.Pages;

public sealed partial class ColorsPage
{
    private static readonly Func<GanttTask, string?> StyleOfTask = static task => task.Id switch
    {
        "survey" => "external",
        "prepare" => "buffer",
        _ => null
    };

    private static readonly Func<GanttDependency, string?> StyleOfDependency = static dependency =>
        dependency.Type == GanttDependencyType.StartToStart ? "overlap" : null;

    private readonly Gantt gantt = SampleSchedules.Colored(DateOnly.FromDateTime(DateTime.Today));

    private MusselGanttView? view;

    private GanttColorMode mode;

    private IReadOnlyList<GanttLegendItem> legend = [];

    private bool styled;

    private Func<GanttTask, string?>? TaskClass => styled ? StyleOfTask : null;

    private Func<GanttDependency, string?>? DependencyClass => styled ? StyleOfDependency : null;

    private string? StylesClass => styled ? "state-styles" : null;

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
