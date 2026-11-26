using RouteForge.Core.DataStructures;

namespace RouteForge.Core.Algorithms.Graphs;

/// <summary>
/// Unweighted graph traversals: breadth-first search, depth-first search and connected components.
/// All are O(V + E) time and O(V) space.
/// </summary>
public static class Traversal
{
    /// <summary>
    /// Breadth-first search. Visits vertices in order of hop count from the source, so it also
    /// yields the minimum number of edges to each vertex.
    /// </summary>
    /// <param name="graph">The graph (weights are ignored).</param>
    /// <param name="source">Start vertex.</param>
    /// <returns>Visit order and hop distance per vertex (-1 if unreachable).</returns>
    public static (IReadOnlyList<int> Order, int[] Hops) BreadthFirst(WeightedGraph graph, int source)
    {
        var hops = new int[graph.VertexCount];
        Array.Fill(hops, -1);
        var order = new List<int>();

        // Array-backed queue: each vertex is enqueued at most once, so V slots suffice.
        var queue = new int[graph.VertexCount];
        int head = 0, tail = 0;
        queue[tail++] = source;
        hops[source] = 0;

        while (head < tail)
        {
            int u = queue[head++];
            order.Add(u);
            foreach (Edge e in graph.Neighbors(u))
            {
                if (hops[e.To] != -1) continue;
                hops[e.To] = hops[u] + 1;
                queue[tail++] = e.To;
            }
        }
        return (order, hops);
    }

    /// <summary>
    /// Iterative depth-first search in the same order a recursive DFS would produce,
    /// without risking a stack overflow on deep graphs.
    /// </summary>
    /// <param name="graph">The graph.</param>
    /// <param name="source">Start vertex.</param>
    /// <returns>Vertices in pre-order.</returns>
    public static IReadOnlyList<int> DepthFirst(WeightedGraph graph, int source)
    {
        var visited = new bool[graph.VertexCount];
        var order = new List<int>();
        // Stack of (vertex, index of next neighbour to try) mimics recursion frames exactly.
        var stack = new Stack<(int Vertex, int NextEdge)>();
        stack.Push((source, 0));
        visited[source] = true;
        order.Add(source);

        while (stack.Count > 0)
        {
            var (u, i) = stack.Pop();
            IReadOnlyList<Edge> adj = graph.Neighbors(u);
            while (i < adj.Count && visited[adj[i].To]) i++;
            if (i == adj.Count) continue; // frame finished

            stack.Push((u, i + 1)); // resume here later
            int v = adj[i].To;
            visited[v] = true;
            order.Add(v);
            stack.Push((v, 0));
        }
        return order;
    }

    /// <summary>
    /// Labels each vertex with its connected-component id (treating edges as undirected), using union-find.
    /// </summary>
    /// <param name="graph">The graph.</param>
    /// <returns>Number of components and a component id per vertex (ids are 0..count-1).</returns>
    public static (int Count, int[] ComponentOf) ConnectedComponents(WeightedGraph graph)
    {
        var dsu = new DisjointSet(graph.VertexCount);
        foreach (Edge e in graph.Edges()) dsu.Union(e.From, e.To);

        var ids = new Dictionary<int, int>();
        var component = new int[graph.VertexCount];
        for (int v = 0; v < graph.VertexCount; v++)
        {
            int root = dsu.Find(v);
            if (!ids.TryGetValue(root, out int id)) ids[root] = id = ids.Count;
            component[v] = id;
        }
        return (dsu.SetCount, component);
    }
}
