namespace MusselGantt;

using System.Collections.Immutable;
using System.Text.Json.Serialization.Metadata;

using MusselGantt.Internal;

public sealed class Gantt
{
    private readonly GanttHistory history = new();

    private GanttSnapshot saved;

    private int updateDepth;

    private GanttSnapshot? updateBefore;

    private ChangeSet? updateChanges;

    private GanttWriteOptions? updateOptions;

    private GanttChangeOrigin updateOrigin;

    private MusselGanttOptions? registeredOptions;

    public Gantt()
        : this(GanttSnapshot.Empty)
    {
    }

    internal Gantt(GanttSnapshot snapshot)
    {
        Snapshot = snapshot;
        saved = snapshot;
    }

    public event EventHandler<GanttChangedEventArgs>? Changed;

    public GanttSnapshot Snapshot { get; private set; }

    public JsonTypeInfo? DataType { get; init; }

    public MusselGanttOptions? Options { get; init; }

    public bool CanUndo => (updateDepth == 0) && history.CanUndo;

    public bool CanRedo => (updateDepth == 0) && history.CanRedo;

    public int UndoLimit
    {
        get => history.Limit;
        set => history.Limit = value;
    }

    public bool IsModified => !SnapshotContent.Same(Snapshot, saved);

    internal MusselGanttOptions EffectiveOptions => Options ?? registeredOptions ?? MusselGanttOptions.Default;

    public GanttTask? Find(string id) => Snapshot.Find(id);

    public void Add(GanttTask task, string? beforeId = null, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.AddTask(task, beforeId));

    public void Replace(GanttTask task, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.ReplaceTask(task));

    public void Delete(IEnumerable<string> taskIds, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.DeleteTasks(taskIds));

    public void Move(string taskId, string? parentId, string? beforeId = null, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.MoveTask(taskId, parentId, beforeId));

    public void Indent(string taskId, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.Indent(taskId));

    public void Outdent(string taskId, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.Outdent(taskId));

    public void MoveUp(string taskId, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.MoveUp(taskId));

    public void MoveDown(string taskId, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.MoveDown(taskId));

    public void SetStart(string taskId, DateOnly start, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetStart(taskId, start));

    public void SetFinish(string taskId, DateOnly finish, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetFinish(taskId, finish));

    public void SetDuration(string taskId, int duration, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetDuration(taskId, duration));

    public void SetDates(string taskId, DateOnly start, DateOnly finish, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetDates(taskId, start, finish));

    public void Shift(string taskId, int workingDays, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.Shift(taskId, workingDays));

    public void SetProgress(string taskId, int progress, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetProgress(taskId, progress));

    public void Connect(GanttDependency dependency, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.AddDependency(dependency));

    public void Disconnect(string predecessorId, string successorId, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.RemoveDependency(new GanttDependencyKey(predecessorId, successorId)));

    public void Replace(GanttDependency dependency, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.ReplaceDependency(dependency));

    public void SetPredecessors(string taskId, IEnumerable<GanttDependency> dependencies, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetPredecessors(taskId, dependencies));

    public void Add(GanttResource resource, string? beforeId = null, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.AddResource(resource, beforeId));

    public void Replace(GanttResource resource, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.ReplaceResource(resource));

    public void DeleteResources(IEnumerable<string> resourceIds, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.DeleteResources(resourceIds));

    public void SetCalendar(GanttCalendar calendar, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetCalendar(calendar));

    public void SetStatusDate(DateOnly? statusDate, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetStatusDate(statusDate));

    public void Reschedule(GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, static editor => editor.Reschedule());

    public IDisposable BeginUpdate(GanttWriteOptions? options = null) => BeginUpdate(options, GanttChangeOrigin.Api);

    public void Undo() => UndoStep();

    public void Redo() => RedoStep();

    public void ClearHistory() => history.Clear();

    public void MarkSaved() => saved = Snapshot;

    public void Save(Stream stream) => GanttJsonFormat.Write(stream, Snapshot, DataType);

    public Task SaveAsync(Stream stream, CancellationToken cancellationToken = default) =>
        GanttJsonFormat.WriteAsync(stream, Snapshot, DataType, cancellationToken);

    public string ToJson() => GanttJsonFormat.ToJson(Snapshot, DataType);

    public string ToJson(GanttSnapshot snapshot) => GanttJsonFormat.ToJson(snapshot, DataType);

    public ImmutableArray<GanttIssue> Load(Stream stream, GanttWriteOptions? options = null) => Reset(GanttJsonFormat.Parse(stream), options);

