namespace MusselGantt;

public sealed class GanttTaskChangingEventArgs : EventArgs
{
    internal GanttTaskChangingEventArgs(GanttOperation operation, IReadOnlyList<string> taskIds, GanttChangedEventArgs changes)
    {
        Operation = operation;
        TaskIds = taskIds;
        Changes = changes;
    }

    public GanttOperation Operation { get; }

    public IReadOnlyList<string> TaskIds { get; }

    public GanttChangedEventArgs Changes { get; }

    public bool Cancel { get; set; }

    public string? Reason { get; set; }
}

public sealed class GanttTaskChangedEventArgs : EventArgs
{
    internal GanttTaskChangedEventArgs(GanttOperation operation, IReadOnlyList<string> taskIds, GanttChangedEventArgs changes)
    {
        Operation = operation;
        TaskIds = taskIds;
        Changes = changes;
    }

    public GanttOperation Operation { get; }

    public IReadOnlyList<string> TaskIds { get; }

    public GanttChangedEventArgs Changes { get; }
}

public sealed class GanttTaskAddingEventArgs : EventArgs
{
    internal GanttTaskAddingEventArgs(GanttOperation operation, GanttTask task, string? value, GanttChangedEventArgs changes)
    {
        Operation = operation;
        Task = task;
        Value = value;
        Changes = changes;
    }

    public GanttOperation Operation { get; }

    public GanttTask Task { get; }

    public string? Value { get; }

    public GanttChangedEventArgs Changes { get; }

    public bool Cancel { get; set; }

    public string? Reason { get; set; }
}

public sealed class GanttTaskAddedEventArgs : EventArgs
{
    internal GanttTaskAddedEventArgs(GanttOperation operation, GanttTask task, string? value, GanttChangedEventArgs changes)
    {
        Operation = operation;
        Task = task;
        Value = value;
        Changes = changes;
    }

    public GanttOperation Operation { get; }

    public GanttTask Task { get; }

    public string? Value { get; }

    public GanttChangedEventArgs Changes { get; }
}

public sealed class GanttConnectingEventArgs : EventArgs
{
    internal GanttConnectingEventArgs(GanttDependency dependency, GanttChangedEventArgs changes)
    {
        Dependency = dependency;
        Changes = changes;
    }

    public GanttDependency Dependency { get; }

    public GanttChangedEventArgs Changes { get; }

    public bool Cancel { get; set; }

    public string? Reason { get; set; }
}

public sealed class GanttConnectedEventArgs : EventArgs
{
    internal GanttConnectedEventArgs(GanttDependency dependency, GanttChangedEventArgs changes)
    {
        Dependency = dependency;
        Changes = changes;
    }

    public GanttDependency Dependency { get; }

    public GanttChangedEventArgs Changes { get; }
}

public sealed class GanttReconnectingEventArgs : EventArgs
{
    internal GanttReconnectingEventArgs(GanttDependency oldDependency, GanttDependency newDependency, GanttChangedEventArgs changes)
    {
        OldDependency = oldDependency;
        NewDependency = newDependency;
        Changes = changes;
    }

    public GanttDependency OldDependency { get; }

    public GanttDependency NewDependency { get; }

    public GanttChangedEventArgs Changes { get; }

    public bool Cancel { get; set; }

    public string? Reason { get; set; }
}

public sealed class GanttReconnectedEventArgs : EventArgs
{
    internal GanttReconnectedEventArgs(GanttDependency oldDependency, GanttDependency newDependency, GanttChangedEventArgs changes)
    {
        OldDependency = oldDependency;
        NewDependency = newDependency;
        Changes = changes;
    }

    public GanttDependency OldDependency { get; }

    public GanttDependency NewDependency { get; }

    public GanttChangedEventArgs Changes { get; }
}

public sealed class GanttDependencyCommittingEventArgs : EventArgs
{
    internal GanttDependencyCommittingEventArgs(GanttDependency oldDependency, GanttDependency newDependency, GanttChangedEventArgs changes)
    {
        OldDependency = oldDependency;
        NewDependency = newDependency;
        Changes = changes;
    }

    public GanttDependency OldDependency { get; }

    public GanttDependency NewDependency { get; }

    public GanttChangedEventArgs Changes { get; }

    public bool Cancel { get; set; }

    public string? Reason { get; set; }
}

public sealed class GanttDependencyCommittedEventArgs : EventArgs
{
    internal GanttDependencyCommittedEventArgs(GanttDependency oldDependency, GanttDependency newDependency, GanttChangedEventArgs changes)
    {
        OldDependency = oldDependency;
        NewDependency = newDependency;
        Changes = changes;
    }

    public GanttDependency OldDependency { get; }

    public GanttDependency NewDependency { get; }

    public GanttChangedEventArgs Changes { get; }
}

public sealed class GanttDeletingEventArgs : EventArgs
{
    internal GanttDeletingEventArgs(IReadOnlyList<string> taskIds, IReadOnlyList<GanttDependencyKey> dependencies, GanttChangedEventArgs changes)
    {
        TaskIds = taskIds;
        Dependencies = dependencies;
        Changes = changes;
    }

    public IReadOnlyList<string> TaskIds { get; }

    public IReadOnlyList<GanttDependencyKey> Dependencies { get; }

    public GanttChangedEventArgs Changes { get; }

    public bool Cancel { get; set; }

    public string? Reason { get; set; }
}

public sealed class GanttDeletedEventArgs : EventArgs
{
    internal GanttDeletedEventArgs(IReadOnlyList<string> taskIds, IReadOnlyList<GanttDependencyKey> dependencies, GanttChangedEventArgs changes)
    {
        TaskIds = taskIds;
        Dependencies = dependencies;
        Changes = changes;
    }

