namespace MusselGantt.E2ETests;

using static Microsoft.Playwright.Assertions;

public sealed class AutoLinkE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task RowsInsertedAndMovedJoinTheChainWhileTheSwitchIsOn(string mode)
    {
        var sample = await OpenAsync(mode);
        var fix = Int32.Parse(await sample.Cell("fix", "Number").InnerTextAsync(), CultureInfo.InvariantCulture);
        await sample.Cell("fix", "Number").ClickAsync();
        await sample.Keyboard.PressAsync("Insert");
        await Expect(sample.Cell("fix", "Number")).ToHaveTextAsync(Text(fix + 1));
        await Expect(Link(sample, "accept", "fix")).ToHaveCountAsync(1);
        await sample.Keyboard.PressAsync("Control+z");
        await Expect(sample.Cell("fix", "Number")).ToHaveTextAsync(Text(fix));

        await sample.Page.Locator("input[data-action=auto-link]").CheckAsync();
        await sample.Cell("fix", "Number").ClickAsync();
        await sample.Keyboard.PressAsync("Insert");

        await Expect(sample.Cell("fix", "Predecessors")).ToHaveTextAsync(Text(fix));
        await Expect(Link(sample, "accept", "fix")).ToHaveCountAsync(0);
        await sample.Keyboard.PressAsync("Control+z");
        await Expect(Link(sample, "accept", "fix")).ToHaveCountAsync(1);

        await sample.Cell("data", "Number").ClickAsync();
        await sample.Keyboard.PressAsync("Alt+Shift+ArrowUp");
        await Expect(sample.Cell("data", "Number")).ToHaveTextAsync("6");
        await sample.Cell("api", "Number").ClickAsync();
        await sample.Keyboard.PressAsync("Delete");
        await Expect(sample.Row("api")).ToHaveCountAsync(0);
        await Expect(Link(sample, "pages", "join")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheMenuInsertsALinkedTaskAndTheNameIsReadyToType(string mode)
    {
        var sample = await OpenAsync(mode);
        var accept = Int32.Parse(await sample.Cell("accept", "Number").InnerTextAsync(), CultureInfo.InvariantCulture);
        var version = await sample.VersionAsync();

        await sample.Cell("accept", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await sample.MenuItem("後続タスクを挿入").ClickAsync();
        await sample.WaitForSettledAsync(version);

        var active = sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row", new() { Has = sample.Page.Locator(".mussel-gantt-active[data-col='Name']") });
        await Expect(active.Locator(".mussel-gantt-cell[data-col='Number']")).ToHaveTextAsync(Text(accept + 1));
        await Expect(active.Locator(".mussel-gantt-cell[data-col='Predecessors']")).ToHaveTextAsync(Text(accept));
        await Expect(Link(sample, "accept", "fix")).ToHaveCountAsync(1);
        await sample.Keyboard.TypeAsync("Report");
        await sample.Keyboard.PressAsync("Enter");
        await Expect(sample.Rows.Filter(new() { HasText = "Report" })).ToHaveCountAsync(1);

        await sample.Cell("needs", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await sample.MenuItem("先行タスクを挿入").ClickAsync();
        await Expect(sample.Cell("needs", "Predecessors")).ToHaveTextAsync("2");
        await Expect(sample.Cell("needs", "Number")).ToHaveTextAsync("3");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheSelectedTaskMovesByAWeekAndByADay(string mode)
    {
        var sample = await OpenAsync(mode);
        var move = sample.Page.Locator("[data-action=move] button");
        await Expect(move).ToBeDisabledAsync();
        var start = await sample.DayAsync("fix", "start");
        await sample.Cell("fix", "Name").ClickAsync();
        await Expect(move).ToBeEnabledAsync();

        await move.ClickAsync();
        await sample.Page.Locator("[data-action=move-week-later]").ClickAsync();
        await Expect(sample.Bar("fix")).ToHaveAttributeAsync("data-start", Text(start + 7));
        await Expect(sample.Page.Locator("[data-action=move-week-later]")).ToHaveCountAsync(0);
        await move.ClickAsync();
        await sample.Page.Locator("[data-action=move-day-earlier]").ClickAsync();

        await Expect(sample.Bar("fix")).Not.ToHaveAttributeAsync("data-start", Text(start + 7));
        Assert.InRange(await sample.DayAsync("fix", "start"), start + 4, start + 6);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheFirstBarComesIntoViewWithoutMovingTheRows(string mode)
    {
        var sample = await OpenAsync(mode);
        await sample.Page.SetViewportSizeAsync(1280, 420);
        await sample.ScrollToAsync(0, 285);
        await sample.WaitForWindowAsync();
        var before = await sample.ScrollAsync();
        var id = await sample.Page.EvaluateAsync<string>(
            """
            () => {
                const top = document.querySelector('.mussel-gantt-scroller').getBoundingClientRect().top + (2 * document.querySelector('.mussel-gantt-row').offsetHeight);
                return [...document.querySelectorAll('.mussel-gantt-table .mussel-gantt-row[data-id]')].find(x => {
                    const box = x.getBoundingClientRect();
                    return box.top + (box.height / 2) >= top;
                }).dataset.id;
            }
            """);

        await sample.Page.Locator("[data-action=first-bar]").ClickAsync();

        await sample.Page.WaitForFunctionAsync("left => document.querySelector('.mussel-gantt-scroller').scrollLeft !== left", before[0]);
        await sample.WaitForWindowAsync();
        var after = await sample.ScrollAsync();
        var table = await SamplePage.RectAsync(sample.Table);
        var bar = await SamplePage.RectAsync(sample.Bar(id).Locator(".mussel-gantt-rest, .mussel-gantt-diamond, path").First);
        Assert.Equal(before[1], after[1], 1.0);
        Assert.InRange(bar[0], table[0] + table[2], table[0] + table[2] + (3 * await sample.NumberAsync("day-width")));
    }

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static ILocator Link(SamplePage sample, string from, string to) =>
        sample.Page.Locator($".mussel-gantt-chart .mussel-gantt-link[data-from='{from}'][data-to='{to}']");

    private async Task<SamplePage> OpenAsync(string mode) =>
        opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode).ConfigureAwait(true);
}
