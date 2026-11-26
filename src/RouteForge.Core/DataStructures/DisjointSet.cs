namespace RouteForge.Core.DataStructures;

/// <summary>
/// Disjoint-set forest (union-find) with union by rank and path compression.
/// </summary>
/// <remarks>
/// With both optimisations each operation runs in amortised O(α(n)), where α is the inverse
/// Ackermann function — under 5 for any input that fits in memory, so effectively constant.
/// Used by Kruskal's MST and connected-component counting.
/// </remarks>
public sealed class DisjointSet
{
    private readonly int[] _parent;
    private readonly byte[] _rank; // rank ≤ log₂ n, so a byte is plenty

    /// <summary>Creates <paramref name="size"/> singleton sets <c>{0}, {1}, …</c>.</summary>
    /// <param name="size">Number of elements.</param>
    public DisjointSet(int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        _parent = new int[size];
        _rank = new byte[size];
        for (int i = 0; i < size; i++) _parent[i] = i;
        SetCount = size;
    }

    /// <summary>Number of disjoint sets remaining.</summary>
    public int SetCount { get; private set; }

    /// <summary>Returns the representative of the set containing <paramref name="x"/>.</summary>
    /// <param name="x">An element.</param>
    public int Find(int x)
    {
        // Two-pass iterative path compression: find the root, then point every node on the path at it.
        int root = x;
        while (_parent[root] != root) root = _parent[root];
        while (_parent[x] != root)
        {
            int next = _parent[x];
            _parent[x] = root;
            x = next;
        }
        return root;
    }

    /// <summary>Merges the sets containing <paramref name="a"/> and <paramref name="b"/>.</summary>
    /// <param name="a">First element.</param>
    /// <param name="b">Second element.</param>
    /// <returns>False if they were already in the same set.</returns>
    public bool Union(int a, int b)
    {
        int ra = Find(a), rb = Find(b);
        if (ra == rb) return false;

        // Attach the shorter tree beneath the taller one so height grows only on ties.
        if (_rank[ra] < _rank[rb]) (ra, rb) = (rb, ra);
        _parent[rb] = ra;
        if (_rank[ra] == _rank[rb]) _rank[ra]++;
        SetCount--;
        return true;
    }

    /// <summary>True if both elements are in the same set.</summary>
    /// <param name="a">First element.</param>
    /// <param name="b">Second element.</param>
    public bool Connected(int a, int b) => Find(a) == Find(b);
}
