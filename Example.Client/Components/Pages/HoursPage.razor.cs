namespace Example.Client.Components.Pages;

using Microsoft.AspNetCore.Components;

public sealed partial class HoursPage
{
    private readonly Gantt gantt = SampleSchedules.Hours(DateOnly.FromDateTime(DateTime.Today));

    private GanttSnap snap;

    [SupplyParameterFromQuery(Name = "precision")]
    public string? PrecisionName { get; set; }

    [SupplyParameterFromQuery(Name = "unit")]
    public string? UnitName { get; set; }

    private GanttPrecision Precision => PrecisionName == "day" ? GanttPrecision.Day : GanttPrecision.Hour;

    private GanttDurationUnit? DurationUnit => UnitName == "hours" ? GanttDurationUnit.WorkingHours : null;
}
