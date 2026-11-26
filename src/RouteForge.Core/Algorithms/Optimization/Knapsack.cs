namespace RouteForge.Core.Algorithms.Optimization;

/// <summary>An item that can be packed.</summary>
/// <param name="Name">Display name.</param>
/// <param name="Weight">Integer weight (e.g. kilograms).</param>
/// <param name="Value">Value gained by packing it (e.g. revenue or priority score).</param>
public sealed record KnapsackItem(string Name, int Weight, int Value);

/// <summary>The best packing found.</summary>
/// <param name="Chosen">Items selected.</param>
/// <param name="TotalWeight">Sum of chosen weights.</param>
/// <param name="TotalValue">Sum of chosen values.</param>
public sealed record KnapsackSolution(IReadOnlyList<KnapsackItem> Chosen, int TotalWeight, int TotalValue);

/// <summary>
/// 0/1 knapsack: choose a subset of items with total weight ≤ capacity that maximises total value.
/// </summary>
public static class Knapsack
{
    /// <summary>
    /// Exact bottom-up dynamic programming with full table, allowing the chosen items to be reconstructed.
    /// </summary>
    /// <remarks>
    /// <para><b>State:</b> <c>best[i, w]</c> = max value using the first <c>i</c> items with capacity <c>w</c>.</para>
    /// <para><b>Recurrence:</b> <c>best[i, w] = max(best[i−1, w], best[i−1, w − wᵢ] + vᵢ)</c> when <c>wᵢ ≤ w</c>.</para>
    /// <para><b>Complexity:</b> O(n·W) time and space — <i>pseudo-polynomial</i>, since W is a number, not an
    /// input size. The problem is NP-hard in general, but DP is fast whenever capacities are moderate.</para>
    /// </remarks>
    /// <param name="items">Candidate items.</param>
    /// <param name="capacity">Maximum total weight.</param>
    public static KnapsackSolution Solve(IReadOnlyList<KnapsackItem> items, int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        int n = items.Count;
        var best = new int[n + 1, capacity + 1];

        for (int i = 1; i <= n; i++)
        {
            int wi = items[i - 1].Weight, vi = items[i - 1].Value;
            for (int w = 0; w <= capacity; w++)
            {
                best[i, w] = best[i - 1, w];
                if (wi <= w && best[i - 1, w - wi] + vi > best[i, w]) best[i, w] = best[i - 1, w - wi] + vi;
            }
        }

        // Backtrack: if the value changed when item i was allowed, item i was taken.
        var chosen = new List<KnapsackItem>();
        int remaining = capacity;
        for (int i = n; i >= 1; i--)
        {
            if (best[i, remaining] == best[i - 1, remaining]) continue;
            chosen.Add(items[i - 1]);
            remaining -= items[i - 1].Weight;
        }
        chosen.Reverse();
        return new KnapsackSolution(chosen, chosen.Sum(c => c.Weight), best[n, capacity]);
    }

    /// <summary>
    /// Space-optimised DP that returns only the optimal value, using one row iterated right-to-left.
    /// </summary>
    /// <remarks>Iterating capacity downwards ensures each item is used at most once. O(n·W) time, O(W) space.</remarks>
    /// <param name="items">Candidate items.</param>
    /// <param name="capacity">Maximum total weight.</param>
    public static int MaxValue(IReadOnlyList<KnapsackItem> items, int capacity)
    {
        var row = new int[capacity + 1];
        foreach (KnapsackItem item in items)
            for (int w = capacity; w >= item.Weight; w--)
                row[w] = Math.Max(row[w], row[w - item.Weight] + item.Value);
        return row[capacity];
    }

    /// <summary>
    /// Greedy by value density (value / weight). Fast — O(n log n) — but not optimal for 0/1 knapsack;
    /// included to show why DP is needed.
    /// </summary>
    /// <param name="items">Candidate items.</param>
    /// <param name="capacity">Maximum total weight.</param>
    public static KnapsackSolution Greedy(IReadOnlyList<KnapsackItem> items, int capacity)
    {
        KnapsackItem[] sorted = items.ToArray();
        Sorting.MergeSort.Sort(sorted, Comparer<KnapsackItem>.Create((a, b) =>
            ((double)b.Value / Math.Max(1, b.Weight)).CompareTo((double)a.Value / Math.Max(1, a.Weight))));

        var chosen = new List<KnapsackItem>();
        int weight = 0;
        foreach (KnapsackItem item in sorted)
        {
            if (weight + item.Weight > capacity) continue;
            chosen.Add(item);
            weight += item.Weight;
        }
        return new KnapsackSolution(chosen, weight, chosen.Sum(c => c.Value));
    }
}
