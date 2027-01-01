namespace MusselGantt;

using System.Diagnostics.CodeAnalysis;

public static class GanttCommands
{
    public const string Undo = nameof(Undo);

    public const string Redo = nameof(Redo);

    public const string Cut = nameof(Cut);

    public const string Copy = nameof(Copy);

    public const string Paste = nameof(Paste);

    public const string InsertTask = nameof(InsertTask);

    public const string InsertSuccessor = nameof(InsertSuccessor);

    public const string InsertPredecessor = nameof(InsertPredecessor);

    public const string Delete = nameof(Delete);

    public const string Indent = nameof(Indent);

    public const string Outdent = nameof(Outdent);

    public const string MoveUp = nameof(MoveUp);

    public const string MoveDown = nameof(MoveDown);

    public const string Link = nameof(Link);

    public const string Unlink = nameof(Unlink);

    public const string SetAuto = nameof(SetAuto);

    public const string SetManual = nameof(SetManual);

    public const string Expand = nameof(Expand);

    public const string Collapse = nameof(Collapse);

    public const string ExpandAll = nameof(ExpandAll);

    public const string CollapseAll = nameof(CollapseAll);

    public const string ExpandToLevel = nameof(ExpandToLevel);

    public const string TaskInformation = nameof(TaskInformation);

    public const string MoveEarlier = nameof(MoveEarlier);

    public const string MoveLater = nameof(MoveLater);

    public const string MoveBy = nameof(MoveBy);

    public const string EndEarlier = nameof(EndEarlier);

    public const string EndLater = nameof(EndLater);

    public const string ZoomIn = nameof(ZoomIn);

    public const string ZoomOut = nameof(ZoomOut);

    public const string ResetZoom = nameof(ResetZoom);

    public const string ZoomToFit = nameof(ZoomToFit);

    public const string ScrollToToday = nameof(ScrollToToday);

    public const string ScrollToTask = nameof(ScrollToTask);

    public const string ScrollToFirstBar = nameof(ScrollToFirstBar);

    public const string ScrollToStart = nameof(ScrollToStart);

    public const string ScrollToEnd = nameof(ScrollToEnd);

    public const string SelectAll = nameof(SelectAll);

    public const string Reschedule = nameof(Reschedule);

    public const string EditDependency = nameof(EditDependency);

    public const string HideColumn = nameof(HideColumn);

    public const string ShowColumn = nameof(ShowColumn);

    public const string SortAscending = nameof(SortAscending);

    public const string SortDescending = nameof(SortDescending);

    public const string ReapplySort = nameof(ReapplySort);

    public const string ClearSort = nameof(ClearSort);

    public const string FreezeColumns = nameof(FreezeColumns);

    public const string UnfreezeColumns = nameof(UnfreezeColumns);

    public const string TaskPath = nameof(TaskPath);

    public const string CriticalPath = nameof(CriticalPath);

    public const string Baseline = nameof(Baseline);

    public const string SaveBaseline = nameof(SaveBaseline);

    public const string SaveSelectedBaseline = nameof(SaveSelectedBaseline);

    public const string ChangePreview = nameof(ChangePreview);

    public const string ReapplyFilter = nameof(ReapplyFilter);

    public const string ClearFilter = nameof(ClearFilter);

    public const string ResourceView = nameof(ResourceView);
}

public sealed class GanttCommandContext
{
    internal GanttCommandContext(MusselGanttView view, GanttSelection selection, object? argument)
    {
        View = view;
        Selection = selection;
        Argument = argument;
    }

    public MusselGanttView View { get; }

    public Gantt Gantt => View.Gantt;

    public GanttSelection Selection { get; }

    public object? Argument { get; }
}

public sealed class GanttCommand
{
    private Func<GanttCommandContext, bool>? appCanExecute;

    private IReadOnlyList<string> keys = [];

    public required string Name { get; init; }

    public string? DisplayName { get => field ?? DefaultName?.Invoke(Name); init; }

    public IReadOnlyList<string> Keys { get => keys; init => keys = value; }

    public bool IsEnabled { get; internal set; }

    public bool IsChecked { get; internal set; }

    public Func<GanttCommandContext, bool>? CanExecute { get; init; }

    public Func<GanttCommandContext, bool>? GetIsChecked { get; init; }

    public required Func<GanttCommandContext, Task> Execute { get; init; }

    internal bool Local { get; init; }

    internal bool Places { get; init; }

    internal Func<string, string>? DefaultName { get; init; }

    internal Func<GanttCommandContext, Task>? Replacement { get; set; }

    internal bool RunsLocally => Local && (Replacement is null) && (appCanExecute is null);

    internal void ReplaceKeys(IReadOnlyList<string> value) => keys = value;

    internal void AddCanExecute(Func<GanttCommandContext, bool> canExecute) => appCanExecute = canExecute;

    internal bool Evaluate(GanttCommandContext context) =>
        (CanExecute?.Invoke(context) ?? true) && (appCanExecute?.Invoke(context) ?? true);

    internal Task RunAsync(GanttCommandContext context) => (Replacement ?? Execute)(context);
}

public sealed class GanttCommandRegistry
{
    private static readonly string[] KeyNames =
    [
        "Enter", "Tab", "Space", "Backspace", "Delete", "Insert", "Home", "End", "PageUp", "PageDown",
        "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Plus", "Minus", "Multiply", "Escape", "ContextMenu"
    ];

