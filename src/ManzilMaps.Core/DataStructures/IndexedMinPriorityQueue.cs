namespace ManzilMaps.Core.DataStructures;

/// <summary>
/// An indexed min-priority queue over the integer keys <c>0 .. capacity-1</c>, supporting
/// <see cref="DecreaseKey"/> in O(log n).
/// </summary>
/// <remarks>
/// <para>A plain binary heap cannot update the priority of an element it already holds, so
/// Dijkstra/Prim implementations built on one push duplicates ("lazy deletion") and the heap
/// grows to O(E). This structure keeps a position map (<c>key → heap slot</c>) so each vertex
/// lives in the heap at most once, bounding the heap at O(V).</para>
/// <list type="table">
///   <listheader><term>Operation</term><description>Complexity</description></listheader>
///   <item><term>Insert / DecreaseKey / DequeueMin</term><description>O(log n)</description></item>
///   <item><term>Contains / PriorityOf / Peek</term><description>O(1)</description></item>
/// </list>
/// </remarks>
public sealed class IndexedMinPriorityQueue
{
    private readonly int[] _heap;      // heap slot  -> key
    private readonly int[] _position;  // key        -> heap slot (-1 if absent)
    private readonly double[] _priority; // key      -> priority

    /// <summary>Creates a queue that can hold keys in <c>[0, capacity)</c>.</summary>
    /// <param name="capacity">Exclusive upper bound on keys.</param>
    public IndexedMinPriorityQueue(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        _heap = new int[capacity];
        _position = new int[capacity];
        _priority = new double[capacity];
        Array.Fill(_position, -1);
    }

    /// <summary>Number of keys currently queued.</summary>
    public int Count { get; private set; }

    /// <summary>True when no keys are queued.</summary>
    public bool IsEmpty => Count == 0;

    /// <summary>True when <paramref name="key"/> is currently queued.</summary>
    /// <param name="key">The key to look up.</param>
    public bool Contains(int key) => _position[key] != -1;

    /// <summary>The priority of a queued key.</summary>
    /// <param name="key">A key that is currently queued.</param>
    public double PriorityOf(int key) => Contains(key)
        ? _priority[key]
        : throw new KeyNotFoundException($"Key {key} is not in the queue.");

    /// <summary>Inserts a new key.</summary>
    /// <param name="key">Key to insert; must not already be queued.</param>
    /// <param name="priority">Its priority (smaller is dequeued first).</param>
    public void Insert(int key, double priority)
    {
        if (Contains(key)) throw new InvalidOperationException($"Key {key} is already queued.");
        _position[key] = Count;
        _heap[Count] = key;
        _priority[key] = priority;
        SiftUp(Count++);
    }

    /// <summary>Lowers the priority of a queued key.</summary>
    /// <param name="key">A queued key.</param>
    /// <param name="priority">New priority, which must not exceed the current one.</param>
    public void DecreaseKey(int key, double priority)
    {
        if (!Contains(key)) throw new KeyNotFoundException($"Key {key} is not in the queue.");
        if (priority > _priority[key]) throw new ArgumentException("New priority is larger than the current one.", nameof(priority));
        _priority[key] = priority;
        SiftUp(_position[key]);
    }

    /// <summary>Inserts the key, or lowers its priority if it is queued with a larger one.</summary>
    /// <param name="key">The key.</param>
    /// <param name="priority">Candidate priority.</param>
    /// <returns>True if the queue changed.</returns>
    public bool InsertOrDecrease(int key, double priority)
    {
        if (!Contains(key)) { Insert(key, priority); return true; }
        if (priority >= _priority[key]) return false;
        DecreaseKey(key, priority);
        return true;
    }

    /// <summary>The key with the smallest priority, without removing it.</summary>
    public int PeekMin() => Count > 0 ? _heap[0] : throw new InvalidOperationException("Queue is empty.");

    /// <summary>Removes and returns the key with the smallest priority.</summary>
    public int DequeueMin()
    {
        if (Count == 0) throw new InvalidOperationException("Queue is empty.");
        int min = _heap[0];
        Swap(0, --Count);
        _position[min] = -1;
        if (Count > 0) SiftDown(0);
        return min;
    }

    private bool Less(int slotA, int slotB) => _priority[_heap[slotA]] < _priority[_heap[slotB]];

    private void Swap(int a, int b)
    {
        (_heap[a], _heap[b]) = (_heap[b], _heap[a]);
        _position[_heap[a]] = a;
        _position[_heap[b]] = b;
    }

    private void SiftUp(int slot)
    {
        while (slot > 0)
        {
            int parent = (slot - 1) / 2;
            if (!Less(slot, parent)) break;
            Swap(slot, parent);
            slot = parent;
        }
    }

    private void SiftDown(int slot)
    {
        while (2 * slot + 1 < Count)
        {
            int child = 2 * slot + 1;
            if (child + 1 < Count && Less(child + 1, child)) child++;
            if (!Less(child, slot)) break;
            Swap(slot, child);
            slot = child;
        }
    }
}
