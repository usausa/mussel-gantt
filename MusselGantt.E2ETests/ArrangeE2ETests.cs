namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class ArrangeE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task AColumnIsSortedFromItsMenuAndStaysSortedUntilTheKeyClearsIt(string mode)
    {
        var sample = await OpenAsync(mode);
        var before = await IdsAsync(sample);

        await sample.ColumnHeader("Name").ClickAsync(new() { Button = MouseButton.Right });
        await sample.MenuItem("降順で並べ替え").ClickAsync();

        await Expect(sample.ColumnHeader("Name").Locator(".mussel-gantt-sort-descending")).ToHaveCountAsync(1);
        var sorted = await IdsAsync(sample);
        Assert.NotEqual(before, sorted);
        Assert.Equal(before.Order(StringComparer.Ordinal), sorted.Order(StringComparer.Ordinal));
        Assert.True(Array.IndexOf(sorted, "needs") > Array.IndexOf(sorted, "plan"));

        await sample.Cell(sorted[^2], "Name").ClickAsync();
        await sample.Keyboard.TypeAsync("0");
        await sample.Keyboard.PressAsync("Enter");
        await Expect(sample.Cell(sorted[^2], "Name")).ToHaveTextAsync("0");
        Assert.Equal(sorted, await IdsAsync(sample));

        await sample.Keyboard.PressAsync("Control+Shift+F3");
        await Expect(sample.Rows.Last).ToHaveAttributeAsync("data-id", sorted[^2]);

        await sample.Cell("needs", "Number").ClickAsync();
        await Expect(sample.Row("needs")).ToHaveClassAsync(new Regex("mussel-gantt-selected"));
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        await sample.Keyboard.PressAsync("Shift+F3");
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        Assert.Equal(before, await IdsAsync(sample));
        await Expect(sample.Page.Locator(".mussel-gantt-sort")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AColumnFrozenFromItsMenuStaysWhenTheTableScrollsSideways(string mode)
    {
        var sample = await OpenAsync(mode);

        await sample.ColumnHeader("Start").ClickAsync(new() { Button = MouseButton.Right });
        await sample.MenuItem("この列まで固定").ClickAsync();
        await Expect(sample.Page.Locator(".mussel-gantt-corner .mussel-gantt-flow [data-col='Start']")).ToHaveCountAsync(0);
        var left = (await SamplePage.RectAsync(sample.ColumnHeader("Start")))[0];
        await sample.ShowColumnsAsync(true);
        Assert.Equal(left, (await SamplePage.RectAsync(sample.ColumnHeader("Start")))[0], 0.5);

        await sample.ColumnHeader("Start").ClickAsync(new() { Button = MouseButton.Right });
        await sample.MenuItem("列の固定を解除").ClickAsync();
        await Expect(sample.Page.Locator(".mussel-gantt-corner .mussel-gantt-flow [data-col='Start']")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task HeadingsAreOpenedAndClosedAndTheKeysPassThem(string mode)
    {
        var sample = await OpenAsync(mode);
        await ChooseAsync(sample, "group", "group-resource");

        var headings = sample.Page.Locator(".mussel-gantt-table .mussel-gantt-heading");
        await Expect(headings).ToHaveCountAsync(5);
        Assert.Equal(["青木3", "佐藤1", "鈴木3", "田中3", "(なし)3"], await headings.EvaluateAllAsync<string[]>("rows => rows.map(r => r.textContent.replace(/\\s*(\\d+)\\s*$/, '$1').trim())"));
        await Expect(sample.Page.Locator(".mussel-gantt-bars .mussel-gantt-span")).ToHaveCountAsync(5);
        Assert.Equal("needs", (await IdsAsync(sample))[0]);

        await headings.First.Locator("[data-toggle-group]").ClickAsync();
        await Expect(sample.Row("needs")).ToHaveCountAsync(0);
        await Expect(sample.Bar("needs")).ToHaveCountAsync(0);
        Assert.Equal("survey", (await IdsAsync(sample))[0]);
        await headings.First.Locator("[data-toggle-group]").ClickAsync();
        await Expect(sample.Row("needs")).ToHaveCountAsync(1);

        await sample.Cell("accept", "Name").ClickAsync();
        await sample.Keyboard.PressAsync("ArrowDown");
        await sample.Keyboard.PressAsync("ArrowDown");
        await Expect(sample.ActiveCell("survey", "Name")).ToHaveCountAsync(1);
        await sample.Keyboard.PressAsync("Shift+ArrowUp");
        await sample.Keyboard.PressAsync("Shift+ArrowUp");
        await Expect(sample.Row("accept").Locator(".mussel-gantt-cell[data-col='Name']")).ToHaveClassAsync(new Regex("mussel-gantt-(range|selected|in-range|active)"));

        await ChooseAsync(sample, "group", "group-none");
        await Expect(headings).ToHaveCountAsync(0);
        await Expect(sample.Row("plan")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task HidingTheDaysOffKeepsTheDayAtTheLeft(string mode)
    {
        var sample = await OpenAsync(mode);
        await AtLeftAsync(sample, "fix");
        var left = (await sample.ShapeAsync("fix"))[0];
        var days = await sample.NumberAsync("days");

        await SwitchAsync(sample, "hide-days-off");

        Assert.InRange(await sample.NumberAsync("days"), days * 0.7, days * 0.73);
        Assert.Equal(left, (await sample.ShapeAsync("fix"))[0], 1.0);
        await Expect(sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-off-days")).ToHaveCountAsync(0);
        await sample.WaitForWindowAsync();

        await SwitchAsync(sample, "hide-days-off");

        Assert.Equal(days, await sample.NumberAsync("days"));
        Assert.Equal(left, (await sample.ShapeAsync("fix"))[0], 1.0);
        await sample.WaitForWindowAsync();
    }

    [Theory]
    [InlineData("server", "fix", 5, 7)]
    [InlineData("wasm", "fix", 5, 7)]
    [InlineData("server", "fix", 3, 3)]
    [InlineData("server", "accept", -2, -4)]
    public async Task ABarMovesOverTheHiddenDaysAndItsShadowIsWhereItGoes(string mode, string id, int slots, int days)
    {
        var sample = await OpenAsync(mode);
        await AtLeftAsync(sample, id);
        await SwitchAsync(sample, "hide-days-off");
        await MoveLeftAsync(sample, -400);
        var start = await sample.DayAsync(id, "start");
        var finish = await sample.DayAsync(id, "finish");
        var version = await sample.VersionAsync();
        var width = await sample.NumberAsync("day-width");
        var shape = await sample.ShapeAsync(id);
        Assert.Equal((id == "fix" ? 3 : 4) * width, shape[2], 0.5);

        var (x, y) = ((float)(shape[0] + 30), (float)(shape[1] + (shape[3] / 2)));
        await sample.Mouse.MoveAsync(x, y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x + (float)(slots * width), y, new() { Steps = 5 });
        var ghost = sample.Page.Locator($".mussel-gantt-ghost[data-id='{id}'] .mussel-gantt-rest");
        await Expect(ghost).ToHaveCountAsync(1);
        var shadow = (await SamplePage.RectAsync(ghost))[0];
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        Assert.Equal(shape[0] + (slots * width), shadow, 1.0);
        Assert.Equal(shadow, (await sample.ShapeAsync(id))[0], 1.0);
        Assert.Equal(start + days, await sample.DayAsync(id, "start"));
        Assert.Equal(slots > 0, await sample.DayAsync(id, "finish") > finish);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AnEndMovesFromFridayToMondayOverTheHiddenDays(string mode)
    {
        var sample = await OpenAsync(mode);
        await AtLeftAsync(sample, "fix");
        await SwitchAsync(sample, "hide-days-off");
        var finish = await sample.DayAsync("prepare", "finish");
        Assert.Equal(DayOfWeek.Friday, DateOnly.FromDayNumber(finish).DayOfWeek);
        var version = await sample.VersionAsync();
        var width = await sample.NumberAsync("day-width");
        var shape = await sample.ShapeAsync("prepare");

        await sample.DragAsync(shape[0] + shape[2] - 2, shape[1] + (shape[3] / 2), shape[0] + shape[2] - 2 + width, shape[1] + (shape[3] / 2));
        await sample.WaitForSettledAsync(version);

        Assert.Equal(finish + 3, await sample.DayAsync("prepare", "finish"));
        Assert.Equal(shape[2] + width, (await sample.ShapeAsync("prepare"))[2], 0.5);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ZoomingWithoutTheDaysOffKeepsTheDayUnderThePointerAndFitsThePlan(string mode)
    {
        var sample = await OpenAsync(mode);
        await AtLeftAsync(sample, "fix");
        await SwitchAsync(sample, "hide-days-off");
        await MoveLeftAsync(sample, -300);
        var shape = await sample.ShapeAsync("fix");
        var before = await sample.NumberAsync("day-width");
        await sample.Mouse.MoveAsync((float)shape[0] + 1, (float)(shape[1] + 100));
        await sample.Keyboard.DownAsync("Control");
        await sample.Mouse.WheelAsync(0, 300);
        await sample.Mouse.WheelAsync(0, 300);
        await sample.Keyboard.UpAsync("Control");
        await sample.Page.WaitForFunctionAsync("width => (Number(document.querySelector('.mussel-gantt').dataset.dayWidth) < width) && !document.querySelector('.mussel-gantt-zooming')", before);

        Assert.Equal(shape[0], (await sample.ShapeAsync("fix"))[0], 3.0);
        await sample.WaitForWindowAsync();

        await sample.Cell("fix", "Name").ClickAsync();
        await sample.Keyboard.PressAsync("Control+Shift+H");
        await sample.Page.WaitForTimeoutAsync(600);
        await sample.WaitForWindowAsync();
        var table = await SamplePage.RectAsync(sample.Table);
        var first = await sample.ShapeAsync("needs");
        var last = await sample.ShapeAsync("launch");
        var width = await sample.NumberAsync("day-width");
        var left = table[0] + await sample.Table.EvaluateAsync<double>("e => e.offsetWidth");
        var scroller = await SamplePage.RectAsync(sample.Scroller);
        Assert.Equal(left + width, first[0], 1.5);
        Assert.InRange(last[0] + (last[2] / 2), scroller[0] + scroller[2] - (3 * width), scroller[0] + scroller[2]);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheRangeGrowsAtItsEdgeWithoutTheDaysOffAndKeepsTheShownDay(string mode)
    {
        var sample = await OpenAsync(mode);
        await SwitchAsync(sample, "hide-days-off");
        var days = await sample.NumberAsync("days");
        var origin = await sample.NumberAsync("origin");
        var top = (await sample.ScrollAsync())[1];

        await sample.ScrollToAsync(0, top);
        await sample.WaitForWindowAsync();
        var label = await FirstLabelAsync(sample);
        await sample.Page.WaitForFunctionAsync("origin => Number(document.querySelector('.mussel-gantt').dataset.origin) < origin", origin);

        Assert.InRange(await sample.NumberAsync("days") - days, 260, 263);
        await sample.WaitForWindowAsync();
        Assert.Equal(label, await FirstLabelAsync(sample));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ACalendarChangedWithoutTheDaysOffKeepsTheDayAtTheLeft(string mode)
    {
        var sample = await OpenAsync(mode);
        await SwitchAsync(sample, "hide-days-off");
        await MoveLeftAsync(sample, 7);
        var days = await sample.NumberAsync("days");
        var left = (await sample.ScrollAsync())[0];
        var label = await FirstLabelAsync(sample);

        await sample.Page.EvaluateAsync("() => Blazor.navigateTo('/?week=six')");
        await sample.Page.WaitForFunctionAsync("days => Number(document.querySelector('.mussel-gantt').dataset.days) > days", days);
        await sample.Page.WaitForFunctionAsync("left => Math.abs(document.querySelector('.mussel-gantt-scroller').scrollLeft - left) > 20", left);
        await sample.WaitForWindowAsync();

        Assert.Equal(label, await FirstLabelAsync(sample));

        await SwitchAsync(sample, "dependency-labels");

        Assert.Equal(label, await FirstLabelAsync(sample));
        await sample.WaitForWindowAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task HidingAndShowingTheDaysOffFarToTheRightKeepsTheDayAtTheLeft(string mode)
    {
        var sample = await OpenAsync(mode);
        await SwitchAsync(sample, "hide-days-off");
        var label = await MoveFarRightAsync(sample);

        for (var i = 0; i < 2; i++)
        {
            await SwitchAsync(sample, "hide-days-off");
            await sample.WaitForWindowAsync();
            Assert.Equal(label, await FirstLabelAsync(sample));

            await SwitchAsync(sample, "hide-days-off");
            await sample.WaitForWindowAsync();
            Assert.Equal(label, await FirstLabelAsync(sample));
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ACalendarChangedFarToTheRightWithoutTheDaysOffKeepsTheDayAtTheLeft(string mode)
    {
        var sample = await OpenAsync(mode);
        await SwitchAsync(sample, "hide-days-off");
        var label = await MoveFarRightAsync(sample);

        await GoAsync(sample, "/?week=six");
        Assert.Equal(label, await FirstLabelAsync(sample));

        await GoAsync(sample, "/");
        Assert.Equal(label, await FirstLabelAsync(sample));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AnotherPlanWithoutTheDaysOffIsShownAtItsOwnPlace(string mode)
    {
        var sample = await OpenAsync(mode);
        await SwitchAsync(sample, "hide-days-off");

        foreach (var url in new[] { "/?plan=later", "/", "/?plan=later&week=six", "/" })
        {
            await MoveLeftAsync(sample, 300);

            await GoAsync(sample, url);
            await AssertAtTargetAsync(sample);

            await SwitchAsync(sample, "dependency-labels");
            await AssertAtTargetAsync(sample);
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task APlaceGivenTogetherWithACalendarIsShownWithoutTheDaysOff(string mode)
    {
        var sample = await OpenAsync(mode);
        await SwitchAsync(sample, "hide-days-off");
        var day = DateOnly.FromDayNumber((int)await sample.NumberAsync("origin")).AddDays(500);

        await GoAsync(sample, $"/?week=six&day={day:yyyy-MM-dd}");
        await AssertAtTargetAsync(sample);

        await GoAsync(sample, $"/?day={day.AddDays(-60):yyyy-MM-dd}");
        await AssertAtTargetAsync(sample);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheZoomCommandsKeepTheDayAtTheLeft(string mode)
    {
        var day = DateOnly.FromDateTime(DateTime.Today).AddDays(40);
        day = day.AddDays((8 - (int)day.DayOfWeek) % 7);
        var sample = opened = await app.OpenAsync($"?day={day:yyyy-MM-dd}", ForcedMode ?? mode);
        await sample.Page.WaitForTimeoutAsync(500);

        foreach (var hides in new[] { false, true })
        {
            if (hides)
            {
                await SwitchAsync(sample, "hide-days-off");
            }

            await sample.Table.Locator(".mussel-gantt-row[data-id] .mussel-gantt-cell[data-col='Name']").First.ClickAsync();
            foreach (var key in new[] { "Minus", "Minus", "Minus", "Equal", "Equal", "Equal", "Equal", "Equal", "Digit0", "Equal", "Digit0" })
            {
                await ZoomAsync(sample, () => sample.Keyboard.PressAsync($"Control+{key}"));
                Assert.Equal(await XAsync(sample, day.DayNumber), (await sample.ScrollAsync())[0], 1.0);
            }

            Assert.Equal(24, await sample.NumberAsync("day-width"));
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ADayWidthGivenByTheAppKeepsTheDayAtTheLeft(string mode)
    {
        var sample = await OpenAsync(mode);
        await MoveLeftAsync(sample, 24 * 30);
        var day = await LeftDayAsync(sample);

        foreach (var width in new[] { 60, 8, 24 })
        {
            await GoAsync(sample, $"/?width={width}");
            Assert.Equal(width, await sample.NumberAsync("day-width"));
            Assert.Equal(day, await LeftDayAsync(sample), 0.2);
        }

        await SwitchAsync(sample, "hide-days-off");
        await MoveLeftAsync(sample, 7);
        var label = await FirstLabelAsync(sample);
        await GoAsync(sample, "/?width=60");
        await GoAsync(sample, "/");
        Assert.Equal(label, await FirstLabelAsync(sample));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheDayAtTheLeftComesBackWithTheTimeline(string mode)
    {
        var sample = await OpenAsync(mode);
        await MoveLeftAsync(sample, 24 * 100);
        var day = await LeftDayAsync(sample);

        await GoAsync(sample, "/?layout=table");
        await sample.ScrollToAsync(0, 60);
        await sample.Page.WaitForTimeoutAsync(500);
        await GoAsync(sample, "/");
        Assert.Equal(day, await LeftDayAsync(sample), 0.1);

        await GoAsync(sample, "/?layout=timeline");
        Assert.Equal(day, await LeftDayAsync(sample), 0.1);
        await GoAsync(sample, "/?layout=table&width=40");
        await GoAsync(sample, "/?width=40");
        Assert.Equal(day, await LeftDayAsync(sample), 0.1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AViewOpenedAsATableShowsTheStartWhenTheTimelineComes(string mode)
    {
        var sample = opened = await app.OpenAsync("?layout=table", ForcedMode ?? mode);

        await sample.ScrollToAsync(0, 60);
        await sample.Page.WaitForTimeoutAsync(500);
        await GoAsync(sample, "/");

        await AssertAtTargetAsync(sample);
    }

    [Theory]
    [InlineData("server", 0)]
    [InlineData("server", 60)]
    [InlineData("wasm", 0)]
    public async Task AJumpAskedTogetherWithAnotherPlanGoesToItsDays(string mode, int delay)
    {
        var sample = opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode, delay: delay);

        foreach (var hides in new[] { false, true })
        {
            if (hides)
            {
                await SwitchAsync(sample, "hide-days-off");
            }

            await GoAsync(sample, "/?jump=start", delay);
            await SwitchAsync(sample, "first-bar", delay);
            Assert.Equal(await XAsync(sample, await sample.NumberAsync("project-start")) - (2 * await sample.NumberAsync("day-width")), (await sample.ScrollAsync())[0], 1.0);

            await GoAsync(sample, "/?jump=end", delay);
            await SwitchAsync(sample, "first-bar", delay);
            var scroll = await sample.ScrollAsync();
            var table = await sample.Table.EvaluateAsync<double>("e => e.offsetWidth");
            Assert.Equal(await XAsync(sample, await sample.NumberAsync("project-finish") + 1) + (2 * await sample.NumberAsync("day-width")), scroll[0] + scroll[2] - table, 1.0);
        }
    }

    [Theory]
    [InlineData("server", 0)]
    [InlineData("server", 60)]
    [InlineData("wasm", 0)]
    public async Task FittingAskedTogetherWithAnotherPlanOrTheDaysOffShowsTheWholePlan(string mode, int delay)
    {
        var sample = opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode, delay: delay);

        foreach (var jump in new[] { "fit", "fit-hidden", "fit-hidden" })
        {
            await GoAsync(sample, $"/?jump={jump}", delay);
            await SwitchAsync(sample, "first-bar", delay);
            await sample.Page.WaitForFunctionAsync("() => !document.querySelector('.mussel-gantt-zooming')");
            await sample.WaitForWindowAsync();

            var width = await sample.NumberAsync("day-width");
            var scroll = await sample.ScrollAsync();
            var table = await sample.Table.EvaluateAsync<double>("e => e.offsetWidth");
            var start = await XAsync(sample, await sample.NumberAsync("project-start"));
            Assert.Equal(start - width, scroll[0], 1.0);
            Assert.Equal(await XAsync(sample, await sample.NumberAsync("project-finish") + 1) + width, scroll[0] + scroll[2] - table, 2.0);
            await GoAsync(sample, "/", delay);
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AViewThatShowsTheWholeRangeZoomsAroundWhatItShows(string mode)
    {
        var sample = opened = await app.OpenAsync("?range=60&width=5", ForcedMode ?? mode);
        var origin = await sample.NumberAsync("origin");
        Assert.Equal(0, (await sample.ScrollAsync())[0]);

        await sample.Table.Locator(".mussel-gantt-row[data-id] .mussel-gantt-cell[data-col='Name']").First.ClickAsync();
        for (var i = 0; i < 5; i++)
        {
            await ZoomAsync(sample, () => sample.Keyboard.PressAsync("Control+Equal"));
            Assert.Equal(origin, await LeftDayAsync(sample), 0.1);
        }

        await GoAsync(sample, "/?range=60&width=6");
        await GoAsync(sample, "/?range=60&width=5");
        var scroller = await SamplePage.RectAsync(sample.Scroller);
        var table = await sample.Table.EvaluateAsync<double>("e => e.offsetWidth");
        await ZoomAsync(sample, () => sample.Body.EvaluateAsync(
            """
            (body, clientX) => {
                for (let i = 0; i < 16; i++) {
                    body.dispatchEvent(new WheelEvent('wheel', { deltaY: -100, ctrlKey: true, clientX, bubbles: true, cancelable: true }));
                }
            }
            """,
            scroller[0] + table + 300));
        Assert.Equal(origin + 60, await LeftDayAsync(sample) + (300 / await sample.NumberAsync("day-width")), 0.2);
    }

    private static async Task ZoomAsync(SamplePage sample, Func<Task> zoom)
    {
        var width = await sample.NumberAsync("day-width").ConfigureAwait(true);
        await zoom().ConfigureAwait(true);
        await sample.Page.WaitForFunctionAsync("width => (Number(document.querySelector('.mussel-gantt').dataset.dayWidth) !== width) && !document.querySelector('.mussel-gantt-zooming')", width).ConfigureAwait(true);
        await sample.WaitForWindowAsync().ConfigureAwait(true);
    }

    private static async Task AssertAtTargetAsync(SamplePage sample)
    {
        var target = (await sample.DataAsync("scroll").ConfigureAwait(true))!.Split(' ')[1];
        Assert.Equal(await XAsync(sample, Double.Parse(target, CultureInfo.InvariantCulture)).ConfigureAwait(true), (await sample.ScrollAsync().ConfigureAwait(true))[0], 1.0);
    }

    private static async Task<double> LeftDayAsync(SamplePage sample) =>
        await sample.NumberAsync("origin").ConfigureAwait(true) + ((await sample.ScrollAsync().ConfigureAwait(true))[0] / await sample.NumberAsync("day-width").ConfigureAwait(true));

    private static Task<double> XAsync(SamplePage sample, double day) =>
        sample.Page.EvaluateAsync<double>(
            """
            day => {
                const { origin, dayWidth, hidesOffDays } = document.querySelector('.mussel-gantt').dataset;
                const off = !hidesOffDays ? [] : location.search.includes('week=six') ? [0] : [0, 6];
                let count = day - Number(origin);
                for (let i = Number(origin); i < day; i++) {
                    count -= off.includes((i + 1) % 7) ? 1 : 0;
                }

                return count * Number(dayWidth);
            }
            """,
            day);

    private static async Task GoAsync(SamplePage sample, string url, int delay = 0)
    {
        var render = await sample.NumberAsync("render").ConfigureAwait(true);
        await sample.Page.EvaluateAsync("url => Blazor.navigateTo(url)", url).ConfigureAwait(true);
        await sample.Page.WaitForFunctionAsync("render => Number(document.querySelector('.mussel-gantt').dataset.render) > render", render).ConfigureAwait(true);
        await sample.Page.WaitForTimeoutAsync(500 + (delay * 10)).ConfigureAwait(true);
        await sample.WaitForWindowAsync().ConfigureAwait(true);
    }

    private static async Task<string> MoveFarRightAsync(SamplePage sample)
    {
        await sample.ScrollToAsync(await sample.Scroller.EvaluateAsync<double>("e => e.scrollWidth * 0.88").ConfigureAwait(true), 0).ConfigureAwait(true);
        await sample.WaitForWindowAsync().ConfigureAwait(true);
        var dx = await sample.Page.EvaluateAsync<double>(
            """
            () => {
                const left = document.querySelector('.mussel-gantt-table').getBoundingClientRect().right;
                const labels = [...document.querySelectorAll('.mussel-gantt-head .mussel-gantt-day')].filter(x => x.getBoundingClientRect().left >= left);
                const index = labels.findIndex((x, i) => x.textContent.endsWith('火') && labels[i + 1].textContent.endsWith('水'));
                return labels[index].getBoundingClientRect().left - left + 7;
            }
            """).ConfigureAwait(true);
        await MoveLeftAsync(sample, dx).ConfigureAwait(true);
        return await FirstLabelAsync(sample).ConfigureAwait(true);
    }

    private static Task<string> FirstLabelAsync(SamplePage sample) =>
        sample.Page.EvaluateAsync<string>(
            """
            () => {
                const left = document.querySelector('.mussel-gantt-table').getBoundingClientRect().right;
                const label = [...document.querySelectorAll('.mussel-gantt-head .mussel-gantt-day')].find(x => x.getBoundingClientRect().left >= left);
                return `${label.textContent} ${Math.round(label.getBoundingClientRect().left - left)}`;
            }
            """);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheConnectorsOfAMilestoneAreAtBothSidesOfIt(bool hides)
    {
        var sample = await OpenAsync("server");
        await AtLeftAsync(sample, "launch");
        if (hides)
        {
            await SwitchAsync(sample, "hide-days-off");
        }

        await MoveLeftAsync(sample, -200);
        var shape = await sample.ShapeAsync("launch");
        await sample.Mouse.ClickAsync((float)(shape[0] + (shape[2] / 2)), (float)(shape[1] + (shape[3] / 2)));

        await sample.Page.WaitForFunctionAsync(
            "center => { const [a, b] = [...document.querySelectorAll('.mussel-gantt-connector')].map(x => x.getBoundingClientRect()); return b && (Math.abs(((a.left + b.right) / 2) - center) < 1); }",
            shape[0] + (shape[2] / 2));
    }

    private static Task<string[]> IdsAsync(SamplePage sample) => sample.Rows.EvaluateAllAsync<string[]>("rows => rows.map(r => r.dataset.id)");

    private static async Task AtLeftAsync(SamplePage sample, string id)
    {
        await sample.RevealAsync(id).ConfigureAwait(true);
        var left = (await SamplePage.RectAsync(sample.Table).ConfigureAwait(true))[0] + await sample.Table.EvaluateAsync<double>("e => e.offsetWidth").ConfigureAwait(true);
        await MoveLeftAsync(sample, (await sample.ShapeAsync(id).ConfigureAwait(true))[0] - left).ConfigureAwait(true);
    }

    private static async Task MoveLeftAsync(SamplePage sample, double dx)
    {
        var scroll = await sample.ScrollAsync().ConfigureAwait(true);
        await sample.ScrollToAsync(scroll[0] + dx, scroll[1]).ConfigureAwait(true);
        await sample.WaitForWindowAsync().ConfigureAwait(true);
    }

    private static async Task SwitchAsync(SamplePage sample, string action, int delay = 0)
    {
        var render = await sample.NumberAsync("render").ConfigureAwait(true);
        await sample.Page.Locator($"[data-action='{action}']").First.ClickAsync().ConfigureAwait(true);
        await sample.Page.WaitForFunctionAsync("render => Number(document.querySelector('.mussel-gantt').dataset.render) > render", render).ConfigureAwait(true);
        await sample.Page.WaitForTimeoutAsync(300 + (delay * 10)).ConfigureAwait(true);
    }

    private static async Task ChooseAsync(SamplePage sample, string menu, string item)
    {
        await sample.Page.Locator($".page-tools [data-action='{menu}'] button").ClickAsync().ConfigureAwait(true);
        await sample.Page.Locator($"[data-action='{item}']").ClickAsync().ConfigureAwait(true);
    }

    private async Task<SamplePage> OpenAsync(string mode) =>
        opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode).ConfigureAwait(true);
}
