namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class AssignE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELGANTT_E2E_MODE");

    private static readonly Regex Range = new("^(?<start>\\S+) – (?<finish>\\S+)\\s+(?<length>\\S+)$");

    private static readonly Regex Assigning = new("mussel-gantt-assigning");

    private static readonly Regex Receiving = new("mussel-gantt-receiving");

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
    public async Task APersonDroppedOnARowOfTheTableJoinsTheTaskWithTheDatesOfThePreview(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await ShowTasksAsync(sample);
        await sample.ShowColumnsAsync(true);
        await sample.Cell("api", "Resources").ClickAsync();
        await sample.Keyboard.PressAsync("Delete");
        await Expect(sample.Cell("api", "Resources")).ToHaveTextAsync(string.Empty);
        await sample.ShowColumnsAsync(false);
        await sample.HoldAnswersAsync();
        var finish = await sample.Cell("api", "Finish").TextContentAsync();
        var name = await SamplePage.RectAsync(sample.Cell("api", "Name"));

        await LiftAsync(sample, "佐藤", X(name), Y(name));
        await sample.WaitForAnswerAsync("DragAssignAsync");

        await Expect(sample.Root).ToHaveClassAsync(Assigning);
        await Expect(sample.Row("api")).ToHaveAttributeAsync("data-target", "taken");
        await Expect(sample.Page.Locator(".mussel-gantt-row[data-target]")).ToHaveCountAsync(1);
        await Expect(sample.Page.Locator(".mussel-gantt-target-row")).ToHaveCountAsync(1);
        var bar = await sample.ShapeAsync("api");
        var mark = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-target"));
        Assert.Equal(bar[0], mark[0], 1.0);
        Assert.Equal(bar[2], mark[2], 1.0);
        Assert.Equal("copy", await CursorAsync(sample.Page, X(name), Y(name)));
        await Expect(Chip(sample)).ToBeVisibleAsync();
        await Expect(Chip(sample)).ToHaveTextAsync("佐藤");
        await Expect(sample.Page.Locator(".mussel-gantt-ghost[data-id=api]")).ToHaveCountAsync(1);
        var tag = await sample.Page.Locator(".mussel-gantt-tag").TextContentAsync() ?? string.Empty;
        var range = Range.Match(tag);
        Assert.True(range.Success, tag);
        Assert.NotEqual(finish, range.Groups["finish"].Value);
        var version = await sample.VersionAsync();
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Cell("api", "Resources")).ToHaveTextAsync("佐藤");
        await Expect(sample.Cell("api", "Start")).ToHaveTextAsync(range.Groups["start"].Value);
        await Expect(sample.Cell("api", "Finish")).ToHaveTextAsync(range.Groups["finish"].Value);
        await ExpectClearAsync(sample);
        await Expect(Chip(sample)).ToHaveCountAsync(0);

        await sample.Keyboard.PressAsync("Control+z");
        await Expect(sample.Cell("api", "Resources")).ToHaveTextAsync(string.Empty);
        await Expect(sample.Cell("api", "Finish")).ToHaveTextAsync(finish!);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task APersonOutsideTheGanttDroppedOnTheTimelineIsAddedWithTheUnitsOfTheSource(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await ShowTasksAsync(sample);
        var row = await SamplePage.RectAsync(sample.Row("manual"));
        var x = await TimelineXAsync(sample);
        var version = await sample.VersionAsync();

        await LiftAsync(sample, "加藤", x, Y(row));
        await Expect(sample.Row("manual")).ToHaveAttributeAsync("data-target", "taken");
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Cell("manual", "Resources")).ToHaveTextAsync("加藤[50%]");
        await sample.Page.Locator("[data-action=view-mode]").GetByText("リソース", new() { Exact = true }).ClickAsync();
        await Expect(sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-resource").Filter(new() { HasText = "加藤" })).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task APersonAlreadyOnTheTaskIsRefusedWithTheReasonAndTheChipFliesBack()
    {
        var sample = await OpenAsync(string.Empty, "server");
        await ShowTasksAsync(sample);
        var name = await SamplePage.RectAsync(sample.Cell("api", "Name"));
        var version = await sample.VersionAsync();

        await LiftAsync(sample, "青木", X(name), Y(name));
        await Expect(sample.Row("api")).ToHaveAttributeAsync("data-target", "refused");
        await Expect(sample.Page.Locator(".mussel-gantt-tag.mussel-gantt-tag-bad")).ToHaveTextAsync("「青木」は、すでにこのタスクに割り当てられています");
        await Expect(sample.Root).Not.ToHaveClassAsync(Assigning);
        Assert.Equal("not-allowed", await CursorAsync(sample.Page, X(name), Y(name)));
        await sample.Mouse.UpAsync();

        await Expect(sample.Reason).ToHaveTextAsync("「青木」は、すでにこのタスクに割り当てられています");
        await ExpectClearAsync(sample);
        await Expect(Chip(sample)).ToHaveCountAsync(0);
        Assert.Equal(version, await sample.VersionAsync());
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task OnTheResourceViewTheBarsOfAPersonAndTheRowsOfTasksTakeAPersonAndTheRestDoesNot(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var page = sample.Page;
        var person = page.Locator(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-resource[data-resource='suzuki']");
        await person.Locator(".mussel-gantt-toggle").ClickAsync();
        await Expect(page.Locator(".mussel-gantt-table .mussel-gantt-row[data-resource='suzuki'][data-id]")).ToHaveCountAsync(0);
        await sample.WaitForWindowAsync();
        var suzuki = await SamplePage.RectAsync(person);
        var stacked = await SamplePage.RectAsync(sample.Bar("review").Locator(".mussel-gantt-rest"));
        await sample.HoldAnswersAsync();

        await LiftAsync(sample, "田中", X(suzuki), (float)suzuki[1] + 5);
        await Expect(sample.Root).ToHaveClassAsync(Receiving);
        await Expect(page.Locator(".mussel-gantt-target, .mussel-gantt-row[data-target]")).ToHaveCountAsync(0);
        Assert.Equal("not-allowed", await CursorAsync(page, X(suzuki), (float)suzuki[1] + 5));

        await page.Mouse.MoveAsync(X(stacked), Y(stacked), new() { Steps = 4 });
        await Expect(page.Locator(".mussel-gantt-target")).ToHaveCountAsync(1);
        await Expect(page.Locator(".mussel-gantt-target-row, .mussel-gantt-row[data-target]")).ToHaveCountAsync(0);
        await Expect(sample.Root).ToHaveClassAsync(Assigning);
        await Expect(page.Locator(".mussel-gantt-tag")).ToHaveTextAsync(Range);
        Assert.False(await page.EvaluateAsync<bool>("() => window.answers.some(x => (x.name === 'DragAssignAsync') && !x.value.task)"));

        var row = page.Locator(".mussel-gantt-table .mussel-gantt-row[data-resource='ito'][data-id='visual']");
        var name = await SamplePage.RectAsync(row);
        var version = await sample.VersionAsync();
        await page.Mouse.MoveAsync((float)name[0] + 60, Y(name), new() { Steps = 4 });
        await Expect(row).ToHaveAttributeAsync("data-target", "taken");
        await page.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        await Expect(page.Locator(".mussel-gantt-table .mussel-gantt-row[data-resource='tanaka'][data-id='visual']")).ToHaveCountAsync(1);
        await ExpectClearAsync(sample);
    }

    [Fact]
    public async Task EscapeClearsTheMarksAndTheAppCanRefuse()
    {
        var sample = await OpenAsync("?refuse=true", "server");
        await ShowTasksAsync(sample);
        var name = await SamplePage.RectAsync(sample.Cell("api", "Name"));
        var version = await sample.VersionAsync();

        await LiftAsync(sample, "鈴木", X(name), Y(name));
        await Expect(sample.Row("api")).ToHaveAttributeAsync("data-target", "taken");
        await sample.Keyboard.PressAsync("Escape");
        await ExpectClearAsync(sample);
        await Expect(Chip(sample)).ToHaveCountAsync(0);
        await sample.Mouse.UpAsync();

        await LiftAsync(sample, "鈴木", X(name), Y(name));
        await Expect(sample.Row("api")).ToHaveAttributeAsync("data-target", "taken");
        await sample.Mouse.UpAsync();

        await Expect(sample.Reason).ToHaveTextAsync("このサンプルではドロップできません");
        await ExpectClearAsync(sample);
        await Expect(sample.Cell("api", "Resources")).ToHaveTextAsync("青木");
        Assert.Equal(version, await sample.VersionAsync());
    }

    [Theory]
    [InlineData("table")]
    [InlineData("timeline")]
    public async Task AViewWithOnlyTheTableOrOnlyTheTimelineTakesAPersonAnywhereOnARow(string layout)
    {
        var sample = opened = await app.OpenAsync($"large?layout={layout}", "server").ConfigureAwait(true);
        await sample.Page.EvaluateAsync(
            """
            async () => {
                const source = document.createElement('div');
                Object.assign(source.dataset, { musselResource: 'late', musselName: 'Late', musselUnits: '50' });
                Object.assign(source.style, { position: 'fixed', left: '0', bottom: '0', width: '80px', height: '30px', zIndex: '999' });
                source.className = 'mussel-gantt-drag-source';
                document.body.append(source);
                const module = await import(performance.getEntriesByType('resource').map(x => x.name).find(x => /MusselGantt[^/]*\.js/.test(x) && x.includes('/_content/MusselGantt/')));
                module.attachSource(source);
            }
            """);
        var box = await SamplePage.RectAsync(sample.Scroller);
        var height = await sample.NumberAsync("row-height");
        var version = await sample.VersionAsync();
        await sample.HoldAnswersAsync();

        await LiftAsync(sample, null, (float)(box[0] + box[2] - 60), (float)(box[1] + (height * 5.5)));
        await sample.WaitForAnswerAsync("DragAssignAsync");
        await Expect(sample.Page.Locator(".mussel-gantt-tag")).ToHaveTextAsync(Range);
        await Expect(sample.Root).ToHaveClassAsync(Assigning);
        await Expect(sample.Page.Locator(layout == "table" ? ".mussel-gantt-row[data-target='taken']" : ".mussel-gantt-target-row")).ToHaveCountAsync(1);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        Assert.True((await sample.AnswerAsync("CommitAssignAsync")).GetProperty("accepted").GetBoolean());
        await ExpectClearAsync(sample);
    }

    private static async Task ExpectClearAsync(SamplePage sample)
    {
        await Expect(sample.Page.Locator(".mussel-gantt-target, .mussel-gantt-target-row, .mussel-gantt-row[data-target], .mussel-gantt-tag, .mussel-gantt-ghost")).ToHaveCountAsync(0).ConfigureAwait(true);
        await Expect(sample.Root).Not.ToHaveClassAsync(Assigning).ConfigureAwait(true);
        await Expect(sample.Root).Not.ToHaveClassAsync(Receiving).ConfigureAwait(true);
    }

    private static ILocator Chip(SamplePage sample) => sample.Page.Locator(".mussel-gantt-drag-ghost");

    private static Task<float> TimelineXAsync(SamplePage sample) =>
        sample.Page.EvaluateAsync<float>("() => { const s = document.querySelector('.mussel-gantt-scroller'); return s.getBoundingClientRect().left + s.clientWidth - 60; }");

    private static Task<string> CursorAsync(IPage page, float x, float y) =>
        page.EvaluateAsync<string>("([x, y]) => getComputedStyle(document.elementFromPoint(x, y)).cursor", new double[] { x, y });

    private static async Task ShowTasksAsync(SamplePage sample)
    {
        await sample.Page.Locator("[data-action=view-mode]").GetByText("タスク", new() { Exact = true }).ClickAsync().ConfigureAwait(true);
        await Expect(sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-resource")).ToHaveCountAsync(0).ConfigureAwait(true);
    }

    private static async Task LiftAsync(SamplePage sample, string? name, float x, float y)
    {
        var source = sample.Page.Locator(".mussel-gantt-drag-source[data-mussel-resource]");
        var box = await SamplePage.RectAsync(name is null ? source : source.Filter(new() { HasText = name })).ConfigureAwait(true);
        await sample.Mouse.MoveAsync(X(box), Y(box)).ConfigureAwait(true);
        await sample.Mouse.DownAsync().ConfigureAwait(true);
        await sample.Mouse.MoveAsync(x, y, new() { Steps = 10 }).ConfigureAwait(true);
    }

    private static float X(double[] shape) => (float)(shape[0] + (shape[2] / 2));

    private static float Y(double[] shape) => (float)(shape[1] + (shape[3] / 2));

    private async Task<SamplePage> OpenAsync(string query, string mode) =>
        opened = await app.OpenAsync($"drop{query}", ForcedMode ?? mode).ConfigureAwait(true);
}
