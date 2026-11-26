# Algorithms & Data Structures Reference

Notation: **V** = vertices, **E** = edges, **n** = number of items, **W** = knapsack capacity, **L** = string length.

## Summary table

| Structure / algorithm | File | Time | Space |
|---|---|---|---|
| Binary min-heap | `DataStructures/MinHeap.cs` | push/pop O(log n), peek O(1), heapify O(n) | O(n) |
| Indexed min-priority queue | `DataStructures/IndexedMinPriorityQueue.cs` | insert/decrease-key/pop O(log n) | O(capacity) |
| Disjoint set (union-find) | `DataStructures/DisjointSet.cs` | O(α(n)) amortised | O(n) |
| Trie | `DataStructures/Trie.cs` | insert/lookup O(L), prefix O(L + results) | O(total chars) |
| LRU cache | `DataStructures/LruCache.cs` | get/put O(1) | O(capacity) |
| k-d tree (2-D) | `DataStructures/KdTree.cs` | build O(n log n), k-NN ≈ O(log n + k) avg | O(n) |
| Weighted graph (adjacency list) | `DataStructures/WeightedGraph.cs` | add edge O(1), neighbours O(deg) | O(V + E) |
| BFS / DFS | `Algorithms/Graphs/Traversal.cs` | O(V + E) | O(V) |
| Connected components | `Algorithms/Graphs/Traversal.cs` | O(E·α(V)) | O(V) |
| Dijkstra | `Algorithms/Graphs/ShortestPath.cs` | O((V + E) log V) | O(V) |
| A\* | `Algorithms/Graphs/ShortestPath.cs` | O((V + E) log V) worst, far less in practice | O(V) |
| Bellman–Ford | `Algorithms/Graphs/ShortestPath.cs` | O(V·E) | O(V) |
| Yen's k shortest paths | `Algorithms/Graphs/KShortestPaths.cs` | O(K·V·(E + V log V)) | O(K·V + candidates) |
| Floyd–Warshall | `Algorithms/Graphs/ShortestPath.cs` | Θ(V³) | Θ(V²) |
| Kruskal MST | `Algorithms/Graphs/MinimumSpanningTree.cs` | O(E log E) | O(V + E) |
| Prim MST | `Algorithms/Graphs/MinimumSpanningTree.cs` | O(E log V) | O(V) |
| Kahn topological sort | `Algorithms/Graphs/DirectedGraphAnalysis.cs` | O(V log V + E) | O(V) |
| Tarjan SCC | `Algorithms/Graphs/DirectedGraphAnalysis.cs` | O(V + E) | O(V) |
| Held–Karp TSP | `Algorithms/Optimization/TravelingSalesman.cs` | O(2ⁿ·n²) | O(2ⁿ·n) |
| Nearest neighbour + 2-opt | `Algorithms/Optimization/TravelingSalesman.cs` | O(n²) per pass | O(n) |
| 0/1 knapsack DP | `Algorithms/Optimization/Knapsack.cs` | O(n·W) | O(n·W), or O(W) value-only |
| Merge sort | `Algorithms/Sorting/Sorting.cs` | Θ(n log n), O(n) if already sorted | O(n) |
| Introsort (3-way quicksort) | `Algorithms/Sorting/Sorting.cs` | O(n log n) guaranteed | O(log n) |
| Heap sort | `Algorithms/Sorting/Sorting.cs` | Θ(n log n) | O(1) |
| Binary search (lower/upper bound) | `Algorithms/Sorting/Sorting.cs` | O(log n) | O(1) |
| Levenshtein distance | `Algorithms/Strings/StringAlgorithms.cs` | O(L₁·L₂) | O(min(L₁, L₂)) |
| KMP substring search | `Algorithms/Strings/StringAlgorithms.cs` | O(n + m) | O(m) |
| Haversine distance | `Domain/CityMap.cs` (`Geo`) | O(1) | O(1) |
| Bresenham line | `ManzilMaps.Cli/MapRenderer.cs` | O(max(Δx, Δy)) | O(1) |

---

## Data structures

### Binary min-heap
A complete binary tree stored in an array: the children of index `i` are at `2i+1` and `2i+2`, and its parent is at `(i−1)/2`. The **invariant** is that every parent is ≤ its children, so the minimum is always at index 0.

