namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class LinkIndicatorE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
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
    public async Task TheEdgesPointToTheLinkedRowsOutOfViewAndAClickGoesToTheNearestOne(string mode)
    {
        var sample = await OpenAsync(mode, false, "colors");
        await sample.RevealAsync("join");
        var api = await RowAsync(sample, "api");
        var join = await RowAsync(sample, "join");
        var accept = await RowAsync(sample, "accept");
        var height = await sample.NumberAsync("row-height");
        await sample.Page.SetViewportSizeAsync(1280, await HeightForAsync(sample, accept - join));
        await sample.ScrollToAsync((await sample.ScrollAsync())[0], join * height);
        await sample.WaitForWindowAsync();
        await Expect(Shown(sample)).ToHaveCountAsync(0);
        await sample.Page.WaitForTimeoutAsync(300);
        var render = await sample.DataAsync("render");

        await sample.Cell("join", "Name").ClickAsync();

        await Expect(Edge(sample, "up")).ToHaveAttributeAsync("data-row", $"{api}");
        await Expect(Edge(sample, "up")).ToHaveAttributeAsync("data-count", "2");
        await Expect(Edge(sample, "down")).ToHaveAttributeAsync("data-row", $"{accept}");
        await Expect(Edge(sample, "down")).ToHaveAttributeAsync("data-count", string.Empty);
        Assert.Equal($"{await NameAsync(sample, "api")}\n{await NameAsync(sample, "pages")}", await Edge(sample, "up").GetAttributeAsync("title"));
        var line = await sample.LinkPointAsync("join", "accept");
        var down = await SamplePage.RectAsync(Edge(sample, "down"));
        Assert.Equal(line[0], down[0] + (down[2] / 2), 1.0);
        var scroller = await sample.Scroller.EvaluateAsync<double[]>("e => { const r = e.getBoundingClientRect(); return [r.y, r.y + e.clientHeight]; }");
        var up = await SamplePage.RectAsync(Edge(sample, "up"));
        Assert.Equal(scroller[0] + (2 * height), up[1], 1.0);
        Assert.Equal(scroller[1], down[1] + down[3], 1.0);
        Assert.Equal(render, await sample.DataAsync("render"));

        await Edge(sample, "up").ClickAsync();

        await sample.Page.WaitForFunctionAsync("top => Math.abs(document.querySelector('.mussel-gantt-scroller').scrollTop - top) < 1", api * height);
        await Expect(sample.Bar("join")).ToHaveClassAsync(new Regex("mussel-gantt-selected"));
        await Expect(sample.Bar("api")).Not.ToHaveClassAsync(new Regex("mussel-gantt-selected"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheActiveTaskOutOfViewIsPointedToAndTheEdgeKeepsToTheCornerWhenTheLineIsOutOfView(string mode)
    {
        var sample = await OpenAsync(mode, false);
        await sample.RevealAsync("join");
        await sample.Cell("join", "Name").ClickAsync();
        var join = await RowAsync(sample, "join");
        var accept = await RowAsync(sample, "accept");
        var height = await sample.NumberAsync("row-height");
        await sample.Page.SetViewportSizeAsync(1280, await HeightForAsync(sample, 2));
        await sample.ScrollToAsync((await sample.ScrollAsync())[0] + 2000, accept * height);

        await Expect(Edge(sample, "up")).ToHaveAttributeAsync("data-row", $"{join}");
        await Expect(Edge(sample, "up")).ToHaveAttributeAsync("data-count", "3");
        var table = await SamplePage.RectAsync(sample.Table);
        var up = await SamplePage.RectAsync(Edge(sample, "up"));
        Assert.Equal(table[0] + table[2] + 28, up[0] + (up[2] / 2), 1.0);

        await sample.Keyboard.PressAsync("Escape");
        await sample.Cell("accept", "Name").ClickAsync();
        await Expect(Edge(sample, "up")).ToHaveAttributeAsync("data-count", string.Empty);
        await Edge(sample, "up").ClickAsync();
        await Expect(sample.Bar("join")).ToBeInViewportAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ATapOnTheEdgeGoesToTheRow(string mode)
    {
        var sample = await OpenAsync(mode, true);
        await sample.RevealAsync("join");
        await sample.Cell("join", "Name").TapAsync();
        var join = await RowAsync(sample, "join");
        var height = await sample.NumberAsync("row-height");
        var api = await RowAsync(sample, "api");
        await sample.Page.SetViewportSizeAsync(1280, await HeightForAsync(sample, 3));
        await sample.ScrollToAsync((await sample.ScrollAsync())[0], join * height);
        await Expect(Edge(sample, "up")).ToHaveAttributeAsync("data-row", $"{api}");
        var up = await SamplePage.RectAsync(Edge(sample, "up"));
        Assert.Equal(28, up[3], 1);

        await sample.TouchAsync("touchStart", (up[0] + (up[2] / 2), up[1] + (up[3] / 2)));
        await sample.TouchAsync("touchEnd");

        await sample.Page.WaitForFunctionAsync("top => Math.abs(document.querySelector('.mussel-gantt-scroller').scrollTop - top) < 1", api * height);
    }

    private static ILocator Edge(SamplePage sample, string side) => sample.Page.Locator($".mussel-gantt-link-indicator[data-edge='{side}'][data-row]");

    private static ILocator Shown(SamplePage sample) => sample.Page.Locator(".mussel-gantt-link-indicator[data-row]");

    private static async Task<int> RowAsync(SamplePage sample, string id) =>
        Int32.Parse(await sample.Row(id).GetAttributeAsync("aria-rowindex").ConfigureAwait(true) ?? "0", CultureInfo.InvariantCulture) - 2;

    private static async Task<string> NameAsync(SamplePage sample, string id) =>
        await sample.Bar(id).EvaluateAsync<string>("e => e.querySelector('title').textContent.split('\\n')[0]").ConfigureAwait(true);

    private static async Task<int> HeightForAsync(SamplePage sample, int rows) =>
        await sample.Scroller.EvaluateAsync<int>("(e, rows) => { const height = Number(document.querySelector('.mussel-gantt').dataset.rowHeight); return Math.ceil(window.innerHeight - e.clientHeight + ((rows + 2) * height)); }", rows).ConfigureAwait(true);

    private async Task<SamplePage> OpenAsync(string mode, bool touch, string path = "") =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode, touch).ConfigureAwait(true);
}
