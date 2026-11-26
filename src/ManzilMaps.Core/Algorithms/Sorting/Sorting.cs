namespace ManzilMaps.Core.Algorithms.Sorting;

/// <summary>
/// Top-down merge sort with a single reusable buffer and an insertion-sort cutoff.
/// </summary>
/// <remarks>
/// <b>Stable</b>, Θ(n log n) time in every case, Θ(n) auxiliary space. Stability matters when sorting
/// records by one key after another (e.g. deliveries by priority, then by deadline).
/// </remarks>
public static class MergeSort
{
    private const int InsertionCutoff = 16;

    /// <summary>Sorts the array in place.</summary>
    /// <typeparam name="T">Element type.</typeparam>
    /// <param name="items">Array to sort.</param>
    /// <param name="comparer">Ordering; defaults to <see cref="Comparer{T}.Default"/>.</param>
    public static void Sort<T>(T[] items, IComparer<T>? comparer = null)
    {
        comparer ??= Comparer<T>.Default;
        if (items.Length < 2) return;
        var buffer = new T[items.Length];
        SortRange(items, buffer, 0, items.Length - 1, comparer);
    }

    private static void SortRange<T>(T[] a, T[] buf, int lo, int hi, IComparer<T> cmp)
    {
        if (hi - lo < InsertionCutoff) { InsertionSort.SortRange(a, lo, hi, cmp); return; }
        int mid = lo + (hi - lo) / 2;
        SortRange(a, buf, lo, mid, cmp);
        SortRange(a, buf, mid + 1, hi, cmp);
        if (cmp.Compare(a[mid], a[mid + 1]) <= 0) return; // halves already in order: O(n) on sorted input

        Array.Copy(a, lo, buf, lo, hi - lo + 1);
        int i = lo, j = mid + 1;
        for (int k = lo; k <= hi; k++)
        {
            if (i > mid) a[k] = buf[j++];
            else if (j > hi) a[k] = buf[i++];
            else if (cmp.Compare(buf[j], buf[i]) < 0) a[k] = buf[j++]; // strict < keeps it stable
            else a[k] = buf[i++];
        }
    }
}

/// <summary>
/// Introsort-style quicksort: randomised median-of-three pivot, three-way partitioning,
/// insertion-sort cutoff, recursion on the smaller side, and a heap-sort fallback.
/// </summary>
/// <remarks>
/// <para><b>Randomised median-of-three</b> makes adversarial ("median-of-3 killer") inputs vanishingly
/// unlikely. <b>Three-way (Dutch national flag) partitioning</b> makes arrays with many duplicate keys
/// linear rather than quadratic. Recursing on the smaller side bounds the stack at O(log n), and if the
/// depth ever exceeds 2·⌊log₂ n⌋ the range is finished with heap sort, so the worst case is
/// <b>guaranteed O(n log n)</b> (this is what makes it "introspective"). Not stable.</para>
/// </remarks>
public static class QuickSort
{
    private const int InsertionCutoff = 16;

    /// <summary>Sorts the array in place.</summary>
    /// <typeparam name="T">Element type.</typeparam>
    /// <param name="items">Array to sort.</param>
    /// <param name="comparer">Ordering; defaults to <see cref="Comparer{T}.Default"/>.</param>
    public static void Sort<T>(T[] items, IComparer<T>? comparer = null)
    {
        comparer ??= Comparer<T>.Default;
        if (items.Length < 2) return;
        var rng = new Random(items.Length); // seeded: results and timings are reproducible
        int depthLimit = 2 * (int)Math.Log2(items.Length);
        SortRange(items, 0, items.Length - 1, depthLimit, comparer, rng);
    }

    private static void SortRange<T>(T[] a, int lo, int hi, int depth, IComparer<T> cmp, Random rng)
    {
        while (hi - lo >= InsertionCutoff)
        {
            if (depth-- == 0) { HeapSort.SortRange(a, lo, hi, cmp); return; }

            T pivot = MedianOfThree(a, rng.Next(lo, hi + 1), rng.Next(lo, hi + 1), rng.Next(lo, hi + 1), cmp);

            // Invariant: a[lo..lt-1] < pivot, a[lt..i-1] == pivot, a[gt+1..hi] > pivot
            int lt = lo, i = lo, gt = hi;
            while (i <= gt)
            {
                int c = cmp.Compare(a[i], pivot);
                if (c < 0) Swap(a, lt++, i++);
                else if (c > 0) Swap(a, i, gt--);
                else i++;
            }

            // Recurse into the smaller side, iterate on the larger: O(log n) stack depth.
            if (lt - lo < hi - gt) { SortRange(a, lo, lt - 1, depth, cmp, rng); lo = gt + 1; }
            else { SortRange(a, gt + 1, hi, depth, cmp, rng); hi = lt - 1; }
        }
        InsertionSort.SortRange(a, lo, hi, cmp);
    }

    private static T MedianOfThree<T>(T[] a, int i, int j, int k, IComparer<T> cmp)
    {
        T x = a[i], y = a[j], z = a[k];
        if (cmp.Compare(x, y) > 0) (x, y) = (y, x);
        if (cmp.Compare(y, z) > 0) (y, z) = (z, y);
        if (cmp.Compare(x, y) > 0) (x, y) = (y, x);
        return y; // read-only: no swaps, so partitioning sees the input untouched
    }

