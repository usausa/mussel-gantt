namespace Example.Client.Components.Pages;

using Microsoft.AspNetCore.Components;

public sealed partial class HomePage
{
    private readonly Gantt gantt = SampleSchedules.Basic(DateOnly.FromDateTime(DateTime.Today));

    [SupplyParameterFromQuery(Name = "readonly")]
    public bool ReadOnly { get; set; }

    [SupplyParameterFromQuery(Name = "commit")]
    public string? Commit { get; set; }

    [SupplyParameterFromQuery(Name = "refuse")]
    public bool Refuse { get; set; }

    private GanttCommitMode CommitMode => Commit == "wait" ? GanttCommitMode.Wait : GanttCommitMode.Optimistic;

    private async Task OnTaskChanging(GanttTaskChangingEventArgs e)
    {
        if (CommitMode == GanttCommitMode.Wait)
        {
            await Task.Delay(500).ConfigureAwait(true);
        }

        if (Refuse)
        {
            e.Cancel = true;
            e.Reason = "この見本では変えられません";
        }
    }
}
