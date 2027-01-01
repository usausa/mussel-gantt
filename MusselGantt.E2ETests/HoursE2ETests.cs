namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class HoursE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task TheHoursPageOpensAtTheHourPrecisionWithTheLunchBreakTheLagAndTheNightShift(string mode)
    {
        var sample = await OpenAsync(mode);
        var hour = await sample.NumberAsync("day-width") / 24;

        await Expect(sample.Cell("move", "Duration")).ToHaveTextAsync("3時間");
        Assert.Equal(["11:00", "15:00"], await TimesAsync(sample, "move"));
        Assert.Equal(4 * hour, (await sample.ShapeAsync("move"))[2], 0.5);
        await Expect(sample.Cell("verify", "Predecessors")).ToHaveTextAsync("4FS+1時間");
        Assert.Equal(["16:00", "18:00"], await TimesAsync(sample, "verify"));
        Assert.Equal(["22:00", "2:00"], await TimesAsync(sample, "night"));
        Assert.Equal(["9:00", "10:00"], await TimesAsync(sample, "report"));
        Assert.Contains("12", await sample.LowerLabels.AllTextContentsAsync());
    }

    [Fact]
    public async Task TheTimelineIsNeverEmptyWhenThePrecisionChangesOnASlowConnection()
    {
        var sample = opened = await app.OpenAsync("hours", "server", delay: 50);
        var width = await sample.NumberAsync("day-width");
        await sample.Page.EvaluateAsync(
            """
            () => {
                window.shown = [];
                const watch = () => {
                    const right = document.querySelector('.mussel-gantt-scroller').getBoundingClientRect().right;
                    const left = document.querySelector('.mussel-gantt-table').getBoundingClientRect().right;
                    window.shown.push([...document.querySelectorAll('.mussel-gantt-lower text')].some(text => {
                        const box = text.getBoundingClientRect();
                        return (box.right > left) && (box.left < right);
                    }));
                    requestAnimationFrame(watch);
                };
                requestAnimationFrame(watch);
            }
            """);

        await sample.Page.EvaluateAsync("() => Blazor.navigateTo('/hours?precision=day')");
        await Expect(sample.Root).Not.ToHaveAttributeAsync("data-day-width", width.ToString(CultureInfo.InvariantCulture));
        await sample.Page.EvaluateAsync("() => { window.changed = window.shown.length; }");
        await sample.Page.WaitForFunctionAsync("() => window.shown.length > window.changed + 30");

        Assert.Equal(0, await sample.Page.EvaluateAsync<int>("() => window.shown.filter(shown => !shown).length"));
    }

    [Theory]
    [InlineData("server", 0)]
    [InlineData("server", 60)]
    [InlineData("wasm", 0)]
    public async Task ACommandAskedTogetherWithThePrecisionUsesIt(string mode, int delay)
    {
        var sample = opened = await app.OpenAsync("hours?precision=day&width=24", ForcedMode ?? mode, delay: delay);
        await sample.Cell("move", "Number").ClickAsync();
        await GoAsync("hour&jump=task", 720);
        var start = Double.Parse((await sample.Bar("move").GetAttributeAsync("data-start"))!, CultureInfo.InvariantCulture) / 1440;
        Assert.Equal((start - await sample.NumberAsync("origin") - (1 / 12d)) * 720, (await sample.ScrollAsync())[0], 1.0);

        await GoAsync("day&width=24", 24);
        await GoAsync("hour&jump=in", 900);

        await GoAsync("day&width=24", 24);
        var view = (await sample.ScrollAsync())[2] - await sample.Table.EvaluateAsync<double>("e => e.offsetWidth");
        await GoAsync("hour&jump=fit", null);
        var days = (await sample.NumberAsync("project-finish") - await sample.NumberAsync("project-start")) / 1440 * 1.1;
        Assert.Equal(view / days, await sample.NumberAsync("day-width"), 0.02);

        async Task GoAsync(string precision, double? width)
        {
            await sample.Page.EvaluateAsync("precision => Blazor.navigateTo(`/hours?precision=${precision}`)", precision).ConfigureAwait(true);
            await sample.Page.WaitForTimeoutAsync(600 + (delay * 10)).ConfigureAwait(true);
            await sample.Page.WaitForFunctionAsync("() => !document.querySelector('.mussel-gantt-zooming')").ConfigureAwait(true);
            await sample.WaitForWindowAsync().ConfigureAwait(true);
            if (width is { } expected)
            {
                Assert.Equal(expected, await sample.NumberAsync("day-width").ConfigureAwait(true));
            }
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingABarSnapsToTheHourOnItsOwnCalendarAndAStartInTheLunchBreakMovesToTheAfternoon(string mode)
    {
        var sample = await OpenAsync(mode);
        var hour = await sample.NumberAsync("day-width") / 24;

        await MoveAsync(sample, "night", 1.6 * hour);
        Assert.Equal(["0:00", "4:00"], await TimesAsync(sample, "night"));

        await MoveAsync(sample, "move", hour);
        Assert.Equal(["13:00", "16:00"], await TimesAsync(sample, "move"));
        Assert.Equal("17:00", (await TimesAsync(sample, "verify"))[0]);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ABarMovesInTheStepsChosenOnThePage(string mode)
    {
        var sample = await OpenAsync(mode);
        var hour = await sample.NumberAsync("day-width") / 24;
        var version = await sample.VersionAsync();
        var shape = await sample.ShapeAsync("backup");
        var x = shape[0] + (shape[2] / 2);
        var y = (float)(shape[1] + (shape[3] / 2));
        var step = sample.Page.Locator("[data-action=snap] .mud-toggle-item", new() { HasText = "30 分" });

        await step.ClickAsync();
        await Expect(step).ToHaveClassAsync(new Regex("mud-toggle-item-selected"));
        await sample.Mouse.MoveAsync((float)x, y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync((float)(x + hour), y, new() { Steps = 5 });
        await Expect(sample.Page.Locator(".mussel-gantt-ghost[data-id='move']")).ToHaveCountAsync(1);
        await sample.Mouse.MoveAsync((float)(x + (1.6 * hour)), y, new() { Steps = 5 });
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        Assert.Equal(["10:30", "13:30"], await TimesAsync(sample, "backup"));
        Assert.Equal(["13:30", "16:30"], await TimesAsync(sample, "move"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TypingATimeMovesTheTaskAndTheNightShiftCountsOnItsOwnCalendar(string mode)
    {
        var sample = await OpenAsync(mode);

        await TypeAsync(sample, "report", "13:30");
        Assert.Equal(["13:30", "14:30"], await TimesAsync(sample, "report"));

        await TypeAsync(sample, "night", "23:00");
        Assert.Equal(["23:00", "3:00"], await TimesAsync(sample, "night"));
        await Expect(sample.Cell("night", "Duration")).ToHaveTextAsync("4時間");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheZoomCommandsKeepTheTimeAtTheLeftEdge(string mode)
    {
        var sample = await OpenAsync(mode);
        var scroll = await sample.ScrollAsync();
        await sample.ScrollToAsync(scroll[0] + 337, scroll[1]);
        await sample.WaitForWindowAsync();
        await sample.Page.WaitForTimeoutAsync(600);
        var left = (await sample.ScrollAsync())[0] / await sample.NumberAsync("day-width");
        await sample.Table.Locator(".mussel-gantt-row[data-id] .mussel-gantt-cell[data-col='Name']").First.ClickAsync();

        foreach (var key in new[] { "Minus", "Minus", "Minus", "Equal", "Equal", "Digit0", "Equal", "Equal", "Digit0" })
        {
            var width = await sample.NumberAsync("day-width");
            await sample.Keyboard.PressAsync($"Control+{key}");
            await sample.Page.WaitForFunctionAsync("width => (Number(document.querySelector('.mussel-gantt').dataset.dayWidth) !== width) && !document.querySelector('.mussel-gantt-zooming')", width);
            await sample.WaitForWindowAsync();
            Assert.Equal(left * await sample.NumberAsync("day-width"), (await sample.ScrollAsync())[0], 1.0);
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task GoingBackToTheDayPrecisionKeepsTheDayAtTheLeftEdge(string mode)
    {
        var sample = await OpenAsync(mode);
        var scroll = await sample.ScrollAsync();
        var width = await sample.NumberAsync("day-width");
        var origin = await sample.NumberAsync("origin");
        var left = scroll[0] + (2.5 * width);
        await sample.ScrollToAsync(left, scroll[1]);
        await sample.WaitForWindowAsync();
        await sample.Page.WaitForTimeoutAsync(600);
        var day = origin + Math.Floor(left / width);

        await sample.Page.EvaluateAsync("() => Blazor.navigateTo('/hours?precision=day')");

        await Expect(sample.Root).ToHaveAttributeAsync("data-day-width", "64");
        await sample.Page.WaitForFunctionAsync(
            "day => { const root = document.querySelector('.mussel-gantt'); const s = root.querySelector('.mussel-gantt-scroller'); return Number(root.dataset.origin) + Math.floor(s.scrollLeft / Number(root.dataset.dayWidth)) === day; }",
            day,
            new() { Timeout = 10_000 });
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AtTheDayPrecisionTheDragTagShowsTheTimeOfTheBarInTheUnitOfTheView(string mode)
    {
        var sample = await OpenAsync(mode, "hours?precision=day&unit=hours");
        await Expect(sample.Cell("night", "Duration")).ToHaveTextAsync("4時間");
        await ExpectTagAsync(sample, "night", "4時間");

        await sample.Page.EvaluateAsync("() => Blazor.navigateTo('/hours?precision=day')");

        await Expect(sample.Cell("night", "Duration")).ToHaveTextAsync("0.5日");
        await ExpectTagAsync(sample, "night", "0.5日");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AtTheDayPrecisionTheDragTagOfABarWithinOneDayShowsItsDayAsStartAndFinishWithItsTime(string mode)
    {
        var sample = await OpenAsync(mode, "hours?precision=day&unit=hours");
        await Expect(sample.Cell("move", "Duration")).ToHaveTextAsync("3時間");
        await ExpectTagAsync(sample, "move", "3時間", true);

        await sample.Page.EvaluateAsync("() => Blazor.navigateTo('/hours?precision=day')");

        await Expect(sample.Cell("move", "Duration")).ToHaveTextAsync("0.38日");
        await ExpectTagAsync(sample, "move", "0.38日", true);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task RightAfterLoadingTheDragTagCountsTheBarOnItsOwnCalendar(string mode)
    {
        var sample = opened = await app.OpenBlankAsync();
        await sample.Page.AddInitScriptAsync(
            """
            const parse = JSON.parse;
            JSON.parse = function (text, reviver) {
                const value = parse.call(this, text, reviver);
                const calendars = (Array.isArray(value) && (value.length === 1)) ? value[0] : null;
                if (calendars && (typeof calendars === 'object') && (Object.keys(calendars).length > 0) && Object.values(calendars).every(x => Array.isArray(x?.weekTimes))) {
                    return [{}];
                }

                return value;
            };
            """);
        await sample.Page.GotoAsync($"{app.BaseAddress}render-mode/{ForcedMode ?? mode}?redirect={Uri.EscapeDataString("/hours?precision=day&unit=hours")}");
        await sample.WaitForGanttAsync();

        await Expect(sample.Cell("night", "Duration")).ToHaveTextAsync("4時間");
        await ExpectTagAsync(sample, "night", "4時間");
    }

    [Fact]
    public async Task TheTagShowsTheDurationOfTheAnswer()
    {
        var sample = await OpenAsync("server");
        var shape = await sample.ShapeAsync("backup");
        var (x, y) = ((float)(shape[0] + (shape[2] / 2)), (float)(shape[1] + (shape[3] / 2)));
        await sample.PatchAnswersAsync("DragTaskAsync", "x => ({ ...x, dates: { ...x.dates, duration: 9 } })");

        await sample.Mouse.MoveAsync(x, y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x + (float)(await sample.NumberAsync("day-width") / 24), y);

        await Expect(sample.Page.Locator(".mussel-gantt-tag")).ToHaveTextAsync(new Regex(" 9時間$"));
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
    }

    private static async Task ExpectTagAsync(SamplePage sample, string id, string duration, bool oneDay = false)
    {
        var width = await sample.NumberAsync("day-width").ConfigureAwait(true);
        var shape = await sample.ShapeAsync(id).ConfigureAwait(true);
        var x = (float)(shape[0] + (shape[2] / 2));
        var y = (float)(shape[1] + (shape[3] / 2));
        await sample.Mouse.MoveAsync(x, y).ConfigureAwait(true);
        await sample.Mouse.DownAsync().ConfigureAwait(true);
        await sample.Mouse.MoveAsync(x + (float)width, y, new() { Steps = 10 }).ConfigureAwait(true);
        await Expect(sample.Page.Locator(".mussel-gantt-tag")).ToHaveTextAsync(new Regex(oneDay ? $"^(\\S+) – \\1  {Regex.Escape(duration)}$" : $"^\\S+ – \\S+  {Regex.Escape(duration)}$")).ConfigureAwait(true);
        await sample.Keyboard.PressAsync("Escape").ConfigureAwait(true);
        await sample.Mouse.UpAsync().ConfigureAwait(true);
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0).ConfigureAwait(true);
    }

    private static async Task<string?[]> TimesAsync(SamplePage sample, string id) =>
        [await sample.Cell(id, "Start").GetAttributeAsync("data-time").ConfigureAwait(true), await sample.Cell(id, "Finish").GetAttributeAsync("data-time").ConfigureAwait(true)];

    private static async Task MoveAsync(SamplePage sample, string id, double dx)
    {
        var version = await sample.VersionAsync().ConfigureAwait(true);
        var shape = await sample.ShapeAsync(id).ConfigureAwait(true);
        var x = shape[0] + (shape[2] / 2);
        var y = shape[1] + (shape[3] / 2);
        await sample.DragAsync(x, y, x + dx, y).ConfigureAwait(true);
        await sample.WaitForSettledAsync(version).ConfigureAwait(true);
    }

    private static async Task TypeAsync(SamplePage sample, string id, string text)
    {
        var version = await sample.VersionAsync().ConfigureAwait(true);
        await sample.Cell(id, "Start").ClickAsync().ConfigureAwait(true);
        await sample.Keyboard.InsertTextAsync(text).ConfigureAwait(true);
        await sample.Keyboard.PressAsync("Enter").ConfigureAwait(true);
        await sample.WaitForSettledAsync(version).ConfigureAwait(true);
    }

    private async Task<SamplePage> OpenAsync(string mode, string path = "hours") =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
