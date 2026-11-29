namespace MusselGantt.E2ETests;

using static Microsoft.Playwright.Assertions;

public sealed class ColorsE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
