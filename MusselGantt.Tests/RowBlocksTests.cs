namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class RowBlocksTests
{
    private static readonly RowOptions Options = new([]);

    [Fact]
    public void BlocksBelowAnAddedRowMoveWithoutAChange()
    {
        var gantt = Many(64);
        var blocks = new BlockTrack(gantt);
        blocks.Move(0, 63);
        var before = blocks.Items.ToArray();
        var rows = before.Select(static x => x.Rows).ToArray();

        gantt.Add(Task("new", Nov(2), Nov(3)), beforeId: "t20");
        blocks.Move(0, 63);

        Assert.Equal(before, blocks.Items);
        Assert.Equal([(0, 16), (16, 17), (33, 16), (49, 15)], blocks.Items.Select(static x => (x.First, x.Count)));
        Assert.Equal([true, false, true, false], blocks.Items.Select((x, i) => ReferenceEquals(x.Rows, rows[i])));
    }

    [Fact]
    public void AFewRowsAtTheEdgesJoinTheNearestBlock()
    {
        var gantt = Many(48);
        var blocks = new BlockTrack(gantt);
        blocks.Move(0, 47);
        gantt.Add(Task("top", Nov(2), Nov(3)), beforeId: "t0");
        gantt.Add(Task("end", Nov(2), Nov(3)));
        blocks.Move(0, 49);

        Assert.Equal([(0, 17), (17, 16), (33, 17)], blocks.Items.Select(static x => (x.First, x.Count)));

        using (gantt.BeginUpdate())
        {
            for (var i = 0; i < 8; i++)
            {
                gantt.Add(Task($"top{i}", Nov(2), Nov(3)), beforeId: "top");
                gantt.Add(Task($"end{i}", Nov(2), Nov(3)));
            }
        }

        blocks.Move(0, 65);

        Assert.Equal([(0, 8), (8, 17), (25, 16), (41, 17), (58, 8)], blocks.Items.Select(static x => (x.First, x.Count)));
    }

    [Fact]
    public void OnlyTheBlockOfARemovedRowChangesAndARowThatEntersFillsTheEnd()
    {
        var gantt = Many(80);
        var blocks = new BlockTrack(gantt);
        blocks.Move(0, 63);
        var rows = blocks.Items.Select(static x => x.Rows).ToArray();

        gantt.Delete(["t3"]);
        blocks.Move(0, 63);

        Assert.Equal([(0, 15), (15, 16), (31, 16), (47, 17)], blocks.Items.Select(static x => (x.First, x.Count)));
        Assert.Equal([false, true, true, false], blocks.Items.Select((x, i) => ReferenceEquals(x.Rows, rows[i])));
    }

    [Fact]
    public void ScrollingKeepsTheBlocksThatStayInTheWindow()
    {
        var blocks = new BlockTrack(Many(200));
        blocks.Move(0, 63);
        var before = blocks.Items.ToArray();
        var rows = before.Select(static x => x.Rows).ToArray();

        blocks.Move(32, 95);

        Assert.Equal(before[2..], blocks.Items.Take(2));
        Assert.Equal([rows[2], rows[3]], blocks.Items.Take(2).Select(static x => x.Rows));
        Assert.Equal([32, 48, 64, 80], blocks.Items.Select(static x => x.First));

        blocks.Move(0, 63);

        Assert.Equal(before[2..], blocks.Items.Skip(2));
        Assert.Equal([0, 16, 32, 48], blocks.Items.Select(static x => x.First));
    }

    [Fact]
    public void ABlockThatGrowsTooLargeIsSplit()
    {
        var gantt = Many(48);
        var blocks = new BlockTrack(gantt);
        blocks.Move(0, 47);
        using (gantt.BeginUpdate())
        {
            for (var i = 0; i < 20; i++)
            {
                gantt.Add(Task($"new{i}", Nov(2), Nov(3)), beforeId: "t20");
            }
        }

        blocks.Move(0, 67);

        Assert.Equal([(0, 16), (16, 16), (32, 20), (52, 16)], blocks.Items.Select(static x => (x.First, x.Count)));
    }

    [Theory]
    [InlineData("t2", "t40")]
    [InlineData("t40", "t2")]
    public void AChangedTaskChangesItsRowsAndTheLinesThatStartAboveIt(string from, string to)
    {
        var gantt = Many(48);
        gantt.Connect(Link(from, to));
        var blocks = new BlockTrack(gantt);
        blocks.Move(0, 47);
        var before = blocks.Items.Select(static x => (x.Rows, x.Lines)).ToArray();

        gantt.Replace(gantt.Find("t40")! with { Name = "renamed" });
        blocks.Move(0, 47);

        Assert.Equal([true, true, false], blocks.Items.Select((x, i) => ReferenceEquals(x.Rows, before[i].Rows)));
        Assert.Equal([false, true, false], blocks.Items.Select((x, i) => ReferenceEquals(x.Lines, before[i].Lines)));
    }

    [Fact]
    public void ABlockAtAnotherRowWithTheSameTopHasItsOwnNumber()
    {
        var block = new RowBlock(0, 36, 16);
        var before = block.PlaceAt(36 * 28);
        Assert.Same(before, block.PlaceAt(36 * 28));

        block.First = 28;

        Assert.Equal(("36", "28", "translate(0,1008)"), (before.Number, block.PlaceAt(28 * 36).Number, block.PlaceAt(28 * 36).Transform));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void BlocksCoverTheWindowAndAnUnchangedBlockHasTheRowsItHad(int seed)
    {
        var random = new RandomEdits(seed);
        var gantt = random.CreateGantt(90);
        var blocks = new BlockTrack(gantt);
        var known = new Dictionary<object, (string Rows, int Block)>(ReferenceEqualityComparer.Instance);
        for (var step = 0; step < 300; step++)
        {
            var name = RowParityTests.Write(random, gantt);
            string[] groups = [.. gantt.Snapshot.Tasks.Select(static x => x.Id).Where(gantt.Snapshot.HasChildren)];
            if ((random.Next(4) == 0) && (groups.Length > 0))
            {
                blocks.Toggle(random.Pick(groups));
            }

            var first = random.Next(3) * 16;
            blocks.Move(first, first + 63);

            var context = $"seed {seed}, step {step}: {name}";
            var (shownFirst, shownLast) = blocks.Window;
            var next = shownFirst;
            foreach (var block in blocks.Items)
            {
                Assert.True((block.First == next) && (block.Count is > 0 and <= 32), $"{context}: {block.First} {block.Count}");
                var rows = String.Join(' ', Enumerable.Range(block.First, block.Count).Select(blocks.IdAt));
                Assert.True(!known.TryGetValue(block.Rows, out var old) || (old == (rows, block.Key)), $"{context}: {old} is {rows}");
                known[block.Rows] = (rows, block.Key);
                next = block.Last + 1;
            }

            Assert.True(next == shownLast + 1, $"{context}: {next} of {shownLast + 1}");
            Assert.Equal(blocks.Items.Count, blocks.Items.Select(static x => x.Key).Distinct().Count());
        }
    }

    private sealed class BlockTrack(Gantt gantt)
    {
        private readonly RowBlocks blocks = new();

        private RowLayout layout = new(gantt.Snapshot, Options);

        private RowOptions options = Options;

        public IReadOnlyList<RowBlock> Items => blocks.Items;

        public (int First, int Last) Window { get; private set; }

        public string IdAt(int index) => gantt.Snapshot.Tasks[layout[index]].Id;

        public void Toggle(string id) => options = new RowOptions(options.Collapsed.Contains(id) ? [.. options.Collapsed.Where(x => x != id)] : [.. options.Collapsed, id]);

        public void Move(int first, int last)
        {
            var differing = gantt.Snapshot.DifferingFrom(layout.Snapshot);
            var next = layout.IsFor(gantt.Snapshot, options) ? layout : layout.After(gantt.Snapshot, options, differing);
            var same = ReferenceEquals(next, layout) || next.SameRows(layout);
            layout = next;
            Window = (Math.Min(first, Math.Max(0, layout.Count - 1)), Math.Min(last, layout.Count - 1));
            blocks.MoveTo(layout, Window.First, Window.Last, same, differing, true);
        }
    }
}
