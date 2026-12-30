namespace MusselGantt.E2ETests;

using System.Text;
using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class DependencyE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task AClickOnALabelOpensTheWindowAndTheLabelFollowsTheLag(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await Expect(Labels(sample)).ToHaveCountAsync(0);
        await sample.Page.Locator("input[data-action=dependency-labels]").CheckAsync();
        var label = Label(sample, "needs", "survey");
        await Expect(label).ToHaveTextAsync("SS+2日");
        await Expect(Label(sample, "needs", "approve")).ToHaveCountAsync(0);
        await sample.RevealAsync("needs");
        var box = await SamplePage.RectAsync(label);
        var version = await sample.VersionAsync();

        await sample.Mouse.ClickAsync((float)X(box), (float)Y(box));
        var dialog = sample.Page.Locator(".mussel-gantt-dialog");
        await Expect(dialog.Locator(".mussel-gantt-dialog-value")).ToHaveTextAsync(["2 要件整理", "3 競合調査"]);
        await Expect(dialog.Locator(".mussel-gantt-dialog-type option")).ToHaveCountAsync(4);
        await dialog.Locator(".mussel-gantt-dialog-lag").FillAsync("1週");
        await dialog.Locator(".mussel-gantt-dialog-ok").ClickAsync();
        await sample.WaitForSettledAsync(version);

        await Expect(label).ToHaveTextAsync("SS+1週");
        await Expect(sample.Cell("survey", "Predecessors")).ToHaveTextAsync("2SS+1週");
        await Expect(sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link[data-from='needs'][data-to='survey']")).ToHaveClassAsync(new Regex("mussel-gantt-link-bad"));

        await sample.Page.Locator("input[data-action=dependency-labels]").UncheckAsync();
        await Expect(Labels(sample)).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ALabelFadesWithItsLineWhileTheBarMovesAndIsWrittenToTheSvg(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.Page.Locator("input[data-action=dependency-labels]").CheckAsync();
        await sample.RevealAsync("screens");
        var label = Label(sample, "screens", "data");
        await Expect(label).ToHaveTextAsync("SS+2日");
        var width = await sample.NumberAsync("day-width");
        var shape = await sample.ShapeAsync("screens");

        await sample.Mouse.MoveAsync((float)X(shape), (float)Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync((float)(X(shape) + (3 * width)), (float)Y(shape), new() { Steps = 6 });
        await Expect(label).ToHaveCSSAsync("opacity", "0.3");
        await Expect(Label(sample, "needs", "survey")).ToHaveCSSAsync("opacity", "1");
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
        await Expect(label).ToHaveCSSAsync("opacity", "1");

        await sample.Page.Locator("[data-action=export] button").ClickAsync();
        var download = await sample.Page.RunAndWaitForDownloadAsync(() => sample.Page.Locator("[data-action=export-svg]").ClickAsync());
        var text = Encoding.UTF8.GetString(await File.ReadAllBytesAsync(await download.PathAsync(), TestContext.Current.CancellationToken));
        Assert.Equal(2, Regex.Count(text, ">SS\\+2日<"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task OnlyTheAllowedTypesCanBeCreated(string mode)
    {
        var sample = await OpenAsync("?links=fs", mode);
        await sample.RevealAsync("pages");
        var pages = await sample.ShapeAsync("pages");
        await sample.Mouse.MoveAsync((float)X(pages), (float)Y(pages));
        var connector = sample.Page.Locator(".mussel-gantt-connector");
        await Expect(connector).ToHaveCountAsync(1);
        var from = await SamplePage.RectAsync(connector);
        Assert.True(from[0] > pages[0] + pages[2]);

        var api = await sample.ShapeAsync("api");
        var version = await sample.VersionAsync();
        await sample.DragAsync(X(from), Y(from), api[0] + api[2] - 5, Y(api));
        await sample.WaitForSettledAsync(version);
        await Expect(sample.Cell("api", "Predecessors")).ToHaveTextAsync("8,10");

        await sample.ShowColumnsAsync(true);
        await sample.Cell("fix", "Predecessors").ClickAsync();
        await sample.Keyboard.TypeAsync("14SS");
        await sample.Keyboard.PressAsync("Enter");
        await Expect(sample.Reason).ToHaveTextAsync("SS の依存は作成できません");
        await sample.Keyboard.PressAsync("Escape");
        await Expect(sample.Cell("fix", "Predecessors")).ToHaveTextAsync("14");

        await sample.RevealAsync("needs");
        var point = await sample.LinkPointAsync("needs", "survey");
        await sample.Mouse.DblClickAsync((float)point[0], (float)point[1]);
        await Expect(sample.Page.Locator(".mussel-gantt-dialog-type option")).ToHaveTextAsync(["終了-開始 (FS)", "開始-開始 (SS)"]);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task PlanningFromTheFinishPushesThePredecessorsBackAndUndoTurnsItOff(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var backward = sample.Page.Locator("input[data-action=backward]");
        var width = await sample.NumberAsync("day-width");
        var version = await sample.VersionAsync();
        await backward.CheckAsync();
        await sample.WaitForSettledAsync(version);
        await sample.RevealAsync("prepare");
        var prepare = await sample.DayAsync("prepare", "start");
        var launch = await sample.DayAsync("launch", "start");
        var shape = await sample.ShapeAsync("launch");

        await sample.DragAsync(X(shape), Y(shape), X(shape) - (2 * width), Y(shape));

        await Expect(sample.Bar("launch")).Not.ToHaveAttributeAsync("data-start", Text(launch));
        Assert.True(await sample.DayAsync("prepare", "start") < prepare);

        await sample.Cell("launch", "Name").ClickAsync();
        await sample.Keyboard.PressAsync("Control+z");
        await Expect(sample.Bar("launch")).ToHaveAttributeAsync("data-start", Text(launch));
        await Expect(backward).ToBeCheckedAsync();
        await sample.Keyboard.PressAsync("Control+z");
        await Expect(backward).Not.ToBeCheckedAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ATaskThatStartsAsLateAsPossibleGoesNextToItsSuccessor(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.Cell("api", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await sample.MenuItem("「タスクモード」を表示").ClickAsync();
        await Expect(sample.ColumnHeader("Mode")).ToHaveCountAsync(1);
        await sample.ShowColumnsAsync(true);
        var version = await sample.VersionAsync();
        var api = await sample.DayAsync("api", "start");
        var join = await sample.DayAsync("join", "start");

        await sample.Cell("api", "Mode").ClickAsync();
        await sample.Keyboard.InsertTextAsync("できるだけ遅");
        await Expect(sample.PopupItems).ToHaveTextAsync(["できるだけ遅く"]);
        await sample.Keyboard.PressAsync("Enter");
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Cell("api", "Mode")).ToHaveAttributeAsync("aria-label", "できるだけ遅く");
        Assert.True(await sample.DayAsync("api", "start") > api);
        Assert.Equal(join, await sample.DayAsync("join", "start"));
    }

    private static double X(double[] rect) => rect[0] + (rect[2] / 2);

    private static double Y(double[] rect) => rect[1] + (rect[3] / 2);

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static ILocator Labels(SamplePage sample) => sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link-label");

    private static ILocator Label(SamplePage sample, string from, string to) =>
        sample.Page.Locator($".mussel-gantt-chart .mussel-gantt-link-label[data-from='{from}'][data-to='{to}']");

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