    public IReadOnlyList<string> TaskIds { get; }

    public IReadOnlyList<GanttDependencyKey> Dependencies { get; }

    public GanttChangedEventArgs Changes { get; }
}

public sealed class GanttPastingEventArgs : EventArgs
{
    internal GanttPastingEventArgs(IReadOnlyList<GanttTask> tasks, GanttChangedEventArgs changes)
    {
        Tasks = tasks;
        Changes = changes;
    }

    public IReadOnlyList<GanttTask> Tasks { get; }

    public GanttChangedEventArgs Changes { get; }

    public bool Cancel { get; set; }

    public string? Reason { get; set; }
}

public sealed class GanttPastedEventArgs : EventArgs
{
    internal GanttPastedEventArgs(IReadOnlyList<GanttTask> tasks, GanttChangedEventArgs changes)
    {
        Tasks = tasks;
        Changes = changes;
    }

    public IReadOnlyList<GanttTask> Tasks { get; }

    public GanttChangedEventArgs Changes { get; }
}

public sealed class GanttTaskReorderingEventArgs : EventArgs
{
    internal GanttTaskReorderingEventArgs(IReadOnlyList<string> taskIds, string? parentId, string? beforeId, GanttChangedEventArgs changes)
    {
        TaskIds = taskIds;
        ParentId = parentId;
        BeforeId = beforeId;
        Changes = changes;
    }

    public IReadOnlyList<string> TaskIds { get; }

    public string? ParentId { get; }

    public string? BeforeId { get; }

    public GanttChangedEventArgs Changes { get; }

    public bool Cancel { get; set; }

    public string? Reason { get; set; }
}

public sealed class GanttTaskReorderedEventArgs : EventArgs
{
    internal GanttTaskReorderedEventArgs(IReadOnlyList<string> taskIds, string? parentId, string? beforeId, GanttChangedEventArgs changes)
    {
        TaskIds = taskIds;
        ParentId = parentId;
        BeforeId = beforeId;
        Changes = changes;
    }

    public IReadOnlyList<string> TaskIds { get; }

    public string? ParentId { get; }

    public string? BeforeId { get; }

    public GanttChangedEventArgs Changes { get; }
}

public sealed class GanttCommitRejectedEventArgs : EventArgs
{
    internal GanttCommitRejectedEventArgs(GanttOperation operation, GanttReason reason)
    {
        Operation = operation;
        Reason = reason;
    }

    public GanttOperation Operation { get; }

    public GanttReason Reason { get; }
}

public sealed class GanttElementPointerEventArgs : EventArgs
{
    internal GanttElementPointerEventArgs(GanttElementKind kind, string? taskId, GanttDependencyKey? dependency, DateTime? date, bool shiftKey, bool ctrlKey, bool altKey, bool metaKey)
    {
        Kind = kind;
        TaskId = taskId;
        Dependency = dependency;
        Date = date;
        ShiftKey = shiftKey;
        CtrlKey = ctrlKey;
        AltKey = altKey;
        MetaKey = metaKey;
    }

    public GanttElementKind Kind { get; }

    public string? TaskId { get; }

    public GanttDependencyKey? Dependency { get; }

    public DateTime? Date { get; }

    public bool ShiftKey { get; }

    public bool CtrlKey { get; }

    public bool AltKey { get; }

    public bool MetaKey { get; }
}

public sealed class GanttMenuItemClickedEventArgs : EventArgs
{
    internal GanttMenuItemClickedEventArgs(string name, GanttSelection selection)
    {
        Name = name;
        Selection = selection;
    }

    public string Name { get; }

    public GanttSelection Selection { get; }
}

public sealed record GanttCellInput(string TaskId, string ColumnId, string Text);

public sealed class GanttCellCommittingEventArgs : EventArgs
{
    internal GanttCellCommittingEventArgs(GanttOperation operation, IReadOnlyList<GanttCellInput> cells, GanttChangedEventArgs changes)
    {
        Operation = operation;
        Cells = cells;
        Changes = changes;
    }

    public GanttOperation Operation { get; }

    public IReadOnlyList<GanttCellInput> Cells { get; }

    public GanttChangedEventArgs Changes { get; }

    public bool Cancel { get; set; }

    public string? Reason { get; set; }
}

public sealed class GanttCellCommittedEventArgs : EventArgs
{
    internal GanttCellCommittedEventArgs(GanttOperation operation, IReadOnlyList<GanttCellInput> cells, GanttChangedEventArgs changes)
    {
        Operation = operation;
        Cells = cells;
        Changes = changes;
    }

    public GanttOperation Operation { get; }

    public IReadOnlyList<GanttCellInput> Cells { get; }

    public GanttChangedEventArgs Changes { get; }
}

public sealed class GanttFillingEventArgs : EventArgs
{
    internal GanttFillingEventArgs(IReadOnlyList<string> sourceTaskIds, IReadOnlyList<string> targetTaskIds, int addedRowCount, IReadOnlyList<string> columnIds, bool toggled)
    {
        SourceTaskIds = sourceTaskIds;
        TargetTaskIds = targetTaskIds;
        AddedRowCount = addedRowCount;
        ColumnIds = columnIds;
        Toggled = toggled;
    }

    public IReadOnlyList<string> SourceTaskIds { get; }

    public IReadOnlyList<string> TargetTaskIds { get; }

    public int AddedRowCount { get; }

    public IReadOnlyList<string> ColumnIds { get; }

    public bool Toggled { get; }

    public IReadOnlyList<IReadOnlyList<string?>>? Values { get; set; }

    public bool Cancel { get; set; }

    public string? Reason { get; set; }
}
