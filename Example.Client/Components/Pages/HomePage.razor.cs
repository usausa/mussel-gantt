namespace Example.Client.Components.Pages;

using Microsoft.AspNetCore.Components;

public sealed partial class HomePage
{
    private const string RefusedReason = "この見本では変えられません";

    private readonly Gantt gantt = SampleSchedules.Basic(DateOnly.FromDateTime(DateTime.Today));

    [SupplyParameterFromQuery(Name = "readonly")]
    public bool ReadOnly { get; set; }

    [SupplyParameterFromQuery(Name = "commit")]
    public string? Commit { get; set; }

    [SupplyParameterFromQuery(Name = "refuse")]
    public bool Refuse { get; set; }

    [SupplyParameterFromQuery(Name = "validation")]
    public string? Validation { get; set; }

    private GanttCommitMode CommitMode => Commit == "wait" ? GanttCommitMode.Wait : GanttCommitMode.Optimistic;

    private GanttValidationMode ValidationMode => Validation == "revert" ? GanttValidationMode.Revert : GanttValidationMode.Stay;

    private async Task OnTaskChanging(GanttTaskChangingEventArgs e)
    {
        if (await RefusesAsync().ConfigureAwait(true))
        {
            e.Cancel = true;
            e.Reason = RefusedReason;
        }
    }

    private async Task OnCellCommitting(GanttCellCommittingEventArgs e)
    {
        if (await RefusesAsync().ConfigureAwait(true))
        {
            e.Cancel = true;
            e.Reason = RefusedReason;
        }
    }

    private async Task<bool> RefusesAsync()
    {
        if (CommitMode == GanttCommitMode.Wait)
        {
            await Task.Delay(500).ConfigureAwait(true);
        }

        return Refuse;
    }
}
