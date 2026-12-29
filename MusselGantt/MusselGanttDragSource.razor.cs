namespace MusselGantt;

using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselGantt.Internal;

public sealed partial class MusselGanttDragSource : IAsyncDisposable
{
    private readonly DragSourceScript script = new();

    private ElementReference root;

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [Parameter]
    public string? Value { get; set; }

    [Parameter]
    public string? Name { get; set; }

    [Parameter]
    public string? Color { get; set; }

    [Parameter]
    public double? Duration { get; set; }

    [Parameter]
    public GanttDurationUnit? DurationUnit { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private string RootClass => AdditionalAttributes?.GetValueOrDefault("class") is { } extra ? $"mussel-gantt-drag-source {extra}" : "mussel-gantt-drag-source";

    private string? ColorText => (Color is { } color) && ColorValues.IsColor(color) ? color : null;

    private string? DurationText => (Duration is { } duration) && Double.IsFinite(duration) && (duration >= 0) ? duration.ToString("R", CultureInfo.InvariantCulture) : null;

    private string? UnitText => DurationUnit is { } unit ? ((int)unit).ToString(CultureInfo.InvariantCulture) : null;

    public ValueTask DisposeAsync() => script.DisposeAsync();

    protected override Task OnAfterRenderAsync(bool firstRender) => firstRender ? script.AttachAsync(Runtime, root) : Task.CompletedTask;
}
