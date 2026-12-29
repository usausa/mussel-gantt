namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class DropE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELGANTT_E2E_MODE");

    private static readonly Regex Range = new("^(?<start>\\S+) – (?<finish>\\S+)\\s+(?<length>\\S+)$");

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
    public async Task ATaskDroppedOnAPersonTakesTheDatesOfItsPreviewAndLeavesTheList(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var source = Source(sample, "要件のヒアリング");
        var x = await TimelineXAsync(sample);
        var person = await SamplePage.RectAsync(Person(sample, "sato"));

        await sample.HoldAnswersAsync();
        await LiftAsync(sample, source, x, Y(person), 1);
        await sample.WaitForAnswerAsync("DragDropAsync");
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-placing"));
        await Expect(Ghost(sample)).ToBeHiddenAsync();
        await Expect(sample.Page.Locator(".mussel-gantt-ghost .mussel-gantt-label")).ToHaveTextAsync("要件のヒアリング");
        var tag = await sample.Page.Locator(".mussel-gantt-tag").TextContentAsync() ?? string.Empty;
        var range = Range.Match(tag);
        Assert.True(range.Success, tag);
        var version = await sample.VersionAsync();
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var row = sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row[data-resource='sato']").Filter(new() { HasText = "要件のヒアリング" });
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row.Locator(".mussel-gantt-cell[data-col='Start']")).ToHaveTextAsync(range.Groups["start"].Value);
        await Expect(row.Locator(".mussel-gantt-cell[data-col='Finish']")).ToHaveTextAsync(range.Groups["finish"].Value);
        await Expect(row.Locator(".mussel-gantt-cell[data-col='Duration']")).ToHaveTextAsync("2日");
        await Expect(source).ToHaveCountAsync(0);
        await Expect(Ghost(sample)).ToHaveCountAsync(0);
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-receiving"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task InTheTaskViewATaskDroppedOnTheLineGoesAfterTheRowAboveInItsGroup(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await ShowTasksAsync(sample);
        var x = await TimelineXAsync(sample);
        var api = await SamplePage.RectAsync(sample.Row("api"));
        var name = await SamplePage.RectAsync(sample.Cell("api", "Name"));

        await LiftAsync(sample, Source(sample, "テスト準備"), x, (float)(api[1] + api[3] - 4));
        var line = sample.Page.Locator(".mussel-gantt-reorder-line");
        await Expect(line).ToBeVisibleAsync();
        await Expect(line).Not.ToHaveClassAsync(new Regex("mussel-gantt-reorder-bad"));
        var box = await SamplePage.RectAsync(line);
        Assert.Equal(api[1] + api[3], box[1] + (box[3] / 2), 1.0);
        Assert.Equal(name[0] + 20, box[0], 1.0);
        var shadow = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-ghost .mussel-gantt-rest"));
        Assert.Equal(api[1] + api[3], shadow[1] + (shadow[3] / 2), 1.0);
        var version = await sample.VersionAsync();
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var ids = await IdsAsync(sample);
        var added = ids[Array.IndexOf(ids, "api") + 1];
        Assert.Equal("batch", ids[Array.IndexOf(ids, "api") + 2]);
        await Expect(sample.Cell(added, "Name")).ToHaveTextAsync("テスト準備");
        Assert.Equal(await sample.Row("api").GetAttributeAsync("aria-level"), await sample.Row(added).GetAttributeAsync("aria-level"));
        await Expect(sample.ActiveCell(added, "Name")).ToHaveCountAsync(1);
        await Expect(line).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task TheGhostFollowsThePointerHidesWhereTheTaskGoesAndFliesBackOnEscape()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var source = Source(sample, "外注作業");
        var from = await SamplePage.RectAsync(source);
        var heading = await SamplePage.RectAsync(page.Locator(".drop-heading").First);
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var x = await TimelineXAsync(sample);
        await RecordFlightsAsync(page);

        await LiftAsync(sample, source, X(heading), Y(heading));
        var ghost = Ghost(sample);
        await Expect(ghost).ToBeVisibleAsync();
        await Expect(ghost).ToHaveTextAsync("外注作業");
        await Expect(ghost).ToHaveCSSAsync("opacity", "0.8");
        await Expect(ghost).ToHaveCSSAsync("background-color", "rgb(235, 104, 52)");
        var box = await SamplePage.RectAsync(ghost);
        Assert.Equal(X(heading), box[0] + (box[2] / 2), 1.0);
        Assert.Equal(Y(heading), box[1] + (box[3] / 2), 1.0);

        await page.Mouse.MoveAsync(x, Y(person), new() { Steps = 4 });
        await Expect(ghost).ToBeHiddenAsync();
        Assert.Equal("#eb6834", await page.Locator(".mussel-gantt-ghost").EvaluateAsync<string>("e => e.style.getPropertyValue('--mussel-gantt-c')"));

        await page.Mouse.MoveAsync(X(person), Y(person), new() { Steps = 4 });
        await Expect(ghost).ToBeVisibleAsync();
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-receiving"));
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-placing"));

        await page.Keyboard.PressAsync("Escape");
        var flight = await page.EvaluateAsync<double[]>("() => window.flights.map((flight) => [...flight.keyframes[1].translate.split(' ').map(parseFloat), flight.options.duration]).flat()");
        Assert.Equal(3, flight.Length);
        Assert.Equal(X(from) - X(person), flight[0], 1.0);
        Assert.Equal(Y(from) - Y(person), flight[1], 1.0);
        Assert.Equal(200, flight[2]);
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-receiving"));
        await page.EvaluateAsync("() => window.flights[0].animation.finish()");
        await Expect(ghost).ToHaveCountAsync(0);
        await page.Mouse.UpAsync();
        await Expect(source).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task TheTotalRowShowsTheForbiddenCursorAndTakesNothingWhileAPersonTakesTheCopyCursor()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var source = Source(sample, "性能調整");
        var x = await TimelineXAsync(sample);
        var total = await SamplePage.RectAsync(page.Locator(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-total"));
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var count = await sample.Rows.CountAsync();
        await RecordFlightsAsync(page);

        await LiftAsync(sample, source, x, Y(total));
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-receiving"));
        Assert.Equal("not-allowed", await CursorAsync(page, x, Y(total)));
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await page.Mouse.MoveAsync(x, Y(person), new() { Steps = 4 });
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-placing"));
        Assert.Equal("copy", await CursorAsync(page, x, Y(person)));
        await page.Mouse.MoveAsync(x, Y(total), new() { Steps = 4 });
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-placing"));
        await page.Mouse.UpAsync();

        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.flights.length"));
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-receiving"));
        Assert.Equal(count, await sample.Rows.CountAsync());
        await Expect(source).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ARefusedDropShowsTheReasonAndKeepsTheSource()
    {
        var sample = await OpenAsync("?refuse=true", "server");
        var source = Source(sample, "テスト準備");
        var x = await TimelineXAsync(sample);
        var person = await SamplePage.RectAsync(Person(sample, "suzuki"));
        var count = await sample.Rows.CountAsync();

        await LiftAsync(sample, source, x, Y(person));
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);
        await sample.Mouse.UpAsync();

        await Expect(sample.Reason).ToHaveTextAsync("このサンプルではドロップできません");
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        Assert.Equal(count, await sample.Rows.CountAsync());
        await Expect(source).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ASourceOfZeroDaysBecomesAMilestoneOnTheDateOfItsPreview()
    {
        var sample = await OpenAsync(string.Empty, "server");
        await ShowTasksAsync(sample);
        var x = await TimelineXAsync(sample);
        var check = await SamplePage.RectAsync(sample.Row("check"));

        var diamond = sample.Page.Locator(".mussel-gantt-ghost.mussel-gantt-milestone .mussel-gantt-diamond");
        await sample.HoldAnswersAsync("DragDropAsync");

        await LiftAsync(sample, Source(sample, "社内説明会"), x, (float)(check[1] + check[3] - 4), 1);
        await sample.WaitForHeldAsync(1);
        await Expect(diamond).ToHaveCountAsync(1);
        await sample.ReleaseAnswerAsync();
        await Expect(diamond).ToHaveCountAsync(1);
        var tag = (await sample.Page.Locator(".mussel-gantt-tag").TextContentAsync() ?? string.Empty).Trim();
        Assert.DoesNotContain("–", tag, StringComparison.Ordinal);
        var version = await sample.VersionAsync();
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var ids = await IdsAsync(sample);
        var added = ids[Array.IndexOf(ids, "check") + 1];
        await Expect(sample.Cell(added, "Name")).ToHaveTextAsync("社内説明会");
        await Expect(sample.Cell(added, "Duration")).ToHaveTextAsync("0日");
        await Expect(sample.Cell(added, "Start")).ToHaveTextAsync(tag);
        await Expect(sample.Bar(added).Locator(".mussel-gantt-diamond")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ATouchLiftsATaskOnlyAfterALongPress()
    {
        var sample = await OpenAsync(string.Empty, "server", true);
        var source = Source(sample, "要件のヒアリング");
        var box = await SamplePage.RectAsync(source);
        var x = await TimelineXAsync(sample);
        var person = await SamplePage.RectAsync(Person(sample, "suzuki"));
        var (fromX, fromY) = ((double)X(box), (double)Y(box));

        await sample.TouchAsync("touchStart", (fromX, fromY));
        for (var i = 1; i <= 10; i++)
        {
            await sample.TouchAsync("touchMove", (fromX, fromY + 16 + (4 * i)));
        }

        await sample.Page.WaitForTimeoutAsync(600);
        Assert.False(await source.EvaluateAsync<bool>("e => e.hasAttribute('data-armed')"));
        Assert.Equal(0, await Ghost(sample).CountAsync());
        await sample.TouchAsync("touchEnd");

        await sample.TouchAsync("touchStart", (fromX, fromY));
        await Expect(source).ToHaveAttributeAsync("data-armed", string.Empty);
        for (var i = 1; i <= 10; i++)
        {
            await sample.TouchAsync("touchMove", (fromX + ((x - fromX) * i / 10), fromY + ((Y(person) - fromY) * i / 10)));
        }

        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);
        var version = await sample.VersionAsync();
        await sample.TouchAsync("touchEnd");
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row[data-resource='suzuki']").Filter(new() { HasText = "要件のヒアリング" })).ToHaveCountAsync(1);
        await Expect(source).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task AFingerMovedWhileThePageIsFrozenDoesNotLiftATask()
    {
        var sample = await OpenAsync(string.Empty, "server", true);

        var armed = await Source(sample, "要件のヒアリング").EvaluateAsync<bool>(
            """
            async (element) => {
                const box = element.getBoundingClientRect();
                const send = (type, dy) => element.dispatchEvent(new PointerEvent(type, { clientX: box.left + (box.width / 2), clientY: box.top + (box.height / 2) + dy, pointerId: 7, pointerType: 'touch', isPrimary: true, button: 0, buttons: 1, bubbles: true, cancelable: true }));
                const wait = (time) => new Promise((resolve) => setTimeout(resolve, time));
                send('pointerdown', 0);
                const end = performance.now() + 500;
                while (performance.now() < end);
                await wait(20);
                send('pointermove', 40);
                await wait(200);
                const armed = element.hasAttribute('data-armed');
                send('pointercancel', 40);
                return armed;
            }
            """);

        Assert.False(armed);
    }

    [Fact]
    public async Task APressRightAfterAShortOneWaitsForItsOwnLongPress()
    {
        var sample = await OpenAsync(string.Empty, "server", true);

        var armed = await Source(sample, "要件のヒアリング").EvaluateAsync<bool>(
            """
            async (element) => {
                const box = element.getBoundingClientRect();
                const send = (type, pointerId) => element.dispatchEvent(new PointerEvent(type, { clientX: box.left + (box.width / 2), clientY: box.top + (box.height / 2), pointerId, pointerType: 'touch', isPrimary: true, button: 0, buttons: type === 'pointerdown' ? 1 : 0, bubbles: true, cancelable: true }));
                const wait = (time) => new Promise((resolve) => setTimeout(resolve, time));
                send('pointerdown', 7);
                await wait(350);
                send('pointerup', 7);
                send('pointerdown', 8);
                await wait(150);
                const armed = element.hasAttribute('data-armed');
                send('pointercancel', 8);
                return armed;
            }
            """);

        Assert.False(armed);
    }

    [Fact]
    public async Task ATouchPressBlocksTheContextMenuEvenBeforeTheLongPressArmsTheSource()
    {
        var sample = await OpenAsync(string.Empty, "server", true);
        var source = Source(sample, "要件のヒアリング");

        var blocked = await source.EvaluateAsync<bool[]>(
            """
            async (e) => {
                const box = e.getBoundingClientRect();
                const at = { bubbles: true, cancelable: true, clientX: box.left + (box.width / 2), clientY: box.top + (box.height / 2) };
                const touch = { ...at, pointerId: 7, pointerType: 'touch', isPrimary: true, button: 0, buttons: 1 };
                const menu = () => !e.dispatchEvent(new MouseEvent('contextmenu', at));
                e.dispatchEvent(new PointerEvent('pointerdown', touch));
                const early = [e.hasAttribute('data-armed'), menu()];
                await new Promise((resolve) => setTimeout(resolve, 600));
                const late = [e.hasAttribute('data-armed'), menu()];
                e.dispatchEvent(new PointerEvent('pointerup', { ...touch, buttons: 0 }));
                return [...early, ...late, menu()];
            }
            """);

        bool[] expected = [false, true, true, true, false];
        Assert.Equal(expected, blocked);
    }

    [Fact]
    public async Task APenLiftsATaskAtOnceAndKeepsItsTouchMovesFromScrollingWhilePressed()
    {
        var sample = await OpenAsync(string.Empty, "server", true);
        var source = Source(sample, "要件のヒアリング");
        var box = await SamplePage.RectAsync(source);
        var x = await TimelineXAsync(sample);
        var person = await SamplePage.RectAsync(Person(sample, "suzuki"));
        var session = await sample.Page.Context.NewCDPSessionAsync(sample.Page);
        const string scrolls = "e => e.dispatchEvent(new TouchEvent('touchmove', { bubbles: true, cancelable: true }))";

        await PenAsync(session, "mousePressed", X(box), Y(box), 1);
        Assert.False(await source.EvaluateAsync<bool>(scrolls));
        await PenAsync(session, "mouseReleased", X(box), Y(box), 0);
        Assert.True(await source.EvaluateAsync<bool>(scrolls));

        await PenAsync(session, "mousePressed", X(box), Y(box), 1);
        for (var i = 1; i <= 10; i++)
        {
            await PenAsync(session, "mouseMoved", X(box) + ((x - X(box)) * i / 10), Y(box) + ((Y(person) - Y(box)) * i / 10), 1);
        }

        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);
        var version = await sample.VersionAsync();
        await PenAsync(session, "mouseReleased", x, Y(person), 0);
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row[data-resource='suzuki']").Filter(new() { HasText = "要件のヒアリング" })).ToHaveCountAsync(1);
        await Expect(source).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task APenOverATaskTurnsPanningOffThereUntilItLeavesAndAMouseDoesNot()
    {
        var sample = await OpenAsync(string.Empty, "server", true);
        var source = Source(sample, "要件のヒアリング");
        var box = await SamplePage.RectAsync(source);
        var x = await TimelineXAsync(sample);
        var person = await SamplePage.RectAsync(Person(sample, "suzuki"));
        var session = await sample.Page.Context.NewCDPSessionAsync(sample.Page);
        const string pans = "e => getComputedStyle(e).touchAction";

        await sample.Page.Mouse.MoveAsync(X(box), Y(box));
        var mouse = await source.EvaluateAsync<string>(pans);
        await PenAsync(session, "mouseMoved", X(box), Y(box), 0);
        var pen = await source.EvaluateAsync<string>(pans);
        await PenAsync(session, "mouseMoved", x, Y(person), 0);

        Assert.Equal("auto", mouse);
        Assert.Equal("none", pen);
        Assert.Equal("auto", await source.EvaluateAsync<string>(pans));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ADropIsShownWhereItsAnswerPutsItAndARefusedPlaceKeepsTheSource(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await ShowTasksAsync(sample);
        var x = await TimelineXAsync(sample);
        var api = await SamplePage.RectAsync(sample.Row("api"));
        var y = (float)(api[1] + api[3] - 4);
        var width = (float)await sample.NumberAsync("day-width");
        var rows = await sample.Rows.CountAsync();
        var tag = sample.Page.Locator(".mussel-gantt-tag");
        var line = sample.Page.Locator(".mussel-gantt-reorder-line");
        var rest = Shadow(sample).Locator(".mussel-gantt-rest");
        await sample.PatchAnswersAsync(
            "DragDropAsync",
            """
            (x, args) => {
                window.first ??= args[5];
                const shift = 2 * x.dayWidth;
                const { task, dates } = x;
                return args[5] > window.first
                    ? { ...x, task: null, dates: null, ghosts: [], links: [], reason: 'Closed' }
                    : { ...x, task: { ...task, left: task.left + shift, right: task.right + shift, done: task.done + shift }, dates: { ...dates, start: dates.start + 2, finish: dates.finish + 2, duration: 9 } };
            }
            """);
        await sample.HoldAnswersAsync("DragDropAsync");

        await LiftAsync(sample, Source(sample, "テスト準備"), x, y, 1);
        await sample.WaitForHeldAsync(1);
        var asked = await SamplePage.RectAsync(rest);
        await sample.ReleaseAnswerAsync();
        var given = await SamplePage.RectAsync(rest);
        Assert.Equal([asked[0] + (2 * width), asked[2]], [given[0], given[2]], (a, b) => Math.Abs(a - b) < 1);
        await Expect(tag).ToHaveTextAsync(new Regex("9日$"));
        Assert.Equal(given[0], (await SamplePage.RectAsync(tag))[0], 1.0);
        var label = await SamplePage.RectAsync(Shadow(sample).Locator(".mussel-gantt-label"));
        Assert.Equal(given[0] + given[2] + 6, label[0], 1.0);
        Assert.Equal(given[1] + (given[3] / 2), label[1] + (label[3] / 2), 3.0);
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-placing"));

        await sample.Mouse.MoveAsync(x + width, y);
        await sample.WaitForHeldAsync(1);
        await sample.ReleaseAnswerAsync();
        await Expect(tag).ToHaveTextAsync("Closed");
        await Expect(tag).ToHaveClassAsync(new Regex("mussel-gantt-tag-bad"));
        await Expect(line).ToHaveClassAsync(new Regex("mussel-gantt-reorder-bad"));
        await Expect(Shadow(sample).Locator(".mussel-gantt-frame")).ToHaveCSSAsync("stroke", await tag.EvaluateAsync<string>("e => getComputedStyle(e).color"));
        Assert.Equal("not-allowed", await CursorAsync(sample.Page, x + width, y));
        await sample.Mouse.UpAsync();

        await Expect(sample.Reason).ToHaveTextAsync("Closed");
        await Expect(Shadow(sample)).ToHaveCountAsync(0);
        await Expect(line).ToHaveCountAsync(0);
        await Expect(Source(sample, "テスト準備")).ToHaveCountAsync(1);
        await Expect(sample.Rows).ToHaveCountAsync(rows);
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-(receiving|placing|refusing)"));
        Assert.Equal(0, await sample.AnswerCountAsync("CommitDropAsync"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheTotalRowShowsHowFarADropExtendsTheProject(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var version = await sample.VersionAsync();
        var shadow = sample.Page.Locator(".mussel-gantt-ghost.mussel-gantt-group .mussel-gantt-rest");
        var bar = sample.Page.Locator(".mussel-gantt-bars .mussel-gantt-group:not([data-id]) .mussel-gantt-rest");
        var before = await SamplePage.RectAsync(bar);

        await LiftAsync(sample, Source(sample, "性能調整"), await RightAsync(sample) - 60, Y(person), 1);
        await Expect(shadow).ToHaveCountAsync(1);
        var total = await SamplePage.RectAsync(shadow);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var after = await SamplePage.RectAsync(bar);
        Assert.True(after[2] > before[2]);
        Assert.Equal(after, total, (a, b) => Math.Abs(a - b) < 1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ALateAnswerShowsNothingForATaskThatIsNoLongerOverTheTimeline(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var x = await RightAsync(sample) - 60;
        var width = (float)await sample.NumberAsync("day-width");
        var shadows = sample.Page.Locator(".mussel-gantt-ghost");
        await sample.HoldAnswersAsync("DragDropAsync");

        await LiftAsync(sample, Source(sample, "性能調整"), x, Y(person), 1);
        await sample.WaitForHeldAsync(1);
        await sample.Mouse.MoveAsync(X(person), Y(person));
        await Expect(shadows).ToHaveCountAsync(0);
        await sample.ReleaseAnswerAsync();
        Assert.Equal((0, 0), (await shadows.CountAsync(), await sample.Page.Locator(".mussel-gantt-tag").CountAsync()));
        await sample.Mouse.MoveAsync(x, Y(person));
        await Expect(shadows).ToHaveCountAsync(2);
        Assert.Equal(1, await sample.AnswerCountAsync("DragDropAsync"));

        await sample.Mouse.MoveAsync(x - width, Y(person));
        await sample.WaitForHeldAsync(1);
        await sample.Keyboard.PressAsync("Escape");
        await sample.ReleaseAnswerAsync();
        Assert.Equal(0, await shadows.CountAsync());
        await sample.Mouse.UpAsync();
    }

    [Fact]
    public async Task ATaskBroughtBackToItsPlaceShowsTheAnswerItHad()
    {
        var sample = await OpenAsync(string.Empty, "server");
        await ShowTasksAsync(sample);
        var api = await SamplePage.RectAsync(sample.Row("api"));
        var x = await RightAsync(sample) - 60;
        var y = (float)(api[1] + api[3] - 4);
        var shadows = sample.Page.Locator(".mussel-gantt-ghost");
        var lines = sample.Page.Locator(".mussel-gantt-ghost-links path");
        await sample.PatchAnswersAsync("DragDropAsync", "x => ({ ...x, links: [{ from: 'api', to: 'data', fromRow: 1, toRow: 2, fromX: 0, toX: 100, exitRight: true, enterLeft: true }] })");
        await sample.HoldAnswersAsync();

        await LiftAsync(sample, Source(sample, "性能調整"), x, y, 1);
        await Expect(lines).ToHaveCountAsync(1);
        var count = await shadows.CountAsync();
        Assert.True(count > 1);
        await sample.Mouse.MoveAsync(X(api), y);
        await Expect(shadows).ToHaveCountAsync(0);
        await Expect(lines).ToHaveCountAsync(0);

        await sample.Mouse.MoveAsync(x, y);
        await Expect(shadows).ToHaveCountAsync(count);
        await Expect(lines).ToHaveCountAsync(1);
        Assert.Equal(1, await sample.AnswerCountAsync("DragDropAsync"));
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
    }

    [Fact]
    public async Task WithAltADropStaysOnADayOff()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var chart = (await SamplePage.RectAsync(sample.Body))[0];
        var width = await sample.NumberAsync("day-width");
        var origin = (int)await sample.NumberAsync("origin");
        var day = origin + (int)Math.Floor((await TimelineXAsync(sample) - chart) / width);
        var saturday = day + ((12 - (day % 7)) % 7);
        var rest = Shadow(sample).Locator(".mussel-gantt-rest");
        await sample.HoldAnswersAsync("DragDropAsync");

        await sample.Keyboard.DownAsync("Alt");
        await LiftAsync(sample, Source(sample, "性能調整"), (float)(chart + ((saturday - origin + 0.5) * width)), Y(person), 1);
        await sample.WaitForHeldAsync(1);
        var asked = await SamplePage.RectAsync(rest);
        await sample.ReleaseAnswerAsync();

        Assert.Equal(chart + ((saturday - origin) * width), asked[0], 1.0);
        Assert.Equal(asked, await SamplePage.RectAsync(rest), (a, b) => Math.Abs(a - b) < 1);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
    }

    [Fact]
    public async Task BeforeTheAnswerTheTagCountsTheDaysOfTheCalendarOfThePerson()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        await sample.PatchAnswersAsync("ExternalRows", "x => ({ ...x, calendars: x.calendars.map(() => 0), definitions: [{ off: [0, 3, 6] }] })");
        await sample.HoldAnswersAsync("DragDropAsync");

        await LiftAsync(sample, Source(sample, "性能調整"), await TimelineXAsync(sample), Y(person));
        await sample.WaitForHeldAsync(1);

        await Expect(sample.Page.Locator(".mussel-gantt-tag")).ToHaveTextAsync(new Regex(" 5日$"));
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
    }

    [Fact]
    public async Task ATaskTakenAwayFromTheTimelineIsNoLongerAskedAbout()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var x = await RightAsync(sample) - 60;
        var width = (float)await sample.NumberAsync("day-width");
        var errors = new List<string>();
        sample.Page.PageError += (_, e) => errors.Add(e);
        await sample.PatchAnswersAsync("DragDropAsync", "x => ({ ...x, heavy: true })");
        await sample.HoldAnswersAsync("DragDropAsync");

        await LiftAsync(sample, Source(sample, "性能調整"), x, Y(person), 1);
        await sample.WaitForHeldAsync(1);
        await sample.Mouse.MoveAsync(x - width, Y(person));
        await sample.Mouse.MoveAsync(X(person), Y(person));
        await sample.ReleaseAnswerAsync();
        await sample.Page.WaitForTimeoutAsync(300);
        Assert.Equal(1, await sample.AnswerCountAsync("DragDropAsync"));

        await sample.Page.EvaluateAsync(
            "([over, away, y]) => { for (const x of [over, away]) { document.elementFromPoint(x, y).dispatchEvent(new PointerEvent('pointermove', { pointerId: 1, pointerType: 'mouse', isPrimary: true, buttons: 1, clientX: x, clientY: y, bubbles: true })); } }",
            new[] { x - (2 * width), X(person), Y(person) });
        await sample.Page.WaitForTimeoutAsync(300);
        Assert.Equal(1, await sample.AnswerCountAsync("DragDropAsync"));
        Assert.Empty(errors);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
    }

    [Fact]
    public async Task TheTimelineScrollsForATaskOnlyAfterItHasBeenAwayFromTheEdges()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var x = await TimelineXAsync(sample);
        var edge = await page.EvaluateAsync<float>("() => { const s = document.querySelector('.mussel-gantt-scroller'); return s.getBoundingClientRect().left + s.clientWidth - 6; }");
        var above = (float)((await SamplePage.RectAsync(sample.Root))[1] - 10);
        var before = (await sample.ScrollAsync())[0];

        await LiftAsync(sample, Source(sample, "性能調整"), X(person), above);
        await page.Mouse.MoveAsync(edge, above, new() { Steps = 4 });
        await page.Mouse.MoveAsync(edge, Y(person), new() { Steps = 10 });
        await page.WaitForTimeoutAsync(500);
        Assert.Equal(before, (await sample.ScrollAsync())[0]);
        await Expect(Shadow(sample)).ToHaveCountAsync(1);

        await page.Mouse.MoveAsync(x, Y(person), new() { Steps = 4 });
        await page.Mouse.MoveAsync(edge, Y(person), new() { Steps = 4 });
        await page.WaitForFunctionAsync("(left) => document.querySelector('.mussel-gantt-scroller').scrollLeft > left", before);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await Expect(Source(sample, "性能調整")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ATaskTakenOverTheTableAndBackScrollsTheTimelineOnlyOnceItMovesTowardTheEdge()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var scroll = await sample.ScrollAsync();
        await sample.ScrollToAsync(scroll[0] + 300, scroll[1]);
        await sample.WaitForWindowAsync();
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var x = await TimelineXAsync(sample);
        var left = await page.EvaluateAsync<float>("() => document.querySelector('.mussel-gantt-splitter').getBoundingClientRect().right");

        await LiftAsync(sample, Source(sample, "性能調整"), x, Y(person));
        await page.Mouse.MoveAsync(left - 60, Y(person), new() { Steps = 4 });
        var before = (await sample.ScrollAsync())[0];
        Assert.True(before > 100);
        await page.Mouse.MoveAsync(left + 20, Y(person));
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(before, (await sample.ScrollAsync())[0]);
        await Expect(Shadow(sample)).ToHaveCountAsync(1);

        await page.Mouse.MoveAsync(left + 14, Y(person));
        await page.WaitForFunctionAsync("(left) => document.querySelector('.mussel-gantt-scroller').scrollLeft < left", before);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ATouchedTaskNearAnEdgeScrollsTheTimelineOnlyOnceTheFingerMovesTowardTheEdge()
    {
        var sample = await OpenAsync(string.Empty, "server", true);
        var page = sample.Page;
        var source = Source(sample, "性能調整");
        var box = await SamplePage.RectAsync(source);
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var right = await page.EvaluateAsync<double>("() => { const s = document.querySelector('.mussel-gantt-scroller'); return s.getBoundingClientRect().left + s.clientWidth; }");
        var above = (await SamplePage.RectAsync(sample.Root))[1] - 10;
        (double X, double Y) from = (X(box), Y(box));
        (double X, double Y) near = (right - 20, Y(person));
        var before = (await sample.ScrollAsync())[0];

        await sample.TouchAsync("touchStart", from);
        await Expect(source).ToHaveAttributeAsync("data-armed", string.Empty);
        await SlideAsync(sample, from, (from.X, above));
        await SlideAsync(sample, (from.X, above), (near.X, above));
        await SlideAsync(sample, (near.X, above), near);
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(before, (await sample.ScrollAsync())[0]);
        await Expect(Shadow(sample)).ToHaveCountAsync(1);

        await sample.TouchAsync("touchMove", (near.X + 6, near.Y));
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(before, (await sample.ScrollAsync())[0]);

        await sample.TouchAsync("touchMove", (near.X + 12, near.Y));
        await page.WaitForFunctionAsync("(left) => document.querySelector('.mussel-gantt-scroller').scrollLeft > left", before);
        await sample.TouchAsync("touchCancel");
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
    }

    private static async Task SlideAsync(SamplePage sample, (double X, double Y) from, (double X, double Y) to)
    {
        for (var i = 1; i <= 10; i++)
        {
            await sample.TouchAsync("touchMove", (from.X + ((to.X - from.X) * i / 10), from.Y + ((to.Y - from.Y) * i / 10))).ConfigureAwait(true);
            await sample.Page.WaitForTimeoutAsync(16).ConfigureAwait(true);
        }
    }

    private static ILocator Source(SamplePage sample, string name) =>
        sample.Page.Locator(".mussel-gantt-drag-source").Filter(new() { HasText = name });

    private static ILocator Ghost(SamplePage sample) => sample.Page.Locator(".mussel-gantt-drag-ghost");

    private static ILocator Shadow(SamplePage sample) => sample.Page.Locator(".mussel-gantt-ghost:has(.mussel-gantt-label)");

    private static ILocator Person(SamplePage sample, string resource) =>
        sample.Page.Locator($".mussel-gantt-table .mussel-gantt-row.mussel-gantt-resource[data-resource='{resource}']");

    private static Task<string[]> IdsAsync(SamplePage sample) => sample.Rows.EvaluateAllAsync<string[]>("rows => rows.map(r => r.dataset.id)");

    private static Task<float> TimelineXAsync(SamplePage sample) =>
        sample.Page.EvaluateAsync<float>("() => { const s = document.querySelector('.mussel-gantt-scroller'); const left = document.querySelector('.mussel-gantt-splitter').getBoundingClientRect().right; return (left + s.getBoundingClientRect().left + s.clientWidth) / 2; }");

    private static Task<string> CursorAsync(IPage page, float x, float y) =>
        page.EvaluateAsync<string>("([x, y]) => getComputedStyle(document.elementFromPoint(x, y)).cursor", new double[] { x, y });

    private static async Task ShowTasksAsync(SamplePage sample)
    {
        await sample.Page.Locator("[data-action=view-mode]").GetByText("タスク", new() { Exact = true }).ClickAsync().ConfigureAwait(true);
        await Expect(sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-resource")).ToHaveCountAsync(0).ConfigureAwait(true);
    }

    private static Task<float> RightAsync(SamplePage sample) =>
        sample.Page.EvaluateAsync<float>("() => { const s = document.querySelector('.mussel-gantt-scroller'); return s.getBoundingClientRect().left + s.clientWidth; }");

    private static async Task LiftAsync(SamplePage sample, ILocator source, float x, float y, int steps = 10)
    {
        var box = await SamplePage.RectAsync(source).ConfigureAwait(true);
        await sample.Mouse.MoveAsync(X(box), Y(box)).ConfigureAwait(true);
        await sample.Mouse.DownAsync().ConfigureAwait(true);
        await sample.Mouse.MoveAsync(x, y, new() { Steps = steps }).ConfigureAwait(true);
    }

    private static async Task RecordFlightsAsync(IPage page) =>
        await page.EvaluateAsync(
            """
            () => {
                const animate = Element.prototype.animate;
                window.flights = [];
                Element.prototype.animate = function (keyframes, options) {
                    const animation = animate.call(this, keyframes, options);
                    if (this.classList.contains('mussel-gantt-drag-ghost')) {
                        animation.pause();
                        window.flights.push({ keyframes, options, animation });
                    }
                    return animation;
                };
            }
            """).ConfigureAwait(true);

    private static async Task PenAsync(ICDPSession session, string type, double x, double y, int buttons) =>
        await session.SendAsync("Input.dispatchMouseEvent", new Dictionary<string, object> { ["type"] = type, ["x"] = x, ["y"] = y, ["button"] = "left", ["buttons"] = buttons, ["clickCount"] = 1, ["pointerType"] = "pen" }).ConfigureAwait(true);

    private static float X(double[] shape) => (float)(shape[0] + (shape[2] / 2));

    private static float Y(double[] shape) => (float)(shape[1] + (shape[3] / 2));

    private async Task<SamplePage> OpenAsync(string query, string mode, bool touch = false) =>
        opened = await app.OpenAsync($"drop{query}", ForcedMode ?? mode, touch).ConfigureAwait(true);
}