    private static void Swap<T>(T[] a, int i, int j) => (a[i], a[j]) = (a[j], a[i]);
}

/// <summary>
/// In-place heap sort: build a max-heap bottom-up, then repeatedly move the max to the end.
/// </summary>
/// <remarks>Θ(n log n) worst case with O(1) extra space. Not stable.</remarks>
public static class HeapSort
{
    /// <summary>Sorts the array in place.</summary>
    /// <typeparam name="T">Element type.</typeparam>
    /// <param name="items">Array to sort.</param>
    /// <param name="comparer">Ordering; defaults to <see cref="Comparer{T}.Default"/>.</param>
    public static void Sort<T>(T[] items, IComparer<T>? comparer = null)
    {
        SortRange(items, 0, items.Length - 1, comparer ?? Comparer<T>.Default);
    }

    /// <summary>Sorts the inclusive range <c>[lo, hi]</c> in place (used as introsort's fallback).</summary>
    /// <typeparam name="T">Element type.</typeparam>
    /// <param name="a">Array.</param>
    /// <param name="lo">First index.</param>
    /// <param name="hi">Last index (inclusive).</param>
    /// <param name="cmp">Ordering.</param>
    public static void SortRange<T>(T[] a, int lo, int hi, IComparer<T> cmp)
    {
        int n = hi - lo + 1;
        for (int i = n / 2 - 1; i >= 0; i--) SiftDown(a, lo, i, n, cmp);
        for (int end = n - 1; end > 0; end--)
        {
            (a[lo], a[lo + end]) = (a[lo + end], a[lo]);
            SiftDown(a, lo, 0, end, cmp);
        }
    }

    /// <summary>Sift-down within the heap stored at <c>a[offset .. offset+size-1]</c>.</summary>
    private static void SiftDown<T>(T[] a, int offset, int i, int size, IComparer<T> cmp)
    {
        T item = a[offset + i];
        while (2 * i + 1 < size)
        {
            int child = 2 * i + 1;
            if (child + 1 < size && cmp.Compare(a[offset + child + 1], a[offset + child]) > 0) child++;
            if (cmp.Compare(item, a[offset + child]) >= 0) break;
            a[offset + i] = a[offset + child];
            i = child;
        }
        a[offset + i] = item;
    }
}

/// <summary>Insertion sort: O(n²) worst case but the fastest choice for tiny or nearly-sorted ranges.</summary>
public static class InsertionSort
{
    /// <summary>Sorts the inclusive range <c>[lo, hi]</c> in place. Stable.</summary>
    /// <typeparam name="T">Element type.</typeparam>
    /// <param name="a">Array.</param>
    /// <param name="lo">First index.</param>
    /// <param name="hi">Last index (inclusive).</param>
    /// <param name="cmp">Ordering.</param>
    public static void SortRange<T>(T[] a, int lo, int hi, IComparer<T> cmp)
    {
        for (int i = lo + 1; i <= hi; i++)
        {
            T key = a[i];
            int j = i - 1;
            while (j >= lo && cmp.Compare(a[j], key) > 0) { a[j + 1] = a[j]; j--; }
            a[j + 1] = key;
        }
    }
}

/// <summary>Binary search variants on sorted arrays. All O(log n).</summary>
public static class BinarySearch
{
    /// <summary>First index whose element is not less than <paramref name="value"/> (C++ <c>lower_bound</c>).</summary>
    /// <typeparam name="T">Element type.</typeparam>
    /// <param name="sorted">Ascending array.</param>
    /// <param name="value">Value to locate.</param>
    /// <param name="comparer">Ordering; defaults to <see cref="Comparer{T}.Default"/>.</param>
    /// <returns>An index in <c>[0, length]</c>.</returns>
    public static int LowerBound<T>(T[] sorted, T value, IComparer<T>? comparer = null)
    {
        comparer ??= Comparer<T>.Default;
        int lo = 0, hi = sorted.Length; // search space is the half-open [lo, hi)
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2; // avoids int overflow of (lo + hi)
            if (comparer.Compare(sorted[mid], value) < 0) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    /// <summary>First index whose element is greater than <paramref name="value"/> (C++ <c>upper_bound</c>).</summary>
    /// <typeparam name="T">Element type.</typeparam>
    /// <param name="sorted">Ascending array.</param>
    /// <param name="value">Value to locate.</param>
    /// <param name="comparer">Ordering; defaults to <see cref="Comparer{T}.Default"/>.</param>
    public static int UpperBound<T>(T[] sorted, T value, IComparer<T>? comparer = null)
    {
        comparer ??= Comparer<T>.Default;
        int lo = 0, hi = sorted.Length;
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2;
            if (comparer.Compare(sorted[mid], value) <= 0) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    /// <summary>Index of <paramref name="value"/> in the array, or -1.</summary>
    /// <typeparam name="T">Element type.</typeparam>
    /// <param name="sorted">Ascending array.</param>
    /// <param name="value">Value to find.</param>
    /// <param name="comparer">Ordering; defaults to <see cref="Comparer{T}.Default"/>.</param>
    public static int IndexOf<T>(T[] sorted, T value, IComparer<T>? comparer = null)
    {
        comparer ??= Comparer<T>.Default;
        int i = LowerBound(sorted, value, comparer);
        return i < sorted.Length && comparer.Compare(sorted[i], value) == 0 ? i : -1;
    }
}
