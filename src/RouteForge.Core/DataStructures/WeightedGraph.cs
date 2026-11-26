namespace RouteForge.Core.DataStructures;

/// <summary>A directed, weighted edge.</summary>
/// <param name="From">Source vertex.</param>
/// <param name="To">Target vertex.</param>
/// <param name="Weight">Edge cost (distance, time, money, …).</param>
public readonly record struct Edge(int From, int To, double Weight);

/// <summary>
/// A weighted graph over vertices <c>0 .. V-1</c> stored as adjacency lists.
/// </summary>
/// <remarks>
/// Adjacency lists use O(V + E) memory and let algorithms iterate a vertex's neighbours in
/// O(deg(v)) — the right choice for sparse road networks, where E ≈ 3V rather than V².
/// An undirected edge is stored as two directed edges.
/// </remarks>
public sealed class WeightedGraph
{
    private readonly List<Edge>[] _adjacency;

    /// <summary>Creates a graph with <paramref name="vertexCount"/> vertices and no edges.</summary>
    /// <param name="vertexCount">Number of vertices.</param>
    /// <param name="directed">Whether <see cref="AddEdge"/> creates one-way edges.</param>
    public WeightedGraph(int vertexCount, bool directed = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(vertexCount);
        IsDirected = directed;
        _adjacency = new List<Edge>[vertexCount];
        for (int i = 0; i < vertexCount; i++) _adjacency[i] = [];
    }

    /// <summary>Number of vertices.</summary>
    public int VertexCount => _adjacency.Length;

    /// <summary>Number of logical edges (an undirected edge counts once).</summary>
    public int EdgeCount { get; private set; }

    /// <summary>Whether edges are one-way.</summary>
    public bool IsDirected { get; }

    /// <summary>Adds an edge (and its reverse when undirected).</summary>
    /// <param name="from">Source vertex.</param>
    /// <param name="to">Target vertex.</param>
    /// <param name="weight">Edge cost.</param>
    public void AddEdge(int from, int to, double weight)
    {
        ValidateVertex(from);
        ValidateVertex(to);
        _adjacency[from].Add(new Edge(from, to, weight));
        if (!IsDirected && from != to) _adjacency[to].Add(new Edge(to, from, weight));
        EdgeCount++;
    }

    /// <summary>Outgoing edges of a vertex.</summary>
    /// <param name="vertex">The vertex.</param>
    public IReadOnlyList<Edge> Neighbors(int vertex)
    {
        ValidateVertex(vertex);
        return _adjacency[vertex];
    }

    /// <summary>True if an edge <paramref name="from"/> → <paramref name="to"/> exists. O(deg(from)).</summary>
    /// <param name="from">Source vertex.</param>
    /// <param name="to">Target vertex.</param>
    public bool HasEdge(int from, int to) => _adjacency[from].Exists(e => e.To == to);

    /// <summary>
    /// Every logical edge once. For undirected graphs only the copy with <c>From &lt; To</c> is
    /// returned (self-loops included once).
    /// </summary>
    public IEnumerable<Edge> Edges()
    {
        foreach (List<Edge> list in _adjacency)
            foreach (Edge e in list)
                if (IsDirected || e.From <= e.To)
                    yield return e;
    }

    /// <summary>Returns a copy of this graph with every edge reversed (the transpose).</summary>
    public WeightedGraph Reverse()
    {
        var r = new WeightedGraph(VertexCount, IsDirected);
        foreach (Edge e in Edges()) r.AddEdge(e.To, e.From, e.Weight);
        return r;
    }

    private void ValidateVertex(int v)
    {
        if ((uint)v >= (uint)_adjacency.Length)
            throw new ArgumentOutOfRangeException(nameof(v), v, $"Vertex must be in [0, {_adjacency.Length}).");
    }
}
