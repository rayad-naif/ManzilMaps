using ManzilMaps.Core.DataStructures;

namespace ManzilMaps.Core.Algorithms.Graphs;

/// <summary>The outcome of a single-pair shortest-path query.</summary>
/// <param name="Algorithm">Name of the algorithm that produced it.</param>
/// <param name="Path">Vertices from source to target inclusive; empty if unreachable.</param>
/// <param name="Cost">Total path cost; <see cref="double.PositiveInfinity"/> if unreachable.</param>
/// <param name="VerticesExplored">How many vertices were settled/relaxed — a measure of search effort.</param>
public sealed record PathResult(string Algorithm, IReadOnlyList<int> Path, double Cost, int VerticesExplored)
{
    /// <summary>True when the target was reachable.</summary>
    public bool Found => Path.Count > 0;
}

/// <summary>Single-source distances plus predecessor links for path reconstruction.</summary>
/// <param name="Distances">Shortest distance from the source to each vertex.</param>
/// <param name="Previous">Predecessor of each vertex on its shortest path, or -1.</param>
public sealed record ShortestPathTree(double[] Distances, int[] Previous)
{
    /// <summary>Rebuilds the path to <paramref name="target"/> by walking predecessors back to the source.</summary>
    /// <param name="target">Destination vertex.</param>
    public IReadOnlyList<int> PathTo(int target) => ShortestPath.Reconstruct(Previous, Distances, target);
}

/// <summary>
/// Shortest-path algorithms: Dijkstra, A*, Bellman–Ford and Floyd–Warshall.
/// </summary>
public static class ShortestPath
{
    /// <summary>
    /// Dijkstra's algorithm for graphs with non-negative weights, using an indexed priority queue.
    /// </summary>
    /// <remarks>
    /// <para><b>Idea:</b> grow a set of "settled" vertices whose distance is final, always settling the
    /// unsettled vertex with the smallest tentative distance next. Non-negative weights guarantee no later
    /// path can undercut it (greedy-choice property).</para>
    /// <para><b>Complexity:</b> O((V + E) log V) time, O(V) extra space.</para>
    /// </remarks>
    /// <param name="graph">Graph with non-negative edge weights.</param>
    /// <param name="source">Start vertex.</param>
    /// <param name="target">Optional early-exit target; pass -1 to compute the full tree.</param>
    /// <param name="explored">Number of vertices settled.</param>
    public static ShortestPathTree Dijkstra(WeightedGraph graph, int source, int target, out int explored)
    {
        int n = graph.VertexCount;
        var dist = new double[n];
        var prev = new int[n];
        Array.Fill(dist, double.PositiveInfinity);
        Array.Fill(prev, -1);

        var pq = new IndexedMinPriorityQueue(n);
        dist[source] = 0;
        pq.Insert(source, 0);
        explored = 0;

        while (!pq.IsEmpty)
        {
            int u = pq.DequeueMin();
            explored++;
            if (u == target) break; // u's distance is final once dequeued

            foreach (Edge e in graph.Neighbors(u))
            {
                if (e.Weight < 0) throw new ArgumentException("Dijkstra requires non-negative weights; use Bellman–Ford.");
                double candidate = dist[u] + e.Weight;
                if (candidate < dist[e.To]) // relaxation
                {
                    dist[e.To] = candidate;
                    prev[e.To] = u;
                    pq.InsertOrDecrease(e.To, candidate);
                }
            }
        }
        return new ShortestPathTree(dist, prev);
    }

    /// <summary>Dijkstra between two vertices.</summary>
    /// <param name="graph">Graph with non-negative weights.</param>
    /// <param name="source">Start vertex.</param>
    /// <param name="target">Destination vertex.</param>
    public static PathResult Dijkstra(WeightedGraph graph, int source, int target)
    {
        ShortestPathTree tree = Dijkstra(graph, source, target, out int explored);
        return new PathResult("Dijkstra", tree.PathTo(target), tree.Distances[target], explored);
    }

    /// <summary>
    /// A* search: Dijkstra guided by a heuristic estimate <c>h(v)</c> of the remaining distance.
    /// </summary>
    /// <remarks>
    /// <para>Vertices are ordered by <c>f(v) = g(v) + h(v)</c>. If <c>h</c> is <i>admissible</i> (never
    /// overestimates) and <i>consistent</i> (<c>h(u) ≤ w(u,v) + h(v)</c>) the first time the target is
    /// dequeued its cost is optimal, and each vertex is settled at most once. Straight-line distance on a
    /// road map satisfies both, because a road can never be shorter than the straight line.</para>
    /// <para><b>Complexity:</b> same worst case as Dijkstra, but typically explores far fewer vertices
    /// because the heuristic steers the search toward the goal.</para>
    /// </remarks>
    /// <param name="graph">Graph with non-negative weights.</param>
    /// <param name="source">Start vertex.</param>
    /// <param name="target">Destination vertex.</param>
    /// <param name="heuristic">Admissible, consistent estimate of distance from a vertex to the target.</param>
    public static PathResult AStar(WeightedGraph graph, int source, int target, Func<int, double> heuristic)
    {
        int n = graph.VertexCount;
        var g = new double[n];
        var prev = new int[n];
        var closed = new bool[n];
        Array.Fill(g, double.PositiveInfinity);
        Array.Fill(prev, -1);

        var open = new IndexedMinPriorityQueue(n);
        g[source] = 0;
        open.Insert(source, heuristic(source));
        int explored = 0;

        while (!open.IsEmpty)
        {
            int u = open.DequeueMin();
            closed[u] = true;
            explored++;
            if (u == target) break;

            foreach (Edge e in graph.Neighbors(u))
            {
                if (closed[e.To]) continue;
                double tentative = g[u] + e.Weight;
                if (tentative < g[e.To])
                {
                    g[e.To] = tentative;
                    prev[e.To] = u;
                    open.InsertOrDecrease(e.To, tentative + heuristic(e.To));
                }
            }
        }
        return new PathResult("A*", Reconstruct(prev, g, target), g[target], explored);
    }

