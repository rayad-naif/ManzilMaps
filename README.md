# Manzil Maps (منزل) 🚚🇵🇰

**A route planner for Pakistan, built as an ASP.NET Core (.NET 8) web app. Every data structure and algorithm in it is written from scratch.**

> **Manzil (منزل) means "destination" in Urdu. In one word: _Navigator_.** It's a small Google Maps "brain" for Pakistan. You pick cities and it finds the shortest road, plans a delivery tour through many stops, packs the truck, and analyses the highway network.

Manzil Maps models 64 Pakistani cities, border crossings and mountain towns, plus hundreds of real landmarks inside them, linked by 83 motorway and highway segments (M-1 … M-16, N-5, N-25, N-35 KKH, N-55 Indus Highway, …). It answers the questions a courier or logistics company asks every day:

- How do I get from Karachi to Gilgit?
- In what order should a truck from Lahore visit 8 Punjab cities?
- Which cargo should go on a 100 kg load?
- Which hub is closest to where I am?

Every answer comes from an algorithm in this repository: priority queues, union-find, tries, k-d trees, Dijkstra, A\*, Held–Karp, knapsack DP, Tarjan and more. Each one has XML documentation, a complexity analysis and tests that compare it against a brute-force reference.

---

## Quick start

You need **.NET 8 or newer** (8, 9, 10 or 11 all work) from https://dotnet.microsoft.com/download. It runs on Windows, macOS and Linux.

The project automatically targets the .NET version of the SDK you have installed (see `Directory.Build.props`). To force a specific one, add `-p:ManzilTfm=net8.0` to any `dotnet` command.

```bash
git clone https://github.com/rayad-naif/ManzilMaps.git ManzilMaps
cd ManzilMaps
dotnet run --project src/ManzilMaps.Web -c Release
```

Then open **http://localhost:5000**.

| Command | What it does |
|---|---|
| `dotnet run --project src/ManzilMaps.Web -c Release` | Web app on http://localhost:5000 |
| `dotnet run --project src/ManzilMaps.Cli -c Release` | Terminal version (generated city) |
| `dotnet run --project src/ManzilMaps.Cli -c Release -- --demo` | Terminal: runs every feature with no prompts |
| `dotnet test` | Runs the 108 tests (unit tests + web API integration tests) |

---

## Maps

Choose a map from the **Map** dropdown in the top-right. Your choice is remembered.

| Provider | Styles | Setup |
|---|---|---|
| OpenStreetMap | Standard, Humanitarian | none |
| CARTO | Voyager, Light, Dark | none |
| Esri | Satellite, Hybrid (satellite + labels), Streets, Topographic, Shaded relief | none |
| OpenTopoMap | Terrain with contour lines | none |
| Offline | No tiles; only the highway network is drawn | none (works with no internet) |
| **Google Maps** | Roadmap, Satellite, Hybrid, Terrain | Google Maps JavaScript API key |
| **Apple Maps** | Standard, Satellite, Hybrid, Muted | Apple MapKit JS token |

Google and Apple only allow their maps through their official SDKs with your own credentials. They show as greyed out in the dropdown until you add a key. To add one, use `appsettings.json` or environment variables:

```bash
export Maps__GoogleMapsApiKey="AIza..."          # Google Cloud Console → Maps JavaScript API
export Maps__AppleMapKitToken="eyJhbGciOi..."    # Apple Developer → Keys → MapKit JS (a JWT)
dotnet run --project src/ManzilMaps.Web -c Release
```

These keys are sent to the browser, as both providers require. Restrict them to your domain or `localhost` in the provider's console.

**Low network use:** Leaflet is bundled in `wwwroot/lib`, and every algorithm runs on your own machine. The only network traffic is the map images. With no internet, choose **Offline** and everything still works.

