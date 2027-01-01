namespace Example.Client.Components.Pages;

using Microsoft.AspNetCore.Components;

public sealed partial class HoursPage
{
    private readonly Gantt gantt = SampleSchedules.Hours(DateOnly.FromDateTime(DateTime.Today));

    private GanttSnap snap;

    private MusselGanttView? view;

    private string? jump;

    [SupplyParameterFromQuery(Name = "precision")]
    public string? PrecisionName { get; set; }

    [SupplyParameterFromQuery(Name = "unit")]
    public string? UnitName { get; set; }

    [SupplyParameterFromQuery(Name = "width")]
    public double? Width { get; set; }

    [SupplyParameterFromQuery(Name = "jump")]
    public string? Jump { get; set; }

    private GanttPrecision Precision => PrecisionName == "day" ? GanttPrecision.Day : GanttPrecision.Hour;

    private GanttDurationUnit? DurationUnit => UnitName == "hours" ? GanttDurationUnit.WorkingHours : null;

    protected override Task OnParametersSetAsync()
    {
        if (jump == Jump)
        {
            return Task.CompletedTask;
        }

        jump = Jump;
        if ((view is null) || (jump is null))
        {
            return Task.CompletedTask;
        }

        return view.Commands.ExecuteAsync(jump switch
        {
            "in" => GanttCommands.ZoomIn,
            "fit" => GanttCommands.ZoomToFit,
            _ => GanttCommands.ScrollToTask
        });
    }
}
