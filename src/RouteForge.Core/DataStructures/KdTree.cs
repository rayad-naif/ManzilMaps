namespace RouteForge.Core.DataStructures;

/// <summary>
/// A static 2-D k-d tree for nearest-neighbour and k-nearest-neighbour queries.
/// </summary>
/// <remarks>
/// <para>Built by recursively splitting on the median along alternating axes (x, then y, …),
/// using quickselect for an expected O(n) median, giving an O(n log n) build and a balanced tree.</para>
/// <para>Queries descend toward the target first, then backtrack into the far subtree only when the
/// splitting plane is closer than the current k-th best distance. For well-distributed points this
/// is O(log n) on average versus O(n) for a linear scan.</para>
/// </remarks>
/// <typeparam name="T">Payload attached to each point.</typeparam>
public sealed class KdTree<T>
{
    private readonly record struct Entry(double X, double Y, T Item);

    private sealed class Node(Entry entry, int axis)
    {
        public readonly Entry Entry = entry;
        public readonly int Axis = axis;
        public Node? Left, Right;
    }

    private readonly Node? _root;

    /// <summary>Builds the tree from points.</summary>
    /// <param name="points">Points with their payloads.</param>
    public KdTree(IEnumerable<(double X, double Y, T Item)> points)
    {
        Entry[] entries = points.Select(p => new Entry(p.X, p.Y, p.Item)).ToArray();
        Count = entries.Length;
        _root = Build(entries, 0, entries.Length - 1, 0);
    }

    /// <summary>Number of points in the tree.</summary>
    public int Count { get; }

    /// <summary>Number of tree nodes whose distance was evaluated by the most recent query.</summary>
    public int LastVisited { get; private set; }

    /// <summary>Finds the single closest point to <c>(x, y)</c>.</summary>
    /// <param name="x">Target x.</param>
    /// <param name="y">Target y.</param>
    public (T Item, double Distance) Nearest(double x, double y)
    {
        var result = KNearest(x, y, 1);
        if (result.Count == 0) throw new InvalidOperationException("Tree is empty.");
        return result[0];
    }

    /// <summary>Finds the <paramref name="k"/> closest points, nearest first.</summary>
    /// <param name="x">Target x.</param>
    /// <param name="y">Target y.</param>
    /// <param name="k">How many neighbours to return.</param>
    public IReadOnlyList<(T Item, double Distance)> KNearest(double x, double y, int k)
    {
        LastVisited = 0;
        if (k <= 0 || _root is null) return [];

        // Bounded max-heap of the best k so far (negated distances in a min-heap = max-heap).
        var best = new MinHeap<(double NegDistSq, Entry E)>(Comparer<(double NegDistSq, Entry E)>.Create((a, b) => a.NegDistSq.CompareTo(b.NegDistSq)));
        Search(_root, x, y, k, best);

        var list = new List<(T, double)>(best.Count);
        while (!best.IsEmpty)
        {
            var (neg, e) = best.Pop();
            list.Add((e.Item, Math.Sqrt(-neg)));
        }
        list.Reverse();
        return list;
    }

    private void Search(Node? node, double x, double y, int k, MinHeap<(double NegDistSq, Entry E)> best)
    {
        if (node is null) return;
        LastVisited++;

        double dx = node.Entry.X - x, dy = node.Entry.Y - y;
        double distSq = dx * dx + dy * dy;
        if (best.Count < k) best.Push((-distSq, node.Entry));
        else if (distSq < -best.Peek().NegDistSq) { best.Pop(); best.Push((-distSq, node.Entry)); }

        double diff = node.Axis == 0 ? x - node.Entry.X : y - node.Entry.Y;
        Node? near = diff < 0 ? node.Left : node.Right;
        Node? far = diff < 0 ? node.Right : node.Left;

        Search(near, x, y, k, best);
        // Prune: the far side can only help if the splitting line is inside the current k-th radius.
        if (best.Count < k || diff * diff < -best.Peek().NegDistSq) Search(far, x, y, k, best);
    }

    private static Node? Build(Entry[] a, int lo, int hi, int depth)
    {
        if (lo > hi) return null;
        int axis = depth & 1;
        int mid = lo + (hi - lo) / 2;
        QuickSelect(a, lo, hi, mid, axis);
        return new Node(a[mid], axis)
        {
            Left = Build(a, lo, mid - 1, depth + 1),
            Right = Build(a, mid + 1, hi, depth + 1),
        };
    }

    /// <summary>Hoare-style quickselect: places the k-th smallest (by axis) at index k, expected O(n).</summary>
    private static void QuickSelect(Entry[] a, int lo, int hi, int k, int axis)
    {
        while (lo < hi)
        {
            double pivot = Key(a[lo + (hi - lo) / 2], axis);
            int i = lo, j = hi;
            while (i <= j)
            {
                while (Key(a[i], axis) < pivot) i++;
                while (Key(a[j], axis) > pivot) j--;
                if (i <= j) { (a[i], a[j]) = (a[j], a[i]); i++; j--; }
            }
            if (k <= j) hi = j;
            else if (k >= i) lo = i;
            else return;
        }
    }

    private static double Key(Entry e, int axis) => axis == 0 ? e.X : e.Y;
}
