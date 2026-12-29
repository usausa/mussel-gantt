namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class PlacementE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private const string Shift = "element => { const box = element.parentElement; box.style.transform = 'translate(0, 0)'; box.style.position = 'relative'; box.style.left = '30px'; box.style.top = '40px'; }";

    private const string Raise = "element => { element.popover = 'manual'; Object.assign(element.style, { inset: '0', margin: '0', padding: '0', border: '0', width: '100%', height: '100%' }); element.showPopover(); }";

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
    public async Task AViewShownLaterStartsAtItsFirstPosition(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var expected = await sample.ScrollAsync();
        Assert.True(expected[0] > 0);
        await sample.DisposeAsync();

        sample = await OpenAsync(string.Empty, mode, script: "addEventListener('DOMContentLoaded', () => { const style = document.createElement('style'); style.id = 'hide'; style.textContent = '.mussel-gantt { display: none !important; }'; document.head.append(style); });");
        await Expect(sample.Root).ToBeHiddenAsync();
        await sample.Page.EvaluateAsync("document.getElementById('hide').remove()");
        await Expect(sample.Root).ToBeVisibleAsync();
        await sample.WaitForWindowAsync();

        Assert.Equal(expected, await sample.ScrollAsync());
        await Expect(sample.Bar("api")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheFloatingPartsStayOnTheirCellInsideATransformedBox(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.Page.SetViewportSizeAsync(1280, 1400);
        await sample.Root.EvaluateAsync(Shift);
        await sample.Cell("api", "Start").ClickAsync();
        var cell = await SamplePage.RectAsync(sample.Cell("api", "Start"));

        var handle = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-fill-handle"));
        AssertNear((cell[0] + cell[2] - 4, cell[1] + cell[3] - 4), (handle[0], handle[1]));
        var drop = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-drop"));
        AssertNear((cell[0] + cell[2] - 16, cell[1]), (drop[0], drop[1]));

        await sample.Keyboard.PressAsync("F2");
        var sink = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-sink.mussel-gantt-editing"));
        AssertNear((cell[0], cell[1]), (sink[0], sink[1]));
        drop = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-drop"));
        AssertNear((cell[0] + cell[2] - 16, cell[1]), (drop[0], drop[1]));
        await sample.Page.Locator(".mussel-gantt-drop").ClickAsync();
        var popup = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-popup"));
        AssertNear((cell[0], cell[1] + cell[3]), (popup[0], popup[1]));
        await sample.Keyboard.PressAsync("Escape");
        await sample.Keyboard.PressAsync("Escape");
        await Expect(sample.Page.Locator(".mussel-gantt-popup")).ToHaveCountAsync(0);

        await sample.Cell("api", "Name").ClickAsync(new() { Button = MouseButton.Right, Position = new() { X = 20, Y = 10 } });
        var name = await SamplePage.RectAsync(sample.Cell("api", "Name"));
        var menu = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-menu"));
        AssertNear((name[0] + 20, name[1] + 10), (menu[0], menu[1]));
        await sample.Keyboard.PressAsync("Escape");
        await Expect(sample.Page.Locator(".mussel-gantt-menu")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheTagAndTheLineOfADragStayInPlaceInsideATransformedBox(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.Root.EvaluateAsync(Shift);
        var number = await SamplePage.RectAsync(sample.Cell("api", "Number"));
        var join = await SamplePage.RectAsync(sample.Row("join"));

        await sample.Cell("api", "Number").ClickAsync();
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        await sample.Mouse.MoveAsync((float)(number[0] + 6), (float)(number[1] + 8));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync((float)(number[0] + 6), (float)(join[1] + join[3] - 3), new() { Steps = 6 });
        var line = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-reorder-line"));
        Assert.Equal(join[1] + join[3], line[1] + (line[3] / 2), 1.0);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();

        await sample.RevealAsync("api");
        var bar = await sample.ShapeAsync("api");
        await sample.Mouse.MoveAsync((float)(bar[0] + (bar[2] / 2)), (float)(bar[1] + (bar[3] / 2)));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync((float)(bar[0] + (bar[2] / 2) + 60), (float)(bar[1] + (bar[3] / 2)), new() { Steps = 6 });
        var tag = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-tag"));
        Assert.InRange(tag[1] + tag[3], bar[1] - 12, bar[1]);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TextComposedInsideATransformedBoxIsKept(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.Root.EvaluateAsync(Shift);
        await sample.Cell("api", "Name").ClickAsync();
        var session = await sample.Page.Context.NewCDPSessionAsync(sample.Page);

        await ComposeAsync(session, "せ");
        await ComposeAsync(session, "せっけい");
        await Expect(sample.Sink).ToHaveValueAsync("せっけい");
        await Expect(sample.Page.Locator(".mussel-gantt-sink.mussel-gantt-editing")).ToHaveCountAsync(1);
        var cell = await SamplePage.RectAsync(sample.Cell("api", "Name"));
        var sink = await SamplePage.RectAsync(sample.Sink);
        AssertNear((cell[0], cell[1]), (sink[0], sink[1]));
        await sample.Keyboard.InsertTextAsync("設計");
        await Expect(sample.Sink).ToHaveValueAsync("設計");
        await sample.Page.WaitForTimeoutAsync(200);
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Cell("api", "Name")).ToHaveTextAsync("設計");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheEditedCellShowsInABoxRaisedAfterTheViewWasAttached(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.Cell("api", "Name").ClickAsync();
        await sample.Root.EvaluateAsync("element => element.querySelector('.mussel-gantt-sink').blur()");
        await sample.Page.Locator(".layout-body").EvaluateAsync(Raise);

        await sample.Cell("api", "Name").DblClickAsync();

        await Expect(sample.Page.Locator(".mussel-gantt-sink.mussel-gantt-editing")).ToHaveCountAsync(1);
        Assert.True(await sample.Sink.EvaluateAsync<bool>("element => { const rect = element.getBoundingClientRect(); return document.elementFromPoint(rect.left + 10, rect.top + 10) === element; }"));
        await sample.Keyboard.TypeAsync("X");
        await Expect(sample.Sink).ToHaveValueAsync("API 作成X");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheImageOfADragSourceIsInFrontInARaisedBox(string mode)
    {
        var sample = await OpenAsync("drop", mode);
        await sample.Page.Locator(".layout-body").EvaluateAsync(Raise);
        var source = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-drag-source").First);

        await sample.Mouse.MoveAsync((float)(source[0] + 20), (float)(source[1] + 8));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync((float)(source[0] + 40), (float)(source[1] + 60), new() { Steps = 5 });

        var ghost = sample.Page.Locator(".mussel-gantt-drag-ghost");
        await Expect(ghost).ToBeVisibleAsync();
        Assert.True(await ghost.EvaluateAsync<bool>("element => { element.style.pointerEvents = 'auto'; const rect = element.getBoundingClientRect(); return document.elementFromPoint(rect.left + (rect.width / 2), rect.top + (rect.height / 2)) === element; }"));
        var box = await SamplePage.RectAsync(ghost);
        AssertNear((source[0] + 40, source[1] + 60), (box[0] + (box[2] / 2), box[1] + (box[3] / 2)));
        Assert.Equal(22, box[3], 1.0);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
        await Expect(ghost).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TodayIsTheDayOfTheBrowser(string mode)
    {
        var west = await OpenAsync(string.Empty, mode, "Etc/GMT+12");
        var before = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-12));
        await Expect(west.Root).ToHaveAttributeAsync("data-today", DateOnly.FromDateTime(before.DateTime).DayNumber.ToString(CultureInfo.InvariantCulture));
        await west.DisposeAsync();

        var east = await OpenAsync(string.Empty, mode, "Pacific/Kiritimati");
        var after = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(14));
        await Expect(east.Root).ToHaveAttributeAsync("data-today", DateOnly.FromDateTime(after.DateTime).DayNumber.ToString(CultureInfo.InvariantCulture));
    }

    private static void AssertNear((double X, double Y) expected, (double X, double Y) actual)
    {
        Assert.Equal(expected.X, actual.X, 1.0);
        Assert.Equal(expected.Y, actual.Y, 1.0);
    }

    private static async Task ComposeAsync(ICDPSession session, string text) =>
        await session.SendAsync("Input.imeSetComposition", new Dictionary<string, object> { ["text"] = text, ["selectionStart"] = text.Length, ["selectionEnd"] = text.Length }).ConfigureAwait(false);

    private async Task<SamplePage> OpenAsync(string path, string mode, string? timeZone = null, string? script = null) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode, timeZone: timeZone, script: script).ConfigureAwait(true);
}
