namespace MusselGantt.E2ETests;

using System.Text.Json;
using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class DragE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private const string Ghosts = ".mussel-gantt-ghost";

    private const string Bars = ".mussel-gantt-bars .mussel-gantt-task";

    private const string GhostLines = ".mussel-gantt-ghost-links .mussel-gantt-link";

    private const string Lines = ".mussel-gantt-links .mussel-gantt-link";

    private const string FixedByConstraint = "このタスクの日付は、制約で決まっています";

    private const string FixedByMode = "タスクモードが「できるだけ早く」のため、開始日を変更できません";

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
    [InlineData("server", "fix", 3, "fix,launch,prepare,release,test,total", "accept>fix,fix>prepare,prepare>launch")]
    [InlineData("wasm", "fix", 3, "fix,launch,prepare,release,test,total", "accept>fix,fix>prepare,prepare>launch")]
    [InlineData("server", "pages", 5, "build,join,pages", "api>join,join>accept,pages>join,review>pages")]
    [InlineData("wasm", "pages", 5, "build,join,pages", "api>join,join>accept,pages>join,review>pages")]
    public async Task TheShadowsOfThePushedBarsAndTheirLinesAreWhereTheBarsAndTheLinesGo(string mode, string id, int days, string expected, string lines)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync(id);
        var version = await sample.VersionAsync();
        await WatchAsync(sample);

        await DragAsync(sample, id, days);
        await WaitForShadowsAsync(sample);

        var shadows = await PlacesAsync(sample, Ghosts);
        Assert.Equal(expected, String.Join(',', shadows.Keys.Order(StringComparer.Ordinal)));
        Assert.Equal(expected, String.Join(',', (await PlacesAsync(sample, ".mussel-gantt-bars .mussel-gantt-dragging")).Keys.Order(StringComparer.Ordinal)));
        var routes = await RoutesAsync(sample, GhostLines);
        Assert.Equal(lines, String.Join(',', routes.Keys.Order(StringComparer.Ordinal)));
        Assert.Equal(lines, String.Join(',', (await RoutesAsync(sample, ".mussel-gantt-links .mussel-gantt-dragging")).Keys.Order(StringComparer.Ordinal)));
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var bars = await PlacesAsync(sample, Bars);
        Assert.All(shadows, x => Assert.Equal(bars[x.Key], x.Value, Near));
        var drawn = await RoutesAsync(sample, Lines);
        Assert.All(routes, x => Assert.Equal(drawn[x.Key], x.Value));
        await Expect(sample.Page.Locator(GhostLines)).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(".mussel-gantt-dragging")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task OnTheResourcePageThePushedBarsShowTheirShadowsOnEveryPerson(string mode)
    {
        var sample = await OpenAsync("resources", mode);
        var version = await sample.VersionAsync();
        await WatchAsync(sample);

        await DragAsync(sample, "wire", 5);
        await WaitForShadowsAsync(sample);

        var shadows = await PlacesAsync(sample, Ghosts);
        Assert.True(shadows.Count > 1);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var bars = await PlacesAsync(sample, Bars);
        Assert.All(shadows, x => Assert.Equal((bars[x.Key][0], bars[x.Key][2]), (x.Value[0], x.Value[2]), static (a, b) => Near(a.Item1, b.Item1) && Near(a.Item2, b.Item2)));
    }

    [Theory]
    [InlineData("server", "screens", "move", 3, "data", "mussel-gantt-dragging-bad")]
    [InlineData("wasm", "screens", "move", 3, "data", "mussel-gantt-dragging-bad")]
    [InlineData("server", "join", "finish", -2, "accept", "mussel-gantt-dragging-good")]
    [InlineData("wasm", "join", "finish", -2, "accept", "mussel-gantt-dragging-good")]
    public async Task ABarThatStaysShowsWhetherItsDependencyIsBrokenAfterTheDrag(string mode, string id, string zone, int days, string stays, string mark)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync(id);
        var version = await sample.VersionAsync();
        var frame = sample.Bar(stays).Locator(".mussel-gantt-frame");
        var before = await StrokeAsync(frame);
        await WatchAsync(sample);

        await DragAsync(sample, id, days, zone);
        await Expect(sample.Bar(stays)).ToHaveClassAsync(new Regex(mark));
        var dragged = await StrokeAsync(frame);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
        await Expect(sample.Page.Locator($".{mark}")).ToHaveCountAsync(0);
        Assert.Equal(before, await StrokeAsync(frame));

        await DragAsync(sample, id, days, zone);
        await Expect(sample.Bar(stays)).ToHaveClassAsync(new Regex(mark));
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Page.Locator($".{mark}")).ToHaveCountAsync(0);
        Assert.NotEqual(before, dragged);
        Assert.Equal(dragged, await StrokeAsync(frame));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task EscapeTakesBackThePushedShadowsAndALateAnswerBringsNothing(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("fix");
        var version = await sample.VersionAsync();
        await sample.HoldAnswersAsync("DragTaskAsync");

        await DragAsync(sample, "fix", 3, steps: 1);
        await sample.WaitForHeldAsync(1);
        await sample.ReleaseAnswerAsync();
        await Expect(Shadow(sample, "prepare")).ToHaveCountAsync(1);
        await Expect(sample.Page.Locator(GhostLines)).ToHaveCountAsync(3);
        await MoveAsync(sample, "fix", 5);
        await sample.WaitForHeldAsync(1);
        await sample.Keyboard.PressAsync("Escape");
        await sample.ReleaseAnswerAsync();
        await sample.Mouse.UpAsync();

        await Expect(sample.Page.Locator(Ghosts)).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(".mussel-gantt-dragging")).ToHaveCountAsync(0);
        await sample.Page.WaitForTimeoutAsync(300);
        await Expect(sample.Page.Locator(Ghosts)).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(GhostLines)).ToHaveCountAsync(0);
        Assert.Equal(version, await sample.VersionAsync());
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task WhileAnAnswerIsPendingOnlyTheLastPlaceIsAskedAndTheAnswersAreShownAsTheyCome(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("fix");
        var start = await sample.DayAsync("fix", "start");
        await sample.HoldAnswersAsync("DragTaskAsync");

        await DragAsync(sample, "fix", 1, steps: 1);
        await sample.WaitForHeldAsync(1);
        foreach (var days in new[] { 2, 3, 7 })
        {
            await MoveAsync(sample, "fix", days);
        }

        await sample.Page.WaitForTimeoutAsync(100);
        await sample.WaitForHeldAsync(1);
        await Expect(sample.Page.Locator(Ghosts)).ToHaveCountAsync(1);
        await sample.ReleaseAnswerAsync();
        await Expect(Shadow(sample, "prepare")).ToHaveCountAsync(1);
        var first = await PlacesAsync(sample, Ghosts);
        Assert.Equal(first["fix"][0] + first["fix"][2], (await LineEndsAsync(sample, "fix", "prepare"))[0], Near);
        Assert.Equal(first["prepare"][0], (await LineEndsAsync(sample, "fix", "prepare"))[1], Near);
        await sample.WaitForHeldAsync(1);
        await sample.ReleaseAnswerAsync();
        await sample.Page.WaitForFunctionAsync("left => document.querySelector(\".mussel-gantt-ghost[data-id='prepare'] .mussel-gantt-rest\").getBoundingClientRect().x > left + 1", first["prepare"][0]);
        await sample.Page.WaitForTimeoutAsync(100);
        await sample.WaitForHeldAsync(0);

        Assert.Equal(2, await sample.AnswerCountAsync("DragTaskAsync"));
        Assert.Equal((await PlacesAsync(sample, Ghosts))["fix"], first["fix"], Near);
        var version = await sample.VersionAsync();
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);
        Assert.Equal(start + 7, await sample.DayAsync("fix", "start"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ALateAnswerDoesNotReplaceWhatIsKnownOfThePlaceUnderThePointer(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("fix");
        await sample.HoldAnswersAsync("DragTaskAsync");

        await DragAsync(sample, "fix", 3, steps: 1);
        await sample.WaitForHeldAsync(1);
        await sample.ReleaseAnswerAsync();
        await Expect(Shadow(sample, "prepare")).ToHaveCountAsync(1);
        var known = await PlacesAsync(sample, Ghosts);
        await MoveAsync(sample, "fix", 7);
        await sample.WaitForHeldAsync(1);
        await MoveAsync(sample, "fix", 3);
        await sample.ReleaseAnswerAsync();
        var shown = await PlacesAsync(sample, Ghosts);
        Assert.Equal(known.Count, shown.Count);
        Assert.All(known, x => Assert.Equal(x.Value, shown[x.Key], Near));

        await MoveAsync(sample, "fix", 9);
        await sample.WaitForHeldAsync(1);
        await MoveAsync(sample, "fix", 0);
        await sample.ReleaseAnswerAsync();
        Assert.Equal(1, await sample.Page.Locator(Ghosts).CountAsync());
        Assert.Equal(3, await sample.AnswerCountAsync("DragTaskAsync"));
        await sample.Mouse.UpAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ThePushedShadowsStayUntilTheMoveIsDrawn(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("fix");
        var version = await sample.VersionAsync();
        await sample.HoldAnswersAsync("CommitTaskAsync");

        await DragAsync(sample, "fix", 3);
        await Expect(sample.Page.Locator(Ghosts)).ToHaveCountAsync(6);
        await sample.Mouse.UpAsync();
        await sample.WaitForHeldAsync(1);

        await Expect(sample.Page.Locator(Ghosts)).ToHaveCountAsync(6);
        await Expect(sample.Page.Locator(".mussel-gantt-bars .mussel-gantt-dragging")).ToHaveCountAsync(6);
        await Expect(sample.Page.Locator(GhostLines)).ToHaveCountAsync(3);
        await Expect(sample.Page.Locator(".mussel-gantt-links .mussel-gantt-dragging")).ToHaveCountAsync(3);
        await sample.ReleaseAnswerAsync();
        await sample.WaitForSettledAsync(version);
        await Expect(sample.Page.Locator(".mussel-gantt-dragging")).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(GhostLines)).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ASelectedLineFadesWhileItsBarIsDraggedAndComesBack(string mode)
    {
        var sample = await OpenAsync("?refuse=true", mode);
        await sample.RevealAsync("api");
        var point = await sample.LinkPointAsync("pages", "join");
        await sample.Mouse.ClickAsync((float)point[0], (float)point[1]);
        var selected = sample.Page.Locator(".mussel-gantt-link-selected");
        var handles = sample.Page.Locator(".mussel-gantt-link-handle");
        await Expect(handles).ToHaveCountAsync(2);

        await DragAsync(sample, "pages", 5);
        await Expect(selected).ToHaveCSSAsync("opacity", "0.3");
        await Expect(handles).ToHaveCountAsync(0);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
        await Expect(selected).ToHaveCSSAsync("opacity", "1");
        await Expect(handles).ToHaveCountAsync(2);

        await DragAsync(sample, "pages", 5);
        await Expect(selected).ToHaveCSSAsync("opacity", "0.3");
        await sample.Mouse.UpAsync();
        await Expect(sample.Reason).ToHaveTextAsync("このサンプルでは変更できません");
        await Expect(sample.Page.Locator(GhostLines)).ToHaveCountAsync(0);
        await Expect(selected).ToHaveCSSAsync("opacity", "1");
        await Expect(handles).ToHaveCountAsync(2);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AHeavyPlanIsAskedOnlyWhenThePointerRests(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("fix");
        await WatchAsync(sample, true);
        await DragAsync(sample, "fix", 2, steps: 1);
        await WaitForShadowsAsync(sample);
        await sample.HoldAnswersAsync("DragTaskAsync");

        var asked = await sample.Page.EvaluateAsync<int>(
            """
            ([x, y, width]) => {
                const scroller = document.querySelector('.mussel-gantt-scroller');
                for (const days of [3, 4, 5]) {
                    scroller.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, pointerId: 1, pointerType: 'mouse', buttons: 1, clientX: x + (days * width), clientY: y }));
                }

                window.moved = performance.now();
                return window.asked.length;
            }
            """,
            await PressPointAsync(sample, "fix"));
        await Expect(Shadow(sample, "prepare")).ToHaveAttributeAsync("data-pending", string.Empty);
        await Expect(Shadow(sample, "fix")).Not.ToHaveAttributeAsync("data-pending", string.Empty);
        await Expect(sample.Page.Locator(".mussel-gantt-ghost-links[data-pending]")).ToHaveCSSAsync("opacity", "0.6");
        await sample.WaitForHeldAsync(1);
        await sample.ReleaseAnswerAsync();

        Assert.Equal(1, asked);
        await Expect(Shadow(sample, "prepare")).Not.ToHaveAttributeAsync("data-pending", string.Empty);
        await Expect(sample.Page.Locator(".mussel-gantt-ghost-links")).ToHaveCSSAsync("opacity", "1");
        Assert.Equal(await sample.DayAsync("fix", "start") + 7, await sample.Page.EvaluateAsync<int>("() => window.asked[1].value"));
        Assert.True(await sample.Page.EvaluateAsync<double>("() => window.asked[1].time - window.moved") > 190);
    }

    [Theory]
    [InlineData("server", "review", "move", FixedByConstraint)]
    [InlineData("wasm", "review", "move", FixedByConstraint)]
    [InlineData("server", "design", "move", FixedByConstraint)]
    [InlineData("wasm", "design", "move", FixedByConstraint)]
    [InlineData("server", "join", "start", FixedByMode)]
    [InlineData("wasm", "join", "start", FixedByMode)]
    public async Task ABarThatCanGoNowhereIsRefusedWhenItsDragBegins(string mode, string id, string zone, string reason)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync(id);
        var version = await sample.VersionAsync();

        await DragAsync(sample, id, 3, zone);

        await Expect(Tag(sample)).ToHaveTextAsync(reason);
        await Expect(Tag(sample)).ToHaveClassAsync(new Regex("mussel-gantt-tag-bad"));
        await Expect(sample.Scroller).ToHaveCSSAsync("cursor", "not-allowed");
        await Expect(sample.Page.Locator(Ghosts)).ToHaveCountAsync(0);
        await sample.Mouse.UpAsync();
        await Expect(sample.Reason).ToHaveTextAsync(reason);
        await Expect(sample.Scroller).Not.ToHaveCSSAsync("cursor", "not-allowed");
        Assert.Equal(version, await sample.VersionAsync());
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ABarThatStopsStaysThereWithItsDatesWhileThePointerGoesOn(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("prepare");
        var bound = await sample.DayAsync("prepare", "start");
        var version = await sample.VersionAsync();
        await DragAsync(sample, "prepare", 5);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);
        version = await sample.VersionAsync();
        var bar = await sample.ShapeAsync("prepare");
        var width = await sample.NumberAsync("day-width");
        var stop = bar[0] - ((await sample.DayAsync("prepare", "start") - bound) * width);
        await sample.HoldAnswersAsync("DragTaskAsync");

        await DragAsync(sample, "prepare", -8, steps: 1);
        await sample.WaitForHeldAsync(1);
        Assert.Equal(bar[0] - (8 * width), await ShadowLeftAsync(sample, "prepare"), Near);
        await sample.ReleaseAnswerAsync();
        Assert.Equal(stop, await ShadowLeftAsync(sample, "prepare"), Near);
        var dates = await Tag(sample).TextContentAsync();

        await MoveAsync(sample, "prepare", -9);
        await sample.WaitForHeldAsync(1);
        Assert.Equal(stop, await ShadowLeftAsync(sample, "prepare"), Near);
        Assert.Equal(dates, await Tag(sample).TextContentAsync());
        await MoveAsync(sample, "prepare", 1);
        Assert.Equal(bar[0] + width, await ShadowLeftAsync(sample, "prepare"), Near);
        Assert.NotEqual(dates, await Tag(sample).TextContentAsync());
        await MoveAsync(sample, "prepare", -8);
        Assert.Equal(stop, await ShadowLeftAsync(sample, "prepare"), Near);
        await sample.ReleaseAnswerAsync();
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        Assert.Equal(bound, await sample.DayAsync("prepare", "start"));
        Assert.StartsWith($"{await sample.Cell("prepare", "Start").TextContentAsync()} – {await sample.Cell("prepare", "Finish").TextContentAsync()}", dates, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ARefusedPlaceIsFramedWithItsReasonAndTheReleaseCommitsNothing(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await SelectBarsAsync(sample, "pages", "api", "join");
        var version = await sample.VersionAsync();
        var bar = await sample.ShapeAsync("pages");
        var width = await sample.NumberAsync("day-width");
        var frames = sample.Page.Locator($"{Ghosts} .mussel-gantt-frame");
        await sample.HoldAnswersAsync();
        await WatchAsync(sample);

        await DragAsync(sample, "pages", 3);
        await WaitForShadowsAsync(sample);
        await Expect(sample.Page.Locator(".mussel-gantt-tag-count")).ToHaveTextAsync("3");
        var free = await StrokeAsync(frames.First);
        await MoveAsync(sample, "pages", -2);
        await Expect(Tag(sample)).ToHaveTextAsync(FixedByMode);

        await Expect(Tag(sample)).ToHaveClassAsync(new Regex("mussel-gantt-tag-bad"));
        await Expect(sample.Scroller).ToHaveCSSAsync("cursor", "not-allowed");
        await Expect(frames).ToHaveCountAsync(3);
        await Expect(sample.Page.Locator(GhostLines)).ToHaveCountAsync(0);
        var color = await Tag(sample).EvaluateAsync<string>("e => getComputedStyle(e).color");
        for (var i = 0; i < 3; i++)
        {
            await Expect(frames.Nth(i)).ToHaveCSSAsync("stroke", color);
        }

        Assert.DoesNotContain(color, free, StringComparison.Ordinal);
        var asked = await sample.Page.EvaluateAsync<int>("() => window.asked.at(-1).value");
        Assert.Equal(bar[0] + ((asked - await sample.DayAsync("pages", "start")) * width), await ShadowLeftAsync(sample, "pages"), Near);
        await sample.Mouse.UpAsync();
        await Expect(sample.Reason).ToHaveTextAsync(FixedByMode);
        await Expect(sample.Page.Locator(".mussel-gantt-dragging")).ToHaveCountAsync(0);
        await Expect(frames).ToHaveCountAsync(0);
        await Expect(sample.Scroller).Not.ToHaveCSSAsync("cursor", "not-allowed");
        Assert.Equal((version, 0), (await sample.VersionAsync(), await sample.AnswerCountAsync("CommitTaskAsync")));

        await DragAsync(sample, "pages", -2);
        await Expect(Tag(sample)).ToHaveTextAsync(FixedByMode);
        await MoveAsync(sample, "pages", 3);
        await Expect(sample.Page.Locator(".mussel-gantt-tag-count")).ToHaveTextAsync("3");
        Assert.Equal(free, await StrokeAsync(frames.First));
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);
        Assert.Equal(1, await sample.AnswerCountAsync("CommitTaskAsync"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ARefusedPlaceThatIsNotAnsweredYetIsRefusedByTheRelease(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await SelectBarsAsync(sample, "pages", "api", "join");
        var version = await sample.VersionAsync();
        await sample.HoldAnswersAsync("DragTaskAsync");

        await DragAsync(sample, "pages", -2, steps: 1);
        await sample.WaitForHeldAsync(1);
        await Expect(sample.Scroller).Not.ToHaveCSSAsync("cursor", "not-allowed");
        await sample.Mouse.UpAsync();
        await Expect(sample.Reason).ToHaveTextAsync(FixedByMode);
        await sample.ReleaseAnswerAsync();

        await Expect(sample.Page.Locator(Ghosts)).ToHaveCountAsync(0);
        await Expect(Tag(sample)).ToHaveCountAsync(0);
        await Expect(sample.Scroller).Not.ToHaveCSSAsync("cursor", "not-allowed");
        Assert.Equal((version, 1), (await sample.VersionAsync(), await sample.AnswerCountAsync("CommitTaskAsync")));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ATaskDrawnToARefusedPlaceIsFramedWithItsReasonAndTheReleaseCommitsNothing(string mode)
    {
        var sample = await OpenAsync("binding", mode);
        await sample.Page.Locator("input[data-action=due]").CheckAsync();
        var (x, y, width) = await EmptyRowAsync(sample);
        var version = await sample.VersionAsync();
        var rows = await sample.Rows.CountAsync();
        var frame = sample.Page.Locator($"{Ghosts} .mussel-gantt-frame");
        await sample.HoldAnswersAsync();
        await WatchAsync(sample);

        await sample.Mouse.MoveAsync(x, y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x + (2 * width), y, new() { Steps = 4 });
        await WaitForFrameAsync(sample);
        await WaitForShadowsAsync(sample);
        await Expect(Tag(sample)).Not.ToHaveClassAsync(new Regex("mussel-gantt-tag-bad"));
        var free = await StrokeAsync(frame);
        var dates = await Tag(sample).TextContentAsync();
        await sample.Mouse.MoveAsync(x + (7 * width), y, new() { Steps = 4 });
        await Expect(Tag(sample)).ToHaveTextAsync("納期を過ぎます");
        await Expect(Tag(sample)).ToHaveClassAsync(new Regex("mussel-gantt-tag-bad"));
        await Expect(sample.Scroller).ToHaveCSSAsync("cursor", "not-allowed");
        await Expect(frame).ToHaveCSSAsync("stroke", await Tag(sample).EvaluateAsync<string>("e => getComputedStyle(e).color"));
        await sample.Mouse.UpAsync();
        await Expect(sample.Reason).ToHaveTextAsync("納期を過ぎます");
        await Expect(sample.Page.Locator(Ghosts)).ToHaveCountAsync(0);
        await Expect(sample.Scroller).Not.ToHaveCSSAsync("cursor", "not-allowed");
        Assert.Equal((version, 0), (await sample.VersionAsync(), await sample.AnswerCountAsync("CommitAddTaskAsync")));

        await sample.Mouse.MoveAsync(x, y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x + (7 * width), y, new() { Steps = 4 });
        await Expect(Tag(sample)).ToHaveTextAsync("納期を過ぎます");
        await sample.Mouse.MoveAsync(x + (2 * width), y, new() { Steps = 4 });
        await Expect(Tag(sample)).ToHaveTextAsync(dates!);
        Assert.Equal(free, await StrokeAsync(frame));
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);
        await Expect(sample.Rows).ToHaveCountAsync(rows + 1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ATaskDrawnOnTheEmptyRowStaysWhereTheAppPutsIt(string mode)
    {
        var sample = await OpenAsync("binding", mode);
        await sample.Page.Locator("input[data-action=monday]").CheckAsync();
        var (x, y, width) = await EmptyRowAsync(sample);
        var version = await sample.VersionAsync();
        var shadow = sample.Page.Locator($"{Ghosts} .mussel-gantt-rest");
        await sample.HoldAnswersAsync("DragAddTaskAsync");

        await sample.Mouse.MoveAsync(x + (2 * width), y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x + (3 * width), y);
        await sample.WaitForHeldAsync(1);
        await Expect(Tag(sample)).ToHaveTextAsync(new Regex(" 2日$"));
        var asked = await SamplePage.RectAsync(shadow);
        await sample.ReleaseAnswerAsync();
        var given = await SamplePage.RectAsync(shadow);
        var dates = await Tag(sample).TextContentAsync();
        Assert.Equal([asked[0] + (5 * width), 2 * width], [given[0], given[2]], Near);

        await sample.Mouse.MoveAsync(x + (4 * width), y);
        await sample.WaitForHeldAsync(1);
        Assert.Equal(given, await SamplePage.RectAsync(shadow), Near);
        Assert.Equal(dates, await Tag(sample).TextContentAsync());
        await sample.ReleaseAnswerAsync();
        given = await SamplePage.RectAsync(shadow);
        dates = await Tag(sample).TextContentAsync();
        Assert.Equal([asked[0] + (5 * width), 3 * width], [given[0], given[2]], Near);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var row = await sample.Rows.Last.GetAttributeAsync("data-id");
        Assert.Equal(given, await sample.ShapeAsync(row!), Near);
        Assert.StartsWith($"{await sample.Cell(row!, "Start").TextContentAsync()} – {await sample.Cell(row!, "Finish").TextContentAsync()}", dates, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(2, -9, 2, 4, 0, 2)]
    [InlineData(-2, -1, 9, -4, -1, 1)]
    [InlineData(4, 3, 9, 1, 0, 2)]
    public async Task ATaskBeingDrawnKeepsTheEndThatTheAppLimitsUntilTheNextAnswer(int to, int first, int last, int next, int left, int right)
    {
        var sample = await OpenAsync("binding", "server");
        var (x, y, width) = await EmptyRowAsync(sample);
        var chart = (await SamplePage.RectAsync(sample.Body))[0];
        var day = Math.Floor((x - chart) / width);
        await sample.PatchAnswersAsync("DragAddTaskAsync", $"(x, args) => ({{ ...x, task: {{ ...x.task, left: Math.max(x.task.left, {day + first} * x.dayWidth), right: args[2] && Math.min(x.task.right, {day + last} * x.dayWidth) }} }})");
        await sample.HoldAnswersAsync("DragAddTaskAsync");

        await sample.Keyboard.DownAsync("Alt");
        await sample.Mouse.MoveAsync(x, y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x + (to * width), y);
        await sample.WaitForHeldAsync(1);
        await sample.ReleaseAnswerAsync();
        await sample.Mouse.MoveAsync(x + (next * width), y);
        await sample.WaitForHeldAsync(1);

        var shadow = await SamplePage.RectAsync(sample.Page.Locator($"{Ghosts}:not([data-id]) .mussel-gantt-rest"));
        Assert.Equal([chart + ((day + left) * width), (right - left) * width], [shadow[0], shadow[2]], Near);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
    }

    [Fact]
    public async Task ATaskBeingDrawnStaysOnTheEmptyRowWhenARowIsAdded()
    {
        var sample = await OpenAsync("binding", "server");
        var (x, y, width) = await EmptyRowAsync(sample);
        var rows = await sample.Rows.CountAsync();
        var shadows = sample.Page.Locator($"{Ghosts}:not([data-id])");
        await HoldCommitsAsync(sample, 1);
        await sample.DragAsync(x, y, x + width, y);

        await sample.Mouse.MoveAsync(x + (3 * width), y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x + (4 * width), y);
        await Expect(shadows).ToHaveCountAsync(2);
        await sample.Page.EvaluateAsync("() => window.sends[0]()");
        await Expect(sample.Rows).ToHaveCountAsync(rows + 1);
        await Expect(shadows).ToHaveCountAsync(1);

        var empty = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-row.mussel-gantt-new"));
        var shadow = await SamplePage.RectAsync(shadows.Locator(".mussel-gantt-rest"));
        Assert.Equal(empty[1] + (empty[3] / 2), shadow[1] + (shadow[3] / 2), Near);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ATaskBeingDrawnIsAskedAgainWhenTheScheduleChanges(string mode)
    {
        var sample = await OpenAsync("binding", mode);
        var (x, y, width) = await EmptyRowAsync(sample);
        var version = await sample.VersionAsync();
        await sample.HoldAnswersAsync();

        await sample.Mouse.MoveAsync(x, y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x + (2 * width), y);
        await sample.WaitForAnswerAsync("DragAddTaskAsync");
        await sample.Page.Locator("[data-action=change]").EvaluateAsync("e => e.click()");
        await sample.Page.WaitForFunctionAsync("version => Number(document.querySelector('.mussel-gantt').dataset.version) > version", version);
        await sample.Page.WaitForFunctionAsync("() => window.answers.filter(x => x.name === 'DragAddTaskAsync').length === 2");

        await Expect(sample.Page.Locator($"{Ghosts}:not([data-id])")).ToHaveCountAsync(1);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
        await Expect(sample.Page.Locator(Ghosts)).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheProgressShowsTheValueOfItsAnswerAndTheReasonOfARefusal(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("pages");
        var version = await sample.VersionAsync();
        var bar = await sample.ShapeAsync("pages");
        var handle = await SamplePage.RectAsync(sample.Bar("pages").Locator(".mussel-gantt-done"));
        var y = (float)(bar[1] + bar[3] - 2);
        var frame = Shadow(sample, "pages").Locator(".mussel-gantt-frame");
        var progress = await sample.DayAsync("pages", "progress");
        await sample.PatchAnswersAsync("DragTaskAsync", "(x, args) => args[2] > 60 ? { ...x, task: null, dates: null, reason: 'No more' } : { ...x, task: { ...x.task, progress: 50, done: (x.task.left + x.task.right) / 2 } }");
        await sample.HoldAnswersAsync("DragTaskAsync");

        await sample.Mouse.MoveAsync((float)(handle[0] + handle[2]), y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync((float)(bar[0] + (bar[2] * 0.2)), y);
        await sample.WaitForHeldAsync(1);
        await Expect(Tag(sample)).Not.ToHaveTextAsync("50%");
        await sample.ReleaseAnswerAsync();
        await Expect(Tag(sample)).ToHaveTextAsync("50%");
        Assert.Equal(bar[2] / 2, (await SamplePage.RectAsync(Shadow(sample, "pages").Locator(".mussel-gantt-done")))[2], Near);
        Assert.Equal(bar[0] + (bar[2] / 2), (await SamplePage.RectAsync(Tag(sample)))[0], Near);
        await sample.Mouse.MoveAsync((float)(bar[0] + (bar[2] * 0.1)), y);
        await sample.WaitForHeldAsync(1);
        await Expect(Tag(sample)).ToHaveTextAsync("50%");
        await sample.ReleaseAnswerAsync();
        await Expect(Tag(sample)).ToHaveTextAsync("50%");
        var free = await StrokeAsync(frame);
        await sample.Mouse.MoveAsync((float)(handle[0] + handle[2]), y);
        await Expect(Tag(sample)).ToHaveTextAsync($"{progress}%");
        await sample.WaitForHeldAsync(0);

        await sample.Mouse.MoveAsync((float)(bar[0] + (bar[2] * 0.9)), y);
        await sample.WaitForHeldAsync(1);
        await sample.ReleaseAnswerAsync();
        await Expect(Tag(sample)).ToHaveTextAsync("No more");
        await Expect(Tag(sample)).ToHaveClassAsync(new Regex("mussel-gantt-tag-bad"));
        await Expect(sample.Scroller).ToHaveCSSAsync("cursor", "not-allowed");
        Assert.NotEqual(free, await StrokeAsync(frame));
        await sample.Mouse.UpAsync();
        await Expect(sample.Reason).ToHaveTextAsync("No more");
        await Expect(sample.Page.Locator(Ghosts)).ToHaveCountAsync(0);
        Assert.Equal((version, 0), (await sample.VersionAsync(), await sample.AnswerCountAsync("CommitTaskAsync")));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AStartPulledToTheLastDayAndBackFollowsThePointerBeforeItsAnswer(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("needs");
        var bar = await sample.ShapeAsync("needs");
        var width = await sample.NumberAsync("day-width");
        var days = await sample.DayAsync("needs", "finish") - await sample.DayAsync("needs", "start");
        await sample.HoldAnswersAsync("DragTaskAsync");

        await DragAsync(sample, "needs", days, "start", 1);
        await sample.WaitForHeldAsync(1);
        await Expect(Shadow(sample, "needs")).ToHaveClassAsync(new Regex("mussel-gantt-dot"));
        await sample.ReleaseAnswerAsync();
        await Expect(Shadow(sample, "needs")).ToHaveClassAsync(new Regex("mussel-gantt-dot"));
        await sample.Mouse.MoveAsync((float)(bar[0] + 2 + ((days - 1) * width)), (float)(bar[1] + (bar[3] / 2)));
        await sample.WaitForHeldAsync(1);

        await Expect(Shadow(sample, "needs")).Not.ToHaveClassAsync(new Regex("mussel-gantt-dot"));
        Assert.Equal([bar[0] + ((days - 1) * width), 2 * width], await Shadow(sample, "needs").Locator(".mussel-gantt-rest").EvaluateAsync<double[]>("e => { const b = e.getBoundingClientRect(); return [b.x, b.width]; }"), Near);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheTagAndTheReasonStayInTheVisibleTimeline(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("pages");
        var scroll = await sample.ScrollAsync();
        await sample.ScrollToAsync(scroll[0] + 240, scroll[1]);
        await sample.WaitForWindowAsync();
        var left = (await SamplePage.RectAsync(sample.Scroller))[0] + await sample.Table.EvaluateAsync<double>("e => e.offsetWidth");
        Assert.True((await sample.ShapeAsync("pages"))[0] < left);

        await DragAsync(sample, "pages", 3, "finish");
        await Expect(Tag(sample)).ToBeVisibleAsync();
        Assert.Equal(left, (await SamplePage.RectAsync(Tag(sample)))[0], Near);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();

        var shape = await sample.NearAnEdgeAsync("join", true);
        var (x, y) = ((float)(shape[0] + (shape[2] / 2)), (float)(shape[1] + (shape[3] / 2)));
        await sample.Mouse.MoveAsync(x, y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x - 8, y);
        await Expect(Tag(sample)).ToHaveTextAsync(FixedByMode);
        var right = await sample.Page.EvaluateAsync<double>("() => window.innerWidth");
        var tag = await SamplePage.RectAsync(Tag(sample));
        await sample.Mouse.UpAsync();
        await Expect(sample.Reason).ToHaveTextAsync(FixedByMode);
        var reason = await SamplePage.RectAsync(sample.Reason);

        Assert.Equal([right, right], [tag[0] + tag[2], reason[0] + reason[2]], Near);
        Assert.InRange(reason[3], 1, 60);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheRowsThatAreScrolledIntoViewGetTheirShadows(string mode)
    {
        var sample = await OpenAsync("large?tasks=300", mode);
        var version = await sample.VersionAsync();
        await WatchAsync(sample);
        await DragAsync(sample, "p0g0t7", 5);
        await WaitForShadowsAsync(sample);
        var first = await PlacesAsync(sample, Ghosts);

        await sample.Mouse.WheelAsync(0, 1500);
        await sample.WaitForWindowAsync();
        await WaitForShadowsAsync(sample);
        await sample.Page.WaitForFunctionAsync(
            """
            known => {
                const ids = new Set([...document.querySelectorAll('.mussel-gantt-ghost')].map(x => x.dataset.id));
                const bars = [...document.querySelectorAll('.mussel-gantt-bars .mussel-gantt-task[data-id]')].filter(x => ids.has(x.dataset.id));
                return bars.some(x => !known.includes(x.dataset.id)) && bars.every(x => x.classList.contains('mussel-gantt-dragging'));
            }
            """,
            first.Keys.ToArray());
        var second = await PlacesAsync(sample, Ghosts);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var bars = await PlacesAsync(sample, Bars);
        var shown = second.Where(x => !first.ContainsKey(x.Key)).ToArray();
        Assert.NotEmpty(shown);
        Assert.All(shown.Where(x => bars.ContainsKey(x.Key)), x => Assert.Equal(bars[x.Key], x.Value, Near));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ADraggedBarStaysUnderThePointerWhenTheScheduleBeginsEarlier(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await WatchAsync(sample);
        await MoveTheFirstTaskAndHoldItsCommitAsync(sample);
        await sample.RevealAsync("pages");
        await DragAsync(sample, "pages", 3);
        await WaitForShadowsAsync(sample);
        var left = await ShadowLeftAsync(sample, "pages");
        var tag = await Tag(sample).InnerTextAsync();
        var asked = await sample.Page.EvaluateAsync<int>("() => window.asked.at(-1).value");

        await SendTheHeldCommitAsync(sample);
        Assert.Equal(left, await ShadowLeftAsync(sample, "pages"), Near);
        Assert.Equal(tag, await Tag(sample).InnerTextAsync());
        var version = await sample.VersionAsync();
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        Assert.Equal(asked, await sample.DayAsync("pages", "start"));
    }

    [Fact]
    public async Task AReleasedBarStaysWhereItWasDroppedWhenTheScheduleBeginsEarlierBeforeItsAnswer()
    {
        var sample = await OpenAsync(string.Empty, "server");
        await WatchAsync(sample);
        await MoveTheFirstTaskAndHoldItsCommitAsync(sample, 3);
        var first = await sample.ShapeAsync("needs");
        var empty = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-row.mussel-gantt-new"));
        await sample.DragAsync(first[0] - 140, empty[1] + (empty[3] / 2), first[0] - 110, empty[1] + (empty[3] / 2));
        await sample.RevealAsync("pages");
        await DragAsync(sample, "pages", 3);
        await WaitForShadowsAsync(sample);
        await sample.Mouse.UpAsync();
        var before = await ReleasedShadowsAsync(sample);

        await SendTheHeldCommitAsync(sample);
        Assert.Equal(before, await ReleasedShadowsAsync(sample), Near);
        await SendTheHeldCommitAsync(sample, 1);
        Assert.Equal(before, await ReleasedShadowsAsync(sample), Near);
    }

    [Fact]
    public async Task AReleasedRowKeepsItsLineWhenTheScheduleBeginsEarlierBeforeItsAnswer()
    {
        var sample = await OpenAsync(string.Empty, "server");
        await MoveTheFirstTaskAndHoldItsCommitAsync(sample, 2);
        await sample.Cell("api", "Number").ClickAsync();
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        var from = await SamplePage.RectAsync(sample.Cell("api", "Number"));
        var to = await SamplePage.RectAsync(sample.Row("data"));
        var x = (float)(from[0] + (from[2] / 2));
        await sample.Mouse.MoveAsync(x, (float)(from[1] + (from[3] / 2)));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x, (float)(to[1] + to[3] - 4), new() { Steps = 10 });
        await sample.Mouse.UpAsync();
        var line = sample.Page.Locator(".mussel-gantt-reorder-line");
        var before = await SamplePage.RectAsync(line);

        await SendTheHeldCommitAsync(sample);

        Assert.Equal(before, await SamplePage.RectAsync(line), Near);
    }

    [Theory]
    [InlineData("connect")]
    [InlineData("link")]
    [InlineData("reconnect")]
    public async Task ALineBeingDrawnKeepsItsEndsWhenTheScheduleBeginsEarlier(string kind)
    {
        var sample = await OpenAsync(string.Empty, "server");
        var body = await SamplePage.RectAsync(sample.Body);
        var table = await SamplePage.RectAsync(sample.Table);
        await MoveTheFirstTaskAndHoldItsCommitAsync(sample);
        await sample.RevealAsync("pages");
        var shape = await sample.ShapeAsync("pages");
        var line = await sample.LinkPointAsync("pages", "join");
        var y = (float)(shape[1] + (shape[3] / 2));

        if (kind == "link")
        {
            await sample.Mouse.ClickAsync((float)(shape[0] - 10), y);
            await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-linking"));
        }
        else if (kind == "connect")
        {
            await sample.Mouse.MoveAsync((float)(shape[0] - 10), y);
            await sample.Mouse.DownAsync();
        }
        else
        {
            await sample.Mouse.ClickAsync((float)line[0], (float)line[1]);
            await Expect(sample.Page.Locator(".mussel-gantt-link-handle")).ToHaveCountAsync(2);
            await sample.Mouse.MoveAsync((float)line[4], (float)line[5]);
            await sample.Mouse.DownAsync();
        }

        await sample.Mouse.MoveAsync((float)(table[0] + table[2] + 400), (float)(body[1] + 520), new() { Steps = 10 });
        await WaitForFrameAsync(sample);
        var temporary = sample.Page.Locator(".mussel-gantt-link-temp");
        var before = await SamplePage.RectAsync(temporary);
        await SendTheHeldCommitAsync(sample);

        Assert.Equal(before, await SamplePage.RectAsync(temporary), Near);
    }

    [Fact]
    public async Task APannedTimelineStaysUnderThePointerWhenTheScheduleBeginsEarlier()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var body = await SamplePage.RectAsync(sample.Body);
        var table = await SamplePage.RectAsync(sample.Table);
        var (x, y) = ((float)(table[0] + table[2] + 400), (float)(body[1] + 520));
        await MoveTheFirstTaskAndHoldItsCommitAsync(sample);

        await sample.Mouse.MoveAsync(x, y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x - 100, y, new() { Steps = 5 });
        await WaitForFrameAsync(sample);
        var before = await LeftDayAsync(sample);
        await SendTheHeldCommitAsync(sample);
        await sample.Mouse.MoveAsync(x - 101, y);
        await WaitForFrameAsync(sample);

        Assert.InRange(await LeftDayAsync(sample) - before, 0, 0.1);
    }

    private static async Task WatchAsync(SamplePage sample, bool heavy = false) =>
        await sample.Page.EvaluateAsync(
            """
            heavy => {
                const proto = DotNet.DotNetObject.prototype;
                const invoke = proto.invokeMethodAsync;
                window.asked = [];
                window.answered = 0;
                proto.invokeMethodAsync = function (name, ...args) {
                    const sent = invoke.call(this, name, ...args);
                    if (!name.startsWith('Drag')) {
                        return sent;
                    }

                    window.asked.push({ value: args[2], time: performance.now() });
                    return sent.then(answer => {
                        window.answered++;
                        return { ...answer, heavy };
                    });
                };
            }
            """,
            heavy).ConfigureAwait(true);

    private static async Task WaitForShadowsAsync(SamplePage sample) =>
        await sample.Page.WaitForFunctionAsync("() => (window.asked.length > 0) && (window.answered === window.asked.length)", null, new() { Timeout = 10_000 }).ConfigureAwait(true);

    private static async Task DragAsync(SamplePage sample, string id, int days, string zone = "move", int steps = 10)
    {
        var shape = await sample.ShapeAsync(id).ConfigureAwait(true);
        var x = zone switch
        {
            "start" => shape[0] + 2,
            "finish" => shape[0] + shape[2] - 2,
            _ => shape[0] + (shape[2] / 2)
        };
        var y = (float)(shape[1] + (shape[3] / 2));
        var width = await sample.NumberAsync("day-width").ConfigureAwait(true);
        await sample.Mouse.MoveAsync((float)x, y).ConfigureAwait(true);
        await sample.Mouse.DownAsync().ConfigureAwait(true);
        await sample.Mouse.MoveAsync((float)(x + (days * width)), y, new() { Steps = steps }).ConfigureAwait(true);
        await WaitForFrameAsync(sample).ConfigureAwait(true);
    }

    private static async Task WaitForFrameAsync(SamplePage sample) =>
        await sample.Page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))").ConfigureAwait(true);

    private static async Task<(float X, float Y, float Width)> EmptyRowAsync(SamplePage sample)
    {
        var width = await sample.NumberAsync("day-width").ConfigureAwait(true);
        var scroll = await sample.ScrollAsync().ConfigureAwait(true);
        await sample.ScrollToAsync(scroll[0] + (10 * width), scroll[1]).ConfigureAwait(true);
        await sample.WaitForWindowAsync().ConfigureAwait(true);
        var bar = await sample.ShapeAsync("7").ConfigureAwait(true);
        var empty = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-row.mussel-gantt-new")).ConfigureAwait(true);
        return ((float)(bar[0] + (width / 2)), (float)(empty[1] + (empty[3] / 2)), (float)width);
    }

    private static async Task<double[]> PressPointAsync(SamplePage sample, string id)
    {
        var shape = await sample.ShapeAsync(id).ConfigureAwait(true);
        return [shape[0] + (shape[2] / 2), shape[1] + (shape[3] / 2), await sample.NumberAsync("day-width").ConfigureAwait(true)];
    }

    private static async Task MoveAsync(SamplePage sample, string id, int days)
    {
        var point = await PressPointAsync(sample, id).ConfigureAwait(true);
        await sample.Mouse.MoveAsync((float)(point[0] + (days * point[2])), (float)point[1]).ConfigureAwait(true);
        await WaitForFrameAsync(sample).ConfigureAwait(true);
    }

    private static async Task MoveTheFirstTaskAndHoldItsCommitAsync(SamplePage sample, int held = 1)
    {
        await HoldCommitsAsync(sample, held).ConfigureAwait(true);
        await sample.RevealAsync("needs").ConfigureAwait(true);
        await DragAsync(sample, "needs", -3).ConfigureAwait(true);
        await sample.Mouse.UpAsync().ConfigureAwait(true);
    }

    private static async Task HoldCommitsAsync(SamplePage sample, int held) =>
        await sample.Page.EvaluateAsync(
            """
            held => {
                const proto = DotNet.DotNetObject.prototype;
                const invoke = proto.invokeMethodAsync;
                window.sends = [];
                proto.invokeMethodAsync = function (name, ...args) {
                    if (!name.startsWith('Commit') || (window.sends.length === held)) {
                        return invoke.call(this, name, ...args);
                    }

                    return new Promise(resolve => { window.sends.push(resolve); }).then(() => invoke.call(this, name, ...args));
                };
            }
            """,
            held).ConfigureAwait(true);

    private static async Task SendTheHeldCommitAsync(SamplePage sample, int index = 0)
    {
        await sample.Page.WaitForFunctionAsync("index => window.sends.length > index", index).ConfigureAwait(true);
        var origin = await sample.NumberAsync("origin").ConfigureAwait(true);
        await sample.Page.EvaluateAsync("index => window.sends[index]()", index).ConfigureAwait(true);
        await sample.Page.WaitForFunctionAsync("origin => Number(document.querySelector('.mussel-gantt').dataset.origin) === origin - 3", origin, new() { Timeout = 10_000 }).ConfigureAwait(true);
        await WaitForFrameAsync(sample).ConfigureAwait(true);
    }

    private static Task<double[]> ReleasedShadowsAsync(SamplePage sample) =>
        sample.Page.EvaluateAsync<double[]>("() => [document.querySelector(\".mussel-gantt-ghost[data-id='pages'] .mussel-gantt-rest\"), document.querySelector('.mussel-gantt-layer-lines').lastElementChild].flatMap(x => { const box = x.getBoundingClientRect(); return [box.left, box.top, box.width, box.height]; })");

    private static Task<double> LeftDayAsync(SamplePage sample) =>
        sample.Page.EvaluateAsync<double>("() => { const d = document.querySelector('.mussel-gantt').dataset; return Number(d.origin) + (document.querySelector('.mussel-gantt-scroller').scrollLeft / Number(d.dayWidth)); }");

    private static async Task SelectBarsAsync(SamplePage sample, params string[] ids)
    {
        await sample.RevealAsync(ids[0]).ConfigureAwait(true);
        foreach (var id in ids)
        {
            var shape = await sample.ShapeAsync(id).ConfigureAwait(true);
            var modifiers = id == ids[0] ? Array.Empty<KeyboardModifier>() : [KeyboardModifier.Control];
            await sample.Bar(id).Locator(".mussel-gantt-rest").First.ClickAsync(new() { Position = new() { X = (float)(shape[2] / 2), Y = (float)(shape[3] / 2) }, Modifiers = modifiers, Force = true }).ConfigureAwait(true);
        }

        await Expect(sample.Page.Locator(".mussel-gantt-bars .mussel-gantt-selected")).ToHaveCountAsync(ids.Length).ConfigureAwait(true);
    }

    private static ILocator Tag(SamplePage sample) => sample.Page.Locator(".mussel-gantt-tag");

    private static Task<double> ShadowLeftAsync(SamplePage sample, string id) =>
        Shadow(sample, id).Locator(".mussel-gantt-rest").EvaluateAsync<double>("e => e.getBoundingClientRect().x");

    private static ILocator Shadow(SamplePage sample, string id) => sample.Page.Locator($"{Ghosts}[data-id='{id}']");

    private static Task<string> StrokeAsync(ILocator frame) =>
        frame.EvaluateAsync<string>("e => { const s = getComputedStyle(e); return [s.stroke, s.strokeWidth, s.strokeDasharray].join(' '); }");

    private static async Task<Dictionary<string, double[]>> PlacesAsync(SamplePage sample, string selector) =>
        JsonSerializer.Deserialize<Dictionary<string, double[]>>(await sample.Page.EvaluateAsync<string>(
            """
            selector => JSON.stringify(Object.fromEntries([...document.querySelectorAll(selector)].map(x => {
                const shape = x.querySelector('.mussel-gantt-rest, .mussel-gantt-diamond').getBoundingClientRect();
                return [x.dataset.id ?? 'total', [shape.x, shape.y, shape.width, shape.height]];
            })))
            """,
            selector).ConfigureAwait(true))!;

    private static async Task<Dictionary<string, string>> RoutesAsync(SamplePage sample, string selector) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(await sample.Page.EvaluateAsync<string>(
            """
            selector => JSON.stringify(Object.fromEntries([...document.querySelectorAll(selector)].map(x => {
                const top = x.parentNode.transform.baseVal.consolidate()?.matrix.f ?? 0;
                const path = x.getAttribute('d').replace(/(M\S+ |V)(-?[\d.]+)/g, (_, before, y) => before + (Number(y) + top));
                return [`${x.dataset.from}>${x.dataset.to}`, `${path} ${x.getAttribute('marker-end')} ${getComputedStyle(x).stroke}`];
            })))
            """,
            selector).ConfigureAwait(true))!;

    private static Task<double[]> LineEndsAsync(SamplePage sample, string from, string to) =>
        sample.Page.EvaluateAsync<double[]>(
            """
            ([from, to]) => {
                const line = document.querySelector(`.mussel-gantt-ghost-links [data-from='${from}'][data-to='${to}']`);
                const left = document.querySelector('.mussel-gantt-chart').getBoundingClientRect().x;
                const ends = line.getAttribute('d').match(/[MH]-?[\d.]+/g).map(x => Number(x.slice(1)));
                return [left + ends[0], left + ends[ends.length - 1]];
            }
            """,
            new[] { from, to });

    private static bool Near(double expected, double actual) => Math.Abs(expected - actual) < 1;

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
