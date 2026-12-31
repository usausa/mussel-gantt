namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class IndicatorE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private const int ShownRows = 19;

    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELGANTT_E2E_MODE");

    private SamplePage? opened;

    public static TheoryData<string> Modes => ["server", "wasm"];

    public async ValueTask DisposeAsync()
    {
        if (opened is not null)
        {
            await opened.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task HiddenBarsPointFromTheEdgesAndAClickBringsTheBarBackWithoutChangingTheSelection(string mode)
    {
        var sample = await OpenAsync(mode, false);
        var needs = await sample.ShapeAsync("needs");
        await sample.Mouse.ClickAsync(X(needs), Y(needs));
        await Expect(sample.Bar("needs")).ToHaveClassAsync(new Regex("mussel-gantt-selected"));
        var title = await sample.Bar("survey").Locator("title").TextContentAsync();
        var start = await sample.DayAsync("survey", "start");
        var origin = await sample.NumberAsync("origin");
        var width = await sample.NumberAsync("day-width");
        var scroll = await sample.ScrollAsync();
        var timeline = await sample.Body.EvaluateAsync<double[]>("e => { const s = document.querySelector('.mussel-gantt-scroller'); const r = s.getBoundingClientRect(); return [r.x + document.querySelector('.mussel-gantt-table').offsetWidth, r.x + s.clientWidth]; }");

        var away = ((await sample.NumberAsync("project-finish") - origin) * width) + 200;
        await sample.ScrollToAsync(away, scroll[1]);
        await sample.WaitForWindowAsync();

        await Expect(Shown(sample, "left")).ToHaveCountAsync(ShownRows);
        await Expect(Shown(sample, "right")).ToHaveCountAsync(0);
        await sample.Page.WaitForTimeoutAsync(500);
        var render = await sample.DataAsync("render");
        await sample.ScrollToAsync(away - 200, scroll[1]);
        await Expect(sample.Page.Locator("[data-block='0'] > .mussel-gantt-indicator[data-row='0'][data-side]")).ToHaveCountAsync(0);
        Assert.Equal(render, await sample.DataAsync("render"));
        await sample.ScrollToAsync(away, scroll[1]);
        await Expect(Shown(sample, "left")).ToHaveCountAsync(ShownRows);
        await sample.Toggle("design").ClickAsync();
        await Expect(Shown(sample, "left")).ToHaveCountAsync(ShownRows - 3);
        await sample.Toggle("design").ClickAsync();
        await Expect(Shown(sample, "left")).ToHaveCountAsync(ShownRows);
        var indicator = sample.Page.Locator("[data-block='0'] > .mussel-gantt-indicator[data-row='3']");
        Assert.Equal(title, await indicator.GetAttributeAsync("title"));
        var box = await SamplePage.RectAsync(indicator);
        var row = await SamplePage.RectAsync(sample.Row("survey"));
        Assert.Equal(timeline[0], box[0], 1);
        Assert.Equal(row[1] + (row[3] / 2), box[1] + (box[3] / 2), 1);

        await sample.ScrollToAsync(Math.Max(0, ((await sample.NumberAsync("project-start") - origin) * width) - 900), scroll[1]);
        await sample.WaitForWindowAsync();

        await Expect(Shown(sample, "right")).ToHaveCountAsync(ShownRows);
        await Expect(Shown(sample, "left")).ToHaveCountAsync(0);
        box = await SamplePage.RectAsync(indicator);
        Assert.Equal(timeline[1], box[0] + box[2], 1);
        await sample.Page.SetViewportSizeAsync(1100, 900);
        await sample.Page.WaitForFunctionAsync("right => Math.abs(document.querySelector(\"[data-block='0'] > .mussel-gantt-indicator[data-row='3']\").getBoundingClientRect().right - right) < 1", timeline[1] - 180);

        await indicator.ClickAsync();
        await sample.WaitForWindowAsync();

        Assert.Equal(((start - origin) * width) - (2 * width), (await sample.ScrollAsync())[0], 1);
        await Expect(sample.Page.Locator("[data-block='0'] > .mussel-gantt-indicator[data-row='3'][data-side]")).ToHaveCountAsync(0);
        await Expect(sample.Bar("needs")).ToHaveClassAsync(new Regex("mussel-gantt-selected"));
        await Expect(sample.Bar("survey")).Not.ToHaveClassAsync(new Regex("mussel-gantt-selected"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheIndicatorsHideWhileABarIsDraggedOrADependencyIsDrawn(string mode)
    {
        var sample = await OpenAsync(mode, false);
        await sample.RevealAsync("join");
        var layer = sample.Page.Locator(".mussel-gantt-indicators");
        await Expect(Shown(sample, "left")).Not.ToHaveCountAsync(0);
        var width = await sample.NumberAsync("day-width");
        var join = await sample.ShapeAsync("join");

        await sample.Mouse.MoveAsync(X(join), Y(join));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(join) + (float)(2 * width), Y(join), new() { Steps = 5 });
        await Expect(layer).ToBeHiddenAsync();
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
        await Expect(layer).ToBeVisibleAsync();

        await sample.Mouse.ClickAsync((float)(join[0] - 10), Y(join));
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-linking"));
        await Expect(layer).ToBeHiddenAsync();
        await sample.Keyboard.PressAsync("Escape");
        await Expect(layer).ToBeVisibleAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheIndicatorsFollowTheSplitterWhileItIsDragged(string mode)
    {
        var sample = await OpenAsync(mode, false);
        var origin = await sample.NumberAsync("origin");
        var width = await sample.NumberAsync("day-width");
        var scroll = await sample.ScrollAsync();
        var table = await sample.Table.EvaluateAsync<double>("e => e.offsetWidth");
        await sample.ScrollToAsync(((await sample.NumberAsync("project-start") - origin) * width) - (scroll[2] - table) + 50, scroll[1]);
        await sample.WaitForWindowAsync();
        await Expect(sample.Page.Locator("[data-block='0'] > .mussel-gantt-indicator[data-row='2'][data-side]")).ToHaveCountAsync(0);
        var splitter = await SamplePage.RectAsync(sample.Splitter);
        var x = (float)(splitter[0] + (splitter[2] / 2));
        var y = (float)(splitter[1] + 300);

        await sample.Mouse.MoveAsync(x, y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x + 100, y, new() { Steps = 5 });

        await Expect(sample.Page.Locator("[data-block='0'] > .mussel-gantt-indicator[data-row='2'][data-side='right']")).ToHaveCountAsync(1);
        await sample.Mouse.UpAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ATapOrALongPressOnAnIndicatorMovesToTheBarButASwipeScrollsAndAPinchHidesTheIndicators(string mode)
    {
        var sample = await OpenAsync(mode, true);
        var start = await sample.DayAsync("survey", "start");
        var origin = await sample.NumberAsync("origin");
        var width = await sample.NumberAsync("day-width");
        var scroll = await sample.ScrollAsync();
        var away = ((await sample.NumberAsync("project-finish") - origin) * width) + 400;
        var target = ((start - origin) * width) - (2 * width);
        var indicator = sample.Page.Locator("[data-block='0'] > .mussel-gantt-indicator[data-row='3']");
        await sample.ScrollToAsync(away, scroll[1]);
        await sample.WaitForWindowAsync();
        await Expect(indicator).ToHaveAttributeAsync("data-side", "left");
        var box = await SamplePage.RectAsync(indicator);
        Assert.Equal(32, box[2], 1);
        var x = box[0] + (box[2] / 2);
        var y = box[1] + (box[3] / 2);

        await sample.SwipeAsync(x, y, x + 200, y);

        Assert.Equal(away - 200, (await sample.ScrollAsync())[0], 2);

        box = await SamplePage.RectAsync(indicator);
        await sample.TouchAsync("touchStart", (box[0] + (box[2] / 2), y));
        await sample.TouchAsync("touchEnd");
        await WaitForScrollAsync(sample, target);

        await sample.ScrollToAsync(away, scroll[1]);
        await sample.WaitForWindowAsync();
        await Expect(indicator).ToHaveAttributeAsync("data-side", "left");
        await sample.TouchAsync("touchStart", (x, y));
        await sample.Page.WaitForTimeoutAsync(600);
        await sample.TouchAsync("touchEnd");
        await WaitForScrollAsync(sample, target);

        var layer = sample.Page.Locator(".mussel-gantt-indicators");
        var body = await SamplePage.RectAsync(sample.Body);
        var table = await SamplePage.RectAsync(sample.Table);
        var middle = table[0] + table[2] + 300;
        var level = body[1] + 450;
        await sample.TouchAsync("touchStart", (middle - 40, level), (middle + 40, level));
        await sample.TouchAsync("touchMove", (middle - 60, level), (middle + 60, level));
        await Expect(layer).ToBeHiddenAsync();
        await sample.TouchAsync("touchEnd");
        await Expect(layer).ToBeVisibleAsync();
    }

    private static async Task WaitForScrollAsync(SamplePage sample, double left) =>
        await sample.Page.WaitForFunctionAsync("v => Math.abs(document.querySelector('.mussel-gantt-scroller').scrollLeft - v) < 1", left).ConfigureAwait(true);

    private static ILocator Shown(SamplePage sample, string side) => sample.Page.Locator($".mussel-gantt-indicator[data-side='{side}']");

    private static float X(double[] shape) => (float)(shape[0] + (shape[2] / 2));

    private static float Y(double[] shape) => (float)(shape[1] + (shape[3] / 2));

    private async Task<SamplePage> OpenAsync(string mode, bool touch) =>
        opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode, touch).ConfigureAwait(true);
}