### About the data
**Landmarks** (mosques, shrines, forts, museums, universities, hospitals, airports, stations, parks…) come from [Wikidata](https://www.wikidata.org), which is free CC0 data. For each city the most notable places are chosen, ranked by how many Wikipedia language editions cover them, with at most 3 per category. Inside a city each landmark connects to the city centre and to its two nearest landmarks by "city roads". Those are estimated at 1.3× the straight-line distance, because streets aren't straight. The list is `src/ManzilMaps.Core/Data/pakistan-landmarks.json`, which you can edit to add your own places.

City coordinates are real (WGS-84, accurate to about 1 km). Road lengths are **approximate** driving distances. Commonly quoted figures are used where they exist (e.g. M-2 Lahore–Islamabad 375 km); otherwise the great-circle distance is multiplied by a terrain factor (1.2 on plains, up to 1.5 on mountain roads). Roads are drawn as straight lines between cities, not along the real road shape. It's a model of the network, so don't use it for actual navigation.

---

## Web app tabs

| Tab | What you do |
|---|---|
| 🧭 Routes | Choose any two places, cities or landmarks (type, or click them on the map). **Every sensible route is drawn at once**, ranked shortest first. Each alternative explains *why* it's longer: where it splits off, where it rejoins, and how many km that detour adds. Includes turn-by-turn directions and a Dijkstra / A\* / Bellman–Ford comparison |
| 🚚 Tour | Pick a hub and up to 15 stops for the exact optimum (or 40 with the heuristic). Presets: Punjab run, Northern areas, all 18 big cities |
| 📦 Truck | Drag the capacity slider. DP and greedy cargo choices update live (rice, Sialkot footballs, Multan mangoes…) |
| 🔌 Network | Minimum spanning tree of the highway network, drawn in green |
| 📍 Nearest | Click anywhere, or use your location, to get the 3 closest hubs |
| 🔎 Search | Live prefix / substring / typo-tolerant search ("pehsawar" → Peshawar) |
| ↪️ One-way | Slider makes a share of the highways one-way; cities are coloured by the regions you can still make round trips in |
| 🗓️ Schedule | Dispatch tasks ordered by their dependencies, plus a cycle-detection demo |
| 📊 Matrix | Road distances between all 10 hubs, and the longest shortest route in the country |
| ⏱️ Sorting | Benchmark the hand-written sorts against .NET's on 10k–1M items |

## Features → algorithms

| Menu item | Problem solved | Algorithms & data structures |
|---|---|---|
| 🌍 Geography | Real distances on Earth | **Haversine** great-circle distance, equirectangular projection for the k-d tree |
| 🗺 City map | Draw the network in the terminal | k-d tree (road generation), union-find (connectivity), Bresenham line rasterisation |
| 🧭 Shortest route | Fastest path A → B | **Dijkstra**, **A\*** (Euclidean heuristic), **Bellman–Ford**, indexed min-PQ, **LRU cache** |
| 🛣 Alternative routes | Next-best routes, ranked, with reasons | **Yen's k-shortest loopless paths**, divergence analysis (longest common prefix/suffix) |
| 🚚 Delivery tour | Visit N stops and return (TSP) | **Held–Karp bitmask DP** (exact), **nearest-neighbour + 2-opt** (heuristic), multi-source Dijkstra |
| 📦 Load the truck | Max value under weight limit | **0/1 knapsack DP** with reconstruction, greedy baseline for comparison |
| 🔌 Cheapest network | Connect everything with minimum road length | **Kruskal** (merge sort + union-find), **Prim** (indexed PQ) |
| 🔎 Search locations | Autocomplete & typo tolerance | **Trie**, **KMP** substring search, **Levenshtein** edit-distance DP |
| 📍 Nearest depot | Closest warehouses to a point | **k-d tree** k-nearest-neighbour with pruning, quickselect build |
| 🗓 Schedule tasks | Order tasks with dependencies | **Kahn's topological sort** (min-heap for stable order), cycle detection |
| ↪ One-way audit | Which areas can you leave and come back to? | **Tarjan's SCC** (iterative) |
| 📊 Distance matrix | Every-pair distances | **Floyd–Warshall** DP + path reconstruction |
| ⏱ Sorting benchmark | Compare sorts on different inputs | **Merge sort**, **introsort** (3-way quick + heap fallback), **heap sort**, binary search |

The `System.Collections.Generic` types (`List`, `Dictionary`, `Stack`) are only used as plain containers. All of the algorithmic structures (heaps, priority queues, union-find, trie, LRU list, k-d tree, graph) are written from scratch in `ManzilMaps.Core/DataStructures`.

---

## Project layout

```
ManzilMaps.sln
├── src/
│   ├── ManzilMaps.Core/            ← class library: all DSA, no UI dependencies
│   │   ├── DataStructures/         MinHeap, IndexedMinPriorityQueue, DisjointSet, Trie,
│   │   │                           LruCache, KdTree, WeightedGraph
│   │   ├── Algorithms/
│   │   │   ├── Graphs/             ShortestPath, Traversal, MinimumSpanningTree,
│   │   │   │                       DirectedGraphAnalysis (topo sort, Tarjan)
│   │   │   ├── Optimization/       TravelingSalesman, Knapsack
│   │   │   ├── Sorting/            MergeSort, QuickSort, HeapSort, InsertionSort, BinarySearch
│   │   │   └── Strings/            Levenshtein, KMP
│   │   └── Domain/                 CityMap, PakistanMap (dataset), RoutePlanner (façade), Geo (haversine)
│   ├── ManzilMaps.Web/             ← ASP.NET Core minimal API + Leaflet single-page app
│   │   ├── Api.cs                  /api/* endpoints (route, tour, knapsack, mst, nearest, …)
│   │   ├── PlannerService.cs       singleton owning the Pakistan map + thread-safe route cache
│   │   └── wwwroot/                index.html, app.js, app.css, lib/ (vendored Leaflet, GoogleMutant)
│   └── ManzilMaps.Cli/             ← Spectre.Console terminal front-end
└── tests/ManzilMaps.Tests/         ← xUnit: 108 tests (unit + WebApplicationFactory integration)
```

More detail:
- **[docs/DEVELOPER-GUIDE.md](docs/DEVELOPER-GUIDE.md)**: the one-stop guide — tech stack, features, and a full map of every DSA concept to where it's used and why (written for presenting the project)
- **[docs/ALGORITHMS.md](docs/ALGORITHMS.md)**: how each algorithm works, its recurrence or invariant, and its time/space complexity
- **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)**: the design decisions and how the layers fit together

