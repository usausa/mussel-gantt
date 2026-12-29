namespace MusselGantt;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

public sealed class MusselGanttResourceDragSourceTests : BunitContext
{
    public MusselGanttResourceDragSourceTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void TheRootCarriesTheResourceAndTheAttributesOfTheApp()
    {
        var cut = Render<MusselGanttResourceDragSource>(static parameters => parameters
            .Add(static p => p.ResourceId, "kim")
            .Add(static p => p.Name, "Kim")
            .Add(static p => p.Color, "#eb6834")
            .Add(static p => p.Units, 50)
            .AddUnmatched("class", "person")
            .AddUnmatched("id", "first")
            .AddChildContent("<span>Kim</span>"));

        var root = cut.Find("div");
        Assert.Equal("mussel-gantt-drag-source person", root.GetAttribute("class"));
        Assert.Equal("first", root.GetAttribute("id"));
        Assert.Equal("kim", root.GetAttribute("data-mussel-resource"));
        Assert.Equal("Kim", root.GetAttribute("data-mussel-name"));
        Assert.Equal("#eb6834", root.GetAttribute("data-mussel-color"));
        Assert.Equal("50", root.GetAttribute("data-mussel-units"));
        Assert.Equal("Kim", root.QuerySelector("span")?.TextContent);
    }

    [Fact]
    public void TheUnitsAreOneHundredUnlessTheAppGivesThemAndUnusableValuesAreLeftOut()
    {
        var cut = Render<MusselGanttResourceDragSource>(static parameters => parameters.Add(static p => p.ResourceId, "kim").Add(static p => p.Color, "red; position: fixed"));

        var root = cut.Find("div");
        Assert.Equal("mussel-gantt-drag-source", root.GetAttribute("class"));
        Assert.Equal("100", root.GetAttribute("data-mussel-units"));
        Assert.False(root.HasAttribute("data-mussel-name"));
        Assert.False(root.HasAttribute("data-mussel-color"));

        cut.Render(static parameters => parameters.Add(static p => p.Units, -1).Add(static p => p.ResourceId, null));

        Assert.False(root.HasAttribute("data-mussel-units"));
        Assert.Equal(string.Empty, root.GetAttribute("data-mussel-resource"));
    }

    [Fact]
    public async Task TheScriptIsAttachedToTheRootAndReleasedWhenTheSourceIsDisposed()
    {
        var instance = new LateModule();
        var runtime = new LateRuntime { Module = { Returned = instance } };
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselGanttResourceDragSource>(static parameters => parameters.Add(static p => p.ResourceId, "kim"));
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));
        await cut.WaitForAssertionAsync(() => Assert.Contains("attachSource", runtime.Module.Calls));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        Assert.Equal(["attachSource"], runtime.Module.Calls);
        Assert.Equal(["dispose"], instance.Calls);
        Assert.True(instance.Released);
        Assert.True(runtime.Module.Released);
    }
}
