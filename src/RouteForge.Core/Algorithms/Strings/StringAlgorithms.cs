namespace RouteForge.Core.Algorithms.Strings;

/// <summary>String algorithms used for location search.</summary>
public static class StringAlgorithms
{
    /// <summary>
    /// Levenshtein edit distance (insertions, deletions, substitutions), case-insensitive.
    /// </summary>
    /// <remarks>
    /// <para><b>Recurrence:</b> <c>d[i,j] = min(d[i−1,j] + 1, d[i,j−1] + 1, d[i−1,j−1] + [aᵢ ≠ bⱼ])</c>.</para>
    /// <para><b>Complexity:</b> O(|a|·|b|) time; only two rows are kept, so O(min(|a|,|b|)) space.</para>
    /// </remarks>
    /// <param name="a">First string.</param>
    /// <param name="b">Second string.</param>
    public static int Levenshtein(string a, string b)
    {
        if (a.Length < b.Length) (a, b) = (b, a); // keep the rows as short as possible
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) prev[j] = j;

        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            char ca = char.ToLowerInvariant(a[i - 1]);
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = ca == char.ToLowerInvariant(b[j - 1]) ? 0 : 1;
                cur[j] = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + cost);
            }
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }

    /// <summary>
    /// Knuth–Morris–Pratt substring search, case-insensitive. Returns every match start index.
    /// </summary>
    /// <remarks>
    /// <para>The failure function <c>lps[i]</c> stores the length of the longest proper prefix of
    /// <c>pattern[0..i]</c> that is also a suffix. On a mismatch the search falls back to <c>lps</c>
    /// instead of re-scanning text, so no text character is examined more than twice.</para>
    /// <para><b>Complexity:</b> O(n + m) time, O(m) space — versus O(n·m) for the naive search.</para>
    /// </remarks>
    /// <param name="text">Text to search.</param>
    /// <param name="pattern">Pattern to find.</param>
    public static IReadOnlyList<int> KmpSearch(string text, string pattern)
    {
        var matches = new List<int>();
        if (pattern.Length == 0 || pattern.Length > text.Length) return matches;
        string t = text.ToLowerInvariant(), p = pattern.ToLowerInvariant();

        int[] lps = BuildFailureFunction(p);
        int k = 0; // characters of p currently matched
        for (int i = 0; i < t.Length; i++)
        {
            while (k > 0 && t[i] != p[k]) k = lps[k - 1];
            if (t[i] == p[k]) k++;
            if (k == p.Length)
            {
                matches.Add(i - k + 1);
                k = lps[k - 1]; // allow overlapping matches
            }
        }
        return matches;
    }

    /// <summary>Builds the KMP longest-proper-prefix-suffix table in O(m).</summary>
    /// <param name="pattern">The pattern.</param>
    public static int[] BuildFailureFunction(string pattern)
    {
        var lps = new int[pattern.Length];
        int len = 0;
        for (int i = 1; i < pattern.Length; i++)
        {
            while (len > 0 && pattern[i] != pattern[len]) len = lps[len - 1];
            if (pattern[i] == pattern[len]) len++;
            lps[i] = len;
        }
        return lps;
    }
}
