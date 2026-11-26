using ManzilMaps.Core.Algorithms.Graphs;
using ManzilMaps.Core.DataStructures;

namespace ManzilMaps.Tests;

public class GraphAlgorithmTests
{
    /// <summary>Random graph with points on a plane and Euclidean-or-longer edge weights.</summary>
    private static (WeightedGraph Graph, (double X, double Y)[] Points) RandomGeometricGraph(int seed, int n = 60, int edges = 180, bool directed = false)
    {
        var rng = new Random(seed);
        var pts = Enumerable.Range(0, n).Select(_ => (rng.NextDouble() * 50, rng.NextDouble() * 50)).ToArray();
        var g = new WeightedGraph(n, directed);
        for (int i = 0; i < edges; i++)
        {
            int a = rng.Next(n), b = rng.Next(n);
            if (a == b) continue;
            double d = Math.Sqrt(Math.Pow(pts[a].Item1 - pts[b].Item1, 2) + Math.Pow(pts[a].Item2 - pts[b].Item2, 2));
            g.AddEdge(a, b, d * (1 + rng.NextDouble()));
        }
        return (g, pts);
    }

    private static double PathCost(WeightedGraph g, IReadOnlyList<int> path)
    {
        double total = 0;
        for (int i = 0; i + 1 < path.Count; i++)
            total += g.Neighbors(path[i]).Where(e => e.To == path[i + 1]).Min(e => e.Weight);
        return total;
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void AllShortestPathAlgorithmsAgree(int seed)
    {
        var (g, pts) = RandomGeometricGraph(seed);
        double[,] all = ShortestPath.FloydWarshall(g, out int[,] next);
        var rng = new Random(seed * 31);

        for (int q = 0; q < 25; q++)
        {
            int s = rng.Next(g.VertexCount), t = rng.Next(g.VertexCount);
            var dij = ShortestPath.Dijkstra(g, s, t);
            var bf = ShortestPath.BellmanFord(g, s, t);
            var astar = ShortestPath.AStar(g, s, t, v => Math.Sqrt(Math.Pow(pts[v].X - pts[t].X, 2) + Math.Pow(pts[v].Y - pts[t].Y, 2)));

            Assert.Equal(all[s, t], dij.Cost, 9);
            Assert.Equal(all[s, t], bf.Cost, 9);
            Assert.Equal(all[s, t], astar.Cost, 9);
            Assert.True(astar.VerticesExplored <= dij.VerticesExplored + 1);

            if (dij.Found)
            {
                Assert.Equal(s, dij.Path[0]);
                Assert.Equal(t, dij.Path[^1]);
                Assert.Equal(dij.Cost, PathCost(g, dij.Path), 9);
                Assert.Equal(dij.Cost, PathCost(g, ShortestPath.FloydWarshallPath(next, s, t)), 9);
            }
            else Assert.True(double.IsPositiveInfinity(all[s, t]));
        }
    }

    [Fact]
    public void Dijkstra_KnownSmallGraph()
    {
        //   0 --1-- 1 --1-- 2
        //    \_____ 5 _____/
        var g = new WeightedGraph(3);
        g.AddEdge(0, 1, 1); g.AddEdge(1, 2, 1); g.AddEdge(0, 2, 5);
        var r = ShortestPath.Dijkstra(g, 0, 2);
        Assert.Equal(2, r.Cost);
        Assert.Equal(new[] { 0, 1, 2 }, r.Path);
    }

    [Fact]
    public void Unreachable_ReturnsEmptyPath()
    {
        var g = new WeightedGraph(3);
        g.AddEdge(0, 1, 1);
        var r = ShortestPath.Dijkstra(g, 0, 2);
        Assert.False(r.Found);
        Assert.True(double.IsPositiveInfinity(r.Cost));
    }

    [Fact]
    public void BellmanFord_HandlesNegativeEdgesAndDetectsCycles()
    {
        var g = new WeightedGraph(4, directed: true);
        g.AddEdge(0, 1, 4); g.AddEdge(0, 2, 5); g.AddEdge(2, 1, -3); g.AddEdge(1, 3, 2);
        var tree = ShortestPath.BellmanFord(g, 0, out bool neg);
        Assert.False(neg);
        Assert.Equal(4, tree.Distances[3]); // 0→2→1→3 = 5 − 3 + 2
        Assert.Equal(new[] { 0, 2, 1, 3 }, tree.PathTo(3));

        g.AddEdge(3, 2, -5); // cycle 2→1→3→2 = −3 + 2 − 5 = −6
        ShortestPath.BellmanFord(g, 0, out neg);
        Assert.True(neg);
    }

    [Fact]
    public void Dijkstra_RejectsNegativeWeights()
    {
        var g = new WeightedGraph(2, directed: true);
        g.AddEdge(0, 1, -1);
        Assert.Throws<ArgumentException>(() => ShortestPath.Dijkstra(g, 0, 1));
    }

    [Theory]
    [InlineData(11)] [InlineData(12)] [InlineData(13)]
    public void KruskalAndPrimProduceSameWeight(int seed)
    {
        var (g, _) = RandomGeometricGraph(seed, n: 80, edges: 400);
        var k = MinimumSpanningTree.Kruskal(g);
        var p = MinimumSpanningTree.Prim(g);
        var (components, _) = Traversal.ConnectedComponents(g);

        Assert.Equal(k.TotalWeight, p.TotalWeight, 9);
        Assert.Equal(g.VertexCount - components, k.Edges.Count); // spanning forest edge count
        Assert.Equal(k.Edges.Count, p.Edges.Count);
    }

    [Fact]
    public void Mst_KnownExample()
    {
        var g = new WeightedGraph(4);
        g.AddEdge(0, 1, 1); g.AddEdge(1, 2, 2); g.AddEdge(2, 3, 3); g.AddEdge(3, 0, 4); g.AddEdge(0, 2, 5);
        Assert.Equal(6, MinimumSpanningTree.Kruskal(g).TotalWeight);
        Assert.Equal(6, MinimumSpanningTree.Prim(g).TotalWeight);
    }

    [Fact]
    public void Bfs_ComputesHopCounts()
    {
        var g = new WeightedGraph(5);
        g.AddEdge(0, 1, 9); g.AddEdge(1, 2, 9); g.AddEdge(0, 3, 9); g.AddEdge(3, 2, 9);
        var (order, hops) = Traversal.BreadthFirst(g, 0);
        Assert.Equal(new[] { 0, 1, 2, 1, -1 }, hops);
        Assert.Equal(4, order.Count);
    }

    [Fact]
    public void Dfs_MatchesRecursiveOrder()
    {
        var (g, _) = RandomGeometricGraph(21, n: 40, edges: 80);
        var expected = new List<int>();
        var seen = new bool[g.VertexCount];
        void Recurse(int u)
        {
            seen[u] = true; expected.Add(u);
            foreach (var e in g.Neighbors(u)) if (!seen[e.To]) Recurse(e.To);
        }
        Recurse(0);
        Assert.Equal(expected, Traversal.DepthFirst(g, 0));
    }

    [Fact]
    public void TopologicalSort_OrdersDagAndDetectsCycle()
    {
        var g = new WeightedGraph(5, directed: true);
        g.AddEdge(0, 2, 1); g.AddEdge(1, 2, 1); g.AddEdge(2, 3, 1); g.AddEdge(3, 4, 1);
        Assert.True(DirectedGraphAnalysis.TryTopologicalSort(g, out var order, out var blocked));
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, order);
        Assert.Empty(blocked);

        g.AddEdge(4, 2, 1);
        Assert.False(DirectedGraphAnalysis.TryTopologicalSort(g, out order, out blocked));
        Assert.Equal(new[] { 0, 1 }, order);
        Assert.Equal(new[] { 2, 3, 4 }, blocked);
    }

