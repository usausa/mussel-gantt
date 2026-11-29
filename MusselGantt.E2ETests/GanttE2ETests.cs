namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class GanttE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task TheTableAndTheTimelineAreDrawn(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);

        await Expect(sample.Cell("needs", "Name")).ToHaveTextAsync("要件の整理");
        await Expect(sample.Cell("needs", "Duration")).ToHaveTextAsync("5日");
        await Expect(sample.Bar("needs")).ToBeVisibleAsync();
        await Expect(sample.Bar("approve").Locator(".mussel-gantt-diamond")).ToHaveCountAsync(1);
        await Expect(sample.Bar("accept")).ToHaveClassAsync(new Regex("mussel-gantt-bad"));
        Assert.True(await sample.Page.Locator(".mussel-gantt-link").CountAsync() >= 10);
        var table = await SamplePage.RectAsync(sample.Table);
        var root = await SamplePage.RectAsync(sample.Root);
        Assert.Equal(root[0], table[0], 0.5);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ScrollingDrawsTheRowsAndDaysThatComeIntoView(string mode)
    {
        var sample = await OpenAsync("large", mode);
        var start = await sample.ScrollAsync();

        await sample.ScrollToAsync(start[0] + 5000, 12000);
        await sample.WaitForWindowAsync();

        var table = await SamplePage.RectAsync(sample.Table);
        Assert.Equal((await SamplePage.RectAsync(sample.Root))[0], table[0], 0.5);
        Assert.True(await sample.NumberAsync("first") > 300);
        Assert.True(await sample.Page.Locator(".mussel-gantt-bars .mussel-gantt-task").CountAsync() > 0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task CtrlWheelZoomsAroundThePointer(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var body = await SamplePage.RectAsync(sample.Body);
        var table = await SamplePage.RectAsync(sample.Table);
        var x = table[0] + table[2] + 200;
        var before = await sample.NumberAsync("day-width");
        var scroll = await sample.ScrollAsync();
        var dayBefore = ((scroll[0] + 200) / before) + await sample.NumberAsync("origin");

        await sample.Mouse.MoveAsync((float)x, (float)(body[1] + 100));
        await sample.Keyboard.DownAsync("Control");
        for (var i = 0; i < 12; i++)
        {
            await sample.Mouse.WheelAsync(0, 100);
            await sample.Page.WaitForTimeoutAsync(16);
        }

        await sample.Keyboard.UpAsync("Control");
        await sample.Page.WaitForFunctionAsync("width => Number(document.querySelector('.mussel-gantt').dataset.dayWidth) < width", before);
        await Expect(sample.Scroller).Not.ToHaveClassAsync(new Regex("mussel-gantt-zooming"));

        var after = await sample.NumberAsync("day-width");
        scroll = await sample.ScrollAsync();
        var dayAfter = ((scroll[0] + 200) / after) + await sample.NumberAsync("origin");
        Assert.Equal("1", await sample.DataAsync("band"));
        Assert.Equal(dayBefore, dayAfter, 0.1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TableColumnsShiftWhileTheNumberColumnStays(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var name = await SamplePage.RectAsync(sample.Cell("needs", "Name"));
        var number = await SamplePage.RectAsync(sample.Cell("needs", "Number"));

        await sample.Mouse.MoveAsync((float)(name[0] + 20), (float)(name[1] + 5));
        await sample.Keyboard.DownAsync("Shift");
        await sample.Mouse.WheelAsync(0, 150);
        await sample.Keyboard.UpAsync("Shift");
        await sample.Page.WaitForFunctionAsync("() => document.querySelector('.mussel-gantt-table').style.getPropertyValue('--mussel-gantt-shift') !== '-0px' && document.querySelector('.mussel-gantt-table').style.getPropertyValue('--mussel-gantt-shift') !== '0px'");

        var shiftedName = await SamplePage.RectAsync(sample.Cell("needs", "Name"));
        var shiftedNumber = await SamplePage.RectAsync(sample.Cell("needs", "Number"));
        Assert.Equal(name[0] - 150, shiftedName[0], 0.5);
        Assert.Equal(number[0], shiftedNumber[0], 0.5);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheSplitterAndTheColumnBordersChangeWidths(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var table = await SamplePage.RectAsync(sample.Table);

        await DragAsync(sample, table[0] + table[2], table[1] + 200, 80);
        await sample.Page.WaitForFunctionAsync("width => document.querySelector('.mussel-gantt').style.getPropertyValue('--mussel-gantt-table-width') === `${width}px`", Math.Round(table[2] + 80));

        var header = await SamplePage.RectAsync(sample.ColumnHeader("Name"));
        await DragAsync(sample, header[0] + header[2] - 1, header[1] + (header[3] / 2), -60);
        await sample.Page.WaitForFunctionAsync("width => document.querySelector('.mussel-gantt').style.getPropertyValue('--mussel-gantt-col-1') === `${width}px`", Math.Round(header[2] - 60));
        Assert.Equal(header[2] - 60, (await SamplePage.RectAsync(sample.Cell("needs", "Name")))[2], 0.5);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task GroupsCollapseAndExpand(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);

        await sample.Toggle("plan").ClickAsync();
        await Expect(sample.Row("needs")).ToHaveCountAsync(0);
        await Expect(sample.Row("plan")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(sample.Bar("needs")).ToHaveCountAsync(0);

        await sample.Toggle("plan").ClickAsync();
        await Expect(sample.Row("needs")).ToHaveCountAsync(1);
        await Expect(sample.Row("plan")).ToHaveAttributeAsync("aria-expanded", "true");
    }

    private static async Task DragAsync(SamplePage sample, double x, double y, double dx)
    {
        await sample.Mouse.MoveAsync((float)x, (float)y).ConfigureAwait(true);
        await sample.Mouse.DownAsync().ConfigureAwait(true);
        await sample.Mouse.MoveAsync((float)(x + dx), (float)y, new() { Steps = 8 }).ConfigureAwait(true);
        await sample.Mouse.UpAsync().ConfigureAwait(true);
    }

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
