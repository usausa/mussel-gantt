namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class BaselineE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task TheBaselineSitsAboveTheBarsAndTheDeadlinesMarkTheRows(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var baseline = sample.Page.Locator(".mussel-gantt-baselines .mussel-gantt-baseline[data-id='pages'] rect.mussel-gantt-baseline-bar");
        var item = sample.Page.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "ベースライン", Exact = true });

        await sample.RevealAsync("pages");
        await Expect(baseline).ToHaveCountAsync(1);
        var line = await SamplePage.RectAsync(baseline);
        var bar = await SamplePage.RectAsync(sample.Bar("pages").Locator("rect.mussel-gantt-rest"));
        Assert.Equal(bar[0], line[0], 0.5);
        Assert.True(line[2] < bar[2]);
        Assert.Equal(3, line[3], 0.1);
        Assert.Equal(bar[1] - 1.5, line[1] + line[3], 0.1);
        await Expect(baseline).ToHaveCSSAsync("fill", "rgb(140, 149, 159)");

        await sample.Cell("data", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await Expect(item).ToHaveAttributeAsync("aria-checked", "true");
        await item.ClickAsync();
        await Expect(sample.Page.Locator(".mussel-gantt-baselines")).ToHaveCountAsync(0);
        await sample.Cell("data", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await Expect(item).ToHaveAttributeAsync("aria-checked", "false");
        await item.ClickAsync();
        await Expect(baseline).ToHaveCountAsync(1);

        await sample.RevealAsync("join");
        var missed = sample.Bar("join").Locator("g.mussel-gantt-deadline.mussel-gantt-missed path.mussel-gantt-deadline-mark");
        await Expect(missed).ToHaveCSSAsync("fill", "rgb(207, 34, 46)");
        await Expect(sample.Bar("join").Locator("line.mussel-gantt-deadline-line")).ToHaveCSSAsync("stroke-dasharray", "2px, 2px");
        await Expect(sample.Bar("join").Locator("line.mussel-gantt-deadline-line")).ToHaveCSSAsync("stroke", "rgb(31, 136, 61)");

        await sample.Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        var text = await SystemColorAsync(sample, "CanvasText");
        var canvas = await SystemColorAsync(sample, "Canvas");
        await Expect(missed).ToHaveCSSAsync("fill", text);
        await sample.RevealAsync("launch");
        var kept = sample.Bar("launch").Locator("g.mussel-gantt-deadline:not(.mussel-gantt-missed) path.mussel-gantt-deadline-mark");
        await Expect(kept).ToHaveCSSAsync("fill", canvas);
        await Expect(kept).ToHaveCSSAsync("stroke", text);
        await sample.RevealAsync("pages");
        await Expect(baseline).ToHaveCSSAsync("fill", await SystemColorAsync(sample, "GrayText"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AnAddedBaselineIsTheFirstAndTakesTheSelectedTask(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("pages");
        await ChooseAsync(sample, "baseline", "baseline-add");
        await Expect(Lines("pages")).ToHaveCountAsync(2);
        await Expect(sample.Page.Locator(".mussel-gantt-baselines")).ToHaveClassAsync(new Regex("mussel-gantt-several"));
        var bar = await sample.ShapeAsync("pages");
        var first = await SamplePage.RectAsync(Lines("pages").First);
        var second = await SamplePage.RectAsync(Lines("pages").Nth(1));
        Assert.Equal((bar[0], bar[2]), (first[0], first[2]));
        Assert.True(second[2] < first[2]);
        Assert.True(second[1] >= first[1] + first[3]);
        Assert.True(bar[1] >= second[1] + second[3]);

        await sample.Cell("pages", "Name").ClickAsync();
        await ChooseAsync(sample, "move", "move-week-later");
        await Expect(sample.Bar("pages")).Not.ToHaveAttributeAsync("data-start", (await sample.DayAsync("api", "start")).ToString(CultureInfo.InvariantCulture));
        await sample.RevealAsync("pages");
        Assert.True((await sample.ShapeAsync("pages"))[0] > (await SamplePage.RectAsync(Lines("pages").First))[0]);
        var join = await Lines("join").First.GetAttributeAsync("x");
        var path = await Lines("pages").First.GetAttributeAsync("x");

        await ChooseAsync(sample, "baseline", "baseline-update");

        await Expect(Lines("pages").First).Not.ToHaveAttributeAsync("x", path!);
        bar = await sample.ShapeAsync("pages");
        first = await SamplePage.RectAsync(Lines("pages").First);
        Assert.Equal((bar[0], bar[2]), (first[0], first[2]));
        Assert.Equal(join, await Lines("join").First.GetAttributeAsync("x"));

        ILocator Lines(string id) => sample.Page.Locator($".mussel-gantt-baselines .mussel-gantt-baseline[data-id='{id}'] rect.mussel-gantt-baseline-bar");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheDeadlineColumnTakesADayFromTheCalendarAndClearsWithDelete(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);

        await sample.Cell("fix", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await sample.MenuItem("「期限」を表示").ClickAsync();
        await Expect(sample.ColumnHeader("Deadline")).ToHaveCountAsync(1);
        await sample.ShowColumnsAsync(true);
        await Expect(sample.Cell("join", "Deadline")).ToHaveClassAsync(new Regex("mussel-gantt-issue"));
        await Expect(sample.Cell("join", "Deadline")).ToHaveAttributeAsync("title", new Regex("超過"));

        var finish = Int32.Parse(await sample.Cell("fix", "Deadline").GetAttributeAsync("data-day") ?? "0", CultureInfo.InvariantCulture);
        await sample.Cell("fix", "Deadline").ClickAsync();
        await sample.Keyboard.PressAsync("Alt+ArrowDown");
        await Expect(sample.Page.Locator(".mussel-gantt-popup-calendar .mussel-gantt-popup-focus")).ToHaveAttributeAsync("data-day", finish.ToString(CultureInfo.InvariantCulture));
        await sample.Keyboard.PressAsync("ArrowRight");
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Cell("fix", "Deadline")).ToHaveAttributeAsync("data-day", (finish + 1).ToString(CultureInfo.InvariantCulture));
        await Expect(sample.Cell("fix", "Deadline")).Not.ToHaveClassAsync(new Regex("mussel-gantt-issue"));
        await sample.RevealAsync("fix");
        await Expect(sample.Bar("fix").Locator("g.mussel-gantt-deadline")).ToHaveCountAsync(1);

        await sample.Cell("fix", "Deadline").ClickAsync();
        await sample.Keyboard.PressAsync("Delete");

        await Expect(sample.Cell("fix", "Deadline")).ToHaveAttributeAsync("data-edit", string.Empty);
        await Expect(sample.Bar("fix").Locator("g.mussel-gantt-deadline")).ToHaveCountAsync(0);
    }

    private static async Task ChooseAsync(SamplePage sample, string menu, string item)
    {
        await sample.Page.Locator($".page-tools [data-action='{menu}'] button").ClickAsync().ConfigureAwait(true);
        await sample.Page.Locator($"[data-action='{item}']").ClickAsync().ConfigureAwait(true);
        await Expect(sample.Page.Locator($"[data-action='{item}']")).ToHaveCountAsync(0).ConfigureAwait(true);
    }

    private static Task<string> SystemColorAsync(SamplePage sample, string name) =>
        sample.Page.EvaluateAsync<string>(
            """
            name => {
                const probe = document.createElement('div');
                probe.style.forcedColorAdjust = 'none';
                probe.style.color = name;
                document.body.append(probe);
                const value = getComputedStyle(probe).color;
                probe.remove();
                return value;
            }
            """,
            name);

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