    [Theory]
    [InlineData(31)] [InlineData(32)] [InlineData(33)]
    public void Tarjan_MatchesMutualReachability(int seed)
    {
        var (g, _) = RandomGeometricGraph(seed, n: 40, edges: 70, directed: true);
        int n = g.VertexCount;

        // Brute force: u and v share an SCC iff each reaches the other.
        var reach = new bool[n][];
        for (int s = 0; s < n; s++)
        {
            reach[s] = new bool[n];
            foreach (int v in Traversal.BreadthFirst(g, s).Order) reach[s][v] = true;
        }

        var sccs = DirectedGraphAnalysis.StronglyConnectedComponents(g);
        Assert.Equal(n, sccs.Sum(c => c.Count));
        var compOf = new int[n];
        for (int c = 0; c < sccs.Count; c++) foreach (int v in sccs[c]) compOf[v] = c;

        for (int u = 0; u < n; u++)
            for (int v = 0; v < n; v++)
                Assert.Equal(reach[u][v] && reach[v][u], compOf[u] == compOf[v]);
    }
}

public class KShortestPathTests
{
    /// <summary>Every simple s→t path by exhaustive DFS, sorted by cost — the brute-force reference.</summary>
    private static List<(List<int> Path, double Cost)> AllSimplePaths(WeightedGraph g, int s, int t)
    {
        var result = new List<(List<int>, double)>();
        var onPath = new bool[g.VertexCount];
        var path = new List<int> { s };
        onPath[s] = true;
        void Dfs(int u, double cost)
        {
            if (u == t) { result.Add((new List<int>(path), cost)); return; }
            foreach (var e in g.Neighbors(u))
            {
                if (onPath[e.To]) continue;
                onPath[e.To] = true; path.Add(e.To);
                Dfs(e.To, cost + e.Weight);
                path.RemoveAt(path.Count - 1); onPath[e.To] = false;
            }
        }
        Dfs(s, 0);
        return result.OrderBy(r => r.Item2).ToList();
    }

