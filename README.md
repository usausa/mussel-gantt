# MusselGantt - Gantt chart for Blazor

[![NuGet](https://img.shields.io/nuget/v/MusselGantt.svg)](https://www.nuget.org/packages/MusselGantt/)
[![NuGet](https://img.shields.io/nuget/v/MusselGantt.Core.svg?label=MusselGantt.Core)](https://www.nuget.org/packages/MusselGantt.Core/)
[![Demo](https://img.shields.io/badge/demo-WebAssembly-blue.svg)](https://usausa.github.io/mussel-gantt/)

## 🐚 What is this?

A Gantt chart for Blazor, made to be built into applications.  
Tasks are typed into a table as in a spreadsheet and moved by dragging their bars on the timeline.  
The resource view lists the tasks under the people and teams who do them, with their loads.  
The schedule itself is in `MusselGantt.Core`, without UI, so a server can build, check and save schedules too.  

| ✏️ Table input | 🎨 Colors | 🌙 Dark theme |
|:-:|:-:|:-:|
| <img src="Document/input.png" width="240" /> | <img src="Document/colors.png" width="240" /> | <img src="Document/dark.png" width="240" /> |

## 🚀 Quick Start

Link the stylesheet in the page head.  

```html
<link rel="stylesheet" href="_content/MusselGantt/MusselGantt.css" />
```

Create a `Gantt` and show it in an interactive component. The view fills the height of its parent.  

```razor
@page "/"
@using MusselGantt

<div style="height: 480px">
    <MusselGanttView Gantt="gantt" TaskChanged="OnTaskChanged" />
</div>

@code {
    private readonly Gantt gantt = CreateGantt();

    private static Gantt CreateGantt()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttTask { Id = "design", Name = "Design", Start = new DateTime(2026, 11, 2, 8, 0, 0), Finish = new DateTime(2026, 11, 6, 17, 0, 0) });
        gantt.Add(new GanttTask { Id = "build", Name = "Build", Start = new DateTime(2026, 11, 2, 8, 0, 0), Finish = new DateTime(2026, 11, 4, 17, 0, 0) });
        gantt.Connect(new GanttDependency { PredecessorId = "design", SuccessorId = "build" });
        gantt.ClearHistory();
        return gantt;
    }

    private void OnTaskChanged(GanttTaskChangedEventArgs e) => Console.WriteLine(string.Join(", ", e.TaskIds));
}
```

Times are wall-clock `DateTime` values, and a task of whole days runs from the start to the end of the working time of the calendar (8:00 to 17:00 by default).  
Connecting the tasks pushes `Build` after `Design`, and dragging a bar or typing a date pushes it again.  
The gantt works without a view as well: `gantt.Snapshot.Violations` lists the dependencies that are not kept, and `gantt.ToJson()` and `gantt.LoadJson(json)` save and load it.  
The `Example` project shows the main features on Server and WebAssembly: a basic schedule with editing and export, a large schedule with a search box, the colors with sample styles by condition, binding to objects of the app and refusing changes past a due date, the resource view of two teams, a day of work at the hour precision with a choice of snapping steps, and lists of work and people to drop onto the schedule.  

## 🎨 Look

| Part | Detail |
|---|---|
| Theme | CSS variables shared with the Mussel family (`--mussel-primary-text`, `--mussel-grid-line` and more), `--mussel-gantt-*` for the gantt, and the dark `mussel-dark` |
| Colors | By group, by task or by resource, with automatic colors from a palette, a legend made by the app, and styles of bars, rows and dependency lines chosen by classes from functions and task states |
| Bars | Bars with their progress, groups, milestones, dots for one-day tasks, dashed manual tasks, stripes on late tasks, labels beside them, up to three baselines over each bar, the tasks of closed groups drawn over their bars, deadlines and constraint marks |
| Timeline | Two levels of scale from years, also fiscal years, to days, and to hours and 15 minutes at the hour precision, non-working days and hours, shaded or with the days hidden, the days off of other calendars in their rows, today, the status date, the progress line, date markers and periods, the task path, the critical path with slack, and indicators for bars and linked tasks out of view |
| Resource view | Resources and teams as rows with their tasks under them, the unassigned tasks, bars stacked in collapsed rows, the load by the unit of the scale, and overallocation in red |
| Table | Columns that can be resized, sorted, hidden and frozen, row numbers, WBS numbers or WBS codes, indentation, headings with counts, a total row, and columns of slack, baseline dates, variances, deadlines and constraints |

## ✅ Supported features

| Category | Detail |
|---|---|
| **Model** | Tasks with times, deadlines and constraints, groups, milestones, the four dependency types with lags in working days, calendar days, hours, minutes, weeks, months or percent of the predecessor, resources in teams with maximum units, assignments with units, named calendars with working times by the day of the week and by date, a base calendar, calendars of tasks and resources, typed data, undo and redo, JSON with versions, comparison with a kept snapshot as a baseline, updating a baseline for chosen tasks only, and binding to lists of objects of the app, written back at once and following their notifications |
| **Scheduling** | Durations and lags in working time counted by the calendars of each task and its resources, pushing successors, group totals, automatic and manual tasks, tasks that start as soon or as late as possible, planning from the start or from the finish, date constraints that push, stop pushes or fix a date, violations, cycle checks, delays against the status date or today, the critical path with slack, variances from a baseline, missed deadlines, and the loads of resources and teams with overallocation |
| **Table input** | Typing as in MusselSheet, with dates and times, durations in days, hours and minutes, predecessors, resources with units, calendars and progress read in each language, the empty row for new tasks, paste, Ctrl+D and Ctrl+Enter, the fill handle continuing numbers, dates and predecessors down the rows, and IME |
| **Rows** | Collapsing groups, filtering by a function of the app with the ancestors kept, sorting by a column, grouping under headings a function of the app gives, dragging the numbers of selected rows to reorder them, inserting linked successors and predecessors, and keeping the links of a sequence while its rows are inserted, moved and deleted (`AutoLinkEnabled`) |
| **Timeline** | Dragging bars to move them, also several selected ones together, to change the start, the finish and the progress, with the tasks they push shown before the release, snapping to working days, to working hours at the hour precision, or to steps the app sets, such as 15 minutes, weeks or months, drawing new tasks, dropping rows of a list of the app (`MusselGanttDragSource`) to add tasks, also onto the rows of people in the resource view, dropping people of a list (`MusselGanttResourceDragSource`) on tasks to assign them, drawing and reconnecting dependencies, also only of the types the app allows, labels with the type and the lag on their lines, and indicators at the edges for bars out of view |
| **Resource view** | Switching from the task view, a tree of teams and people, tasks with several resources under each of them, editing cells and dragging bars as in the task view, and dragging bars up and down to change the resource |
| **Commands** | A registry of commands with keys for toolbars and menus of the app, and a context menu |
| **Commit** | Optimistic or waiting commits, rules, functions of the app that correct tasks before they push others and that refuse changes with a reason, also during a drag, a preview of the tasks a change will move that waits for the user, events before and after each change that the app can cancel, and reasons for refusals |
| **Export** | SVG, PNG and JPEG, with the table and every shown row, also of the resource view |
| **Accessibility** | Keyboard operation through the table, a tree grid for screen readers, announced results and forced colors (high contrast) |
| **Touch** | Pan, pinch zoom and long press to drag |
| **Languages** | English and Japanese built in, others as data of the same shape |
| **Hosting** | Interactive Server, WebAssembly (also trimmed) and Auto; the core also runs without UI and with Native AOT |

## 📖 API

See the [API reference](Document/API.md) and the [specification](Document/SPEC.md).  

## 🌊 Mussel family

- [MusselChart](https://github.com/usausa/mussel-chart) - Charts
- [MusselSheet](https://github.com/usausa/mussel-sheet) - Input sheet
- [MusselCalendar](https://github.com/usausa/mussel-calendar) - Calendar
- [MusselDiagram](https://github.com/usausa/mussel-diagram) - Diagram editor
- [MusselGantt](https://github.com/usausa/mussel-gantt) - Gantt chart
