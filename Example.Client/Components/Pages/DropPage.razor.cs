namespace Example.Client.Components.Pages;

using Microsoft.AspNetCore.Components;

public sealed partial class DropPage
{
    private const string RefusedReason = "このサンプルではドロップできません";

    private const string DefaultColor = "#2a78d6";

    private static readonly Member[] Members =
    [
        new("aoki", "青木", 100),
        new("sato", "佐藤", 100),
        new("suzuki", "鈴木", 100),
        new("tanaka", "田中", 100),
        new("ito", "伊藤", 100),
        new("kato", "加藤", 50)
    ];

    private readonly Gantt gantt = SampleSchedules.Staffed(DateOnly.FromDateTime(DateTime.Today));

    private readonly List<Work> works =
    [
        new("hearing", "要件のヒアリング", 2, null),
        new("test", "テスト準備", 3, null),
        new("tuning", "性能調整", 5, null),
        new("briefing", "社内説明会", 0, null),
        new("vendor", "外注作業", 4, "#eb6834")
    ];

    private GanttViewMode mode = GanttViewMode.Resources;

    [SupplyParameterFromQuery(Name = "refuse")]
    public bool Refuse { get; set; }

    private void OnTaskAdding(GanttTaskAddingEventArgs e)
    {
        if (Refuse && (e.Operation == GanttOperation.Drop))
        {
            e.Cancel = true;
            e.Reason = RefusedReason;
        }
    }

    private void OnTaskChanging(GanttTaskChangingEventArgs e)
    {
        if (Refuse && (e.Operation == GanttOperation.Assign))
        {
            e.Cancel = true;
            e.Reason = RefusedReason;
        }
    }

    private void OnTaskAdded(GanttTaskAddedEventArgs e)
    {
        if (e.Operation == GanttOperation.Drop)
        {
            works.RemoveAll(x => x.Id == e.Value);
        }
    }

    private sealed record Work(string Id, string Name, int Duration, string? Color);

    private sealed record Member(string Id, string Name, int Units);
}
