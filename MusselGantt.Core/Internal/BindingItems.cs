namespace MusselGantt.Internal;

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.ExceptionServices;

internal static class BindingItems
{
    public static void RequireConstructor<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TItem>(Func<TItem>? create)
    {
        if ((create is null) && (typeof(TItem).GetConstructor(Type.EmptyTypes) is null))
        {
            throw new InvalidOperationException($"{typeof(TItem).Name} needs a parameterless constructor, or set Create to make new items.");
        }
    }

    public static TItem New<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TItem>(Func<TItem>? create)
    {
        if (create is not null)
        {
            return create();
        }

        try
        {
            return Activator.CreateInstance<TItem>();
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }

    public static int IndexOf<TItem>(IList<TItem> list, TItem item)
        where TItem : class
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (ReferenceEquals(list[i], item))
            {
                return i;
            }
        }

        return -1;
    }

    public static void Remove<TItem>(IList<TItem> list, TItem item)
        where TItem : class
    {
        var index = IndexOf(list, item);
        if (index >= 0)
        {
            list.RemoveAt(index);
        }
    }
}
