namespace Example.Client.Components.Pages;

using Microsoft.AspNetCore.Components;

public sealed partial class LargePage
{
    private Gantt gantt = default!;

    private string? search;

    private Func<GanttTask, bool>? filter;

    [SupplyParameterFromQuery(Name = "tasks")]
    public int? Tasks { get; set; }

    [SupplyParameterFromQuery(Name = "layout")]
    public string? View { get; set; }

    private GanttLayout Layout => View switch
    {
        "table" => GanttLayout.Table,
        "timeline" => GanttLayout.Timeline,
        _ => GanttLayout.Both
    };

    protected override void OnInitialized()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        gantt = SampleSchedules.Large(Math.Clamp(Tasks ?? 1000, 1, 20000), today.AddDays(-28 - (((int)today.DayOfWeek + 6) % 7)));
    }

    private void Search()
    {
        var text = search;
        filter = String.IsNullOrEmpty(text) ? null : task => task.Name.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    private void ClearSearch() => search = null;
}
