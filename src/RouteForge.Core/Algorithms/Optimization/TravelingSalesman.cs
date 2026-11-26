namespace RouteForge.Core.Algorithms.Optimization;

/// <summary>A closed tour that starts and ends at index 0 of the distance matrix.</summary>
/// <param name="Algorithm">Name of the algorithm that produced it.</param>
/// <param name="Order">Stop indices in visiting order, beginning and ending with 0.</param>
/// <param name="Length">Total tour length.</param>
/// <param name="IsOptimal">True if the algorithm guarantees optimality.</param>
public sealed record Tour(string Algorithm, IReadOnlyList<int> Order, double Length, bool IsOptimal);

/// <summary>
/// Travelling-salesman solvers over a complete distance matrix (typically built from shortest-path
/// distances between delivery stops, so it is metric).
/// </summary>
public static class TravelingSalesman
{
    /// <summary>Largest stop count accepted by <see cref="HeldKarp"/> (2^n·n² grows fast).</summary>
    public const int MaxExactStops = 16;

    /// <summary>
    /// Held–Karp exact algorithm: dynamic programming over subsets encoded as bitmasks.
    /// </summary>
    /// <remarks>
    /// <para><b>State:</b> <c>dp[mask, j]</c> = shortest path that starts at 0, visits exactly the stops in
    /// <c>mask</c>, and ends at <c>j</c>.</para>
    /// <para><b>Transition:</b> <c>dp[mask ∪ {k}, k] = min_j dp[mask, j] + d[j, k]</c>.</para>
    /// <para><b>Complexity:</b> O(2ⁿ·n²) time, O(2ⁿ·n) space — exponential, but vastly better than the
    /// O(n!) brute force (for n = 16: ~1.7·10⁷ steps vs 1.3·10¹²). Stop 0 is fixed as depot, so masks
    /// only range over the other n−1 stops, halving memory.</para>
    /// </remarks>
    /// <param name="distance">Square matrix of pairwise distances; index 0 is the depot.</param>
    public static Tour HeldKarp(double[,] distance)
    {
        int n = distance.GetLength(0);
        if (n > MaxExactStops) throw new ArgumentException($"Held–Karp is limited to {MaxExactStops} stops; use the heuristic.", nameof(distance));
        if (n == 1) return new Tour("Held–Karp", [0, 0], 0, true);

        int m = n - 1;            // stops other than the depot, re-indexed 0..m-1 (stop s ↔ city s+1)
        int full = 1 << m;
        var dp = new double[full, m];
        var parent = new sbyte[full, m];
        for (int mask = 0; mask < full; mask++)
            for (int j = 0; j < m; j++) { dp[mask, j] = double.PositiveInfinity; parent[mask, j] = -1; }

        for (int j = 0; j < m; j++) dp[1 << j, j] = distance[0, j + 1];

        for (int mask = 1; mask < full; mask++)
            for (int j = 0; j < m; j++)
            {
                if ((mask & (1 << j)) == 0) continue;
                double cur = dp[mask, j];
                if (double.IsPositiveInfinity(cur)) continue;
                for (int k = 0; k < m; k++)
                {
                    if ((mask & (1 << k)) != 0) continue;
                    int next = mask | (1 << k);
                    double cand = cur + distance[j + 1, k + 1];
                    if (cand < dp[next, k]) { dp[next, k] = cand; parent[next, k] = (sbyte)j; }
                }
            }

        // Close the loop back to the depot.
        double best = double.PositiveInfinity;
        int last = -1;
        for (int j = 0; j < m; j++)
        {
            double cand = dp[full - 1, j] + distance[j + 1, 0];
            if (cand < best) { best = cand; last = j; }
        }

        // Walk parent pointers backwards to recover the order.
        var order = new List<int>(n + 1) { 0 };
        int curMask = full - 1, curNode = last;
        while (curNode != -1)
        {
            order.Add(curNode + 1);
            int prev = parent[curMask, curNode];
            curMask &= ~(1 << curNode);
            curNode = prev;
        }
        order.Add(0);
        order.Reverse(); // was depot, last … first, depot — reverse is still depot-anchored
        return new Tour("Held–Karp", order, best, true);
    }

    /// <summary>
    /// Nearest-neighbour construction followed by 2-opt local search. Handles any size.
    /// </summary>
    /// <remarks>
    /// <para><b>Nearest neighbour</b> (O(n²)) greedily visits the closest unvisited stop; typically ~25% above
    /// optimal. <b>2-opt</b> then repeatedly reverses a segment <c>tour[i..j]</c> whenever replacing edges
    /// (a,b),(c,d) with (a,c),(b,d) shortens the tour, until no improving move exists (a local optimum,
    /// usually within ~5% of optimal). Each pass is O(n²); the gain of a move is computed in O(1).</para>
    /// </remarks>
    /// <param name="distance">Square matrix of pairwise distances; index 0 is the depot.</param>
    /// <param name="improvingPasses">Number of full 2-opt passes performed.</param>
    public static Tour NearestNeighborTwoOpt(double[,] distance, out int improvingPasses)
    {
        int n = distance.GetLength(0);
        var tour = new int[n + 1];
        var visited = new bool[n];
        visited[0] = true;
        for (int step = 1; step < n; step++)
        {
            int from = tour[step - 1], best = -1;
            for (int c = 0; c < n; c++)
                if (!visited[c] && (best == -1 || distance[from, c] < distance[from, best])) best = c;
            tour[step] = best;
            visited[best] = true;
        }
        tour[n] = 0;

        improvingPasses = 0;
        bool improved = true;
        while (improved)
        {
            improved = false;
            for (int i = 1; i < n - 1; i++)
                for (int j = i + 1; j < n; j++)
                {
                    int a = tour[i - 1], b = tour[i], c = tour[j], d = tour[j + 1];
                    double delta = distance[a, c] + distance[b, d] - distance[a, b] - distance[c, d];
                    if (delta < -1e-9)
                    {
                        Array.Reverse(tour, i, j - i + 1);
                        improved = true;
                    }
                }
            if (improved) improvingPasses++;
        }
        return new Tour("Nearest neighbour + 2-opt", tour, Length(tour, distance), false);
    }

    /// <summary>Computes the length of a closed tour.</summary>
    /// <param name="order">Stop indices including the return to the start.</param>
    /// <param name="distance">Distance matrix.</param>
    public static double Length(IReadOnlyList<int> order, double[,] distance)
    {
        double total = 0;
        for (int i = 0; i + 1 < order.Count; i++) total += distance[order[i], order[i + 1]];
        return total;
    }
}
