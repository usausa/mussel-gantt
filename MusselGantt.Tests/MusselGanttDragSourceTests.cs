namespace MusselGantt;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

public sealed class MusselGanttDragSourceTests : BunitContext
{
    public MusselGanttDragSourceTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void TheRootCarriesTheValuesOfTheSourceAndTheAttributesOfTheApp()
    {
        var cut = Render<MusselGanttDragSource>(static parameters => parameters
            .Add(static p => p.Value, "work-1")
            .Add(static p => p.Name, "Report")
            .Add(static p => p.Color, "#eb6834")
            .Add(static p => p.Duration, 2.5)
            .Add(static p => p.DurationUnit, GanttDurationUnit.WorkingHours)
            .AddUnmatched("class", "work")
            .AddUnmatched("id", "first")
            .AddChildContent("<span>Report</span>"));

        var root = cut.Find("div");
        Assert.Equal("mussel-gantt-drag-source work", root.GetAttribute("class"));
        Assert.Equal("first", root.GetAttribute("id"));
        Assert.Equal("work-1", root.GetAttribute("data-mussel-value"));
        Assert.Equal("Report", root.GetAttribute("data-mussel-name"));
        Assert.Equal("#eb6834", root.GetAttribute("data-mussel-color"));
        Assert.Equal("2.5", root.GetAttribute("data-mussel-duration"));
        Assert.Equal("1", root.GetAttribute("data-mussel-unit"));
        Assert.Equal("Report", root.QuerySelector("span")?.TextContent);
    }

    [Fact]
    public void ANegativeOrEndlessLengthAndAnUnsafeColorAreLeftOutAndZeroStays()
    {
        var cut = Render<MusselGanttDragSource>(static parameters => parameters
            .Add(static p => p.Duration, -1)
            .Add(static p => p.Color, "red; position: fixed"));

        var root = cut.Find("div");
        Assert.Equal("mussel-gantt-drag-source", root.GetAttribute("class"));
        Assert.False(root.HasAttribute("data-mussel-value"));
        Assert.False(root.HasAttribute("data-mussel-name"));
        Assert.False(root.HasAttribute("data-mussel-color"));
        Assert.False(root.HasAttribute("data-mussel-duration"));
        Assert.False(root.HasAttribute("data-mussel-unit"));

        cut.Render(static parameters => parameters.Add(static p => p.Duration, Double.PositiveInfinity).Add(static p => p.Color, "url(x)"));
        Assert.False(root.HasAttribute("data-mussel-duration"));
        Assert.False(root.HasAttribute("data-mussel-color"));

        cut.Render(static parameters => parameters.Add(static p => p.Duration, 0).Add(static p => p.DurationUnit, GanttDurationUnit.WorkingDays));
        Assert.Equal("0", root.GetAttribute("data-mussel-duration"));
        Assert.Equal("0", root.GetAttribute("data-mussel-unit"));
    }

    [Fact]
    public async Task TheScriptIsAttachedToTheRootAndReleasedWhenTheSourceIsDisposed()
    {
        var instance = new LateModule();
        var runtime = new LateRuntime { Module = { Returned = instance } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselGanttDragSource>(static parameters => parameters.Add(static p => p.Value, "work-1"));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("attachSource", runtime.Module.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        Assert.Equal(["attachSource"], runtime.Module.Calls);
        Assert.Equal(["dispose"], instance.Calls);
        Assert.True(instance.Released);
        Assert.True(runtime.Module.Released);
    }

    [Fact]
    public async Task TheScriptThatArrivesAfterTheSourceIsGoneIsReleased()
    {
        var runtime = new LateRuntime();
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselGanttDragSource>(static parameters => parameters.Add(static p => p.Value, "work-1"));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));

        await cut.WaitForAssertionAsync(() => Assert.True(runtime.Module.Released));
        Assert.Empty(runtime.Module.Calls);
    }

    [Fact]
    public async Task DisposingWhileTheScriptIsAttachingReleasesWhatAttachReturns()
    {
        var instance = new LateModule();
        var runtime = new LateRuntime { Module = { Hold = "attachSource", Returned = instance } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselGanttDragSource>(static parameters => parameters.Add(static p => p.Value, "work-1"));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("attachSource", runtime.Module.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        await cut.InvokeAsync(runtime.Module.Resume.SetResult);

        await cut.WaitForAssertionAsync(() => Assert.True(instance.Released));
        Assert.Equal(["dispose"], instance.Calls);
    }
}
