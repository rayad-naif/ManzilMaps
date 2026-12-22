# Manzil Maps — Developer Guide & DSA Concept Report

*A route planner for Pakistan where every data structure and algorithm is written from scratch — no library does the thinking.*

This document is the one-stop guide for understanding the project: what it is, how it is built, what it does, and — most importantly for a Data Structures & Algorithms course — **exactly which DSA concepts it uses, where, and why.** Deep dives live in [`ALGORITHMS.md`](ALGORITHMS.md) (complexity + proofs) and [`ARCHITECTURE.md`](ARCHITECTURE.md) (layering).

---

## 1. What it is (one paragraph)

Manzil Maps (*منزل* = "destination") is a small "Google Maps brain" for Pakistan. It models **64 cities**, border crossings and mountain towns, **281 real landmarks** inside those cities, and **83 real motorway/highway segments** (M-1…M-16, N-5, N-25, N-35 KKH, …). It answers the questions a courier company asks daily — *shortest road from A to B, all sensible alternative routes, the best order to visit many stops, what cargo to load, which hub is nearest, how robust the network is* — and **every answer is produced by an algorithm implemented in this repository**, not by a third-party library.

---

## 2. Tech stack

| Layer | Technology | Notes |
|---|---|---|
| Language / runtime | **C# on .NET 8+** | Targets the SDK you have (8/9/10/11) via `Directory.Build.props`; `RollForward=Major`. |
| Core library | **`ManzilMaps.Core`** | Pure algorithms + data structures. **Zero NuGet dependencies** — everything is hand-written. |
| Web app | **ASP.NET Core Minimal API** | `ManzilMaps.Web` — thin JSON API over the core library. |
| Web frontend | **HTML/CSS/JS + Leaflet, Google Maps, Apple MapKit JS** | Three pluggable map engines rendering the same overlay. |
| Terminal app | **`ManzilMaps.Cli`** + **Spectre.Console** | Interactive menu and a `--demo` mode for grading/CI. |
| Tests | **xUnit** | 108 tests; most compare an algorithm against a brute-force reference. |
| CI | **GitHub Actions** | Builds and runs the full test suite on every push. |

**Why this matters for a DSA submission:** the core library deliberately has **no external algorithm packages**. Dijkstra, the heaps, union-find, the k-d tree, TSP, knapsack — all implemented from first principles, with XML documentation (the build fails without it) and complexity analysis.

---

## 3. Architecture (strict layering)

```
UI  (Web API / Browser maps  ·  CLI + Spectre.Console)
      │ uses
Domain  (RoutePlanner façade · CityMap · PakistanMap · RouteComparison)
      │ composes
Algorithms  (Graphs · Optimization · Sorting · Strings)
      │ built on
Data Structures  (MinHeap · IndexedMinPQ · DisjointSet · Trie · LruCache · KdTree · WeightedGraph)
```

Dependencies point **downward only**: data structures depend on nothing, algorithms depend only on data structures, the domain depends on both, UI depends on the domain. Algorithms are **static and stateless** (`Dijkstra(graph, s, t)` returns an immutable `record`), which makes each one independently testable. Full rationale in [`ARCHITECTURE.md`](ARCHITECTURE.md).

---

## 4. Features (and the algorithms behind each)

| Feature | What the user does | Algorithms used |
|---|---|---|
| **Shortest route** | "Karachi → Gilgit" | Dijkstra / A\* (with haversine heuristic) |
| **Alternative routes, ranked** | See every sensible route, shortest first, with *why* each is longer | Yen's k-shortest-paths + longest-common-prefix/suffix divergence analysis |
| **Delivery tour** | Best order to visit N stops and return | Held–Karp (exact) or nearest-neighbour + 2-opt (heuristic), over a Dijkstra distance matrix |
| **Cargo packing** | Fit the most valuable load under a weight limit | 0/1 knapsack DP |
| **Nearest hub** | Closest city/landmark to a point | k-d tree k-NN |
| **Autocomplete / fuzzy search** | Type a city or landmark name | Trie prefix search + Levenshtein + KMP |
| **Network analysis** | Diameter, MST backbone, connectivity, dependency order | Floyd–Warshall, Kruskal/Prim, BFS/DFS, Tarjan SCC, Kahn topo-sort |
| **Fast repeat queries** | Re-ask the same route instantly | LRU cache (≈0.2 µs cached vs ≈14 µs fresh) |

