# RouteForge 🚚

**A city-logistics engine in .NET 8 that implements its data structures and algorithms from scratch.**

RouteForge models a city as a weighted road graph and answers the questions a delivery company asks every day:

- How do I get from A to B?
- In what order should a truck visit 12 shops?
- What should go on the truck?
- Which depot is closest?
- Which tasks have to happen first?

Every answer comes from an algorithm written by hand in this repository: priority queues, union-find, tries, k-d trees, Dijkstra, A\*, Held–Karp, knapsack DP, Tarjan and more. Each one has XML documentation, a complexity analysis and tests that compare it against a brute-force reference.

```
── 🧭  Shortest route        (Dijkstra · A* · Bellman–Ford) ──────────────────────
╭──────────────┬──────────┬───────────────────┬─────────┬──────────────────────────────────╮
│ Algorithm    │ Distance │ Vertices explored │    Time │ Complexity                       │
├──────────────┼──────────┼───────────────────┼─────────┼──────────────────────────────────┤
│ Dijkstra     │ 28.58 km │                33 │ 14.7 µs │ O((V+E) log V)                   │
│ A*           │ 28.58 km │                17 │ 13.1 µs │ O((V+E) log V), heuristic-guided │
│ Bellman–Ford │ 28.58 km │                40 │ 43.8 µs │ O(V·E)                           │
╰──────────────┴──────────┴───────────────────┴─────────┴──────────────────────────────────╯
Route (9 roads): Harbor Point → Tannery Yard → Parkside → Old Town → … → Clocktower
```

A full run of every feature is in [`docs/sample-output.txt`](docs/sample-output.txt).

---

## Quick start

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). It runs on Windows, macOS and Linux.

```bash
git clone <this-repo-url> RouteForge
cd RouteForge
dotnet run --project src/RouteForge.Cli -c Release
```

Use the arrow keys and Enter in the menu. In the location pickers you can type to search.

| Command | What it does |
|---|---|
| `dotnet run --project src/RouteForge.Cli -c Release` | Interactive menu |
| `dotnet run --project src/RouteForge.Cli -c Release -- --demo` | Runs every feature once with sample inputs (no prompts) |
| `dotnet run --project src/RouteForge.Cli -c Release -- --demo --seed 7` | Same, on a different generated city |
| `dotnet test` | Runs the 72 unit tests |

---

## Features → algorithms

| Menu item | Problem solved | Algorithms & data structures |
|---|---|---|
| 🗺 City map | Draw the network in the terminal | k-d tree (road generation), union-find (connectivity), Bresenham line rasterisation |
| 🧭 Shortest route | Fastest path A → B | **Dijkstra**, **A\*** (Euclidean heuristic), **Bellman–Ford**, indexed min-PQ, **LRU cache** |
| 🚚 Delivery tour | Visit N stops and return (TSP) | **Held–Karp bitmask DP** (exact), **nearest-neighbour + 2-opt** (heuristic), multi-source Dijkstra |
| 📦 Load the truck | Max value under weight limit | **0/1 knapsack DP** with reconstruction, greedy baseline for comparison |
| 🔌 Cheapest network | Connect everything with minimum road length | **Kruskal** (merge sort + union-find), **Prim** (indexed PQ) |
| 🔎 Search locations | Autocomplete & typo tolerance | **Trie**, **KMP** substring search, **Levenshtein** edit-distance DP |
| 📍 Nearest depot | Closest warehouses to a point | **k-d tree** k-nearest-neighbour with pruning, quickselect build |
| 🗓 Schedule tasks | Order tasks with dependencies | **Kahn's topological sort** (min-heap for stable order), cycle detection |
| ↪ One-way audit | Which areas can you leave and come back to? | **Tarjan's SCC** (iterative) |
| 📊 Distance matrix | Every-pair distances | **Floyd–Warshall** DP + path reconstruction |
| ⏱ Sorting benchmark | Compare sorts on different inputs | **Merge sort**, **introsort** (3-way quick + heap fallback), **heap sort**, binary search |

The `System.Collections.Generic` types (`List`, `Dictionary`, `Stack`) are only used as plain containers. All of the algorithmic structures (heaps, priority queues, union-find, trie, LRU list, k-d tree, graph) are written from scratch in `RouteForge.Core/DataStructures`.

---

## Project layout

```
RouteForge.sln
├── src/
│   ├── RouteForge.Core/            ← class library: all DSA, no UI dependencies
│   │   ├── DataStructures/         MinHeap, IndexedMinPriorityQueue, DisjointSet, Trie,
│   │   │                           LruCache, KdTree, WeightedGraph
│   │   ├── Algorithms/
│   │   │   ├── Graphs/             ShortestPath, Traversal, MinimumSpanningTree,
│   │   │   │                       DirectedGraphAnalysis (topo sort, Tarjan)
│   │   │   ├── Optimization/       TravelingSalesman, Knapsack
│   │   │   ├── Sorting/            MergeSort, QuickSort, HeapSort, InsertionSort, BinarySearch
│   │   │   └── Strings/            Levenshtein, KMP
│   │   └── Domain/                 CityMap (generator), RoutePlanner (façade)
│   └── RouteForge.Cli/             ← Spectre.Console front-end
└── tests/RouteForge.Tests/         ← xUnit: 72 tests
```

More detail:
- **[docs/ALGORITHMS.md](docs/ALGORITHMS.md)**: how each algorithm works, its recurrence or invariant, and its time/space complexity
- **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)**: the design decisions and how the layers fit together

---

## Testing strategy

Most of the tests check correctness against an independent method rather than a few hand-made examples:

| Under test | Checked against |
|---|---|
| Dijkstra, A\*, Bellman–Ford | Floyd–Warshall on 5 random geometric graphs × 25 queries; path cost is recomputed edge by edge |
| Held–Karp | Brute-force permutation search (n ≤ 9) |
| 2-opt | Held–Karp; must be valid and within 25% of optimal |
| Knapsack DP | Exhaustive 2¹⁴ subset enumeration |
| Kruskal | Prim (same total weight, same edge count = V − components) |
| Tarjan SCC | Mutual reachability computed with BFS from every vertex |
| Iterative DFS | A recursive reference DFS (identical visit order) |
| k-d tree | Linear scan for k = 1, 5, 20 |
| Indexed PQ | 5,000 random insert/decrease/dequeue operations against a dictionary |
| KMP | Naive substring search on 200 random strings |
| Sorts | `Array.Sort` on empty, sorted, reversed, all-equal, few-unique, organ-pipe, sawtooth and random inputs, plus a timing guard on 1 M sorted elements |

```bash
dotnet test
# Passed!  - Failed: 0, Passed: 72, Skipped: 0, Total: 72
```

---

## Code quality

- **Documentation is enforced.** `RouteForge.Core` builds with `GenerateDocumentationFile` and `TreatWarningsAsErrors`, so a public member without XML docs fails the build.
- **Nullable reference types** are on everywhere.
- **No recursion in the deep paths.** DFS and Tarjan are iterative, so large graphs can't overflow the stack.
- **Deterministic.** The city generator is seeded, so every run and every test is reproducible.
- **CI.** GitHub Actions builds and tests on Ubuntu and Windows (`.github/workflows/ci.yml`).
