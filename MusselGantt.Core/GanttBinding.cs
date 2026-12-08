namespace MusselGantt;

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;

using MusselGantt.Internal;

public sealed class GanttBinding<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T> : IDisposable
    where T : class
{
    private bool disposed;

    internal GanttBinding(Gantt gantt, T source)
    {
        Hub = new BindingHub(gantt);
        Source = source;
        if (source is INotifyPropertyChanged notifier)
        {
            notifier.PropertyChanged += OnSourceChanged;
        }
    }

    public T Source { get; }

    internal BindingHub Hub { get; }

    public GanttBinding<T> Tasks<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(Expression<Func<T, IList<TItem>>> list, Action<GanttTaskBinding<TItem>> fields)
        where TItem : class
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var bound = BoundList<T, TItem>.Of(list);
        var side = new GanttTaskBinding<TItem>(Hub, bound.Name, () => bound.Get(Source));
        fields(side);
        side.Validate();
        Attach(side, static (x, value) => x.Tasks = value, static x => x.Tasks);
        return this;
    }

    public GanttBinding<T> Dependencies<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(Expression<Func<T, IList<TItem>>> list, Action<GanttDependencyBinding<TItem>> fields)
        where TItem : class
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var bound = BoundList<T, TItem>.Of(list);
        var side = new GanttDependencyBinding<TItem>(Hub, bound.Name, () => bound.Get(Source));
        fields(side);
        side.Validate();
        Attach(side, static (x, value) => x.Dependencies = value, static x => x.Dependencies);
        return this;
    }

    public GanttBinding<T> Resources<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(Expression<Func<T, IList<TItem>>> list, Action<GanttResourceBinding<TItem>> fields)
        where TItem : class
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var bound = BoundList<T, TItem>.Of(list);
        var side = new GanttResourceBinding<TItem>(Hub, bound.Name, () => bound.Get(Source));
        fields(side);
        side.Validate();
        Attach(side, static (x, value) => x.Resources = value, static x => x.Resources);
        return this;
    }

    public GanttBinding<T> Assignments<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(Expression<Func<T, IList<TItem>>> list, Action<GanttAssignmentBinding<TItem>> fields)
        where TItem : class
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var bound = BoundList<T, TItem>.Of(list);
        var side = new GanttAssignmentBinding<TItem>(Hub, bound.Name, () => bound.Get(Source));
        fields(side);
        side.Validate();
        Attach(side, static (x, value) => x.Assignments = value, static x => x.Assignments);
        return this;
    }

    public void Refresh()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Hub.Refresh();
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        if (Source is INotifyPropertyChanged notifier)
        {
            notifier.PropertyChanged -= OnSourceChanged;
        }

        Hub.Detach();
        Hub.Gantt.Unbind(Hub);
    }

    private void Attach<TSide>(TSide side, Action<BindingHub, TSide?> set, Func<BindingHub, TSide?> get)
        where TSide : class, IBindingSide
    {
        var previous = get(Hub);
        if (previous is not null)
        {
            throw new InvalidOperationException("The list is already bound.");
        }

        if (Hub.Gantt.IsUpdating)
        {
            throw new InvalidOperationException("The Gantt chart cannot be bound inside BeginUpdate.");
        }

        set(Hub, side);
        try
        {
            Hub.Reload();
        }
        catch
        {
            set(Hub, previous);
            side.Detach();
            throw;
        }
    }

    private void OnSourceChanged(object? sender, PropertyChangedEventArgs e) => Hub.OnSourceChanged(e.PropertyName);
}