---

## 5. DSA concepts used — the map

This is the heart of the submission. Each concept below is **implemented from scratch**, used in a real feature, tested, and analysed for complexity.

### 5a. Data structures

| Concept | File | Used by | Complexity |
|---|---|---|---|
| **Binary min-heap** (array-based, Floyd heapify, sift-by-shift) | `DataStructures/MinHeap.cs` | Yen's candidates, Kahn's queue | push/pop O(log n), build O(n) |
| **Indexed min-priority queue** (heap + position map, decrease-key) | `DataStructures/IndexedMinPriorityQueue.cs` | Dijkstra, A\*, Prim | insert/decrease-key/pop O(log n) |
| **Disjoint set / union-find** (union by rank + path compression) | `DataStructures/DisjointSet.cs` | Kruskal, connected components, map generation | O(α(n)) amortised |
| **Trie** (prefix tree, sorted children) | `DataStructures/Trie.cs` | City/landmark autocomplete | insert/lookup O(L) |
| **LRU cache** (hash map + doubly linked list) | `DataStructures/LruCache.cs` | Route memoisation | get/put O(1) |
| **k-d tree** (2-D, quickselect build, bounded k-NN) | `DataStructures/KdTree.cs` | Nearest-hub search | build O(n log n), query ≈ O(log n + k) |
| **Weighted graph** (adjacency list) | `DataStructures/WeightedGraph.cs` | Every graph algorithm | O(V+E) space |

### 5b. Graph algorithms

| Concept | File | Used by | Complexity |
|---|---|---|---|
| **BFS / DFS** (iterative, explicit stack) | `Algorithms/Graphs/Traversal.cs` | Reachability, components | O(V+E) |
| **Dijkstra** (greedy, early-exit) | `Algorithms/Graphs/ShortestPath.cs` | Shortest route, tour matrix | O((V+E) log V) |
| **A\*** (Dijkstra + admissible/consistent heuristic) | `Algorithms/Graphs/ShortestPath.cs` | Shortest route (faster) | O((V+E) log V) worst, far less in practice |
| **Bellman–Ford** (handles negative edges, detects negative cycles) | `Algorithms/Graphs/ShortestPath.cs` | Robustness / teaching | O(V·E) |
| **Floyd–Warshall** (all-pairs DP) | `Algorithms/Graphs/ShortestPath.cs` | Network diameter, depot matrix | Θ(V³) |
| **Yen's k-shortest loopless paths** | `Algorithms/Graphs/KShortestPaths.cs` | Ranked alternatives | O(K·V·(E + V log V)) |
| **Kruskal MST** (sort + union-find, cut property) | `Algorithms/Graphs/MinimumSpanningTree.cs` | Cheapest network backbone | O(E log E) |
| **Prim MST** (eager, indexed PQ) | `Algorithms/Graphs/MinimumSpanningTree.cs` | Same, cross-checked vs Kruskal | O(E log V) |
| **Kahn topological sort** (min-heap for determinism) | `Algorithms/Graphs/DirectedGraphAnalysis.cs` | Dependency ordering, cycle detection | O(V log V + E) |
| **Tarjan SCC** (iterative, low-link) | `Algorithms/Graphs/DirectedGraphAnalysis.cs` | Strongly-connected regions | O(V+E) |

### 5c. Optimization & dynamic programming

| Concept | File | Used by | Complexity |
|---|---|---|---|
| **Held–Karp** (exact TSP, bitmask DP) | `Algorithms/Optimization/TravelingSalesman.cs` | Optimal delivery tour (≤~16 stops) | O(2ⁿ·n²) |
| **Nearest neighbour + 2-opt** (construct + local search) | `Algorithms/Optimization/TravelingSalesman.cs` | Tour for many stops | O(n²) per pass |
| **0/1 knapsack DP** (with O(W)-space variant + reconstruction) | `Algorithms/Optimization/Knapsack.cs` | Cargo loading | O(n·W) pseudo-polynomial |

### 5d. Sorting & searching

