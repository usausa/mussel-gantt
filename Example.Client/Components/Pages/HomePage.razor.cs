namespace Example.Client.Components.Pages;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

public sealed partial class HomePage
{
    private const string RefusedReason = "このサンプルでは変更できません";

    private const string FailedText = "エクスポートできませんでした";

    private static readonly int[] FiscalMonths = [1, 4, 7, 10];

    private static readonly GanttWbsFormat WbsFormat = new() { Prefix = "PRJ-", Levels = [new(GanttWbsCharacters.UppercaseLetters), new() { Length = 2 }] };

    private readonly Gantt basic;

    private readonly Func<GanttTask, string?> resourceGroup;

    public HomePage()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var baseline = SampleSchedules.PlannedBaseline(today);
        baselines = [new GanttBaseline { Snapshot = baseline }];
        gantt = basic = SampleSchedules.Planned(today, baseline);
        gantt.Changed += OnChanged;
        resourceGroup = task => task.Assignments.Length > 0 ? gantt.Snapshot.FindResource(task.Assignments[0].ResourceId)?.Name : null;
    }

    private Gantt gantt;

    private Gantt? later;

    private GanttScrollPosition? position;

    private MusselGanttView? view;

    private GanttBaseline[] baselines;

    private int baselineCount = 1;

    private string? message;

    private bool autoLink;

    private bool dependencyLabels;

    private bool hideDaysOff;

    private bool rollup;

    private bool wbsCodes;

    private int fiscalMonth = 1;

    private Func<GanttTask, string?>? groupBy;

    private bool movable;

    private string? week;

    private IReadOnlyList<GanttMarker> Markers => field ??= SampleSchedules.BasicMarkers(gantt, DateOnly.FromDateTime(DateTime.Today));

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [SupplyParameterFromQuery(Name = "scale")]
    public double? Scale { get; set; }

    [SupplyParameterFromQuery(Name = "readonly")]
    public bool ReadOnly { get; set; }

    [SupplyParameterFromQuery(Name = "commit")]
    public string? Commit { get; set; }

    [SupplyParameterFromQuery(Name = "refuse")]
    public bool Refuse { get; set; }

    [SupplyParameterFromQuery(Name = "validation")]
    public string? Validation { get; set; }

    [SupplyParameterFromQuery(Name = "links")]
    public string? Links { get; set; }

    [SupplyParameterFromQuery(Name = "week")]
    public string? Week { get; set; }

    [SupplyParameterFromQuery(Name = "plan")]
    public string? Plan { get; set; }

    [SupplyParameterFromQuery(Name = "day")]
    public DateOnly? Day { get; set; }

    [SupplyParameterFromQuery(Name = "layout")]
    public string? Layout { get; set; }

    [SupplyParameterFromQuery(Name = "width")]
    public double? Width { get; set; }

    [SupplyParameterFromQuery(Name = "jump")]
    public string? Jump { get; set; }

    [SupplyParameterFromQuery(Name = "range")]
    public int? Range { get; set; }

    private bool Backward => gantt.Snapshot.SchedulingDirection == GanttSchedulingDirection.Backward;

    private GanttLayout ViewLayout => Layout switch
    {
        "table" => GanttLayout.Table,
        "timeline" => GanttLayout.Timeline,
        _ => GanttLayout.Both
    };

    private GanttTimeRange? TimeRange => Range is { } days ? new GanttTimeRange(DateTime.Today.AddDays(-days), DateTime.Today.AddDays(days)) : null;

    private GanttDependencyTypes AllowedTypes => Links == "fs" ? GanttDependencyTypes.FinishToStart : GanttDependencyTypes.All;

    private GanttCommitMode CommitMode => Commit == "wait" ? GanttCommitMode.Wait : GanttCommitMode.Optimistic;

    private GanttValidationMode ValidationMode => Validation == "revert" ? GanttValidationMode.Revert : GanttValidationMode.Stay;

    protected override void OnParametersSet()
    {
        gantt = Plan == "later" ? later ??= CreateLater() : basic;
        position = Day is { } day ? new GanttScrollPosition(day.ToDateTime(TimeOnly.MinValue), 0) : null;
        if (week == Week)
        {
            return;
        }

        week = Week;
        gantt.SetCalendar(gantt.Snapshot.Calendar with { WeekDays = week == "six" ? [new() { Day = DayOfWeek.Sunday }] : GanttCalendar.Default.WeekDays });
    }

    private Gantt CreateLater()
    {
        var plan = PlanAfter(300);
        plan.Changed += OnChanged;
        return plan;
    }

    private static Gantt PlanAfter(int days)
    {
        var day = DateOnly.FromDateTime(DateTime.Today).AddDays(days);
        return SampleSchedules.Planned(day, SampleSchedules.PlannedBaseline(day));
    }

    private void OnChanged(object? sender, GanttChangedEventArgs e)
    {
        if (e.SchedulingDirectionChanged)
        {
            StateHasChanged();
        }
    }

    private static string StateOf(GanttTask task) => task.Progress switch
    {
        0 => "未着手",
        100 => "完了",
        _ => "進行中"
    };

    private void SetBackward(bool value) =>
        gantt.SetSchedulingDirection(value ? GanttSchedulingDirection.Backward : GanttSchedulingDirection.Forward);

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

    private async Task OnTaskReordering(GanttTaskReorderingEventArgs e)
    {
        if (await RefusesAsync().ConfigureAwait(true))
        {
            e.Cancel = true;
            e.Reason = RefusedReason;
        }
    }

    private void OnSelectionChanged(GanttSelection selection) => movable = !ReadOnly && (selection.TaskIds.Count > 0);

    private void AddBaseline() =>
        baselines = [new GanttBaseline { Snapshot = gantt.Snapshot, Name = $"ベースライン {++baselineCount}" }, .. baselines.Take(2)];

    private Task UpdateBaselineAsync() => view?.Commands.ExecuteAsync(GanttCommands.SaveSelectedBaseline) ?? Task.CompletedTask;

    private void OnBaselineSaved(GanttSnapshot snapshot) =>
        baselines = [baselines[0] with { Snapshot = snapshot }, .. baselines.Skip(1)];

    private Task MoveAsync(GanttLag amount) => view?.Commands.ExecuteAsync(GanttCommands.MoveBy, amount) ?? Task.CompletedTask;

    private Task ScrollToFirstBarAsync()
    {
        if (Jump == "fit-hidden")
        {
            hideDaysOff = !hideDaysOff;
        }
        else if (Jump is not null)
        {
            gantt.LoadJson(PlanAfter(Jump == "end" ? 0 : 300).ToJson());
        }

        return view?.Commands.ExecuteAsync(Jump switch
        {
            "start" => GanttCommands.ScrollToStart,
            "end" => GanttCommands.ScrollToEnd,
            "fit" or "fit-hidden" => GanttCommands.ZoomToFit,
            _ => GanttCommands.ScrollToFirstBar
        }) ?? Task.CompletedTask;
    }

    private Task ExportSvgAsync() =>
        ExportAsync(static target => target.ExportSvgAsync(new GanttSvgExportOptions { EmbedFonts = true }), "gantt.svg", "image/svg+xml");

    private Task ExportImageAsync(GanttImageFormat format)
    {
        var png = format == GanttImageFormat.Png;
        var scale = Scale ?? 2;
        return ExportAsync(target => target.ExportImageAsync(new GanttImageExportOptions { Format = format, Scale = scale }), png ? "gantt.png" : "gantt.jpg", png ? "image/png" : "image/jpeg");
    }

    private async Task ExportAsync(Func<MusselGanttView, Task<GanttExportResult>> export, string name, string type)
    {
        if (view is not { } target)
        {
            return;
        }

        GanttExportResult result;
        try
        {
            result = await export(target);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSException)
        {
            message = FailedText;
            return;
        }

        message = result.Error?.Message;
        if (result.Content is not { } content)
        {
            return;
        }

        await using (content)
        {
            using var stream = new DotNetStreamReference(content, true);
            try
            {
                await using var module = await Runtime.InvokeAsync<IJSObjectReference>("import", "./js/download.js");
                await module.InvokeVoidAsync("download", name, type, stream);
            }
            catch (JSDisconnectedException)
            {
            }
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
