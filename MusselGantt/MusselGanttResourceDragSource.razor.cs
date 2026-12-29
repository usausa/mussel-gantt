namespace MusselGantt;

using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselGantt.Internal;

public sealed partial class MusselGanttResourceDragSource : IAsyncDisposable
{
    private readonly DragSourceScript script = new();

    private ElementReference root;

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public string? ResourceId { get; set; }

    [Parameter]
    public string? Name { get; set; }

    [Parameter]
    public string? Color { get; set; }

    [Parameter]
    public int Units { get; set; } = 100;

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private string RootClass => AdditionalAttributes?.GetValueOrDefault("class") is { } extra ? $"mussel-gantt-drag-source {extra}" : "mussel-gantt-drag-source";

    private string? ColorText => (Color is { } color) && ColorValues.IsColor(color) ? color : null;

    private string? UnitsText => Units >= 0 ? Units.ToString(CultureInfo.InvariantCulture) : null;

    public ValueTask DisposeAsync() => script.DisposeAsync();

    protected override Task OnAfterRenderAsync(bool firstRender) => firstRender ? script.AttachAsync(Runtime, root) : Task.CompletedTask;
}
