namespace MusselGantt.E2ETests;

public sealed class TimeRangeE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task StoppingAtAnEdgeAddsAYearOnceAndKeepsTheShownDay(string mode)
    {
        var sample = await OpenAsync(mode);
        var days = await sample.NumberAsync("days");
        var origin = await sample.NumberAsync("origin");
        var width = await sample.NumberAsync("day-width");
        var top = (await sample.ScrollAsync())[1];

        await sample.ScrollToAsync(1e7, top);
        var right = (await sample.ScrollAsync())[0];
        await WaitForDaysAsync(sample, days + 364);
        Assert.Equal(origin, await sample.NumberAsync("origin"));
        Assert.Equal(right, (await sample.ScrollAsync())[0], 1);

        var wider = await sample.NumberAsync("days");
        await sample.ScrollToAsync(20, top);
        await WaitForDaysAsync(sample, wider + 364);
        var moved = await sample.NumberAsync("origin");
        Assert.InRange(origin - moved, 365, 366);
        Assert.Equal(((origin - moved) * width) + 20, (await sample.ScrollAsync())[0], 1);

        var widest = await sample.NumberAsync("days");
        await sample.Page.WaitForTimeoutAsync(600);
        Assert.Equal(widest, await sample.NumberAsync("days"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ADragKeepsTheRangeUntilItEnds(string mode)
    {
        var sample = await OpenAsync(mode);
        await sample.RevealAsync("join");
        var days = await sample.NumberAsync("days");
        var shape = await sample.ShapeAsync("join");
        var x = (float)(shape[0] + (shape[2] / 2));
        var y = (float)(shape[1] + (shape[3] / 2));
        await sample.Mouse.MoveAsync(x, y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x + 30, y, new() { Steps = 3 });

        await sample.ScrollToAsync(1e7, (await sample.ScrollAsync())[1]);
        await sample.Page.WaitForTimeoutAsync(500);
        Assert.Equal(days, await sample.NumberAsync("days"));

        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
        await WaitForDaysAsync(sample, days + 364);
    }

    private static async Task WaitForDaysAsync(SamplePage sample, double days) =>
        await sample.Page.WaitForFunctionAsync("days => Number(document.querySelector('.mussel-gantt').dataset.days) > days", days).ConfigureAwait(true);

    private async Task<SamplePage> OpenAsync(string mode) =>
        opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode).ConfigureAwait(true);
}
