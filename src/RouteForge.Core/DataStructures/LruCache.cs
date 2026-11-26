namespace RouteForge.Core.DataStructures;

/// <summary>
/// A fixed-capacity Least-Recently-Used cache: hash map + intrusive doubly linked list.
/// </summary>
/// <remarks>
/// The hash map gives O(1) lookup of a node; the linked list keeps nodes in recency order
/// (head = most recent, tail = least recent) and lets a node be unlinked in O(1).
/// <see cref="TryGet"/> and <see cref="Put"/> are both O(1). Used to memoise route queries.
/// </remarks>
/// <typeparam name="TKey">Key type.</typeparam>
/// <typeparam name="TValue">Value type.</typeparam>
public sealed class LruCache<TKey, TValue> where TKey : notnull
{
    private sealed class Node(TKey key, TValue value)
    {
        public readonly TKey Key = key;
        public TValue Value = value;
        public Node? Prev, Next;
    }

    private readonly Dictionary<TKey, Node> _map;
    private Node? _head, _tail;

    /// <summary>Creates a cache holding at most <paramref name="capacity"/> entries.</summary>
    /// <param name="capacity">Maximum entries; must be positive.</param>
    public LruCache(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        Capacity = capacity;
        _map = new Dictionary<TKey, Node>(capacity);
    }

    /// <summary>Maximum number of entries.</summary>
    public int Capacity { get; }

    /// <summary>Current number of entries.</summary>
    public int Count => _map.Count;

    /// <summary>Number of lookups that found their key.</summary>
    public long Hits { get; private set; }

    /// <summary>Number of lookups that missed.</summary>
    public long Misses { get; private set; }

    /// <summary>Looks up a key and marks it most-recently used.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The cached value if present.</param>
    public bool TryGet(TKey key, out TValue value)
    {
        if (_map.TryGetValue(key, out Node? node))
        {
            MoveToFront(node);
            Hits++;
            value = node.Value;
            return true;
        }
        Misses++;
        value = default!;
        return false;
    }

    /// <summary>Inserts or updates a key, evicting the least-recently-used entry if full.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public void Put(TKey key, TValue value)
    {
        if (_map.TryGetValue(key, out Node? existing))
        {
            existing.Value = value;
            MoveToFront(existing);
            return;
        }
        if (_map.Count == Capacity)
        {
            Node lru = _tail!;
            Unlink(lru);
            _map.Remove(lru.Key);
        }
        var node = new Node(key, value);
        LinkAtFront(node);
        _map[key] = node;
    }

    /// <summary>Gets the value for a key, computing and caching it on a miss.</summary>
    /// <param name="key">The key.</param>
    /// <param name="factory">Computes the value on a miss.</param>
    public TValue GetOrAdd(TKey key, Func<TKey, TValue> factory)
    {
        if (TryGet(key, out TValue value)) return value;
        value = factory(key);
        Put(key, value);
        return value;
    }

    /// <summary>Keys from most- to least-recently used.</summary>
    public IEnumerable<TKey> KeysByRecency()
    {
        for (Node? n = _head; n is not null; n = n.Next) yield return n.Key;
    }

    private void MoveToFront(Node node)
    {
        if (node == _head) return;
        Unlink(node);
        LinkAtFront(node);
    }

    private void LinkAtFront(Node node)
    {
        node.Prev = null;
        node.Next = _head;
        if (_head is not null) _head.Prev = node;
        _head = node;
        _tail ??= node;
    }

    private void Unlink(Node node)
    {
        if (node.Prev is not null) node.Prev.Next = node.Next; else _head = node.Next;
        if (node.Next is not null) node.Next.Prev = node.Prev; else _tail = node.Prev;
        node.Prev = node.Next = null;
    }
}
