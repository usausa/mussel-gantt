namespace MusselGantt;

using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselGantt.Internal;

public sealed partial class MusselGanttDragSource : IAsyncDisposable
{
    private ElementReference root;

    private IJSObjectReference? module;

    private IJSObjectReference? source;

    private bool disposed;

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

    public async ValueTask DisposeAsync()
    {
        disposed = true;
        await ReleaseAsync().ConfigureAwait(true);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            module = await Runtime.InvokeAsync<IJSObjectReference>("import", MusselGanttView.ModulePath).ConfigureAwait(true);
            if (disposed)
            {
                await ReleaseAsync().ConfigureAwait(true);
                return;
            }

            source = await module.InvokeAsync<IJSObjectReference>("attachSource", root).ConfigureAwait(true);
            if (disposed)
            {
                await ReleaseAsync().ConfigureAwait(true);
            }
        }
        catch (JSDisconnectedException)
        {
        }
    }

    private Task ReleaseAsync()
    {
        var attached = source;
        var loaded = module;
        source = null;
        module = null;
        return ScriptCalls.ReleaseAsync(attached, loaded);
    }
}
