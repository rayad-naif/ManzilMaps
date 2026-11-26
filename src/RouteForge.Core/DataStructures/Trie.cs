namespace RouteForge.Core.DataStructures;

/// <summary>
/// A case-insensitive prefix tree mapping words to a payload, used for location autocomplete.
/// </summary>
/// <remarks>
/// <list type="table">
///   <listheader><term>Operation</term><description>Complexity (L = key length, k = results)</description></listheader>
///   <item><term><see cref="Insert"/></term><description>O(L)</description></item>
///   <item><term><see cref="TryGet"/></term><description>O(L)</description></item>
///   <item><term><see cref="StartsWith"/></term><description>O(L + size of the matching subtree), stops early at <c>limit</c></description></item>
/// </list>
/// Children are stored in a <see cref="SortedDictionary{TKey,TValue}"/>, so prefix results come back
/// in alphabetical order without a separate sort.
/// </remarks>
/// <typeparam name="TValue">Payload stored at the end of each word.</typeparam>
public sealed class Trie<TValue>
{
    private sealed class Node
    {
        public readonly SortedDictionary<char, Node> Children = new();
        public bool IsTerminal;
        public string? Word;
        public TValue? Value;
    }

    private readonly Node _root = new();

    /// <summary>Number of distinct words stored.</summary>
    public int Count { get; private set; }

    /// <summary>Inserts or replaces a word.</summary>
    /// <param name="word">The key (matched case-insensitively).</param>
    /// <param name="value">The payload.</param>
    public void Insert(string word, TValue value)
    {
        ArgumentException.ThrowIfNullOrEmpty(word);
        Node node = _root;
        foreach (char raw in word)
        {
            char c = char.ToLowerInvariant(raw);
            if (!node.Children.TryGetValue(c, out Node? next))
            {
                next = new Node();
                node.Children[c] = next;
            }
            node = next;
        }
        if (!node.IsTerminal) Count++;
        node.IsTerminal = true;
        node.Word = word;
        node.Value = value;
    }

    /// <summary>Looks up an exact word.</summary>
    /// <param name="word">The key.</param>
    /// <param name="value">The payload if found.</param>
    public bool TryGet(string word, out TValue? value)
    {
        Node? node = Walk(word);
        value = node is { IsTerminal: true } ? node.Value : default;
        return node is { IsTerminal: true };
    }

    /// <summary>Returns up to <paramref name="limit"/> words beginning with <paramref name="prefix"/>, alphabetically.</summary>
    /// <param name="prefix">The prefix (empty returns everything).</param>
    /// <param name="limit">Maximum number of results.</param>
    public IReadOnlyList<(string Word, TValue Value)> StartsWith(string prefix, int limit = int.MaxValue)
    {
        var results = new List<(string, TValue)>();
        Node? start = Walk(prefix);
        if (start is null || limit <= 0) return results;

        // Iterative pre-order DFS; children are pushed in reverse so the smallest is visited first.
        var stack = new Stack<Node>();
        stack.Push(start);
        while (stack.Count > 0 && results.Count < limit)
        {
            Node node = stack.Pop();
            if (node.IsTerminal) results.Add((node.Word!, node.Value!));
            foreach (Node child in node.Children.Values.Reverse()) stack.Push(child);
        }
        return results;
    }

    private Node? Walk(string key)
    {
        Node node = _root;
        foreach (char raw in key)
        {
            if (!node.Children.TryGetValue(char.ToLowerInvariant(raw), out Node? next)) return null;
            node = next;
        }
        return node;
    }
}
