namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class RecordEqualityTests
{
    [Fact]
    public void TasksCompareTheirAssignmentsByContent()
    {
        var task = Task("t", Nov(2), Nov(3)) with { ResourceIds = ["a", "b"] };
        var copy = task with { ResourceIds = ["a", "b"] };

        Assert.Equal(task, copy);
        Assert.Equal(task.GetHashCode(), copy.GetHashCode());
        Assert.NotEqual(task, task with { ResourceIds = ["b", "a"] });
        Assert.NotEqual(task, task with { Name = "other" });
        Assert.NotEqual(task, task with { Deadline = Nov(4) });
        Assert.NotEqual(task, task with { Constraint = new GanttConstraint(GanttConstraintType.MustStartOn, Nov(2)) });
        Assert.NotEqual(task, task with { Mode = GanttTaskMode.AsSoonAsPossible });
        Assert.NotEqual(task, task with { Data = new object() });
    }

    [Fact]
    public void MissingAssignmentsEqualEmptyOnes()
    {
        var task = Task("t", Nov(2), Nov(3));
        var missing = task with { ResourceIds = default };

        Assert.Equal(task, missing);
        Assert.Equal(task.GetHashCode(), missing.GetHashCode());
    }

    [Fact]
    public void CalendarsCompareTheirDaysByContent()
    {
        var calendar = new GanttCalendar { Days = [new GanttCalendarDay { Date = Nov(3), Kind = GanttDayKind.NonWorking, Name = "Culture Day" }] };
        var copy = new GanttCalendar { Days = [new GanttCalendarDay { Date = Nov(3), Kind = GanttDayKind.NonWorking, Name = "Culture Day" }] };

        Assert.Equal(calendar, copy);
        Assert.Equal(calendar.GetHashCode(), copy.GetHashCode());
        Assert.Equal(GanttCalendar.Default, new GanttCalendar());
        Assert.NotEqual(calendar, calendar with { NonWorkingDays = [DayOfWeek.Sunday] });
        Assert.NotEqual(calendar, calendar with { Days = [] });
    }
}