    public async Task<ImmutableArray<GanttIssue>> LoadAsync(Stream stream, GanttWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        Reset(await GanttJsonFormat.ParseAsync(stream, cancellationToken).ConfigureAwait(true), options);

    public ImmutableArray<GanttIssue> LoadJson(string json, GanttWriteOptions? options = null) => Reset(GanttJsonFormat.Parse(json), options);

    internal void UseRegisteredOptions(MusselGanttOptions? registered) => registeredOptions ??= registered;

    internal IReadOnlyCollection<string>? UndoStep()
    {
        if (!CanUndo)
        {
            return null;
        }

        var step = history.Undo();
        Restore(step.Before, step.Changes, GanttChangeOrigin.Undo);
        return step.Changes.Targets;
    }

    internal IReadOnlyCollection<string>? RedoStep()
    {
        if (!CanRedo)
        {
            return null;
        }

        var step = history.Redo();
        Restore(step.After, step.Changes, GanttChangeOrigin.Redo);
        return step.Changes.Targets;
    }

    internal void Write(GanttWriteOptions? options, GanttChangeOrigin origin, Action<SnapshotEditor> edit)
    {
        var before = Snapshot;
        var editor = new SnapshotEditor(before, DataType);
        edit(editor);
        editor.Complete();
        if (!editor.Changes.HasChanges)
        {
            return;
        }

        if (updateDepth > 0)
        {
            Snapshot = editor.Build(updateBefore!.Version + 1);
            updateChanges!.Merge(editor.Changes);
            return;
        }

        Commit(before, editor.Build(before.Version + 1), editor.Changes, origin, options);
    }

    internal GanttPreview Preview(Action<SnapshotEditor> edit)
    {
        var before = Snapshot;
        var editor = new SnapshotEditor(before, DataType);
        edit(editor);
        editor.Complete();
        return new GanttPreview(before, editor.Changes.HasChanges ? editor.Build(before.Version + 1) : before, editor.Changes, editor.PushedCount);
    }

    internal bool Apply(GanttPreview preview, GanttWriteOptions? options, GanttChangeOrigin origin)
    {
        if (!ReferenceEquals(Snapshot, preview.Before))
        {
            return false;
        }

        if (!preview.Changes.HasChanges)
        {
            return true;
        }

        if (updateDepth > 0)
        {
            Snapshot = preview.After.WithVersion(updateBefore!.Version + 1);
            updateChanges!.Merge(preview.Changes);
            return true;
        }

        Commit(preview.Before, preview.After, preview.Changes, origin, options);
        return true;
    }

    internal IDisposable BeginUpdate(GanttWriteOptions? options, GanttChangeOrigin origin)
    {
        if (updateDepth == 0)
        {
            updateBefore = Snapshot;
            updateChanges = new ChangeSet();
            updateOptions = options;
            updateOrigin = origin;
        }

        updateDepth++;
        return new UpdateScope(this);
    }

    private void EndUpdate()
    {
        updateDepth--;
        if (updateDepth > 0)
        {
            return;
        }

        var before = updateBefore!;
        var changes = updateChanges!;
        var options = updateOptions;
        updateBefore = null;
        updateChanges = null;
        updateOptions = null;
        if (!changes.HasChanges)
        {
            return;
        }

        var net = ChangeSet.Between(before, Snapshot, changes);
        if (!net.HasChanges)
        {
            Snapshot = before;
            return;
        }

        Commit(before, Snapshot, net, updateOrigin, options);
    }

    private void Commit(GanttSnapshot before, GanttSnapshot after, ChangeSet changes, GanttChangeOrigin origin, GanttWriteOptions? options)
    {
        Snapshot = after;
        history.Add(before, after, changes, options?.History ?? GanttHistoryMode.Record, DataType);
        Changed?.Invoke(this, changes.ToArgs(before, after, origin, options?.Tag));
    }

    private void Restore(GanttSnapshot target, ChangeSet recorded, GanttChangeOrigin origin)
    {
        var before = Snapshot;
        var after = target.WithVersion(before.Version + 1);
        Snapshot = after;
        Changed?.Invoke(this, ChangeSet.Restored(before, after, recorded).ToArgs(before, after, origin, null));
    }

    private ImmutableArray<GanttIssue> Reset(GanttJsonDocument document, GanttWriteOptions? options)
    {
        var (snapshot, issues) = GanttJsonFormat.Read(document, DataType, Snapshot.Version + 1);
        var before = Snapshot;
        Snapshot = snapshot;
        history.Clear();
        MarkSaved();
        if (updateDepth > 0)
        {
            updateBefore = Snapshot;
            updateChanges = new ChangeSet();
        }

        var localizer = EffectiveOptions;
        Changed?.Invoke(this, new GanttChangedEventArgs(before, Snapshot, GanttChangeOrigin.Load, options?.Tag, new ChangeSet()) { IsReset = true });
        return [.. issues.Select(localizer.Localize)];
    }

    private sealed class UpdateScope(Gantt gantt) : IDisposable
    {
        private Gantt? owner = gantt;

        public void Dispose()
        {
            var current = owner;
            owner = null;
            current?.EndUpdate();
        }
    }
}
