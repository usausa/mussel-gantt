namespace MusselGantt;

using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    [Parameter]
    public GanttValidationMode ValidationMode { get; set; }

    [Parameter]
    public EventCallback<GanttCellCommittingEventArgs> CellCommitting { get; set; }

    [Parameter]
    public EventCallback<GanttCellCommittedEventArgs> CellCommitted { get; set; }

    internal Task<ScriptCommitResult> CommitCellAsync(string? taskId, string columnId, string text, long startVersion, int rejectionsSeen, GanttSelection? selection)
    {
        var column = ShownColumn(columnId);
        if (column is null)
        {
            return Task.FromResult(new ScriptCommitResult(false, Gantt.Snapshot.Version, null, rejections));
        }

        return CommitCellsAsync([new CellWrite(taskId, 0, column, text)], startVersion, true, rejectionsSeen, selection);
    }

    internal Task<ScriptCommitResult> PasteCellsAsync(int row, string columnId, string[][] values, int rejectionsSeen, GanttSelection? selection)
    {
        var writes = new List<CellWrite>();
        var shown = viewColumns.Shown;
        var first = ColumnIndex(columnId);
        if (first < 0)
        {
            return Task.FromResult(new ScriptCommitResult(false, Gantt.Snapshot.Version, null, rejections));
        }

        var newRow = 0;
        for (var i = 0; i < values.Length; i++)
        {
            var target = row + i;
            var taskId = (target < layout.Count) && (layout[target] >= 0) ? snapshot.Tasks[layout[target]].Id : null;
            if ((taskId is null) && (target < layout.Count) && (layout[target] == RowLayout.TotalRow))
            {
                continue;
            }

            var index = taskId is null ? newRow++ : 0;
            for (var j = 0; (j < values[i].Length) && (first + j < shown.Count); j++)
            {
                writes.Add(new CellWrite(taskId, index, shown[first + j], values[i][j]));
            }
        }

        return CommitCellsAsync(writes, null, false, rejectionsSeen, selection);
    }

    internal Task<ScriptCommitResult> FillCellsAsync(int fromRow, int toRow, string fromColumn, string toColumn, string? text, int rejectionsSeen, GanttSelection? selection)
    {
        var writes = new List<CellWrite>();
        var rows = TaskRows(fromRow, toRow);
        var range = ColumnRange(fromColumn, toColumn);
        if (rows.Count == 0)
        {
            return Task.FromResult(new ScriptCommitResult(false, Gantt.Snapshot.Version, null, rejections));
        }

        foreach (var column in range)
        {
            var source = text ?? CellEditText(rows[0], column);
            foreach (var (id, _) in text is null ? rows.Skip(1) : rows)
            {
                writes.Add(new CellWrite(id, 0, column, source));
            }
        }

        return CommitCellsAsync(writes, null, false, rejectionsSeen, selection);
    }

    internal Task<ScriptCommitResult> ClearCellsAsync(int fromRow, int toRow, string fromColumn, string toColumn, int rejectionsSeen, GanttSelection? selection)
    {
        var writes = new List<CellWrite>();
        foreach (var column in ColumnRange(fromColumn, toColumn).Where(static x => x.Kind is GanttColumnKind.Name or GanttColumnKind.Predecessors or GanttColumnKind.Resources or GanttColumnKind.Notes or GanttColumnKind.Deadline))
        {
            foreach (var (id, _) in TaskRows(fromRow, toRow))
            {
                writes.Add(new CellWrite(id, 0, column, string.Empty));
            }
        }

        return CommitCellsAsync(writes, null, false, rejectionsSeen, selection);
    }

    internal string CopyCells(int fromRow, int toRow, string fromColumn, string toColumn)
    {
        var range = ColumnRange(fromColumn, toColumn);
        var builder = new StringBuilder();
        for (var row = Math.Min(fromRow, toRow); row <= Math.Max(fromRow, toRow); row++)
        {
            var task = (row >= 0) && (row < layout.Count) && (layout[row] >= 0) ? snapshot.Tasks[layout[row]] : null;
            for (var i = 0; i < range.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append('\t');
                }

                builder.Append(Quote(task is null ? string.Empty : CellEditText((task.Id, layout[row]), range[i])));
            }

            builder.Append("\r\n");
        }

        return builder.ToString();
    }

    private static string Quote(string text) =>
        (text.AsSpan().IndexOfAny('\t', '\r', '\n') >= 0) || ((text.Length > 0) && (text[0] == '"')) ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : text;

    private static int Rank(GanttColumnKind kind) => kind switch
    {
        GanttColumnKind.Start => 1,
        GanttColumnKind.Finish => 2,
        GanttColumnKind.Duration => 3,
        _ => 0
    };

    private static bool CanWrite(bool group, GanttColumnKind kind, GanttTaskPermissions permissions) => kind switch
    {
        GanttColumnKind.Name or GanttColumnKind.Resources or GanttColumnKind.Mode or GanttColumnKind.Notes or GanttColumnKind.Deadline => (permissions & GanttTaskPermissions.Other) != 0,
        GanttColumnKind.Duration or GanttColumnKind.Start or GanttColumnKind.Finish => !group && ((permissions & GanttTaskPermissions.Dates) != 0),
        GanttColumnKind.Progress => !group && ((permissions & GanttTaskPermissions.Progress) != 0),
        GanttColumnKind.Predecessors => (permissions & GanttTaskPermissions.Dependencies) != 0,
        _ => false
    };

    private GanttColumn? ShownColumn(string id) => viewColumns.Shown.FirstOrDefault(x => String.Equals(x.Id, id, StringComparison.Ordinal));

    private int ColumnIndex(string id)
    {
        var shown = viewColumns.Shown;
        for (var i = 0; i < shown.Count; i++)
        {
            if (String.Equals(shown[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private List<GanttColumn> ColumnRange(string fromColumn, string toColumn)
    {
        var from = ColumnIndex(fromColumn);
        var to = ColumnIndex(toColumn);
        if ((from < 0) || (to < 0))
        {
            return [];
        }

        return [.. viewColumns.Shown.Skip(Math.Min(from, to)).Take(Math.Abs(to - from) + 1)];
    }

    private List<(string Id, int Row)> TaskRows(int fromRow, int toRow)
    {
        var list = new List<(string Id, int Row)>();
        for (var row = Math.Max(0, Math.Min(fromRow, toRow)); row <= Math.Min(layout.Count - 1, Math.Max(fromRow, toRow)); row++)
        {
            if (layout[row] >= 0)
            {
                list.Add((snapshot.Tasks[layout[row]].Id, layout[row]));
            }
        }

        return list;
    }

    private string CellEditText((string Id, int Row) target, GanttColumn column)
    {
        var task = snapshot.Tasks[target.Row];
        return column.Kind switch
        {
            GanttColumnKind.Number => TextFormats.Number(snapshot, task.Id, Numbering),
            GanttColumnKind.Name => task.Name,
            GanttColumnKind.Duration => DurationText(snapshot.DurationAt(target.Row)),
            GanttColumnKind.Start => EditDate(task.Start),
            GanttColumnKind.Finish => EditDate(task.Finish),
            GanttColumnKind.Predecessors => TextFormats.Predecessors(snapshot, task.Id, Numbering, language),
            GanttColumnKind.Resources => TextFormats.Resources(snapshot, task, language),
            GanttColumnKind.Progress => task.Progress.ToString(CultureInfo.InvariantCulture),
            GanttColumnKind.Mode => Gantt.EffectiveOptions.ModeName(task.Mode, uiCulture),
            GanttColumnKind.Notes => task.Notes ?? string.Empty,
            GanttColumnKind.Slack => CriticalPathOf().Path.GetSlack(task.Id) is { } days ? DurationText(days) : string.Empty,
            GanttColumnKind.BaselineStart => ComparisonOf()?.GetBaseline(task.Id) is { } baseline ? EditDate(baseline.Start) : string.Empty,
            GanttColumnKind.BaselineFinish => ComparisonOf()?.GetBaseline(task.Id) is { } baseline ? EditDate(baseline.Finish) : string.Empty,
            GanttColumnKind.StartVariance => ComparisonOf()?.GetVariance(task.Id) is { } variance ? TextFormats.Variance(variance.Start, language) : string.Empty,
            GanttColumnKind.FinishVariance => ComparisonOf()?.GetVariance(task.Id) is { } variance ? TextFormats.Variance(variance.Finish, language) : string.Empty,
            GanttColumnKind.Deadline => task.Deadline is { } deadline ? EditDate(deadline) : string.Empty,
            _ => string.Empty
        };
    }

    private async Task<ScriptCommitResult> CommitCellsAsync(IReadOnlyList<CellWrite> writes, long? startVersion, bool strict, int rejectionsSeen, GanttSelection? selection)
    {
        if (writes.Count == 0)
        {
            return new ScriptCommitResult(true, Gantt.Snapshot.Version, null, rejections);
        }

        List<GanttCellInput> applied = [];
        var unread = 0;
        string? created = null;
        var result = await CommitAsync(
            GanttOperation.Cell,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                applied = [];
                unread = 0;
                var plan = PlanCells(writes, startVersion, strict, applied, out unread, out created);
                return plan;
            },
            async changes =>
            {
                var args = new GanttCellCommittingEventArgs(applied, changes);
                await CellCommitting.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => CellCommitted.InvokeAsync(new GanttCellCommittedEventArgs(applied, changes))).ConfigureAwait(true);
        if (result.Accepted && (unread > 0))
        {
            var format = Gantt.EffectiveOptions.Text(CultureInfo.CurrentUICulture, static x => x.UnreadCellsFormat);
            result = result with { Reason = MusselGanttOptions.Fill(format.Length > 0 ? format : "{0}", unread.ToString(CultureInfo.InvariantCulture)) };
        }

        return result with { Id = created };
    }

    private CommitPlan PlanCells(IReadOnlyList<CellWrite> writes, long? startVersion, bool strict, List<GanttCellInput> applied, out int unread, out string? created)
    {
        unread = 0;
        created = null;
        var current = Gantt.Snapshot;
        if (ReadOnly)
        {
            return new CommitPlan(Reason(GanttReasonKind.NotAllowed), null, null);
        }

        if ((startVersion is { } version) && (writes[0].TaskId is { } staleId) && Stale(staleId, writes[0].Column.Kind, version))
        {
            return new CommitPlan(Reason(GanttReasonKind.Changed), null, null);
        }

        GanttReason? refused = null;
        var skipped = 0;
        var made = new List<string>();
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        GanttPreview preview;
        try
        {
            preview = Gantt.Preview(editor =>
            {
                var rows = new Dictionary<int, string>();
                foreach (var row in writes.GroupBy(static x => (x.TaskId, x.NewRow)))
                {
                    var id = row.Key.TaskId ?? (rows.TryGetValue(row.Key.NewRow, out var existing) ? existing : rows[row.Key.NewRow] = AddRowTask(editor, current, made));
                    foreach (var write in row.OrderBy(static x => Rank(x.Column.Kind)))
                    {
                        var task = editor.Find(id)!;
                        if (!CanWrite(editor.IsGroup(id), write.Column.Kind, PermissionsOf(task)))
                        {
                            if (strict)
                            {
                                refused = Reason(GanttReasonKind.NotAllowed);
                                return;
                            }

                            continue;
                        }

                        GanttReason? reason;
                        try
                        {
                            reason = WriteCell(editor, task, write.Column.Kind, write.Text, current, names, row.Key.TaskId is null);
                        }
                        catch (GanttException)
                        {
                            reason = new GanttReason(GanttReasonKind.OutOfRange) { Arguments = [write.Text.Trim()] };
                        }

                        if (reason is not null)
                        {
                            if (strict)
                            {
                                refused = reason;
                                return;
                            }

                            skipped++;
                            continue;
                        }

                        applied.Add(new GanttCellInput(id, write.Column.Id, write.Text));
                    }
                }
            });
        }
        catch (GanttException)
        {
            return new CommitPlan(new GanttReason(GanttReasonKind.OutOfRange) { Arguments = [writes[0].Text.Trim()] }, null, null);
        }

        unread = skipped;
        if (refused is not null)
        {
            return new CommitPlan(refused, null, null);
        }

        created = made.Count > 0 ? made[0] : null;
        return new CommitPlan(null, preview, created);
    }

    private bool Stale(string id, GanttColumnKind kind, long version) => kind switch
    {
        GanttColumnKind.Duration or GanttColumnKind.Start or GanttColumnKind.Finish => stamps.DatesChanged(id, version),
        GanttColumnKind.Progress => stamps.ProgressChanged(id, version),
        GanttColumnKind.Predecessors => stamps.PredecessorsChanged(id, version),
        _ => stamps.OtherChanged(id, version)
    };

    private string AddRowTask(SnapshotEditor editor, GanttSnapshot current, List<string> made)
    {
        var above = made.Count > 0 ? editor.Find(made[^1]) : current.Tasks.Length > 0 ? current.Tasks[^1] : null;
        var start = current.AddWorkingDays(above?.Start ?? today, 0);
        var task = new GanttTask { Id = GanttIds.Create(), Name = string.Empty, Start = start, Finish = start, ParentId = above?.ParentId };
        editor.AddTask(task, null);
        made.Add(task.Id);
        return task.Id;
    }

    private GanttReason? WriteCell(SnapshotEditor editor, GanttTask task, GanttColumnKind kind, string text, GanttSnapshot current, Dictionary<string, string> names, bool fresh)
    {
        switch (kind)
        {
            case GanttColumnKind.Name:
                editor.ReplaceTask(task with { Name = text.ReplaceLineEndings(string.Empty) });
                return null;
            case GanttColumnKind.Notes:
                editor.ReplaceTask(task with { Notes = text.Length == 0 ? null : text });
                return null;
            case GanttColumnKind.Mode:
                if (text.Trim().Length == 0)
                {
                    return null;
                }

                if (ReadMode(text) is not { } mode)
                {
                    return new GanttReason(GanttReasonKind.Unreadable) { Arguments = [text.Trim()] };
                }

                editor.ReplaceTask(task with { Mode = mode });
                return null;
            case GanttColumnKind.Resources:
                editor.ReplaceTask(task with { ResourceIds = [.. ReadResources(editor, text, current, names)] });
                return null;
            case GanttColumnKind.Progress:
            {
                if (text.Trim().Length == 0)
                {
                    return null;
                }

                var reason = TextFormats.ReadProgress(text, language, out var progress);
                if (reason is null)
                {
                    editor.SetProgress(task.Id, progress);
                }

                return reason;
            }

            case GanttColumnKind.Duration:
            {
                if (text.Trim().Length == 0)
                {
                    return null;
                }

                var reason = TextFormats.ReadDuration(text, language, out var days);
                if (reason is null)
                {
                    editor.SetDuration(task.Id, days);
                }

                return reason;
            }

            case GanttColumnKind.Start:
            case GanttColumnKind.Finish:
            {
                if (text.Trim().Length == 0)
                {
                    return null;
                }

                var start = kind == GanttColumnKind.Start;
                var reason = TextFormats.ReadDate(text, language, fresh ? today : start ? task.Start : task.Finish, out var date);
                if (reason is not null)
                {
                    return reason;
                }

                if (task.Kind == GanttTaskKind.Milestone)
                {
                    editor.SetDates(task.Id, date, date);
                }
                else if (start)
                {
                    editor.SetStart(task.Id, date);
                }
                else if (date < task.Start)
                {
                    return Reason(GanttReasonKind.FinishBeforeStart);
                }
                else
                {
                    editor.SetFinish(task.Id, date);
                }

                return null;
            }

            case GanttColumnKind.Deadline:
            {
                if (text.Trim().Length == 0)
                {
                    editor.ReplaceTask(task with { Deadline = null });
                    return null;
                }

                var reason = TextFormats.ReadDate(text, language, fresh ? today : task.Deadline ?? task.Finish, out var date);
                if (reason is null)
                {
                    editor.ReplaceTask(task with { Deadline = date });
                }

                return reason;
            }

            case GanttColumnKind.Predecessors:
            {
                var (dependencies, reason) = TextFormats.ReadPredecessors(current, task.Id, text, Numbering, language);
                if (reason is null)
                {
                    editor.SetPredecessors(task.Id, dependencies);
                }

                return reason;
            }

            default:
                return Reason(GanttReasonKind.NotAllowed);
        }
    }

    private GanttTaskMode? ReadMode(string text)
    {
        var value = TextReading.ToHalfwidth(text).Trim();
        var options = Gantt.EffectiveOptions;
        foreach (var mode in Enum.GetValues<GanttTaskMode>())
        {
            if (String.Equals(value, options.ModeName(mode, uiCulture), StringComparison.OrdinalIgnoreCase) ||
                String.Equals(value, GanttTexts.English.Modes.GetValueOrDefault(mode), StringComparison.OrdinalIgnoreCase) ||
                String.Equals(value, mode.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return mode;
            }
        }

        return null;
    }

    private List<string> ReadResources(SnapshotEditor editor, string text, GanttSnapshot current, Dictionary<string, string> names)
    {
        var ids = new List<string>();
        foreach (var name in TextFormats.SplitList(text, language))
        {
            var key = TextReading.ToHalfwidth(name).ToUpperInvariant();
            if (!names.TryGetValue(key, out var id))
            {
                id = current.Resources.FirstOrDefault(x => String.Equals(TextReading.ToHalfwidth(x.Name).ToUpperInvariant(), key, StringComparison.Ordinal))?.Id;
                if (id is null)
                {
                    id = GanttIds.Create();
                    editor.AddResource(new GanttResource { Id = id, Name = name }, null);
                }

                names[key] = id;
            }

            if (!ids.Contains(id, StringComparer.Ordinal))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    private sealed record CellWrite(string? TaskId, int NewRow, GanttColumn Column, string Text);
}
