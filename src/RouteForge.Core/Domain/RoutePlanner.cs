using RouteForge.Core.Algorithms.Graphs;
using RouteForge.Core.Algorithms.Optimization;
using RouteForge.Core.Algorithms.Strings;
using RouteForge.Core.DataStructures;

namespace RouteForge.Core.Domain;

/// <summary>Shortest-path algorithm selector.</summary>
public enum RouteAlgorithm
{
    /// <summary>Dijkstra with an indexed priority queue.</summary>
    Dijkstra,
    /// <summary>A* with the straight-line heuristic.</summary>
    AStar,
    /// <summary>Bellman–Ford.</summary>
    BellmanFord,
}

/// <summary>A delivery tour expanded into the actual streets driven.</summary>
/// <param name="Tour">The stop order chosen by the TSP solver (indices into <paramref name="Stops"/>).</param>
/// <param name="Stops">The stops, with the depot first.</param>
/// <param name="StreetPath">Every location driven through, in order.</param>
public sealed record DeliveryPlan(Tour Tour, IReadOnlyList<Location> Stops, IReadOnlyList<Location> StreetPath);

/// <summary>A unit of work that may depend on other tasks finishing first.</summary>
/// <param name="Name">Unique task name.</param>
/// <param name="DependsOn">Names of tasks that must finish before this one.</param>
public sealed record WorkTask(string Name, IReadOnlyList<string> DependsOn);

/// <summary>
/// High-level façade that answers logistics questions about a <see cref="CityMap"/> by
/// composing the algorithms and data structures in this library.
/// </summary>
public sealed class RoutePlanner
{
    private readonly LruCache<(int, int, RouteAlgorithm), PathResult> _routeCache;
    private readonly Trie<Location> _nameIndex = new();
    private readonly KdTree<Location> _depotIndex;
    private readonly KdTree<Location> _locationIndex;

    /// <summary>Creates a planner for a map.</summary>
    /// <param name="map">The city.</param>
    /// <param name="cacheCapacity">How many route answers to memoise.</param>
    public RoutePlanner(CityMap map, int cacheCapacity = 128)
    {
        Map = map;
        _routeCache = new LruCache<(int, int, RouteAlgorithm), PathResult>(cacheCapacity);
        foreach (Location l in map.Locations) _nameIndex.Insert(l.Name, l);
        _depotIndex = new KdTree<Location>(map.Depots.Select(d => (d.X, d.Y, d)));
        _locationIndex = new KdTree<Location>(map.Locations.Select(l => (l.X, l.Y, l)));
    }

    /// <summary>The map being planned over.</summary>
    public CityMap Map { get; }

    /// <summary>The route cache, exposed for statistics.</summary>
    public LruCache<(int, int, RouteAlgorithm), PathResult> RouteCache => _routeCache;

    /// <summary>Finds a shortest route, memoised in an LRU cache.</summary>
    /// <param name="from">Start location.</param>
    /// <param name="to">Destination.</param>
    /// <param name="algorithm">Which algorithm to use.</param>
    public PathResult FindRoute(Location from, Location to, RouteAlgorithm algorithm = RouteAlgorithm.AStar) =>
        _routeCache.GetOrAdd((from.Id, to.Id, algorithm), key => algorithm switch
        {
            RouteAlgorithm.Dijkstra => ShortestPath.Dijkstra(Map.Roads, key.Item1, key.Item2),
            RouteAlgorithm.AStar => ShortestPath.AStar(Map.Roads, key.Item1, key.Item2, v => Map.Locations[v].DistanceTo(to)),
            RouteAlgorithm.BellmanFord => ShortestPath.BellmanFord(Map.Roads, key.Item1, key.Item2),
            _ => throw new ArgumentOutOfRangeException(nameof(algorithm)),
        });

    /// <summary>
    /// Plans a round trip from a depot through every stop. Builds a stop-to-stop distance matrix with
    /// one Dijkstra per stop (k·O(E log V)), solves the TSP on it, then expands each leg into streets.
    /// </summary>
    /// <param name="depot">Where the truck starts and ends.</param>
    /// <param name="stops">Locations to visit.</param>
    /// <param name="exact">Use Held–Karp (exact, ≤ 16 stops incl. depot) instead of the 2-opt heuristic.</param>
    public DeliveryPlan PlanDelivery(Location depot, IReadOnlyList<Location> stops, bool exact = true)
    {
        var all = new List<Location> { depot };
        all.AddRange(stops.Where(s => s.Id != depot.Id).DistinctBy(s => s.Id));
        int k = all.Count;

        var matrix = new double[k, k];
        var trees = new ShortestPathTree[k];
        for (int i = 0; i < k; i++)
        {
            trees[i] = ShortestPath.Dijkstra(Map.Roads, all[i].Id, -1, out _);
            for (int j = 0; j < k; j++) matrix[i, j] = trees[i].Distances[all[j].Id];
        }

        Tour tour = exact && k <= TravelingSalesman.MaxExactStops
            ? TravelingSalesman.HeldKarp(matrix)
            : TravelingSalesman.NearestNeighborTwoOpt(matrix, out _);

        var streets = new List<Location> { depot };
        for (int i = 0; i + 1 < tour.Order.Count; i++)
        {
            IReadOnlyList<int> leg = trees[tour.Order[i]].PathTo(all[tour.Order[i + 1]].Id);
            streets.AddRange(leg.Skip(1).Select(v => Map.Locations[v]));
        }
        return new DeliveryPlan(tour, all, streets);
    }

