namespace MusselGantt.Internal;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

internal sealed class DragSourceScript : IAsyncDisposable
{
    private IJSObjectReference? module;

    private IJSObjectReference? source;

    private bool disposed;

    public async Task AttachAsync(IJSRuntime runtime, ElementReference root)
    {
        try
        {
            module = await runtime.InvokeAsync<IJSObjectReference>("import", MusselGanttView.ModulePath).ConfigureAwait(true);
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

    public async ValueTask DisposeAsync()
    {
        disposed = true;
        await ReleaseAsync().ConfigureAwait(true);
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
