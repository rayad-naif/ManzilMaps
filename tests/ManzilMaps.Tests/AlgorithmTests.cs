using ManzilMaps.Core.Algorithms.Optimization;
using ManzilMaps.Core.Algorithms.Sorting;
using ManzilMaps.Core.Algorithms.Strings;

namespace ManzilMaps.Tests;

public class SortingTests
{
    public static IEnumerable<object[]> Inputs()
    {
        var rng = new Random(5);
        yield return [Array.Empty<int>()];
        yield return [new[] { 1 }];
        yield return [Enumerable.Range(0, 1000).ToArray()];                 // sorted
        yield return [Enumerable.Range(0, 1000).Reverse().ToArray()];       // reversed
        yield return [Enumerable.Repeat(7, 500).ToArray()];                 // all equal
        yield return [Enumerable.Range(0, 5000).Select(_ => rng.Next(10)).ToArray()]; // many duplicates
        yield return [Enumerable.Range(0, 5000).Select(_ => rng.Next()).ToArray()];   // random
        yield return [Enumerable.Range(0, 4000).Select(i => i < 2000 ? i : 4000 - i).ToArray()]; // organ pipe
        yield return [Enumerable.Range(0, 4000).Select(i => i % 50).ToArray()];       // sawtooth
        yield return [Enumerable.Range(0, 4000).Select(i => i % 2 == 0 ? i : -i).ToArray()]; // interleaved
    }

    [Theory]
    [MemberData(nameof(Inputs))]
    public void AllSortsMatchArraySort(int[] input)
    {
        int[] expected = (int[])input.Clone();
        Array.Sort(expected);
        foreach (Action<int[]> sort in new Action<int[]>[] { a => MergeSort.Sort(a), a => QuickSort.Sort(a), a => HeapSort.Sort(a) })
        {
            int[] copy = (int[])input.Clone();
            sort(copy);
            Assert.Equal(expected, copy);
        }
    }

    [Fact]
    public void QuickSort_StaysFastOnSortedInput()
    {
        int[] sorted = Enumerable.Range(0, 1_000_000).ToArray();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        QuickSort.Sort(sorted);
        Assert.True(sw.ElapsedMilliseconds < 2000, $"took {sw.ElapsedMilliseconds} ms — quadratic behaviour?");
        Assert.Equal(Enumerable.Range(0, 1_000_000), sorted);
    }

    [Fact]
    public void HeapSort_SortRangeOnlyTouchesRange()
    {
        int[] a = [9, 8, 5, 3, 7, 1, 0];
        HeapSort.SortRange(a, 2, 5, Comparer<int>.Default);
        Assert.Equal(new[] { 9, 8, 1, 3, 5, 7, 0 }, a);
    }

    [Fact]
    public void MergeSort_IsStable()
    {
        var items = Enumerable.Range(0, 300).Select(i => (Key: i % 7, Seq: i)).ToArray();
        MergeSort.Sort(items, Comparer<(int Key, int Seq)>.Create((a, b) => a.Key.CompareTo(b.Key)));
        for (int i = 1; i < items.Length; i++)
            if (items[i].Key == items[i - 1].Key) Assert.True(items[i].Seq > items[i - 1].Seq);
    }

    [Fact]
    public void BinarySearch_Bounds()
    {
        int[] a = [1, 3, 3, 3, 5, 8];
        Assert.Equal(1, BinarySearch.LowerBound(a, 3));
        Assert.Equal(4, BinarySearch.UpperBound(a, 3));
        Assert.Equal(6, BinarySearch.LowerBound(a, 100));
        Assert.Equal(-1, BinarySearch.IndexOf(a, 4));
        Assert.Equal(5, BinarySearch.IndexOf(a, 8));
    }
}

public class OptimizationTests
{
    private static double[,] RandomMetric(int n, int seed)
    {
        var rng = new Random(seed);
        var pts = Enumerable.Range(0, n).Select(_ => (X: rng.NextDouble() * 100, Y: rng.NextDouble() * 100)).ToArray();
        var d = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                d[i, j] = Math.Sqrt(Math.Pow(pts[i].X - pts[j].X, 2) + Math.Pow(pts[i].Y - pts[j].Y, 2));
        return d;
    }

    private static double BruteForceTsp(double[,] d)
    {
        int n = d.GetLength(0);
        double best = double.PositiveInfinity;
        void Permute(List<int> rest, int at, double soFar)
        {
            if (soFar >= best) return;
            if (rest.Count == 0) { best = Math.Min(best, soFar + d[at, 0]); return; }
            for (int i = 0; i < rest.Count; i++)
            {
                int next = rest[i];
                rest.RemoveAt(i);
                Permute(rest, next, soFar + d[at, next]);
                rest.Insert(i, next);
            }
        }
        Permute(Enumerable.Range(1, n - 1).ToList(), 0, 0);
        return best;
    }

