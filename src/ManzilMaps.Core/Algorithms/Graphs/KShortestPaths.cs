using ManzilMaps.Core.DataStructures;

namespace ManzilMaps.Core.Algorithms.Graphs;

/// <summary>
/// Yen's algorithm for the k shortest <i>loopless</i> paths between two vertices.
/// </summary>
/// <remarks>
/// <para><b>Idea.</b> The 1st shortest path P₁ comes from Dijkstra. Every other path must leave some earlier
/// path at a "spur" vertex. So for each vertex <c>i</c> of the previous path Pₖ₋₁ the algorithm:</para>
/// <list type="number">
///   <item>keeps the <b>root</b> Pₖ₋₁[0..i] unchanged;</item>
///   <item>blocks the next edge of every already-found path that shares that root (so the spur must deviate);</item>
///   <item>blocks the root's vertices (so the result stays loop-free);</item>
///   <item>runs Dijkstra from the spur vertex to the target, and offers <c>root + spur path</c> as a candidate.</item>
/// </list>
/// <para>Candidates wait in a min-heap; the cheapest becomes Pₖ. Paths therefore come out in non-decreasing cost
/// order, so the first one is provably the shortest and each later one is the next-best alternative.</para>
/// <para><b>Complexity:</b> O(K·V·(E + V log V)) — up to V Dijkstra runs per path found. Results are
/// produced lazily (<c>yield return</c>), so callers can stop as soon as they have what they need.</para>
/// </remarks>
public static class KShortestPaths
{
    /// <summary>Enumerates loopless paths from <paramref name="source"/> to <paramref name="target"/> in order of increasing cost.</summary>
    /// <param name="graph">Graph with non-negative weights.</param>
    /// <param name="source">Start vertex.</param>
    /// <param name="target">End vertex.</param>
    /// <param name="stats">Optional counters, updated as paths are produced.</param>
    public static IEnumerable<PathResult> Yen(WeightedGraph graph, int source, int target, YenStats? stats = null)
    {
        stats ??= new YenStats();
        var first = RestrictedDijkstra(graph, source, target, blockedVertices: null, blockedEdges: null);
        stats.DijkstraRuns++;
        if (first is null) yield break;

        var found = new List<(List<int> Path, double Cost)> { first.Value };
        var candidates = new MinHeap<(double Cost, List<int> Path)>(Comparer<(double Cost, List<int> Path)>.Create(
            (a, b) => a.Cost != b.Cost ? a.Cost.CompareTo(b.Cost) : a.Path.Count.CompareTo(b.Path.Count)));
        var seen = new HashSet<string> { Key(first.Value.Path) };
        yield return new PathResult("Yen #1", first.Value.Path, first.Value.Cost, stats.DijkstraRuns);

        while (true)
        {
            List<int> previous = found[^1].Path;
            var blockedVertices = new HashSet<int>();
            double rootCost = 0;

            for (int i = 0; i < previous.Count - 1; i++)
            {
                int spur = previous[i];
                if (i > 0) rootCost += EdgeWeight(graph, previous[i - 1], spur);

                // Force a deviation: block the edge every known path takes after this same root.
                var blockedEdges = new HashSet<(int, int)>();
                foreach (var (p, _) in found)
                    if (p.Count > i + 1 && SharesPrefix(p, previous, i))
                        blockedEdges.Add((p[i], p[i + 1]));

                var spurPath = RestrictedDijkstra(graph, spur, target, blockedVertices, blockedEdges);
                stats.DijkstraRuns++;
                if (spurPath is not null)
                {
                    var total = new List<int>(i + spurPath.Value.Path.Count);
                    total.AddRange(previous.Take(i));
                    total.AddRange(spurPath.Value.Path);
                    if (seen.Add(Key(total))) candidates.Push((rootCost + spurPath.Value.Cost, total));
                }
                blockedVertices.Add(spur); // root vertices may not be revisited by later spurs
            }

            if (!candidates.TryPop(out var next)) yield break;
            found.Add((next.Path, next.Cost));
            stats.CandidatesConsidered = seen.Count;
            yield return new PathResult($"Yen #{found.Count}", next.Path, next.Cost, stats.DijkstraRuns);
        }
    }

    /// <summary>Dijkstra that ignores blocked vertices and blocked directed edges.</summary>
    private static (List<int> Path, double Cost)? RestrictedDijkstra(WeightedGraph g, int source, int target,
        HashSet<int>? blockedVertices, HashSet<(int, int)>? blockedEdges)
    {
        int n = g.VertexCount;
        var dist = new double[n];
        var prev = new int[n];
        Array.Fill(dist, double.PositiveInfinity);
        Array.Fill(prev, -1);
        var pq = new IndexedMinPriorityQueue(n);
        dist[source] = 0;
        pq.Insert(source, 0);

        while (!pq.IsEmpty)
        {
            int u = pq.DequeueMin();
            if (u == target) break;
            foreach (Edge e in g.Neighbors(u))
            {
                if (blockedVertices?.Contains(e.To) == true || blockedEdges?.Contains((u, e.To)) == true) continue;
                double c = dist[u] + e.Weight;
                if (c < dist[e.To])
                {
                    dist[e.To] = c;
                    prev[e.To] = u;
                    pq.InsertOrDecrease(e.To, c);
                }
            }
        }
        if (double.IsPositiveInfinity(dist[target])) return null;
        return (ShortestPath.Reconstruct(prev, dist, target).ToList(), dist[target]);
    }

    /// <summary>Weight of the cheapest edge u → v.</summary>
    internal static double EdgeWeight(WeightedGraph g, int u, int v)
    {
        double best = double.PositiveInfinity;
        foreach (Edge e in g.Neighbors(u)) if (e.To == v && e.Weight < best) best = e.Weight;
        return best;
    }

    private static bool SharesPrefix(List<int> a, List<int> b, int length)
    {
        for (int j = 0; j <= length; j++) if (a[j] != b[j]) return false;
        return true;
    }

    private static string Key(List<int> path) => string.Join(',', path);
}

/// <summary>Work counters for <see cref="KShortestPaths.Yen"/>.</summary>
public sealed class YenStats
{
    /// <summary>Total Dijkstra searches run so far.</summary>
    public int DijkstraRuns { get; internal set; }

    /// <summary>Distinct candidate paths generated so far.</summary>
    public int CandidatesConsidered { get; internal set; }
}
