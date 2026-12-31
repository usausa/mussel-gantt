namespace MusselGantt;

using System.Globalization;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private static readonly string[][] TaskItems =
    [
        [GanttCommands.Cut, GanttCommands.Copy, GanttCommands.Paste],
        [GanttCommands.InsertTask, GanttCommands.InsertSuccessor, GanttCommands.InsertPredecessor, GanttCommands.Delete],
        [GanttCommands.Indent, GanttCommands.Outdent],
        [GanttCommands.Link, GanttCommands.Unlink],
        [GanttCommands.TaskPath, GanttCommands.CriticalPath, GanttCommands.Baseline, GanttCommands.ChangePreview],
        [GanttCommands.TaskInformation]
    ];

    private static readonly string[][] DependencyItems =
    [
        [GanttCommands.EditDependency, GanttCommands.Delete]
    ];

    [Parameter]
    public EventCallback<GanttMenuItemClickedEventArgs> MenuItemClicked { get; set; }

    [Parameter]
    public EventCallback<GanttElementPointerEventArgs> ElementClicked { get; set; }

    [Parameter]
    public EventCallback<GanttElementPointerEventArgs> ElementDoubleClicked { get; set; }

    internal async Task<List<ScriptMenuEntry>> MenuAsync(string kind, string? columnId, GanttSelection? selection)
    {
        if (selection is not null)
        {
            await SetSelectionAsync(Normalize(selection)).ConfigureAwait(true);
        }

        Commands.Refresh();
        var options = Gantt.EffectiveOptions;
        var hidden = options.Menu.Hidden;
        var entries = new List<ScriptMenuEntry>();
        var builtIn = kind switch
        {
            "dependency" => DependencyItems,
            "column" => [],
            _ => TaskItems
        };
        foreach (var group in builtIn)
        {
            AddGroup(entries, group.Where(x => !hidden.Contains(x) && ((baselines.Length > 0) || !String.Equals(x, GanttCommands.Baseline, StringComparison.Ordinal))).Select(x => Entry(x, null, null)));
        }

        if (ShowsTable && (kind is "column" or "cell"))
        {
            var column = columnId ?? Selection.ActiveColumnId;
            AddGroup(entries, ColumnEntries(GanttCommands.SortAscending, GanttCommands.SortDescending, GanttCommands.ClearSort));
            AddGroup(entries, ColumnEntries(GanttCommands.FreezeColumns, GanttCommands.UnfreezeColumns));
            var items = new List<ScriptMenuEntry>();
            if (!hidden.Contains(GanttCommands.HideColumn) && (column is not null))
            {
                items.Add(Entry(GanttCommands.HideColumn, column, null));
            }

            if (!hidden.Contains(GanttCommands.ShowColumn))
            {
                var format = options.Text(CultureInfo.CurrentUICulture, static x => x.ShowColumnFormat);
                foreach (var hiddenColumn in columns.Where(static x => !x.Visible && (x.Kind != GanttColumnKind.Number)))
                {
                    items.Add(Entry(GanttCommands.ShowColumn, hiddenColumn.Id, MusselGanttOptions.Fill(format.Length > 0 ? format : "{0}", HeaderText(hiddenColumn))));
                }
            }

            AddGroup(entries, items);

            IEnumerable<ScriptMenuEntry> ColumnEntries(params string[] names) =>
                column is null ? [] : names.Where(x => !hidden.Contains(x)).Select(x => Entry(x, column, null));
        }

        AddGroup(entries, options.Menu.Items.Where(x => !hidden.Contains(x.Name)).Select(x => new ScriptMenuEntry(x.Name, x.TextFor(CultureInfo.CurrentUICulture), null, true, null)));
        return entries;
    }

    internal async Task OnMenuItemAsync(string name, string? argument, GanttSelection? selection)
    {
        if (selection is not null)
        {
            await SetSelectionAsync(Normalize(selection)).ConfigureAwait(true);
        }

        if (Commands.TryGet(name, out _) && !Gantt.EffectiveOptions.Menu.Items.Any(x => String.Equals(x.Name, name, StringComparison.Ordinal)))
        {
            await ExecuteFromScriptAsync(name, null, argument).ConfigureAwait(true);
            return;
        }

        await MenuItemClicked.InvokeAsync(new GanttMenuItemClickedEventArgs(name, Selection)).ConfigureAwait(true);
    }

    internal Task OnElementPointerAsync(bool doubleClick, GanttElementKind kind, string? taskId, GanttDependencyKey? dependency, long? day, bool shift, bool ctrl, bool alt, bool meta)
    {
        var date = day is { } value ? TimeAt(value) : (DateTime?)null;
        var args = new GanttElementPointerEventArgs(kind, taskId, dependency, date, shift, ctrl, alt, meta);
        return (doubleClick ? ElementDoubleClicked : ElementClicked).InvokeAsync(args);
    }

    private static void AddGroup(List<ScriptMenuEntry> entries, IEnumerable<ScriptMenuEntry> group)
    {
        var first = true;
        foreach (var entry in group)
        {
            if (first && (entries.Count > 0))
            {
                entries.Add(new ScriptMenuEntry(string.Empty, string.Empty, null, false, null));
            }

            first = false;
            entries.Add(entry);
        }
    }

    private ScriptMenuEntry Entry(string name, string? argument, string? label)
    {
        var command = Commands[name];
        var context = new GanttCommandContext(this, Selection, argument);
        var enabled = command.Evaluate(context);
        return new ScriptMenuEntry(name, label ?? command.DisplayName ?? name, command.Keys.Count > 0 ? KeyText(command.Keys[0]) : null, enabled, argument, command.GetIsChecked?.Invoke(context));
    }

    private static string KeyText(string key)
    {
        var plus = key.AsSpan().LastIndexOf('+');
        var last = plus < 0 ? key : key[(plus + 1)..];
        var text = last switch
        {
            "ArrowLeft" => "←",
            "ArrowUp" => "↑",
            "ArrowRight" => "→",
            "ArrowDown" => "↓",
            "Plus" => "+",
            "Minus" => "-",
            "Multiply" => "*",
            _ => last
        };
        return plus < 0 ? text : String.Concat(key.AsSpan(0, plus + 1), text);
    }
}