    [Theory]
    [InlineData(2, 1)] [InlineData(4, 2)] [InlineData(6, 3)] [InlineData(8, 4)] [InlineData(9, 5)]
    public void HeldKarp_MatchesBruteForce(int n, int seed)
    {
        var d = RandomMetric(n, seed);
        Tour tour = TravelingSalesman.HeldKarp(d);
        Assert.Equal(BruteForceTsp(d), tour.Length, 9);
        Assert.Equal(n + 1, tour.Order.Count);
        Assert.Equal(0, tour.Order[0]);
        Assert.Equal(0, tour.Order[^1]);
        Assert.Equal(Enumerable.Range(0, n), tour.Order.Take(n).OrderBy(x => x));
        Assert.Equal(tour.Length, TravelingSalesman.Length(tour.Order, d), 9);
    }

    [Theory]
    [InlineData(10, 7)] [InlineData(14, 8)]
    public void TwoOpt_IsValidAndCloseToOptimal(int n, int seed)
    {
        var d = RandomMetric(n, seed);
        Tour exact = TravelingSalesman.HeldKarp(d);
        Tour heuristic = TravelingSalesman.NearestNeighborTwoOpt(d, out _);
        Assert.Equal(Enumerable.Range(0, n), heuristic.Order.Take(n).OrderBy(x => x));
        Assert.True(heuristic.Length >= exact.Length - 1e-9);
        Assert.True(heuristic.Length <= exact.Length * 1.25, $"2-opt {heuristic.Length:F1} vs optimal {exact.Length:F1}");
    }

    [Fact]
    public void Knapsack_ClassicExample()
    {
        KnapsackItem[] items = [new("A", 1, 1), new("B", 3, 4), new("C", 4, 5), new("D", 5, 7)];
        var s = Knapsack.Solve(items, 7);
        Assert.Equal(9, s.TotalValue); // B + C
        Assert.Equal(new[] { "B", "C" }, s.Chosen.Select(c => c.Name));
        Assert.Equal(9, Knapsack.MaxValue(items, 7));
        Assert.True(Knapsack.Greedy(items, 7).TotalValue <= 9);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void Knapsack_MatchesExhaustiveSearch(int seed)
    {
        var rng = new Random(seed);
        var items = Enumerable.Range(0, 14).Select(i => new KnapsackItem($"i{i}", rng.Next(1, 20), rng.Next(1, 50))).ToArray();
        int cap = 60, best = 0;
        for (int mask = 0; mask < 1 << items.Length; mask++)
        {
            int w = 0, v = 0;
            for (int i = 0; i < items.Length; i++) if ((mask & (1 << i)) != 0) { w += items[i].Weight; v += items[i].Value; }
            if (w <= cap) best = Math.Max(best, v);
        }
        var s = Knapsack.Solve(items, cap);
        Assert.Equal(best, s.TotalValue);
        Assert.Equal(best, s.Chosen.Sum(c => c.Value));
        Assert.True(s.TotalWeight <= cap);
        Assert.Equal(best, Knapsack.MaxValue(items, cap));
    }
}

public class StringTests
{
    [Theory]
    [InlineData("kitten", "sitting", 3)]
    [InlineData("", "abc", 3)]
    [InlineData("same", "SAME", 0)]
    [InlineData("flaw", "lawn", 2)]
    public void Levenshtein_KnownValues(string a, string b, int expected) =>
        Assert.Equal(expected, StringAlgorithms.Levenshtein(a, b));

    [Fact]
    public void Kmp_FindsOverlappingMatches()
    {
        Assert.Equal(new[] { 0, 2, 4 }, StringAlgorithms.KmpSearch("aaaaaa", "aa").Where(i => i % 2 == 0));
        Assert.Equal(5, StringAlgorithms.KmpSearch("aaaaaa", "aa").Count);
        Assert.Equal(new[] { 10 }, StringAlgorithms.KmpSearch("ABABDABACDABABCABAB", "ABABCABAB"));
        Assert.Equal(new[] { 0, 1, 0, 1, 2, 3 }, StringAlgorithms.BuildFailureFunction("aabaab"));
        Assert.Equal(new[] { 0, 0, 0, 0, 1, 2, 3 }, StringAlgorithms.BuildFailureFunction("abcdabc"));
    }

    [Fact]
    public void Kmp_MatchesNaiveSearch()
    {
        var rng = new Random(9);
        for (int t = 0; t < 200; t++)
        {
            string text = new(Enumerable.Range(0, 60).Select(_ => "ab"[rng.Next(2)]).ToArray());
            string pat = new(Enumerable.Range(0, rng.Next(1, 5)).Select(_ => "ab"[rng.Next(2)]).ToArray());
            var naive = Enumerable.Range(0, text.Length - pat.Length + 1).Where(i => text.Substring(i, pat.Length) == pat);
            Assert.Equal(naive, StringAlgorithms.KmpSearch(text, pat));
        }
    }
}
