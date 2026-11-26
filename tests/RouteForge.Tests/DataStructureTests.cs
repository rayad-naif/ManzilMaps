using RouteForge.Core.DataStructures;

namespace RouteForge.Tests;

public class DataStructureTests
{
    [Fact]
    public void MinHeap_PopsInSortedOrder()
    {
        var rng = new Random(1);
        int[] values = Enumerable.Range(0, 1000).Select(_ => rng.Next(-500, 500)).ToArray();
        var heap = new MinHeap<int>();
        foreach (int v in values) heap.Push(v);

        var popped = new List<int>();
        while (heap.TryPop(out int v)) popped.Add(v);
        Assert.Equal(values.OrderBy(v => v), popped);
    }

    [Fact]
    public void MinHeap_HeapifyConstructorMatchesPushes()
    {
        int[] values = [9, 4, 7, 1, 8, 2, 2, 6];
        var heap = new MinHeap<int>(values);
        var popped = new List<int>();
        while (!heap.IsEmpty) popped.Add(heap.Pop());
        Assert.Equal(values.OrderBy(v => v), popped);
    }

    [Fact]
    public void MinHeap_EmptyThrows() => Assert.Throws<InvalidOperationException>(() => new MinHeap<int>().Pop());

    [Fact]
    public void IndexedPq_DecreaseKeyReordersElements()
    {
        var pq = new IndexedMinPriorityQueue(5);
        pq.Insert(0, 50); pq.Insert(1, 40); pq.Insert(2, 30); pq.Insert(3, 20);
        pq.DecreaseKey(0, 10);
        Assert.False(pq.InsertOrDecrease(1, 45)); // larger: ignored
        Assert.Equal(new[] { 0, 3, 2, 1 }, Enumerable.Range(0, 4).Select(_ => pq.DequeueMin()));
        Assert.True(pq.IsEmpty);
    }

    [Fact]
    public void IndexedPq_RandomisedAgainstSortedList()
    {
        var rng = new Random(3);
        var pq = new IndexedMinPriorityQueue(200);
        var reference = new Dictionary<int, double>();
        for (int step = 0; step < 5000; step++)
        {
            int key = rng.Next(200);
            double p = rng.NextDouble() * 1000;
            if (rng.Next(3) == 0 && reference.Count > 0)
            {
                int min = pq.DequeueMin();
                double expected = reference.Values.Min();
                Assert.Equal(expected, reference[min]);
                reference.Remove(min);
            }
            else if (pq.InsertOrDecrease(key, p))
                reference[key] = p;
        }
    }

    [Fact]
    public void DisjointSet_TracksComponents()
    {
        var dsu = new DisjointSet(6);
        Assert.True(dsu.Union(0, 1));
        Assert.True(dsu.Union(2, 3));
        Assert.True(dsu.Union(1, 3));
        Assert.False(dsu.Union(0, 2)); // already joined
        Assert.True(dsu.Connected(0, 3));
        Assert.False(dsu.Connected(0, 4));
        Assert.Equal(3, dsu.SetCount); // {0,1,2,3}, {4}, {5}
    }

    [Fact]
    public void Trie_PrefixSearchIsCaseInsensitiveAndSorted()
    {
        var trie = new Trie<int>();
        string[] words = ["Maple", "Market", "Mars", "Marina", "Oak", "market"];
        for (int i = 0; i < words.Length; i++) trie.Insert(words[i], i);

        Assert.Equal(5, trie.Count); // "Market" and "market" are the same key
        Assert.Equal(new[] { "Marina", "market", "Mars" }, trie.StartsWith("MAR").Select(r => r.Word));
        Assert.Equal(2, trie.StartsWith("mar", limit: 2).Count);
        Assert.True(trie.TryGet("oak", out int v) && v == 4);
        Assert.Empty(trie.StartsWith("zz"));
    }

    [Fact]
    public void LruCache_EvictsLeastRecentlyUsed()
    {
        var cache = new LruCache<string, int>(2);
        cache.Put("a", 1);
        cache.Put("b", 2);
        Assert.True(cache.TryGet("a", out _)); // a is now most recent
        cache.Put("c", 3);                     // evicts b
        Assert.False(cache.TryGet("b", out _));
        Assert.Equal(new[] { "c", "a" }, cache.KeysByRecency());
        Assert.Equal(1, cache.Hits);
        Assert.Equal(1, cache.Misses);
    }

    [Fact]
    public void LruCache_GetOrAddOnlyComputesOnce()
    {
        var cache = new LruCache<int, int>(4);
        int calls = 0;
        for (int i = 0; i < 3; i++) cache.GetOrAdd(7, k => { calls++; return k * k; });
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(20)]
    public void KdTree_KNearestMatchesLinearScan(int k)
    {
        var rng = new Random(k);
        var points = Enumerable.Range(0, 500).Select(i => (rng.NextDouble() * 100, rng.NextDouble() * 100, i)).ToList();
        var tree = new KdTree<int>(points);

        for (int q = 0; q < 50; q++)
        {
            double x = rng.NextDouble() * 100, y = rng.NextDouble() * 100;
            var expected = points.Select(p => Math.Sqrt((p.Item1 - x) * (p.Item1 - x) + (p.Item2 - y) * (p.Item2 - y)))
                                 .OrderBy(d => d).Take(k).ToList();
            var actual = tree.KNearest(x, y, k).Select(r => r.Distance).ToList();
            Assert.Equal(expected.Count, actual.Count);
            for (int i = 0; i < k; i++) Assert.Equal(expected[i], actual[i], 9);
        }
        Assert.True(tree.LastVisited < points.Count, "k-d tree should prune part of the tree");
    }

    [Fact]
    public void WeightedGraph_UndirectedEdgesAppearBothWays()
    {
        var g = new WeightedGraph(3);
        g.AddEdge(0, 1, 2.5);
        Assert.True(g.HasEdge(1, 0));
        Assert.Single(g.Edges());
        Assert.Throws<ArgumentOutOfRangeException>(() => g.AddEdge(0, 3, 1));
    }
}
