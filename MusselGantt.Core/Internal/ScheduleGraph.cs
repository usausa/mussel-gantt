namespace MusselGantt.Internal;

internal sealed class ScheduleGraph
{
    private readonly List<int>?[] edges;

    public ScheduleGraph(IReadOnlyDictionary<string, GanttTask> tasks, IReadOnlyDictionary<string, List<string>> children, IEnumerable<GanttDependency> dependencies)
    {
        Ids = [.. tasks.Keys];
        var count = Ids.Length;
        Index = new Dictionary<string, int>(count, StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            Index[Ids[i]] = i;
        }

        IsGroup = new bool[count];
        for (var i = 0; i < count; i++)
        {
            IsGroup[i] = children.TryGetValue(Ids[i], out var list) && (list.Count > 0);
        }

        edges = new List<int>?[2 * count];
        for (var i = 0; i < count; i++)
        {
            if ((tasks[Ids[i]].ParentId is { } parentId) && Index.TryGetValue(parentId, out var parent))
            {
                Add(Out(i), count + parent);
            }

            if (IsGroup[i])
            {
                foreach (var child in children[Ids[i]])
                {
                    Add(i, Index[child]);
                }
            }
        }

        foreach (var dependency in dependencies)
        {
            if (Index.TryGetValue(dependency.PredecessorId, out var predecessor) && Index.TryGetValue(dependency.SuccessorId, out var successor))
            {
                Add(Out(predecessor), successor);
            }
        }
    }

    public string[] Ids { get; }

    public Dictionary<string, int> Index { get; }

    public bool[] IsGroup { get; }

    public int NodeCount => edges.Length;

    public int Out(int task) => IsGroup[task] ? Ids.Length + task : task;

    public bool IsActive(int node) => (node < Ids.Length) || IsGroup[node - Ids.Length];

    public IReadOnlyList<int> Next(int node) => edges[node] ?? (IReadOnlyList<int>)[];

    public bool Reaches(int from, int to)
    {
        var seen = new bool[edges.Length];
        var stack = new Stack<int>();
        seen[from] = true;
        stack.Push(from);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node == to)
            {
                return true;
            }

            foreach (var next in Next(node))
            {
                if (!seen[next])
                {
                    seen[next] = true;
                    stack.Push(next);
                }
            }
        }

        return false;
    }

    public void AddEdge(int from, int to) => Add(from, to);

    public bool Reaches(int from, int to, int[] component)
    {
        var area = component[from];
        var seen = new bool[edges.Length];
        var stack = new Stack<int>();
        seen[from] = true;
        stack.Push(from);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node == to)
            {
                return true;
            }

            foreach (var next in Next(node))
            {
                if (!seen[next] && (component[next] == area))
                {
                    seen[next] = true;
                    stack.Push(next);
                }
            }
        }

        return false;
    }

    public int[] Components(out int[] sizes)
    {
        var count = edges.Length;
        var order = new int[count];
        Array.Fill(order, -1);
        var low = new int[count];
        var onStack = new bool[count];
        var component = new int[count];
        var stack = new Stack<int>();
        var work = new Stack<(int Node, int Edge)>();
        var counter = 0;
        var found = new List<int>();
        for (var start = 0; start < count; start++)
        {
            if (order[start] >= 0)
            {
                continue;
            }

            Enter(start);
            while (work.Count > 0)
            {
                var (node, edge) = work.Pop();
                var next = edges[node];
                if ((next is not null) && (edge < next.Count))
                {
                    work.Push((node, edge + 1));
                    var target = next[edge];
                    if (order[target] < 0)
                    {
                        Enter(target);
                    }
                    else if (onStack[target])
                    {
                        low[node] = Math.Min(low[node], order[target]);
                    }

                    continue;
                }

                if (work.Count > 0)
                {
                    var parent = work.Peek().Node;
                    low[parent] = Math.Min(low[parent], low[node]);
                }

                if (low[node] != order[node])
                {
                    continue;
                }

                var size = 0;
                int member;
                do
                {
                    member = stack.Pop();
                    onStack[member] = false;
                    component[member] = found.Count;
                    size++;
                }
                while (member != node);

                found.Add(size);
            }
        }

        sizes = [.. found];
        return component;

        void Enter(int node)
        {
            order[node] = counter;
            low[node] = counter;
            counter++;
            stack.Push(node);
            onStack[node] = true;
            work.Push((node, 0));
        }
    }

    public bool HasCycle()
    {
        var reached = new bool[edges.Length];
        for (var node = 0; node < edges.Length; node++)
        {
            reached[node] = IsActive(node);
        }

        return Order(reached) is null;
    }

    public List<int>? Order(bool[] reached)
    {
        var degree = new int[edges.Length];
        var total = 0;
        for (var node = 0; node < edges.Length; node++)
        {
            if (!reached[node])
            {
                continue;
            }

            total++;
            foreach (var next in Next(node))
            {
                if (reached[next])
                {
                    degree[next]++;
                }
            }
        }

        var ready = new Queue<int>();
        for (var node = 0; node < edges.Length; node++)
        {
            if (reached[node] && (degree[node] == 0))
            {
                ready.Enqueue(node);
            }
        }

        var order = new List<int>(total);
        while (ready.Count > 0)
        {
            var node = ready.Dequeue();
            order.Add(node);
            foreach (var next in Next(node))
            {
                if (reached[next] && (--degree[next] == 0))
                {
                    ready.Enqueue(next);
                }
            }
        }

        return order.Count == total ? order : null;
    }

    public bool[] Reach(IEnumerable<int> starts)
    {
        var reached = new bool[edges.Length];
        var stack = new Stack<int>();
        foreach (var start in starts)
        {
            if (!reached[start])
            {
                reached[start] = true;
                stack.Push(start);
            }
        }

        while (stack.Count > 0)
        {
            foreach (var next in Next(stack.Pop()))
            {
                if (!reached[next])
                {
                    reached[next] = true;
                    stack.Push(next);
                }
            }
        }

        return reached;
    }

    private void Add(int from, int to) => (edges[from] ??= []).Add(to);
}