    [Theory]
    [InlineData(1, false)] [InlineData(2, false)] [InlineData(3, true)] [InlineData(4, true)] [InlineData(5, false)]
    public void Yen_MatchesBruteForceEnumeration(int seed, bool directed)
    {
        var rng = new Random(seed);
        var g = new WeightedGraph(9, directed);
        for (int i = 0; i < 20; i++)
        {
            int a = rng.Next(9), b = rng.Next(9);
            if (a != b && !g.HasEdge(a, b)) g.AddEdge(a, b, rng.Next(1, 30));
        }
        var expected = AllSimplePaths(g, 0, 8);
        var actual = KShortestPaths.Yen(g, 0, 8).Take(12).ToList();

        Assert.Equal(Math.Min(12, expected.Count), actual.Count);
        for (int i = 0; i < actual.Count; i++)
        {
            Assert.Equal(expected[i].Cost, actual[i].Cost, 9);                       // same cost sequence
            Assert.Equal(actual[i].Path.Count, actual[i].Path.Distinct().Count());   // loop-free
            Assert.Contains(expected, e => e.Path.SequenceEqual(actual[i].Path));   // a real path
        }
        Assert.Equal(actual.Count, actual.Select(p => string.Join(',', p.Path)).Distinct().Count()); // no duplicates
    }

    [Fact]
    public void Yen_FirstPathIsDijkstra_AndStopsWhenExhausted()
    {
        var g = new WeightedGraph(4);
        g.AddEdge(0, 1, 1); g.AddEdge(1, 3, 1); g.AddEdge(0, 2, 2); g.AddEdge(2, 3, 2);
        var paths = KShortestPaths.Yen(g, 0, 3).ToList();
        Assert.Equal(2, paths.Count);
        Assert.Equal(new[] { 0, 1, 3 }, paths[0].Path);
        Assert.Equal(new[] { 0, 2, 3 }, paths[1].Path);
        Assert.Empty(KShortestPaths.Yen(new WeightedGraph(2), 0, 1));
    }
}
