namespace MusselGantt.E2ETests;

using static Microsoft.Playwright.Assertions;

public sealed class RollupE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task TheBarsOverAClosedGroupLeaveThePointerToItsBar(string mode)
    {
        var sample = await OpenAsync(mode);
        var shapes = sample.Page.Locator(".mussel-gantt-bars path.mussel-gantt-rollup");
        var over = sample.Bar("plan").Locator("path.mussel-gantt-rollup");
        await sample.RevealAsync("needs");
        await sample.RevealAsync("plan");
        var needs = await sample.ShapeAsync("needs");
        await sample.Page.Locator("input[data-action=rollup]").CheckAsync();
        await Expect(shapes).ToHaveCountAsync(0);

        await sample.Toggle("plan").ClickAsync();

        await Expect(sample.Row("needs")).ToHaveCountAsync(0);
        await Expect(over).Not.ToHaveCountAsync(0);
        Assert.Equal(await over.CountAsync(), await shapes.CountAsync());
        var shape = await sample.ShapeAsync("plan");
        var first = await SamplePage.RectAsync(over.First);
        Assert.Equal(needs[0], first[0], 1.5);
        Assert.True(first[1] > shape[1]);
        Assert.True(first[1] + first[3] < shape[1] + shape[3]);
        var (x, y) = (needs[0] + (needs[2] / 2), shape[1] + (shape[3] / 2));
        Assert.Equal("plan false", await sample.Page.EvaluateAsync<string>("([x, y]) => { const target = document.elementFromPoint(x, y); return `${target.closest('.mussel-gantt-task').dataset.id} ${target.matches('.mussel-gantt-rollup, .mussel-gantt-rollup-edge')}`; }", new[] { x, y }));

        var start = await sample.DayAsync("plan", "start");
        await sample.DragAsync(x, y, x + (7 * await sample.NumberAsync("day-width")), y);

        await Expect(sample.Bar("plan")).ToHaveAttributeAsync("data-start", (start + 7).ToString(CultureInfo.InvariantCulture));
        Assert.Equal(first[0] + (7 * await sample.NumberAsync("day-width")), (await SamplePage.RectAsync(over.First))[0], 1.5);

        await sample.Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        Assert.True(await sample.Page.EvaluateAsync<bool>(
            """
            () => {
                const probe = document.createElement('div');
                probe.style.forcedColorAdjust = 'none';
                document.body.append(probe);
                const is = (selector, name) => {
                    probe.style.color = name;
                    return getComputedStyle(document.querySelector(selector)).fill === getComputedStyle(probe).color;
                };
                const result = is('path.mussel-gantt-rollup', 'CanvasText') && is('path.mussel-gantt-rollup-edge', 'Canvas');
                probe.remove();
                return result;
            }
            """));

        await sample.Toggle("plan").ClickAsync();
        await Expect(sample.Row("needs")).ToHaveCountAsync(1);
        await Expect(shapes).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheBarsOverAClosedGroupAreInTheExport(string mode)
    {
        var sample = await OpenAsync(mode);
        await sample.Toggle("plan").ClickAsync();
        await Expect(sample.Row("needs")).ToHaveCountAsync(0);
        var plain = await ExportAsync(sample);

        await sample.Page.Locator("input[data-action=rollup]").CheckAsync();
        await Expect(sample.Bar("plan").Locator("path.mussel-gantt-rollup")).Not.ToHaveCountAsync(0);

        var added = await ExportAsync(sample);
        var shapes = await sample.Bar("plan").Locator("path.mussel-gantt-rollup, path.mussel-gantt-rollup-edge").CountAsync();
        Assert.Equal(shapes, Count(added) - Count(plain));

        static int Count(string svg) => svg.Split("<path ").Length;
    }

    private static async Task<string> ExportAsync(SamplePage sample)
    {
        await Expect(sample.Page.Locator("[data-action^=export-]")).ToHaveCountAsync(0).ConfigureAwait(true);
        await sample.Page.Locator("[data-action=export] button").ClickAsync().ConfigureAwait(true);
        var download = await sample.Page.RunAndWaitForDownloadAsync(() => sample.Page.Locator("[data-action=export-svg]").ClickAsync()).ConfigureAwait(true);
        return await File.ReadAllTextAsync(await download.PathAsync().ConfigureAwait(true)).ConfigureAwait(true);
    }

    private async Task<SamplePage> OpenAsync(string mode) =>
        opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode).ConfigureAwait(true);
}
