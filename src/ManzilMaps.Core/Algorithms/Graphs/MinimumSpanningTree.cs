using ManzilMaps.Core.Algorithms.Sorting;
using ManzilMaps.Core.DataStructures;

namespace ManzilMaps.Core.Algorithms.Graphs;

/// <summary>A minimum spanning tree (or forest, if the graph is disconnected).</summary>
/// <param name="Algorithm">Name of the algorithm that produced it.</param>
/// <param name="Edges">Edges in the tree.</param>
/// <param name="TotalWeight">Sum of edge weights.</param>
public sealed record SpanningTree(string Algorithm, IReadOnlyList<Edge> Edges, double TotalWeight);

/// <summary>
/// Minimum spanning tree algorithms for undirected graphs. Both rely on the <i>cut property</i>:
/// the lightest edge crossing any cut of the graph belongs to some MST.
/// </summary>
public static class MinimumSpanningTree
{
    /// <summary>
    /// Kruskal's algorithm: sort edges by weight and add each one that joins two different components.
    /// </summary>
    /// <remarks>
    /// <b>Complexity:</b> O(E log E) for the sort (our own merge sort) + O(E·α(V)) for union-find.
    /// Best for sparse graphs or when edges are already available as a list.
    /// </remarks>
    /// <param name="graph">An undirected graph.</param>
    public static SpanningTree Kruskal(WeightedGraph graph)
    {
        Edge[] edges = graph.Edges().ToArray();
        MergeSort.Sort(edges, Comparer<Edge>.Create((a, b) => a.Weight.CompareTo(b.Weight)));

        var dsu = new DisjointSet(graph.VertexCount);
        var tree = new List<Edge>(Math.Max(0, graph.VertexCount - 1));
        double total = 0;
        foreach (Edge e in edges)
        {
            if (!dsu.Union(e.From, e.To)) continue; // would create a cycle
            tree.Add(e);
            total += e.Weight;
            if (tree.Count == graph.VertexCount - 1) break; // spanning tree complete
        }
        return new SpanningTree("Kruskal", tree, total);
    }

    /// <summary>
    /// Prim's algorithm (eager version): grow one tree from a root, always attaching the closest outside vertex.
    /// </summary>
    /// <remarks>
    /// <b>Complexity:</b> O(E log V) with the indexed priority queue, which holds at most one entry per
    /// vertex. Restarts from every unvisited vertex, so a disconnected graph yields a spanning forest.
    /// </remarks>
    /// <param name="graph">An undirected graph.</param>
    public static SpanningTree Prim(WeightedGraph graph)
    {
        int n = graph.VertexCount;
        var inTree = new bool[n];
        var bestEdge = new Edge?[n];
        var pq = new IndexedMinPriorityQueue(n);
        var tree = new List<Edge>();
        double total = 0;

        for (int root = 0; root < n; root++)
        {
            if (inTree[root]) continue;
            pq.Insert(root, 0);
            while (!pq.IsEmpty)
            {
                int u = pq.DequeueMin();
                inTree[u] = true;
                if (bestEdge[u] is Edge chosen)
                {
                    tree.Add(chosen);
                    total += chosen.Weight;
                }
                foreach (Edge e in graph.Neighbors(u))
                {
                    if (inTree[e.To]) continue;
                    if (bestEdge[e.To] is null || e.Weight < bestEdge[e.To]!.Value.Weight)
                    {
                        bestEdge[e.To] = e;
                        pq.InsertOrDecrease(e.To, e.Weight);
                    }
                }
            }
        }
        return new SpanningTree("Prim", tree, total);
    }
}
