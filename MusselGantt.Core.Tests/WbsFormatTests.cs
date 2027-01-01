namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class WbsFormatTests
{
    private static readonly GanttLanguage English = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo("en-US"));

    private static readonly GanttWbsLevel Upper = new(GanttWbsCharacters.UppercaseLetters);

    private static readonly GanttWbsLevel Lower = new(GanttWbsCharacters.LowercaseLetters);

    private static readonly GanttWbsLevel Two = new() { Length = 2 };

    private static readonly GanttWbsFormat[] Formats =
    [
        new(),
        new() { Prefix = "P-" },
        new() { Prefix = "ＡＢ：", Levels = [Upper, Two] },
        new() { Levels = [Upper with { Separator = string.Empty }, Lower with { Separator = string.Empty }, Two] },
        new() { Levels = [Two with { Separator = "-" }] },
        new() { Levels = [Upper with { Length = 2, Separator = "/" }, Lower with { Length = 3, Separator = "+" }, Two with { Separator = "::" }] },
        new() { Prefix = "FS", Levels = [Upper, Lower] },
        new() { Prefix = "1.", Levels = [new() { Length = 99 }] },
        new() { Prefix = "PRJ ", Levels = [Upper, Two] },
        new() { Prefix = "工程\u3000", Levels = [Two with { Separator = "\u3000" }] },
        new() { Levels = [new() { Separator = " " }] },
        new() { Prefix = " \u3000P\u00A0", Levels = [Upper with { Separator = " - " }, Two with { Separator = " " }] },
        new() { Prefix = " " }
    ];

    public static TheoryData<int> FormatIndexes => [.. Enumerable.Range(0, Formats.Length)];

    [Theory]
    [InlineData(1, GanttWbsCharacters.Numbers, 0, "1")]
    [InlineData(7, GanttWbsCharacters.Numbers, 3, "007")]
    [InlineData(30, GanttWbsCharacters.Numbers, 1, "30")]
    [InlineData(30, GanttWbsCharacters.Numbers, -5, "30")]
    [InlineData(1, GanttWbsCharacters.UppercaseLetters, 0, "A")]
    [InlineData(26, GanttWbsCharacters.UppercaseLetters, 1, "Z")]
    [InlineData(27, GanttWbsCharacters.UppercaseLetters, 1, "AA")]
    [InlineData(53, GanttWbsCharacters.LowercaseLetters, 0, "ba")]
    [InlineData(1, GanttWbsCharacters.LowercaseLetters, 2, "aa")]
    [InlineData(27, GanttWbsCharacters.UppercaseLetters, 2, "BA")]
    [InlineData(703, GanttWbsCharacters.UppercaseLetters, 1, "AAA")]
    [InlineData(677, GanttWbsCharacters.UppercaseLetters, 2, "BAA")]
    public void LevelsCountInTheirCharacters(int position, GanttWbsCharacters characters, int length, string expected)
    {
        var format = new GanttWbsFormat { Levels = [new(characters) { Length = length }] };
        var snapshot = Create([.. Enumerable.Range(1, position).Select(static x => Task($"t{x}", Nov(2), Nov(2)))]).Snapshot;

        Assert.Equal(expected, snapshot.GetWbsNumber($"t{position}", format));
        Assert.Equal($"t{position}", snapshot.FindByWbsNumber(expected, format)?.Id);
    }

    [Fact]
    public void CodesJoinThePrefixTheLevelsAndTheirSeparators()
    {
        var snapshot = Tree().Snapshot;
        var format = new GanttWbsFormat { Prefix = "P-", Levels = [Upper with { Separator = string.Empty }, Two with { Separator = "/" }, Lower with { Separator = ":" }] };

        Assert.Equal(["P-A", "P-A01", "P-A02", "P-A02/a", "P-A02/a:a", "P-B"], snapshot.Tasks.Take(6).Select(x => snapshot.GetWbsNumber(x.Id, format)));
        Assert.Equal(snapshot.Tasks.Select(x => snapshot.GetWbsNumber(x.Id)), snapshot.Tasks.Select(x => snapshot.GetWbsNumber(x.Id, new())));
        Assert.Null(snapshot.GetWbsNumber("none", format));
    }

    [Theory]
    [MemberData(nameof(FormatIndexes))]
    public void EveryCodeAndPredecessorIsReadBack(int index)
    {
        var format = Formats[index];
        var gantt = Tree();
        var numbering = new TaskNumbering(GanttNumbering.Wbs, format);
        GanttLag[] lags = [default, new(2), new(-1), new(1.5, GanttLagUnit.CalendarDays), new(50, GanttLagUnit.Percent)];
        foreach (var task in gantt.Snapshot.Tasks.SkipLast(1))
        {
            var code = gantt.Snapshot.GetWbsNumber(task.Id, format)!;
            Assert.Equal(task.Id, gantt.Snapshot.FindByWbsNumber(code, format)?.Id);
            Assert.Equal(task.Id, gantt.Snapshot.FindByWbsNumber(code.ToUpperInvariant(), format)?.Id);
            foreach (var type in Enum.GetValues<GanttDependencyType>())
            {
                foreach (var lag in lags)
                {
                    var link = new GanttDependency { PredecessorId = task.Id, SuccessorId = "s", Type = type, Lag = lag };
                    var text = TextFormats.Predecessors(gantt.Snapshot, [link], numbering, English);

                    var (read, reason) = TextFormats.ReadPredecessors(gantt.Snapshot, "s", text, numbering, English);

                    Assert.True(reason is null, $"{text}: {reason}");
                    Assert.Equal([link], read);
                }
            }
        }
    }

    [Theory]
    [InlineData("9", GanttReasonKind.MissingTask, "9")]
    [InlineData("P-9.1FS+2d", GanttReasonKind.MissingTask, "P-9.1")]
    [InlineData("P1", GanttReasonKind.MissingTask, "P1")]
    [InlineData("P-1XX+3y", GanttReasonKind.MissingTask, "P-1XX+3y")]
    [InlineData("P-01", GanttReasonKind.MissingTask, "P-01")]
    [InlineData("X-1", GanttReasonKind.MissingTask, "X")]
    [InlineData("P-1.", GanttReasonKind.MissingTask, "P-1.")]
    [InlineData("P-0", GanttReasonKind.MissingTask, "P-0")]
    public void CodesOfNoTaskAreRefused(string text, GanttReasonKind kind, string argument)
    {
        var (dependencies, reason) = TextFormats.ReadPredecessors(Tree().Snapshot, "s", text, new(GanttNumbering.Wbs, Formats[1]), English);

        Assert.Empty(dependencies);
        Assert.Equal((kind, argument), (reason!.Kind, Assert.Single(reason.Arguments)));
    }

    [Theory]
    [MemberData(nameof(FormatIndexes))]
    public void ThePrefixCanBeLeftOutOfThePredecessors(int index)
    {
        var format = Formats[index] with { Prefix = "P-" };
        var snapshot = Tree().Snapshot;
        var numbering = new TaskNumbering(GanttNumbering.Wbs, format);
        foreach (var task in snapshot.Tasks.SkipLast(1))
        {
            var code = snapshot.GetWbsNumber(task.Id, format)![2..];
            foreach (var (relation, type, lag) in new[] { (string.Empty, GanttDependencyType.FinishToStart, default(GanttLag)), ("SS+2d", GanttDependencyType.StartToStart, new(2)), ("FF-50%", GanttDependencyType.FinishToFinish, new(-50, GanttLagUnit.Percent)) })
            {
                var (read, reason) = TextFormats.ReadPredecessors(snapshot, "s", code.ToUpperInvariant() + relation, numbering, English);

                Assert.True(reason is null, $"{code}{relation}: {reason}");
                Assert.Equal((task.Id, type, lag), (Assert.Single(read).PredecessorId, read[0].Type, read[0].Lag));
            }

            Assert.Null(snapshot.FindByWbsNumber(code, format));
        }
    }

    [Theory]
    [InlineData("P", "t16")]
    [InlineData("PA", "t1")]
    [InlineData("PP", "t16")]
    [InlineData("B", "t2")]
    public void TheWholeCodeIsReadBeforeTheCodeWithoutThePrefix(string text, string expected)
    {
        var format = new GanttWbsFormat { Prefix = "P", Levels = [Upper] };
        var snapshot = Create([.. Enumerable.Range(1, 20).Select(static x => Task($"t{x}", Nov(2), Nov(2)))]).Snapshot;

        var (read, _) = TextFormats.ReadPredecessors(snapshot, "t20", text, new(GanttNumbering.Wbs, format), English);

        Assert.Equal(expected, Assert.Single(read).PredecessorId);
    }

    [Theory]
    [InlineData("w1x1", true)]
    [InlineData("W1X1", true)]
    [InlineData("w1y1", false)]
    [InlineData("w.", false)]
    public void LettersOfThePrefixAndTheSeparatorAreReadInEitherCase(string code, bool found)
    {
        var format = new GanttWbsFormat { Prefix = "w", Levels = [new() { Separator = "x" }] };

        Assert.Equal(found, Tree().Snapshot.FindByWbsNumber(code, format) is not null);
    }

    [Fact]
    public void SignsInSeparatorsAreNotLags()
    {
        var numbering = new TaskNumbering(GanttNumbering.Wbs, new() { Levels = [new() { Separator = "-" }] });
        var snapshot = Tree().Snapshot;

        Assert.Equal("1-9", Assert.Single(TextFormats.ReadPredecessors(snapshot, "s", "1-9", numbering, English).Reason!.Arguments));
        Assert.Equal(new GanttLag(9), Assert.Single(TextFormats.ReadPredecessors(snapshot, "s", "1+9", numbering, English).Dependencies).Lag);
        Assert.Equal(new GanttLag(-9), Assert.Single(TextFormats.ReadPredecessors(snapshot, "s", "1FS-9", numbering, English).Dependencies).Lag);
    }

    [Fact]
    public void RowNumbersIgnoreTheFormat()
    {
        var snapshot = Tree().Snapshot;

        Assert.Equal("3", TextFormats.Number(snapshot, "b", new(GanttNumbering.Row, Formats[1])));
        Assert.Equal("b", Assert.Single(TextFormats.ReadPredecessors(snapshot, "s", "3", new(GanttNumbering.Row, Formats[1]), English).Dependencies).PredecessorId);
    }

    [Fact]
    public void FormatsWithTheSameValuesAreEqual()
    {
        Assert.Equal(new GanttWbsFormat { Prefix = "P", Levels = [new(GanttWbsCharacters.LowercaseLetters)] }, new GanttWbsFormat { Prefix = "P", Levels = [new(GanttWbsCharacters.LowercaseLetters)] });
        Assert.Equal(new GanttWbsFormat { Levels = [Two] }.GetHashCode(), new GanttWbsFormat { Levels = [Two with { }] }.GetHashCode());
        Assert.NotEqual(new GanttWbsFormat { Levels = [Two] }, new GanttWbsFormat { Levels = [Two, Two] });
        Assert.NotEqual(new GanttWbsFormat { Prefix = "P" }, new GanttWbsFormat { Prefix = "p" });
    }

    private static Gantt Tree() =>
        Create(
        [
            Task("g", Nov(2), Nov(2)),
            Task("a", Nov(2), Nov(3), "g"),
            Task("b", Nov(4), Nov(4), "g"),
            Task("c", Nov(4), Nov(4), "b"),
            Task("d", Nov(4), Nov(4), "c"),
            Task("h", Nov(4), Nov(4)),
            .. Enumerable.Range(0, 30).Select(static x => Task($"h{x}", Nov(4), Nov(4), "h")),
            Task("s", Nov(20), Nov(20))
        ]);
}
