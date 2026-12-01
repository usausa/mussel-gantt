# MusselGantt - Gantt chart for Blazor

[![NuGet](https://img.shields.io/nuget/v/MusselGantt.svg)](https://www.nuget.org/packages/MusselGantt/)
[![NuGet](https://img.shields.io/nuget/v/MusselGantt.Core.svg?label=MusselGantt.Core)](https://www.nuget.org/packages/MusselGantt.Core/)
[![Demo](https://img.shields.io/badge/demo-WebAssembly-blue.svg)](https://usausa.github.io/mussel-gantt/)

## 🐚 What is this?

A Gantt chart for Blazor, made to be built into applications.  
Tasks are typed into a table as in a spreadsheet and moved by dragging their bars on the timeline.  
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
        var start = new DateOnly(2026, 11, 2);
        var gantt = new Gantt();
        gantt.Add(new GanttTask { Id = "design", Name = "Design", Start = start, Finish = start.AddDays(4) });
        gantt.Add(new GanttTask { Id = "build", Name = "Build", Start = start, Finish = start.AddDays(2) });
        gantt.Connect(new GanttDependency { PredecessorId = "design", SuccessorId = "build" });
        gantt.ClearHistory();
        return gantt;
    }

    private void OnTaskChanged(GanttTaskChangedEventArgs e) => Console.WriteLine(string.Join(", ", e.TaskIds));
}
```

Connecting the tasks pushes `Build` after `Design`, and dragging a bar or typing a date pushes it again.  
The gantt works without a view as well: `gantt.Snapshot.Violations` lists the dependencies that are not kept, and `gantt.ToJson()` and `gantt.LoadJson(json)` save and load it.  
The `Example` project shows the main features on Server and WebAssembly: a basic schedule with editing and export, a large schedule, and the colors with sample styles by condition.  

## 🎨 Look

| Part | Detail |
|---|---|
| Theme | CSS variables shared with the Mussel family (`--mussel-primary-text`, `--mussel-grid-line` and more), `--mussel-gantt-*` for the gantt, and the dark `mussel-dark` |
| Colors | By group, by task or by resource, with automatic colors from a palette, a legend made by the app, and styles chosen by classes from a function and task states |
| Bars | Bars with their progress, groups, milestones, dots for one-day tasks, dashed manual tasks, stripes on late tasks, labels beside them, a baseline over each bar and deadlines |
| Timeline | Two levels of scale from years to days, non-working days, today, the status date, the progress line, date markers and periods, the task path, and the critical path with slack |
| Table | Columns that can be resized, hidden and frozen, row or WBS numbers, indentation, a total row, and columns of slack, baseline dates, variances and deadlines |

## ✅ Supported features

| Category | Detail |
|---|---|
| **Model** | Tasks with deadlines, groups, milestones, the four dependency types with lags in working or calendar days, resources, calendars with non-working days, typed data, undo and redo, JSON with versions, and comparison with a kept snapshot as a baseline |
| **Scheduling** | Pushing successors, group totals, automatic and manual tasks, violations, cycle checks, delays against the status date or today, the critical path with slack, variances from a baseline, and missed deadlines |
| **Table input** | Typing as in MusselSheet, with dates, durations, predecessors, resources and progress read in each language, the empty row for new tasks, paste, Ctrl+D and Ctrl+Enter, and IME |
| **Timeline** | Dragging bars to move them, to change the start, the finish and the progress, drawing new tasks, and drawing and reconnecting dependencies |
| **Commands** | A registry of commands with keys for toolbars and menus of the app, and a context menu |
| **Commit** | Optimistic or waiting commits, rules, events before and after each change that the app can cancel, and reasons for refusals |
| **Export** | SVG, PNG and JPEG, with the table and every row |
| **Accessibility** | Keyboard operation through the table, a tree grid for screen readers, announced results and forced colors (high contrast) |
| **Touch** | Pan, pinch zoom and long press to drag |
| **Languages** | English and Japanese built in, others as data of the same shape |
| **Hosting** | Interactive Server, WebAssembly (also trimmed) and Auto; the core also runs without UI and with Native AOT |

## 📏 Size

The view draws only the rows and days on the screen. Measured on the large schedule of the Example at 1280×800, as the 95th percentile of the frame time:  

| | Server | WebAssembly (published) |
|---|---|---|
| Wheel scrolling, 1,000 / 10,000 tasks | 2.6 / 2.8 ms | 2.6 / 2.7 ms |
| Fast scrolling, 1,000 / 10,000 tasks | 2.7 / 2.4 ms | 14.5 / 16.0 ms |
| Zooming, 1,000 / 10,000 tasks | 11.4 / 11.1 ms | 12.4 / 13.4 ms |
| Dragging a bar, 1,000 / 10,000 tasks | 1.8 / 1.8 ms | 1.8 / 1.8 ms |

A commit with WebAssembly takes 60 to 85 ms with 1,000 tasks and about 310 ms with 10,000 tasks without AOT. With WebAssembly and schedules of thousands of tasks or large screens, publish with AOT (`RunAOTCompilation`).  

## 📖 API

See the [API reference](Document/API.md) and the [specification](Document/SPEC.md).  

## 🌊 Mussel family

- [MusselChart](https://github.com/usausa/mussel-chart) - Charts
- [MusselSheet](https://github.com/usausa/mussel-sheet) - Input sheet
- [MusselCalendar](https://github.com/usausa/mussel-calendar) - Calendar
- [MusselDiagram](https://github.com/usausa/mussel-diagram) - Diagram editor
- [MusselGantt](https://github.com/usausa/mussel-gantt) - Gantt chart
