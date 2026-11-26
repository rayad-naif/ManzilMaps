# Architecture

```
┌──────────────────────────────┐  ┌──────────────────────────────┐
│ Browser (wwwroot/app.js)     │  │ ManzilMaps.Cli               │
│ Leaflet / Google / Apple map │  │ Spectre.Console terminal UI  │
└──────────────┬───────────────┘  └──────────────┬───────────────┘
               │ JSON over HTTP                  │
┌──────────────▼───────────────┐                 │
│ ManzilMaps.Web (ASP.NET Core)│                 │
│ Api.cs · PlannerService.cs   │                 │
└──────────────┬───────────────┘                 │
               └──────────────┬──────────────────┘
                            │ uses
┌───────────────────────────▼─────────────────────────────────┐
│ ManzilMaps.Core  (pure library, no UI, no external packages)│
│                                                             │
│  Domain/          CityMap  ·  RoutePlanner (façade)         │
│     │ composes                                              │
│  Algorithms/      Graphs · Optimization · Sorting · Strings │
│     │ built on                                              │
│  DataStructures/  MinHeap · IndexedMinPQ · DisjointSet ·    │
│                   Trie · LruCache · KdTree · WeightedGraph  │
└─────────────────────────────────────────────────────────────┘
                            ▲
┌───────────────────────────┴─────────────────────────────────┐
│ ManzilMaps.Tests (xUnit): checks against brute-force refs   │
└─────────────────────────────────────────────────────────────┘
```

## Design decisions

**1. A strict layer order.** Data structures depend on nothing. Algorithms depend only on data structures. The domain layer depends on both. The UI depends on the domain layer. Because the core library has no UI code and no NuGet dependencies, all of it can be tested in isolation.

**2. Algorithms are static and stateless.** `ShortestPath.Dijkstra(graph, s, t)` takes everything it needs as arguments and returns an immutable `record`, which makes each algorithm easy to test and reuse. State such as caches and indexes lives only in `RoutePlanner`.

**3. `RoutePlanner` is a façade.** It turns logistics questions into calls that combine several algorithms. For example, `PlanDelivery`:
1. runs Dijkstra once from each stop to build a k×k distance matrix,
2. runs Held–Karp (or 2-opt) on that matrix,
3. expands each leg of the tour back into actual streets using the Dijkstra predecessor trees.

**4. Integer vertex ids.** The graph uses `0..V−1` instead of `Location` objects, so the algorithms can use flat arrays (`dist[]`, `prev[]`) rather than dictionaries. That is faster and makes the complexity analysis straightforward. `CityMap` maps ids to locations.

**5. Records for results.** `PathResult`, `Tour`, `SpanningTree` and `KnapsackSolution` are immutable records with value equality. The UI only displays them and never has to recompute anything.

**6. Reproducibility.** `CityMap.Generate(seed)` is deterministic. Road lengths are at least the straight-line distance, so the A\* heuristic stays admissible. Leftover islands are bridged by their closest pair, so the city is always connected.

**7. The CLI has two modes.** The interactive menu is for people. `--demo` is for scripts, CI and grading. Demo mode also switches on automatically when stdin is redirected, and it fixes the output width at 120 columns when stdout is piped, so `--demo > output.txt` produces a readable file.

**8. The web layer is thin.** `Api.cs` validates input, calls `RoutePlanner` and the algorithm classes, and returns DTO records. It does no algorithmic work itself. `PlannerService` is a singleton that builds the Pakistan map once. The LRU route cache isn't thread-safe, so cached lookups go through a lock, while the other endpoints only read shared immutable data. An endpoint filter turns `KeyNotFoundException`/`ArgumentException` into HTTP 400.

**9. Map engines are pluggable in the browser.** `app.js` keeps an engine-neutral "overlay" (lines and markers given as city ids or lat/lon) and has two renderers: Leaflet (used for all free tile providers, plus Google through GoogleMutant) and Apple MapKit JS. Switching provider redraws the same overlay, so every tab works on every map.

**10. Real geography.** For geographic locations `Location.DistanceTo` uses the haversine great-circle distance, which gives the A\* heuristic. The k-d tree works on an equirectangular projection (planar km around 30° N): it shortlists 2k candidates, which are then re-ranked by exact haversine. A test checks this against a brute-force scan.

## Extending

- **Add an algorithm:** put a static class under `Algorithms/<Area>/`, give it XML docs (the build fails without them), add a test that compares it with a brute-force reference, then add a screen method in `Screens.cs` and an entry in the `menu` array in `Program.cs`.
- **Use real map data:** build a `CityMap` from your own `Location` list and `WeightedGraph`. Every feature keeps working as long as road lengths are at least the straight-line distance (needed for A\*).