    /// <summary>
    /// Bellman–Ford: handles negative edge weights and detects negative cycles.
    /// </summary>
    /// <remarks>
    /// <para>Any shortest simple path has at most V−1 edges, so relaxing every edge V−1 times is enough.
    /// If a V-th pass still improves something, a negative cycle is reachable. This version stops early
    /// as soon as a full pass makes no change.</para>
    /// <para><b>Complexity:</b> O(V·E) time, O(V) space.</para>
    /// </remarks>
    /// <param name="graph">Any weighted graph.</param>
    /// <param name="source">Start vertex.</param>
    /// <param name="hasNegativeCycle">True if a negative cycle is reachable from the source.</param>
    public static ShortestPathTree BellmanFord(WeightedGraph graph, int source, out bool hasNegativeCycle)
    {
        int n = graph.VertexCount;
        var dist = new double[n];
        var prev = new int[n];
        Array.Fill(dist, double.PositiveInfinity);
        Array.Fill(prev, -1);
        dist[source] = 0;

        // Materialise directed edges once (undirected edges become two arcs).
        var arcs = new List<Edge>();
        for (int v = 0; v < n; v++) arcs.AddRange(graph.Neighbors(v));

        hasNegativeCycle = false;
        for (int pass = 0; pass < n; pass++)
        {
            bool changed = false;
            foreach (Edge e in arcs)
            {
                if (double.IsPositiveInfinity(dist[e.From])) continue;
                double candidate = dist[e.From] + e.Weight;
                if (candidate < dist[e.To])
                {
                    dist[e.To] = candidate;
                    prev[e.To] = e.From;
                    changed = true;
                }
            }
            if (!changed) return new ShortestPathTree(dist, prev);
            if (pass == n - 1) hasNegativeCycle = true; // still relaxing on the V-th pass
        }
        return new ShortestPathTree(dist, prev);
    }

    /// <summary>Bellman–Ford between two vertices.</summary>
    /// <param name="graph">Any weighted graph without reachable negative cycles.</param>
    /// <param name="source">Start vertex.</param>
    /// <param name="target">Destination vertex.</param>
    public static PathResult BellmanFord(WeightedGraph graph, int source, int target)
    {
        ShortestPathTree tree = BellmanFord(graph, source, out bool negative);
        if (negative) throw new InvalidOperationException("Graph contains a negative cycle reachable from the source.");
        return new PathResult("Bellman–Ford", tree.PathTo(target), tree.Distances[target], graph.VertexCount);
    }

    /// <summary>
    /// Floyd–Warshall all-pairs shortest paths via dynamic programming.
    /// </summary>
    /// <remarks>
    /// <para><b>Recurrence:</b> <c>d_k[i,j] = min(d_{k−1}[i,j], d_{k−1}[i,k] + d_{k−1}[k,j])</c> — the best
    /// i→j path using only intermediate vertices from <c>{0..k}</c>. The k dimension is rolled into a
    /// single matrix updated in place.</para>
    /// <para><b>Complexity:</b> Θ(V³) time, Θ(V²) space. Ideal for dense or small graphs where every pair is needed.</para>
    /// </remarks>
    /// <param name="graph">Weighted graph without negative cycles.</param>
    /// <param name="next">Successor matrix: <c>next[i,j]</c> is the vertex after i on the best i→j path, or -1.</param>
    /// <returns>The distance matrix.</returns>
    public static double[,] FloydWarshall(WeightedGraph graph, out int[,] next)
    {
        int n = graph.VertexCount;
        var d = new double[n, n];
        next = new int[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                d[i, j] = i == j ? 0 : double.PositiveInfinity;
                next[i, j] = i == j ? i : -1;
            }

        for (int u = 0; u < n; u++)
            foreach (Edge e in graph.Neighbors(u))
                if (e.Weight < d[u, e.To]) { d[u, e.To] = e.Weight; next[u, e.To] = e.To; }

        for (int k = 0; k < n; k++)
            for (int i = 0; i < n; i++)
            {
                double dik = d[i, k];
                if (double.IsPositiveInfinity(dik)) continue; // nothing to gain through k
                for (int j = 0; j < n; j++)
                {
                    double through = dik + d[k, j];
                    if (through < d[i, j]) { d[i, j] = through; next[i, j] = next[i, k]; }
                }
            }
        return d;
    }

    /// <summary>Extracts an i→j path from a Floyd–Warshall successor matrix.</summary>
    /// <param name="next">Successor matrix from <see cref="FloydWarshall"/>.</param>
    /// <param name="from">Start vertex.</param>
    /// <param name="to">End vertex.</param>
    public static IReadOnlyList<int> FloydWarshallPath(int[,] next, int from, int to)
    {
        if (next[from, to] == -1) return [];
        var path = new List<int> { from };
        while (from != to)
        {
            from = next[from, to];
            path.Add(from);
        }
        return path;
    }

    internal static IReadOnlyList<int> Reconstruct(int[] prev, double[] dist, int target)
    {
        if (double.IsPositiveInfinity(dist[target])) return [];
        var path = new List<int>();
        for (int v = target; v != -1; v = prev[v])
        {
            path.Add(v);
            if (path.Count > prev.Length) throw new InvalidOperationException("Cycle in predecessor links.");
        }
        path.Reverse();
        return path;
    }
}