- **Push** puts the item at the end and *sifts it up* while it is smaller than its parent.
- **Pop** moves the last item to the root and *sifts it down* toward the smaller child.
- **Heapify** (Floyd's method) sifts down every internal node from the bottom up. Most nodes are near the leaves, so the total work is Σ heights = **O(n)**. Pushing n items one at a time would cost O(n log n).
- **Optimisation:** sifting *shifts* elements into the hole instead of swapping them, which halves the number of array writes.

### Indexed min-priority queue
This is a binary heap plus a **position map** `key → heap slot`, which makes `DecreaseKey(v, p)` possible in O(log n): the queue finds `v`'s slot in O(1) and sifts it up.

**Why it matters.** Dijkstra and Prim built on a plain heap have to push duplicate entries ("lazy deletion"), which grows the heap to O(E). With the indexed PQ, each vertex is in the queue at most once, so the heap stays at O(V).

### Disjoint set (union-find)
This is a forest where each tree is one set and its root is the representative.
- **Union by rank:** the shorter tree goes under the taller one, so trees stay O(log n) tall.
- **Path compression:** after `Find(x)`, every node on the path points straight at the root.
- Together these give **O(α(n))** amortised per operation, where α is the inverse Ackermann function (≤ 4 for any realistic n).

Used by Kruskal's MST, connected components and city generation.

### Trie
Each edge is a character and each path from the root spells a prefix. A lookup costs O(L) no matter how many words are stored. Children are kept in a `SortedDictionary`, so a pre-order DFS returns prefix matches **already in alphabetical order**. Keys are lower-cased, so search is case-insensitive.

### LRU cache
A `Dictionary<key, node>` plus a **doubly linked list** kept in recency order.
- `Get`: look up the node in O(1), unlink it and re-link it at the head in O(1).
- `Put` when full: evict the tail (the least recently used entry) in O(1).

`RoutePlanner` uses it to memoise route queries. In the demo a repeated query takes about 0.2 µs, against about 14 µs for a fresh Dijkstra run.

### k-d tree
A binary tree that splits the plane on the **median x**, then the **median y**, alternating with depth.
- **Build:** quickselect (Hoare partition) finds each median in expected O(n), so the build is O(n log n) and the tree is balanced.
- **k-NN query:** search the side of the split that contains the target first, keeping the best k in a bounded max-heap. Then cross into the far side **only if** the splitting line is closer than the current k-th best distance (`diff² < bestDist²`).
- On 100,000 random points a nearest-neighbour query visits about 20 nodes instead of 100,000.

### Weighted graph
Adjacency lists use O(V + E) memory and visit neighbours in O(deg(v)). A road network is sparse (E ≈ 2V here), so an adjacency matrix would waste O(V²) space. An undirected edge is stored as two arcs.

---

## Graph algorithms

### Breadth-first search
BFS processes vertices level by level using an array-backed FIFO queue, so the first time it reaches a vertex is along the fewest possible edges. It returns the visit order and hop counts.

### Depth-first search (iterative)
An explicit stack of `(vertex, nextEdgeIndex)` frames reproduces the recursive pre-order **exactly**, which a test checks. Deep graphs cannot overflow the call stack.

### Dijkstra
```
dist[s] = 0; PQ = {s}
while PQ not empty:
    u = PQ.extractMin()            # u's distance is now final
    for (u → v, w):
        if dist[u] + w < dist[v]:  # relaxation
            dist[v] = dist[u] + w; prev[v] = u
            PQ.insertOrDecrease(v, dist[v])
```
**Correctness:** weights are non-negative, so no path through an unsettled vertex can be shorter than the current minimum (the greedy-choice property). **Early exit:** the search stops as soon as the target is extracted. Paths are rebuilt by following `prev[]` backwards.

### A\*
A\* is Dijkstra with the priority set to `f(v) = g(v) + h(v)`, where `h` estimates the distance left. Manzil Maps uses the **straight-line distance**, which is:
- **admissible:** a road is never shorter than the straight line. The city generator makes every road at least as long as the straight line between its ends (a detour factor of 1.0–1.35×), and a test checks this.
- **consistent:** by the triangle inequality, `h(u) ≤ w(u,v) + h(v)`.

Because of this, the first time A\* extracts the target its path is optimal, and each vertex is settled at most once. In the demo A\* settles 17 vertices against Dijkstra's 33, and both give the same 28.58 km route.

### Bellman–Ford
This relaxes **every** edge V−1 times, because a shortest simple path has at most V−1 edges. If a V-th pass still improves a distance, there is a negative cycle. The implementation stops early after a pass with no changes. Unlike Dijkstra it handles negative weights; the tests use them, and a test checks that a −6 cycle is detected.

### Yen's k shortest loopless paths
Used by the Routes tab to show **every sensible alternative** in order of length.
1. P₁ = Dijkstra's shortest path.
2. To find Pₖ, take each vertex `i` of Pₖ₋₁ as a **spur**. Keep the **root** `Pₖ₋₁[0..i]`, then:
   - block the next edge of every already-found path that shares this root, which forces a deviation;
   - block the root's other vertices, which keeps the path loop-free;
   - run Dijkstra from the spur to the target, and offer `root + spur path` as a candidate.
3. Candidates sit in a **min-heap**, and the cheapest becomes Pₖ. A hash set removes duplicates.

Paths come out in non-decreasing cost order, so the first is provably the shortest and each later one is the next best. The cost is O(K·V·(E + V log V)), up to V Dijkstra runs per path. The implementation is a lazy `IEnumerable` (`yield return`), so the caller stops as soon as it has enough *distinct* routes.

**Why one route is shorter (divergence analysis).** For each alternative, the **longest common prefix** and **longest common suffix** with the shortest route give the city where it splits off and the city where it rejoins. Everything outside that window is shared, so the detour alone accounts for the whole extra distance (a test checks this). The explanation compares the two detours: their km, the towns they pass and the roads they use.

**Landmarks.** Inside a city, landmarks connect to each other and to the city centre. Highways only touch city centres, so any route between two cities passes through both centres. The problem therefore splits *exactly* into local leg + highway route + local leg, and Yen runs on the highway part. Without this, the "alternatives" would be hundreds of trivial "visit a different landmark first" variations.

### Floyd–Warshall
This is dynamic programming over the set of allowed intermediate vertices:

> `d[i][j] ← min(d[i][j], d[i][k] + d[k][j])` for k = 0 … V−1

A **successor matrix** `next[i][j]` lets any i→j path be rebuilt in O(path length). The loop skips row `i` early when `d[i][k] = ∞`. The demo uses it for the depot distance matrix and the network diameter.

### Minimum spanning tree
Both algorithms rely on the **cut property**: the lightest edge that crosses any cut belongs to some MST.
- **Kruskal:** sort the edges with our own merge sort, then add each edge whose endpoints are in different union-find sets. It stops after V−1 edges.
- **Prim (eager):** grow a single tree using the indexed PQ, keyed by the cheapest edge into the tree. It restarts from any unvisited vertex, so a disconnected graph gives a spanning **forest**.

The tests check that the two always produce the same total weight on random graphs.

### Kahn's topological sort
Repeatedly remove a vertex with in-degree 0. If vertices remain but none has in-degree 0, they are on (or behind) a **cycle**, and the algorithm reports them. Ready vertices are kept in a **min-heap**, so the result is the *lexicographically smallest* valid order. That keeps it deterministic and easy to test.

### Tarjan's strongly connected components
A single DFS gives each vertex a discovery `index` and a `low` value: the smallest index reachable from its subtree through at most one back edge to a vertex still on the stack. When `low[u] == index[u]`, u is the root of an SCC, and the stack is popped down to u. The implementation is **iterative**: it uses an explicit call stack and passes `low` up to the parent frame when a child finishes. A test checks the result against brute-force mutual reachability.

---

## Optimisation

### Held–Karp (exact TSP)
- **State:** `dp[mask][j]` = the shortest path that starts at the depot, visits exactly the stops in `mask`, and ends at `j`.
- **Transition:** `dp[mask | 1<<k][k] = min(dp[mask][j] + d[j][k])`
- **Answer:** `min_j dp[all][j] + d[j][depot]`, with the tour rebuilt from parent pointers.

The depot is fixed, so masks only cover the other n−1 stops, which halves memory. Its cost is **O(2ⁿ·n²)**, compared with O(n!) for brute force. For 16 stops that is about 1.7×10⁷ steps against 1.3×10¹². The distance matrix comes from running Dijkstra once from each stop.

### Nearest neighbour + 2-opt
1. **Construction:** always drive to the closest unvisited stop next (O(n²)).
2. **Improvement:** for each pair of tour edges (a,b) and (c,d), if `d(a,c) + d(b,d) < d(a,b) + d(c,d)`, reverse the segment between them, which removes a crossing. Each candidate move is checked in O(1). Passes repeat until a full pass finds no improvement (a *2-optimal* tour).

The tests require the result to be within 25% of Held–Karp. In practice it usually matches the optimum on the demo city.

### 0/1 knapsack
- **Recurrence:** `best[i][w] = max(best[i−1][w], best[i−1][w−wᵢ] + vᵢ)`
- **Reconstruction:** walk back from `best[n][W]`. If `best[i][w] ≠ best[i−1][w]`, item i was taken.
- **O(W)-space variant:** a single row iterated **right to left**, so each item is used at most once.
- This runs in **pseudo-polynomial** time: O(n·W) is polynomial in the *value* of W, not in its bit-length, and the problem itself is NP-hard.
- The demo includes the greedy value-per-kg strategy to show why DP is needed: greedy reaches $570 where DP finds the optimal $590.

---

## Sorting & searching

| Algorithm | Best | Average | Worst | Space | Stable |
|---|---|---|---|---|---|
| Merge sort | O(n) (sorted) | Θ(n log n) | Θ(n log n) | O(n) | ✅ |
| Introsort | O(n) (all equal) | O(n log n) | O(n log n) | O(log n) | ❌ |
| Heap sort | Θ(n log n) | Θ(n log n) | Θ(n log n) | O(1) | ❌ |
| Insertion sort | O(n) | O(n²) | O(n²) | O(1) | ✅ |

- **Merge sort:** one auxiliary buffer is allocated once and reused. Ranges under 16 elements use insertion sort. If `a[mid] ≤ a[mid+1]` the merge is skipped, which makes sorted input linear.
- **Introsort:** the pivot is the median of three *random* indices, which defeats "median-of-3 killer" inputs. Partitioning is **3-way** (Dutch national flag), so duplicate keys are handled in linear time. It recurses on the smaller side and loops on the larger one, keeping the stack O(log n). Past a depth of 2⌊log₂ n⌋ it switches to heap sort for that range, which guarantees O(n log n).
- **Heap sort:** builds a max-heap bottom-up, then repeatedly swaps the root to the end. `SortRange` is offset-aware so introsort can use it on a sub-array.
- **Binary search:** `LowerBound` and `UpperBound` search the half-open range `[lo, hi)` and compute `mid = lo + (hi−lo)/2`, so the midpoint cannot overflow.

---

## Strings

### Levenshtein distance
- **Recurrence:** `d[i][j] = min(d[i−1][j] + 1, d[i][j−1] + 1, d[i−1][j−1] + [aᵢ≠bⱼ])`
- Only two rows are kept, and the shorter string sets the row length, so space is O(min(L₁, L₂)).
- Location search compares the query against the whole name and against each word in it, so "rivresid" suggests "Riverside".

### Knuth–Morris–Pratt
The failure table `lps[i]` holds the length of the longest proper prefix of `pattern[0..i]` that is also a suffix. On a mismatch the matcher falls back to `lps[k−1]` instead of moving back in the text, so the search is O(n + m). Overlapping matches are reported. A test checks it against naive search.

---

## Geography: haversine

`d = 2R · asin(√(sin²(Δφ/2) + cos φ₁ · cos φ₂ · sin²(Δλ/2)))`, with R = 6371 km. This is the shortest distance over the Earth's surface. A road can never beat it, so it is an **admissible A\* heuristic** on the Pakistan map. Every road in the dataset is forced to be at least 1.02× its great-circle length, and a test checks this.

## Visualisation: Bresenham's line algorithm
Roads are drawn on a pixel canvas using only integer arithmetic. An error term tracks how far the drawn line has drifted from the ideal one, and each step moves along the major axis, plus the minor axis when the error says to. It sets one pixel per step and uses no floating point.
