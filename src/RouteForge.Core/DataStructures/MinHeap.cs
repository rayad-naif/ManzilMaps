namespace RouteForge.Core.DataStructures;

/// <summary>
/// A generic binary min-heap backed by a dynamic array.
/// </summary>
/// <remarks>
/// <para>The heap invariant is: for every index <c>i</c>, <c>items[parent(i)] &lt;= items[i]</c>.
/// The array layout keeps the tree complete, so its height is always <c>⌊log₂ n⌋</c>.</para>
/// <list type="table">
///   <listheader><term>Operation</term><description>Complexity</description></listheader>
///   <item><term><see cref="Push"/></term><description>O(log n)</description></item>
///   <item><term><see cref="Pop"/></term><description>O(log n)</description></item>
///   <item><term><see cref="Peek"/></term><description>O(1)</description></item>
///   <item><term>Build from collection</term><description>O(n) via bottom-up heapify (Floyd's method)</description></item>
/// </list>
/// </remarks>
/// <typeparam name="T">Element type.</typeparam>
public sealed class MinHeap<T>
{
    private T[] _items;
    private readonly IComparer<T> _comparer;

    /// <summary>Creates an empty heap.</summary>
    /// <param name="comparer">Ordering to use; defaults to <see cref="Comparer{T}.Default"/>.</param>
    /// <param name="capacity">Initial capacity of the backing array.</param>
    public MinHeap(IComparer<T>? comparer = null, int capacity = 16)
    {
        _comparer = comparer ?? Comparer<T>.Default;
        _items = new T[Math.Max(1, capacity)];
    }

    /// <summary>Builds a heap from an existing collection in linear time.</summary>
    /// <param name="source">Items to place in the heap.</param>
    /// <param name="comparer">Ordering to use; defaults to <see cref="Comparer{T}.Default"/>.</param>
    public MinHeap(IEnumerable<T> source, IComparer<T>? comparer = null)
    {
        _comparer = comparer ?? Comparer<T>.Default;
        _items = source.ToArray();
        Count = _items.Length;
        if (_items.Length == 0) _items = new T[16];

        // Floyd's heapify: sift down every internal node, starting from the last one.
        // Sum of node heights is O(n), so this beats n pushes (O(n log n)).
        for (int i = Count / 2 - 1; i >= 0; i--) SiftDown(i);
    }

    /// <summary>Number of items in the heap.</summary>
    public int Count { get; private set; }

    /// <summary>True when the heap holds no items.</summary>
    public bool IsEmpty => Count == 0;

    /// <summary>Adds an item. O(log n) worst case, O(1) amortised array growth.</summary>
    /// <param name="item">The item to add.</param>
    public void Push(T item)
    {
        if (Count == _items.Length) Array.Resize(ref _items, _items.Length * 2);
        _items[Count] = item;
        SiftUp(Count);
        Count++;
    }

    /// <summary>Returns the smallest item without removing it. O(1).</summary>
    /// <exception cref="InvalidOperationException">The heap is empty.</exception>
    public T Peek()
    {
        if (Count == 0) throw new InvalidOperationException("Heap is empty.");
        return _items[0];
    }

    /// <summary>Removes and returns the smallest item. O(log n).</summary>
    /// <exception cref="InvalidOperationException">The heap is empty.</exception>
    public T Pop()
    {
        if (Count == 0) throw new InvalidOperationException("Heap is empty.");
        T top = _items[0];
        Count--;
        _items[0] = _items[Count];
        _items[Count] = default!;
        if (Count > 0) SiftDown(0);
        return top;
    }

    /// <summary>Attempts to remove the smallest item.</summary>
    /// <param name="item">The removed item, or default when empty.</param>
    /// <returns>True if an item was removed.</returns>
    public bool TryPop(out T item)
    {
        if (Count == 0) { item = default!; return false; }
        item = Pop();
        return true;
    }

    private void SiftUp(int i)
    {
        T item = _items[i];
        while (i > 0)
        {
            int parent = (i - 1) >> 1;
            if (_comparer.Compare(item, _items[parent]) >= 0) break;
            _items[i] = _items[parent]; // shift parent down instead of swapping: half the writes
            i = parent;
        }
        _items[i] = item;
    }

    private void SiftDown(int i)
    {
        T item = _items[i];
        int half = Count >> 1; // nodes at index >= half are leaves
        while (i < half)
        {
            int child = 2 * i + 1;
            int right = child + 1;
            if (right < Count && _comparer.Compare(_items[right], _items[child]) < 0) child = right;
            if (_comparer.Compare(item, _items[child]) <= 0) break;
            _items[i] = _items[child];
            i = child;
        }
        _items[i] = item;
    }
}