| Concept | File | Notes |
|---|---|---|
| **Merge sort** (stable, sorted-input fast path) | `Algorithms/Sorting/Sorting.cs` | Used by Kruskal's edge sort |
| **Introsort** (3-way quicksort → heap sort fallback) | `Algorithms/Sorting/Sorting.cs` | Guaranteed O(n log n) |
| **Heap sort** (in-place, offset-aware) | `Algorithms/Sorting/Sorting.cs` | Introsort's depth-limit fallback |
| **Binary search** (lower/upper bound, overflow-safe mid) | `Algorithms/Sorting/Sorting.cs` | O(log n) lookups |

### 5e. Strings

| Concept | File | Used by |
|---|---|---|
| **Levenshtein edit distance** (two-row DP) | `Algorithms/Strings/StringAlgorithms.cs` | Fuzzy location search ("rivresid" → "Riverside") |
| **Knuth–Morris–Pratt** (failure table) | `Algorithms/Strings/StringAlgorithms.cs` | Substring search, O(n+m) |

### 5f. Geometry & visualisation

| Concept | File | Notes |
|---|---|---|
| **Haversine great-circle distance** | `Domain/CityMap.cs` | The admissible A\* heuristic |
| **Bresenham's line** (integer-only) | `ManzilMaps.Cli/MapRenderer.cs` | Draws roads on the terminal canvas |

---

## 6. How it maps to course topics

If the teacher has a syllabus, here is where each classic topic is demonstrated:

| Course topic | Demonstrated by |
|---|---|
| Arrays & amortised analysis | Dynamic array-backed heap; union-find inverse-Ackermann analysis |
| Linked lists | Doubly linked list inside the LRU cache |
| Hashing | LRU cache map; duplicate detection in Yen's |
| Trees | Trie, k-d tree, heap-as-tree, union-find forest |
| Priority queues / heaps | MinHeap, IndexedMinPQ, heap sort |
| Graphs & graph theory | Weighted graph, BFS/DFS, SCC, topological order, MST |
| Greedy algorithms | Dijkstra, Prim, Kruskal, nearest-neighbour TSP |
| Divide & conquer | Merge sort, quickselect (k-d build), introsort |
| Dynamic programming | Floyd–Warshall, Held–Karp, knapsack, Levenshtein |
| Backtracking / bitmask | Held–Karp state `dp[mask][j]` |
| String algorithms | KMP, edit distance |
| Computational geometry | k-d tree, haversine, Bresenham |
| Complexity analysis | Every algorithm has a documented time/space bound (see `ALGORITHMS.md`) |
| Correctness & testing | Brute-force reference comparisons in the test suite |

---

## 7. Testing & correctness

- **108 xUnit tests.** Run with `dotnet test`.
- Most algorithms are validated **against a brute-force reference** on random inputs — e.g. Tarjan SCC vs. mutual-reachability, Prim vs. Kruskal totals, 2-opt within 25% of Held–Karp, KMP vs. naive search, k-d tree k-NN vs. a full scan.
- Invariants are asserted: A\*'s heuristic is proven admissible (roads ≥ straight-line), the city graph is always connected, Dijkstra's iterative DFS matches recursive order, Bellman–Ford detects a seeded negative cycle.

This "compare against the obvious-but-slow version" approach is how we show the clever implementations are actually **correct**, not just fast.

---

## 8. How to run

```bash
# Web app (http://localhost:5000) — pick Leaflet / Google / Apple map in the UI
dotnet run --project src/ManzilMaps.Web -c Release

# Terminal app — interactive menu
dotnet run --project src/ManzilMaps.Cli -c Release

# Terminal app — runs every feature automatically (good for a demo/grading)
dotnet run --project src/ManzilMaps.Cli -c Release -- --demo

# Full test suite
dotnet test
```

Needs **.NET 8 or newer**; runs on Windows, macOS and Linux.

---

## 9. What to highlight in the presentation

1. **Everything is from scratch** — no library computes a route; the core project has zero NuGet dependencies.
2. **One real problem, many paradigms** — greedy (Dijkstra), DP (knapsack/TSP/Floyd–Warshall), divide-and-conquer (sorts), amortised structures (union-find, LRU), all serving one coherent app.
3. **Correctness is proven, not assumed** — brute-force reference tests and asserted invariants.
4. **The "why is this route longer?" feature** — Yen's k-shortest-paths plus a divergence analysis (longest common prefix/suffix) is the standout: it not only finds alternatives but *explains* them.
5. **Complexity is documented everywhere** — point the teacher at [`ALGORITHMS.md`](ALGORITHMS.md) for the full table with derivations.