---

## Testing strategy

Most of the tests check correctness against an independent method rather than a few hand-made examples:

| Under test | Checked against |
|---|---|
| Yen's k-shortest paths | Exhaustive enumeration of every simple path on 5 random graphs: same costs in the same order, loop-free, no duplicates |
| Route explanations | The detour accounts for exactly the extra km; alternatives differ at city level; same-city routes stay inside the city |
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
| Pakistan data | Every road ≥ great-circle distance; A\* = Dijkstra between all hub pairs; realistic Karachi–Lahore etc. |
| Geo nearest hub | Linear haversine scan at 200 random points |
| Web API | `WebApplicationFactory` integration tests on every endpoint, including 400s for bad input |
| Sorts | `Array.Sort` on empty, sorted, reversed, all-equal, few-unique, organ-pipe, sawtooth and random inputs, plus a timing guard on 1 M sorted elements |

```bash
dotnet test
# Passed!  - Failed: 0, Passed: 108, Skipped: 0, Total: 108
```

---

## Code quality

- **Documentation is enforced.** `ManzilMaps.Core` builds with `GenerateDocumentationFile` and `TreatWarningsAsErrors`, so a public member without XML docs fails the build.
- **Nullable reference types** are on everywhere.
- **No recursion in the deep paths.** DFS and Tarjan are iterative, so large graphs can't overflow the stack.
- **Deterministic.** The city generator is seeded, so every run and every test is reproducible.
- **CI.** GitHub Actions builds and tests on Ubuntu and Windows (`.github/workflows/ci.yml`).
- **Readable errors.** Bad input (an unknown city, impossible coordinates) returns HTTP 400 with a message, including "did you mean" suggestions.

Sample output of the terminal version: [`docs/sample-output.txt`](docs/sample-output.txt).