    private readonly List<GanttCommand> commands = [];

    private readonly Func<GanttSelection?, object?, GanttCommandContext> createContext;

    internal GanttCommandRegistry(Func<GanttSelection?, object?, GanttCommandContext> createContext)
    {
        this.createContext = createContext;
    }

    public event EventHandler? Changed;

    public IReadOnlyList<GanttCommand> All => commands;

    public GanttCommand this[string name] => TryGet(name, out var command) ? command : throw new KeyNotFoundException($"The command '{name}' is not registered.");

    public bool TryGet(string name, [NotNullWhen(true)] out GanttCommand? command)
    {
        command = commands.Find(x => String.Equals(x.Name, name, StringComparison.Ordinal));
        return command is not null;
    }

    public void Add(GanttCommand command)
    {
        if (TryGet(command.Name, out var existing))
        {
            commands.Remove(existing);
        }

        var keys = command.Keys;
        command.ReplaceKeys([]);
        commands.Add(command);
        SetKeys(command.Name, keys);
        Refresh();
    }

    public bool Remove(string name)
    {
        if (!TryGet(name, out var command))
        {
            return false;
        }

        commands.Remove(command);
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void SetKeys(string name, IEnumerable<string> keys)
    {
        var command = this[name];
        string[] list = [.. keys.Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase)];
        foreach (var other in commands)
        {
            if (!ReferenceEquals(other, command) && other.Keys.Any(x => list.Contains(x, StringComparer.OrdinalIgnoreCase)))
            {
                other.ReplaceKeys([.. other.Keys.Where(x => !list.Contains(x, StringComparer.OrdinalIgnoreCase))]);
            }
        }

        command.ReplaceKeys(list);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetCanExecute(string name, Func<GanttCommandContext, bool> canExecute)
    {
        this[name].AddCanExecute(canExecute);
        Refresh();
    }

    public void SetExecute(string name, Func<GanttCommandContext, Task> execute)
    {
        this[name].Replacement = execute;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task ExecuteAsync(string name, object? argument = null)
    {
        if (TryGet(name, out var command) && command.Places)
        {
            await Task.Yield();
        }

        await ExecuteCoreAsync(name, null, argument).ConfigureAwait(true);
    }

    internal Task ExecuteForSelectionAsync(string name, GanttSelection selection, object? argument) => ExecuteCoreAsync(name, selection, argument);

    private async Task ExecuteCoreAsync(string name, GanttSelection? selection, object? argument)
    {
        if (!TryGet(name, out var command))
        {
            return;
        }

        var context = createContext(selection, argument);
        if (command.Evaluate(context))
        {
            await command.RunAsync(context).ConfigureAwait(true);
        }
    }

    internal void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);

    internal void Register(GanttCommand command)
    {
        commands.Add(command);
        var keys = command.Keys;
        command.ReplaceKeys([]);
        SetKeys(command.Name, keys);
    }

    internal void Refresh()
    {
        var context = createContext(null, null);
        var changed = false;
        foreach (var command in commands)
        {
            var enabled = command.Evaluate(context);
            var isChecked = command.GetIsChecked?.Invoke(context) ?? false;
            if ((enabled != command.IsEnabled) || (isChecked != command.IsChecked))
            {
                command.IsEnabled = enabled;
                command.IsChecked = isChecked;
                changed = true;
            }
        }

        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private static string Normalize(string key)
    {
        var entries = key.Split('+', StringSplitOptions.TrimEntries);
        string[] parts = [.. entries.Where(static x => x.Length > 0)];
        if ((entries.Length >= 2) && (entries[^1].Length == 0) && (entries[^2].Length == 0))
        {
            parts = [.. parts, "+"];
        }

        if (parts.Length == 0)
        {
            return key;
        }

        var (ctrl, alt, shift) = (false, false, false);
        var others = new List<string>();
        foreach (var modifier in parts.AsSpan(0, parts.Length - 1))
        {
            switch (modifier.ToUpperInvariant())
            {
                case "CTRL" or "CONTROL" or "META" or "CMD":
                    ctrl = true;
                    break;
                case "ALT":
                    alt = true;
                    break;
                case "SHIFT":
                    shift = true;
                    break;
                default:
                    others.Add(modifier + "+");
                    break;
            }
        }

        return String.Concat(others) + (ctrl ? "Ctrl+" : string.Empty) + (alt ? "Alt+" : string.Empty) + (shift ? "Shift+" : string.Empty) + NameOf(parts[^1], ctrl);
    }

    private static string NameOf(string name, bool ctrl)
    {
        switch (name)
        {
            case "+":
                return "Plus";
            case "-":
                return "Minus";
            case "=" when ctrl:
                return "Plus";
            case "_" when ctrl:
                return "Minus";
        }

        if (name.Length == 1)
        {
            return name.ToUpperInvariant();
        }

        foreach (var known in KeyNames)
        {
            if (String.Equals(known, name, StringComparison.OrdinalIgnoreCase))
            {
                return known;
            }
        }

        return (name[0] == 'f') && !name.AsSpan(1).ContainsAnyExceptInRange('0', '9') ? String.Concat("F", name.AsSpan(1)) : name;
    }
}