    /// <summary>Autocompletes location names by prefix using the trie.</summary>
    /// <param name="prefix">Typed prefix.</param>
    /// <param name="limit">Maximum suggestions.</param>
    public IReadOnlyList<Location> Autocomplete(string prefix, int limit = 8) =>
        _nameIndex.StartsWith(prefix, limit).Select(r => r.Value).ToList();

    /// <summary>
    /// Fuzzy "did you mean" search: ranks names by Levenshtein distance against the whole name and each word in it.
    /// </summary>
    /// <param name="query">Possibly misspelled name.</param>
    /// <param name="limit">Maximum suggestions.</param>
    public IReadOnlyList<(Location Location, int Distance)> FuzzySearch(string query, int limit = 3) =>
        Map.Locations
            .Select(l => (l, Math.Min(
                StringAlgorithms.Levenshtein(query, l.Name),
                l.Name.Split(' ').Min(w => StringAlgorithms.Levenshtein(query, w)))))
            .OrderBy(t => t.Item2).ThenBy(t => t.l.Name)
            .Take(limit)
            .ToList();

    /// <summary>Finds the closest depots to a point using the k-d tree.</summary>
    /// <param name="x">Point x (km).</param>
    /// <param name="y">Point y (km).</param>
    /// <param name="k">How many depots.</param>
    /// <param name="nodesVisited">Tree nodes examined (to compare with a linear scan).</param>
    public IReadOnlyList<(Location Depot, double Distance)> NearestDepots(double x, double y, int k, out int nodesVisited)
    {
        var result = _depotIndex.KNearest(x, y, k);
        nodesVisited = _depotIndex.LastVisited;
        return result;
    }

    /// <summary>
    /// Nearest depots to a latitude/longitude: the k-d tree (on projected km) shortlists 2k candidates,
    /// which are then re-ranked by exact great-circle distance.
    /// </summary>
    /// <param name="latitude">Degrees north.</param>
    /// <param name="longitude">Degrees east.</param>
    /// <param name="k">How many depots.</param>
    /// <param name="nodesVisited">Tree nodes examined.</param>
    public IReadOnlyList<(Location Depot, double Distance)> NearestDepotsGeo(double latitude, double longitude, int k, out int nodesVisited)
    {
        var (x, y) = Geo.Project(latitude, longitude);
        var shortlist = _depotIndex.KNearest(x, y, 2 * k);
        nodesVisited = _depotIndex.LastVisited;
        return shortlist
            .Select(c => (c.Item, Geo.HaversineKm(latitude, longitude, c.Item.Latitude ?? 0, c.Item.Longitude ?? 0)))
            .OrderBy(c => c.Item2).Take(k).ToList();
    }

    /// <summary>The location closest to a latitude/longitude (k-d tree shortlist, re-ranked by haversine).</summary>
    /// <param name="latitude">Degrees north.</param>
    /// <param name="longitude">Degrees east.</param>
    public Location NearestLocationGeo(double latitude, double longitude)
    {
        var (x, y) = Geo.Project(latitude, longitude);
        return _locationIndex.KNearest(x, y, 3)
            .MinBy(c => Geo.HaversineKm(latitude, longitude, c.Item.Latitude ?? 0, c.Item.Longitude ?? 0)).Item;
    }

    /// <summary>Cheapest set of roads that keeps every location connected (e.g. for snow-plough or fibre planning).</summary>
    public (SpanningTree Kruskal, SpanningTree Prim) CheapestNetwork() =>
        (MinimumSpanningTree.Kruskal(Map.Roads), MinimumSpanningTree.Prim(Map.Roads));

    /// <summary>Orders tasks so every dependency comes first (Kahn's algorithm).</summary>
    /// <param name="tasks">Tasks and their dependencies.</param>
    /// <param name="order">Task names in a valid order (partial if there is a cycle).</param>
    /// <param name="cyclic">Tasks stuck in a dependency cycle.</param>
    /// <returns>True if a complete order exists.</returns>
    public static bool ScheduleTasks(IReadOnlyList<WorkTask> tasks, out IReadOnlyList<string> order, out IReadOnlyList<string> cyclic)
    {
        var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < tasks.Count; i++) index[tasks[i].Name] = i;

        var g = new WeightedGraph(tasks.Count, directed: true);
        foreach (WorkTask t in tasks)
            foreach (string dep in t.DependsOn)
            {
                if (!index.TryGetValue(dep, out int d)) throw new ArgumentException($"Task '{t.Name}' depends on unknown task '{dep}'.");
                g.AddEdge(d, index[t.Name], 1);
            }

        bool ok = DirectedGraphAnalysis.TryTopologicalSort(g, out var o, out var blocked);
        order = o.Select(i => tasks[i].Name).ToList();
        cyclic = blocked.Select(i => tasks[i].Name).ToList();
        return ok;
    }
}
