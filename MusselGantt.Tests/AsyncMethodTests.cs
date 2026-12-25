namespace MusselGantt;

using System.Reflection;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using static MusselGantt.ViewTestData;

public sealed class AsyncMethodTests : BunitContext
{
    private readonly BunitJSModuleInterop module;

    public AsyncMethodTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void PublicMethodsReturnTask()
    {
        var names = typeof(MusselGanttView).Assembly.GetExportedTypes()
            .Concat(typeof(Gantt).Assembly.GetExportedTypes())
            .SelectMany(static x => x.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(static x => (x.Name != nameof(IAsyncDisposable.DisposeAsync)) && x.ReturnType.Name.StartsWith(nameof(ValueTask), StringComparison.Ordinal))
            .Select(static x => $"{x.DeclaringType!.Name}.{x.Name}");

        Assert.Empty(names);
    }

    [Fact]
    public async Task AFailureOfTheBrowserReachesTheEventHandler()
    {
        var controller = module.SetupModule("attach", static _ => true);
        controller.SetupVoid("select", static _ => true).SetException(new JSException("Broken"));
        var gantt = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5))]);
        var view = Render<MusselGanttView>(parameters => parameters.Add(static p => p.Gantt, gantt));
        var handler = EventCallback.Factory.Create(this, () => view.Instance.SelectAsync(["a"]));

        await Assert.ThrowsAsync<JSException>(() => view.InvokeAsync(handler.InvokeAsync));
    }
}
