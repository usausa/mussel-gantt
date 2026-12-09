namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class ColorTests
{
    private static readonly GanttTaskColor TaskDefault = new(GanttColorKind.TaskDefault);

    private static readonly GanttTaskColor GroupDefault = new(GanttColorKind.GroupDefault);

    [Fact]
    public void GroupsOfTheAutoLevelTakeThePaletteInOrder()
    {
        var colors = Groups().Snapshot.GetColors(GanttColorMode.Group, 0, 8);

        Assert.Equal(Palette(0), colors["g1"]);
        Assert.Equal(Palette(0), colors["a"]);
        Assert.Equal(Color("red"), colors["b"]);
        Assert.Equal(Color("#123456"), colors["g2"]);
        Assert.Equal(Color("#123456"), colors["c"]);
        Assert.Equal(Palette(1), colors["g3"]);
        Assert.Equal(Palette(1), colors["h"]);
        Assert.Equal(Palette(1), colors["d"]);
        Assert.Equal(TaskDefault, colors["e"]);
    }

    [Fact]
    public void ThePaletteStartsAgainAfterItsLastColor()
    {
        var gantt = Create(Task("g1", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g1"), Task("g2", Nov(2), Nov(2)), Task("b", Nov(2), Nov(2), "g2"), Task("g3", Nov(2), Nov(2)), Task("c", Nov(2), Nov(2), "g3"));

        var colors = gantt.Snapshot.GetColors(GanttColorMode.Group, 0, 2);

        Assert.Equal(Palette(0), colors["g1"]);
        Assert.Equal(Palette(1), colors["g2"]);
        Assert.Equal(Palette(0), colors["g3"]);
    }

    [Fact]
    public void DeeperAutoLevelsLeaveUpperGroupsWithTheDefault()
    {
        var colors = Groups().Snapshot.GetColors(GanttColorMode.Group, 1, 8);

        Assert.Equal(GroupDefault, colors["g1"]);
        Assert.Equal(TaskDefault, colors["a"]);
        Assert.Equal(GroupDefault, colors["g3"]);
        Assert.Equal(Palette(0), colors["h"]);
        Assert.Equal(Palette(0), colors["d"]);
    }

    [Fact]
    public void TaskModeOnlyInheritsColorsOfTasks()
    {
        var colors = Groups().Snapshot.GetColors(GanttColorMode.Task, 0, 8);

        Assert.Equal(GroupDefault, colors["g1"]);
        Assert.Equal(TaskDefault, colors["a"]);
        Assert.Equal(Color("red"), colors["b"]);
        Assert.Equal(Color("#123456"), colors["c"]);
        Assert.Equal(GroupDefault, colors["h"]);
        Assert.Equal(TaskDefault, colors["d"]);
    }

    [Fact]
    public void ResourceModeUsesTheFirstResource()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "r1", Color = "#00aa00" });
        gantt.Add(new GanttResource { Id = "r2" });
        gantt.Add(new GanttResource { Id = "r3" });
        gantt.Add(Task("x", Nov(2), Nov(2)) with { Assignments = [new("r2"), new("r1")] });
        gantt.Add(Task("y", Nov(2), Nov(2)) with { Assignments = [new("r1")] });
        gantt.Add(Task("z", Nov(2), Nov(2)));
        gantt.Add(Task("w", Nov(2), Nov(2)) with { Color = "blue", Assignments = [new("r1")] });
        gantt.Add(Task("g", Nov(2), Nov(2)) with { Assignments = [new("r3")] });
        gantt.Add(Task("v", Nov(2), Nov(2), "g") with { Assignments = [new("r3")] });

        var colors = gantt.Snapshot.GetColors(GanttColorMode.Resource, 0, 8);

        Assert.Equal(Palette(0), colors["x"]);
        Assert.Equal(Color("#00aa00"), colors["y"]);
        Assert.Equal(TaskDefault, colors["z"]);
        Assert.Equal(Color("blue"), colors["w"]);
        Assert.Equal(GroupDefault, colors["g"]);
        Assert.Equal(Palette(1), colors["v"]);
        Assert.Equal(Palette(1), gantt.Snapshot.GetResourceColors(8)["r3"]);
    }

    private static GanttTaskColor Palette(int index) => new(GanttColorKind.Palette, null, index);

    private static GanttTaskColor Color(string color) => new(GanttColorKind.Color, color);

    private static Gantt Groups() => Create(
        Task("g1", Nov(2), Nov(2)),
        Task("a", Nov(2), Nov(2), "g1"),
        Task("b", Nov(2), Nov(2), "g1") with { Color = "red" },
        Task("g2", Nov(2), Nov(2)) with { Color = "#123456" },
        Task("c", Nov(2), Nov(2), "g2"),
        Task("g3", Nov(2), Nov(2)),
        Task("h", Nov(2), Nov(2), "g3"),
        Task("d", Nov(2), Nov(2), "h"),
        Task("e", Nov(2), Nov(2)));
}
