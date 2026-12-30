namespace MusselGantt.E2ETests;

using static Microsoft.Playwright.Assertions;

public sealed class ColorsE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private const string LineColor = "rgb(237, 161, 0)";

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
    public async Task TheLegendFollowsTheColorModeWithTheColorsOfTheBars(string mode)
    {
        var sample = await OpenAsync("colors", mode);
        var legend = sample.Page.Locator("[data-legend] .legend-item");

        await Expect(legend).ToHaveTextAsync(["企画", "設計", "開発", "テスト", "受け入れテスト", "公開"]);
        await sample.Page.Locator("[data-action=color-mode]").GetByText("リソース", new() { Exact = true }).ClickAsync();
        await Expect(legend).ToHaveTextAsync(["青木", "佐藤", "鈴木", "田中"]);

        var swatch = await legend.Nth(3).Locator(".legend-swatch").EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor");
        var bar = await sample.Bar("data").Locator(".mussel-gantt-done").EvaluateAsync<string>("e => getComputedStyle(e).fill");
        Assert.Equal("rgb(191, 135, 0)", swatch);
        Assert.Equal(swatch, bar);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ClassesStyleBarsAndRowsAndForcedColorsKeepOnlyTheShapes(string mode)
    {
        var sample = await OpenAsync("colors", mode);
        var frame = sample.Bar("survey").Locator("rect.mussel-gantt-frame");
        var done = sample.Bar("needs").Locator(".mussel-gantt-done");
        var label = sample.Bar("data").Locator(".mussel-gantt-label");
        var line = sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link[data-from='needs'][data-to='survey']");

        await Expect(frame).ToHaveCSSAsync("stroke-width", "0px");
        await sample.Page.Locator("input[data-action=state-styles]").CheckAsync();

        await Expect(frame).ToHaveCSSAsync("stroke-dasharray", "4px, 2px");
        await Expect(frame).ToHaveCSSAsync("stroke-width", "1.5px");
        Assert.NotEqual(
            await sample.Row("needs").EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"),
            await sample.Row("survey").EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));
        await Expect(done).ToHaveCSSAsync("fill", "rgb(87, 96, 106)");
        await Expect(sample.Row("data")).ToHaveCSSAsync("color", "rgb(154, 103, 0)");
        await Expect(label).ToHaveCSSAsync("fill", "rgb(154, 103, 0)");
        await Expect(line).ToHaveCSSAsync("stroke-dasharray", "4px, 2px");
        await Expect(line).ToHaveCSSAsync("stroke", LineColor);
        Assert.Equal(LineColor, await line.EvaluateAsync<string>("e => getComputedStyle(document.getElementById(/#([^\")]+)/.exec(getComputedStyle(e).markerEnd)[1]).querySelector('path')).fill"));

        await sample.RevealAsync("prepare");
        var rest = await SamplePage.RectAsync(sample.Bar("prepare").Locator("rect.mussel-gantt-rest"));
        Assert.Equal(8.4, rest[3], 0.1);
        await sample.Mouse.MoveAsync((float)(rest[0] + 1), (float)(rest[1] + rest[3] - 2));
        await Expect(sample.Body).ToHaveAttributeAsync("data-cursor", "progress");

        await sample.Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        var text = await sample.Page.EvaluateAsync<string>(
            """
            () => {
                const probe = document.createElement('div');
                probe.style.forcedColorAdjust = 'none';
                probe.style.color = 'CanvasText';
                document.body.append(probe);
                const value = getComputedStyle(probe).color;
                probe.remove();
                return value;
            }
            """);
        await Expect(done).ToHaveCSSAsync("fill", text);
        await Expect(label).ToHaveCSSAsync("fill", text);
        await Expect(sample.Row("data")).ToHaveCSSAsync("color", text);
        await Expect(frame).ToHaveCSSAsync("stroke-dasharray", "4px, 2px");
        await Expect(line).ToHaveCSSAsync("stroke", text);
        await Expect(line).ToHaveCSSAsync("stroke-dasharray", "4px, 2px");
    }

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
