namespace MusselGantt.Internal;

internal sealed class SiblingOrders(TaskTable before, TaskTable after)
{
    private readonly Dictionary<int, bool> changed = [];

    public bool IsChanged(string id)
    {
        var slot = after.SlotOf(id);
        if ((before.At(slot) is not { } was) || (after.At(slot) is not { } now) || (was.Parent != now.Parent))
        {
            return true;
        }

        if (!changed.TryGetValue(was.Parent, out var result))
        {
            result = Differs(was.Parent);
            changed.Add(was.Parent, result);
        }

        return result;
    }

    private bool Differs(int parent)
    {
        var was = before[parent].Children.Items;
        var now = after[parent].Children.Items;
        var j = 0;
        foreach (var slot in was)
        {
            if (after.At(slot)?.Parent != parent)
            {
                continue;
            }

            while (before.At(now[j])?.Parent != parent)
            {
                j++;
            }

            if (now[j] != slot)
            {
                return true;
            }

            j++;
        }

        return false;
    }
}
