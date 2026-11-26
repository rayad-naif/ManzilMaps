using ManzilMaps.Core.DataStructures;

namespace ManzilMaps.Core.Algorithms.Graphs;

/// <summary>
/// Algorithms on directed graphs: topological ordering and strongly connected components.
/// </summary>
public static class DirectedGraphAnalysis
{
    /// <summary>
    /// Kahn's algorithm for topological sorting, with deterministic tie-breaking.
    /// </summary>
    /// <remarks>
    /// <para>Repeatedly removes a vertex with in-degree 0. If vertices remain when none has in-degree 0,
    /// they all lie on or behind a cycle, so no ordering exists.</para>
    /// <para>A min-heap of ready vertices makes the result the lexicographically smallest valid order,
    /// which keeps schedules stable and testable. <b>Complexity:</b> O(V log V + E).</para>
    /// </remarks>
    /// <param name="graph">A directed graph; an edge u→v means "u must come before v".</param>
    /// <param name="order">A valid order, or the partial order produced before a cycle blocked progress.</param>
    /// <param name="blocked">Vertices that could not be ordered because of a cycle (empty when acyclic).</param>
    /// <returns>True if the graph is a DAG.</returns>
    public static bool TryTopologicalSort(WeightedGraph graph, out IReadOnlyList<int> order, out IReadOnlyList<int> blocked)
    {
        if (!graph.IsDirected) throw new ArgumentException("Topological sort needs a directed graph.", nameof(graph));
        int n = graph.VertexCount;
        var inDegree = new int[n];
        for (int u = 0; u < n; u++)
            foreach (Edge e in graph.Neighbors(u)) inDegree[e.To]++;

        var ready = new MinHeap<int>();
        for (int v = 0; v < n; v++) if (inDegree[v] == 0) ready.Push(v);

        var result = new List<int>(n);
        while (ready.TryPop(out int u))
        {
            result.Add(u);
            foreach (Edge e in graph.Neighbors(u))
                if (--inDegree[e.To] == 0) ready.Push(e.To);
        }

        order = result;
        blocked = Enumerable.Range(0, n).Where(v => inDegree[v] > 0).ToList();
        return result.Count == n;
    }

    /// <summary>
    /// Tarjan's strongly connected components algorithm (iterative, so deep graphs cannot overflow the stack).
    /// </summary>
    /// <remarks>
    /// <para>A single DFS assigns each vertex a discovery index and a <i>low-link</i>: the smallest index
    /// reachable from its DFS subtree using at most one back edge to a vertex still on the stack. A vertex whose
    /// low-link equals its own index is the root of an SCC, and everything above it on the stack belongs to it.</para>
    /// <para><b>Complexity:</b> O(V + E). Components are emitted in reverse topological order of the condensation.</para>
    /// </remarks>
    /// <param name="graph">A directed graph.</param>
    /// <returns>Each strongly connected component as a list of vertices.</returns>
    public static IReadOnlyList<IReadOnlyList<int>> StronglyConnectedComponents(WeightedGraph graph)
    {
        int n = graph.VertexCount;
        var index = new int[n];
        var low = new int[n];
        var onStack = new bool[n];
        Array.Fill(index, -1);
        var sccStack = new Stack<int>();
        var callStack = new Stack<(int Vertex, int NextEdge)>();
        var components = new List<IReadOnlyList<int>>();
        int counter = 0;

        for (int start = 0; start < n; start++)
        {
            if (index[start] != -1) continue;
            callStack.Push((start, 0));

            while (callStack.Count > 0)
            {
                var (u, i) = callStack.Pop();
                if (i == 0) // first time we enter u
                {
                    index[u] = low[u] = counter++;
                    sccStack.Push(u);
                    onStack[u] = true;
                }

                IReadOnlyList<Edge> adj = graph.Neighbors(u);
                bool descended = false;
                for (; i < adj.Count; i++)
                {
                    int v = adj[i].To;
                    if (index[v] == -1)
                    {
                        callStack.Push((u, i + 1)); // come back to u's next edge afterwards
                        callStack.Push((v, 0));
                        descended = true;
                        break;
                    }
                    if (onStack[v]) low[u] = Math.Min(low[u], index[v]);
                }
                if (descended) continue;

                // u is finished: is it an SCC root?
                if (low[u] == index[u])
                {
                    var component = new List<int>();
                    int w;
                    do
                    {
                        w = sccStack.Pop();
                        onStack[w] = false;
                        component.Add(w);
                    } while (w != u);
                    component.Sort();
                    components.Add(component);
                }

                // Propagate low-link to the parent frame (the caller that descended into u).
                if (callStack.Count > 0)
                {
                    int parent = callStack.Peek().Vertex;
                    low[parent] = Math.Min(low[parent], low[u]);
                }
            }
        }
        return components;
    }
}
