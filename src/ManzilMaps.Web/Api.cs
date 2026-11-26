using System.Diagnostics;
using Microsoft.Extensions.Options;
using ManzilMaps.Core.Algorithms.Graphs;
using ManzilMaps.Core.Algorithms.Optimization;
using ManzilMaps.Core.Algorithms.Sorting;
using ManzilMaps.Core.Algorithms.Strings;
using ManzilMaps.Core.Domain;

namespace ManzilMaps.Web;

// ───────────────────────────── DTOs ─────────────────────────────

/// <summary>A place (city or landmark) as sent to the browser.</summary>
/// <param name="Id">Vertex id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Lat">Latitude.</param>
/// <param name="Lon">Longitude.</param>
/// <param name="Region">Province / territory.</param>
/// <param name="Hub">True for logistics hubs.</param>
/// <param name="Kind">"hub", "city" or "landmark".</param>
/// <param name="Category">Landmark category, e.g. "Mosque".</param>
/// <param name="CityId">For landmarks: the city it belongs to.</param>
public sealed record CityDto(int Id, string Name, double Lat, double Lon, string Region, bool Hub,
    string Kind = "city", string? Category = null, int? CityId = null);
/// <summary>One ranked alternative route.</summary>
public sealed record AlternativeDto(int Rank, IReadOnlyList<int> Path, double Km, double ExtraKm, IReadOnlyList<string> Roads,
    string Explanation, object? Divergence);
/// <summary>A road segment.</summary>
public sealed record RoadDto(int From, int To, double Km, string? Highway);
/// <summary>One algorithm's run in a comparison.</summary>
public sealed record AlgorithmRun(string Algorithm, double CostKm, int Explored, double Micros, string Complexity);
/// <summary>A leg of a route, with the highway used.</summary>
public sealed record LegDto(int From, int To, double Km, string? Highway);
/// <summary>A TSP solution.</summary>
public sealed record TourDto(string Algorithm, IReadOnlyList<int> Order, double LengthKm, double Millis, bool Optimal);
/// <summary>Request body for tour planning.</summary>
public sealed record TourRequest(string Depot, IReadOnlyList<string> Stops);
/// <summary>A cargo item.</summary>
public sealed record CargoDto(string Name, int Weight, int Value);
/// <summary>Request body for truck loading.</summary>
public sealed record KnapsackRequest(int Capacity, IReadOnlyList<CargoDto>? Items);

/// <summary>Maps every <c>/api/*</c> endpoint.</summary>
public static class Api
{
    private static readonly CargoDto[] DefaultCargo =
    [
        new("Basmati rice", 40, 220), new("Sialkot footballs", 10, 120), new("Surgical instruments", 8, 260),
        new("Faisalabad textiles", 35, 240), new("Multan mangoes", 25, 150), new("Cement bags", 60, 90),
        new("Peshawari chappals", 12, 95), new("Himalayan pink salt", 30, 110), new("Hyderabad bangles", 6, 70),
        new("Karachi electronics", 20, 300), new("Gujranwala ceiling fans", 28, 180), new("Wazirabad cutlery", 9, 85),
        new("Swat honey", 7, 105), new("Quetta dry fruit", 15, 190), new("Lahori truck art panels", 18, 60),
    ];

    private static readonly WorkTask[] LogisticsTasks =
    [
        new("Receive stock at Karachi port", []),
        new("Customs clearance", ["Receive stock at Karachi port"]),
        new("Quality check", ["Customs clearance"]),
        new("Print waybills", []),
        new("Pack consignments", ["Quality check", "Print waybills"]),
        new("Plan route", []),
        new("Book M-9 / M-5 tolls (M-Tag)", ["Plan route"]),
        new("Load truck", ["Pack consignments", "Plan route"]),
        new("Fuel truck", []),
        new("Depart", ["Load truck", "Fuel truck", "Book M-9 / M-5 tolls (M-Tag)"]),
        new("SMS ETA to customers", ["Depart"]),
    ];

    /// <summary>Registers the API.</summary>
    public static void MapManzilMapsApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        // Turn bad input into 400s with a readable message instead of 500s.
        api.AddEndpointFilter(async (ctx, next) =>
        {
            try { return await next(ctx); }
            catch (Exception ex) when (ex is KeyNotFoundException or ArgumentException or InvalidOperationException)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        api.MapGet("/config", (IOptions<MapsOptions> o) => new
        {
            googleMapsApiKey = o.Value.GoogleMapsApiKey,
            appleMapKitToken = o.Value.AppleMapKitToken,
        });

        api.MapGet("/map", (PlannerService s) => new
        {
            name = s.Map.Name,
            cities = s.Map.Locations.Select(ToDto),
            landmarkCount = s.Map.Locations.Count(l => l.Kind == LocationKind.Landmark),
            roads = s.Map.Roads.Edges().Select(e => new RoadDto(e.From, e.To, e.Weight, s.Map.RoadName(e.From, e.To))),
        });

        api.MapGet("/route", (string from, string to, int? k, PlannerService s) =>
        {
            Location a = s.Resolve(from), b = s.Resolve(to);
            var g = s.Map.Roads;
            var runs = new (string Name, string Complexity, Func<PathResult> Run)[]
            {
                ("Dijkstra", "O((V+E) log V)", () => ShortestPath.Dijkstra(g, a.Id, b.Id)),
                ("A*", "O((V+E) log V), guided by haversine", () => ShortestPath.AStar(g, a.Id, b.Id, v => s.Map.Locations[v].DistanceTo(b))),
                ("Bellman–Ford", "O(V·E)", () => ShortestPath.BellmanFord(g, a.Id, b.Id)),
            };
            var results = runs.Select(r =>
            {
                var (res, us) = PlannerService.Time(r.Run, repeat: 100);
                return new AlgorithmRun(r.Name, res.Cost, res.VerticesExplored, us, r.Complexity);
            }).ToList();

            PathResult best = s.CachedRoute(a, b, out long hits, out long misses);
            if (!best.Found) throw new InvalidOperationException($"No road connects {a.Name} and {b.Name}.");

            var sw = Stopwatch.StartNew();
            RouteComparison cmp = RouteComparer.Compare(s.Map, a, b, Math.Clamp(k ?? 5, 1, 8),
                isMajor: l => l.Kind != LocationKind.Landmark);
            double yenMs = sw.Elapsed.TotalMilliseconds;
            return new
            {
                results,
                path = best.Path,
                legs = Legs(s, best.Path),
                straightLineKm = a.DistanceTo(b),
                cache = new { hits, misses },
                alternatives = cmp.Options.Select(o => new AlternativeDto(o.Rank, o.Path.Select(l => l.Id).ToList(), o.Km, o.ExtraKm, o.Roads, o.Explanation,
                    o.Divergence is null ? null : new
                    {
                        splitAt = o.Divergence.SplitAt.Id, rejoinAt = o.Divergence.RejoinAt.Id,
                        thisKm = o.Divergence.ThisKm, shortestKm = o.Divergence.ShortestKm,
                    })),
                yen = new { candidates = cmp.CandidatesExamined, dijkstraRuns = cmp.DijkstraRuns, millis = yenMs },
            };
        });

        api.MapPost("/tour", (TourRequest req, PlannerService s) =>
        {
            Location depot = s.Resolve(req.Depot);
            var stops = (req.Stops ?? []).Select(s.Resolve).Where(l => l.Id != depot.Id).DistinctBy(l => l.Id).ToList();
            if (stops.Count == 0) throw new ArgumentException("Pick at least one stop.");
            if (stops.Count > 40) throw new ArgumentException("At most 40 stops.");

            bool exactPossible = stops.Count + 1 <= TravelingSalesman.MaxExactStops;
            DeliveryPlan? exact = null;
            double exactMs = 0;
            if (exactPossible)
            {
                var sw = Stopwatch.StartNew();
                exact = s.Planner.PlanDelivery(depot, stops, exact: true);
                exactMs = sw.Elapsed.TotalMilliseconds;
            }
            var sw2 = Stopwatch.StartNew();
            DeliveryPlan heuristic = s.Planner.PlanDelivery(depot, stops, exact: false);
            double heurMs = sw2.Elapsed.TotalMilliseconds;

            DeliveryPlan plan = exact ?? heuristic;
            var streetIds = plan.StreetPath.Select(l => l.Id).ToList();
            return new
            {
                exact = exact is null ? null : TourOf(exact, exactMs),
                heuristic = TourOf(heuristic, heurMs),
                maxExactStops = TravelingSalesman.MaxExactStops - 1,
                path = streetIds,
                legs = Legs(s, streetIds),
            };

            static TourDto TourOf(DeliveryPlan p, double ms) =>
                new(p.Tour.Algorithm, p.Tour.Order.Select(i => p.Stops[i].Id).ToList(), p.Tour.Length, ms, p.Tour.IsOptimal);
        });

        api.MapGet("/cargo", () => DefaultCargo);

        api.MapPost("/knapsack", (KnapsackRequest req) =>
        {
            if (req.Capacity is <= 0 or > 100_000) throw new ArgumentException("Capacity must be 1–100,000 kg.");
            var items = (req.Items is { Count: > 0 } ? req.Items : DefaultCargo)
                .Select(i => new KnapsackItem(i.Name, Math.Max(1, i.Weight), Math.Max(0, i.Value))).ToList();
            if (items.Count > 200) throw new ArgumentException("At most 200 items.");
            var (dp, us) = PlannerService.Time(() => Knapsack.Solve(items, req.Capacity), repeat: 20);
            var greedy = Knapsack.Greedy(items, req.Capacity);
            return new
            {
                items,
                dp = new { chosen = dp.Chosen.Select(c => c.Name), dp.TotalWeight, dp.TotalValue, micros = us, cells = (items.Count + 1) * (req.Capacity + 1) },
                greedy = new { chosen = greedy.Chosen.Select(c => c.Name), greedy.TotalWeight, greedy.TotalValue },
            };
        });

        api.MapGet("/mst", (PlannerService s) =>
        {
            var (k, kUs) = PlannerService.Time(() => MinimumSpanningTree.Kruskal(s.Highways.Roads), repeat: 100);
            var (p, pUs) = PlannerService.Time(() => MinimumSpanningTree.Prim(s.Highways.Roads), repeat: 100);
            return new
            {
                kruskal = new { totalKm = k.TotalWeight, edges = k.Edges.Count, micros = kUs },
                prim = new { totalKm = p.TotalWeight, edges = p.Edges.Count, micros = pUs },
                totalRoadKm = s.Highways.Roads.Edges().Sum(e => e.Weight),
                roadCount = s.Highways.Roads.EdgeCount,
                tree = k.Edges.Select(e => new RoadDto(e.From, e.To, e.Weight, s.Highways.RoadName(e.From, e.To))),
            };
        });

        api.MapGet("/nearest", (double lat, double lon, int? k, PlannerService s) =>
        {
            if (lat is < -90 or > 90 || lon is < -180 or > 180) throw new ArgumentException("Invalid coordinates.");
            int count = Math.Clamp(k ?? 3, 1, 10);
            Location city = s.Planner.NearestLocationGeo(lat, lon);
            var depots = s.Planner.NearestDepotsGeo(lat, lon, count, out int visited);
            return new
            {
                nearestCity = ToDto(city),
                nearestCityKm = Geo.HaversineKm(lat, lon, city.Latitude!.Value, city.Longitude!.Value),
                visited,
                depotCount = s.Map.Depots.Count(),
                depots = depots.Select(d =>
                {
                    var road = s.CachedRoute(city, d.Depot, out _, out _);
                    return new { depot = ToDto(d.Depot), straightKm = d.Distance, roadKmFromNearestCity = road.Cost, path = road.Path };
                }),
            };
        });

        api.MapGet("/search", (string q, PlannerService s) =>
        {
            q = (q ?? "").Trim();
            if (q.Length is 0 or > 60) throw new ArgumentException("Query must be 1–60 characters.");
            return new
            {
                prefix = s.Planner.Autocomplete(q, 10).Select(ToDto),
                contains = s.Map.Locations
                    .Select(l => (l, hits: StringAlgorithms.KmpSearch(l.Name, q)))
                    .Where(t => t.hits.Count > 0)
                    .Take(10)
                    .Select(t => new { city = ToDto(t.l), index = t.hits[0], length = q.Length }),
                fuzzy = s.Planner.FuzzySearch(q, 5).Select(f => new { city = ToDto(f.Location), edits = f.Distance }),
            };
        });

        api.MapGet("/scc", (int? seed, double? ratio, PlannerService s) =>
        {
            var oneWay = s.Highways.BuildOneWayNetwork(seed ?? 7, Math.Clamp(ratio ?? 0.6, 0, 1));
            var sccs = DirectedGraphAnalysis.StronglyConnectedComponents(oneWay).OrderByDescending(c => c.Count).ToList();
            return new
            {
                components = sccs,
                arcs = oneWay.Edges().Select(e => new { from = e.From, to = e.To }),
            };
        });

        api.MapGet("/schedule", () =>
        {
            RoutePlanner.ScheduleTasks(LogisticsTasks, out var order, out _);
            var broken = LogisticsTasks.Select(t => t.Name == "Receive stock at Karachi port" ? t with { DependsOn = ["Depart"] } : t).ToArray();
            RoutePlanner.ScheduleTasks(broken, out _, out var cyclic);
            return new { tasks = LogisticsTasks, order, cycleDemo = new { change = "'Receive stock' now depends on 'Depart'", stuck = cyclic } };
        });

        api.MapGet("/matrix", (PlannerService s) =>
        {
            var (dist, us) = PlannerService.Time(() => ShortestPath.FloydWarshall(s.Highways.Roads, out _), repeat: 3);
            var hubs = s.Highways.Depots.ToList();
            int n = s.Highways.Locations.Count;
            double diameter = 0; int fa = 0, fb = 0;
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) if (dist[i, j] > diameter) { diameter = dist[i, j]; fa = i; fb = j; }
            return new
            {
                hubs = hubs.Select(ToDto),
                // (Floyd–Warshall runs on the city-level highway graph.)
                matrix = hubs.Select(a => hubs.Select(b => Math.Round(dist[a.Id, b.Id], 1))),
                pairs = n * n,
                millis = us / 1000,
                diameter = new { km = diameter, from = s.Highways.Locations[fa].Name, to = s.Highways.Locations[fb].Name },
            };
        });

        api.MapGet("/sort", (int? n) =>
        {
            int size = Math.Clamp(n ?? 100_000, 1_000, 1_000_000);
            var rng = new Random(99);
            var inputs = new Dictionary<string, int[]>
            {
                ["random"] = Enumerable.Range(0, size).Select(_ => rng.Next()).ToArray(),
                ["fewUnique"] = Enumerable.Range(0, size).Select(_ => rng.Next(8)).ToArray(),
                ["sorted"] = Enumerable.Range(0, size).ToArray(),
            };
            var algorithms = new (string Name, Action<int[]> Sort)[]
            {
                ("Merge sort", a => MergeSort.Sort(a)),
                ("Quick sort (introsort)", a => QuickSort.Sort(a)),
                ("Heap sort", a => HeapSort.Sort(a)),
                (".NET Array.Sort", Array.Sort),
            };
            return new
            {
                size,
                results = algorithms.Select(a => new
                {
                    algorithm = a.Name,
                    ms = inputs.ToDictionary(kv => kv.Key, kv => Bench(a.Sort, kv.Value)),
                }),
            };

            static double Bench(Action<int[]> sort, int[] input)
            {
                sort((int[])input.Clone()); // warm-up
                int[] copy = (int[])input.Clone();
                var sw = Stopwatch.StartNew();
                sort(copy);
                return Math.Round(sw.Elapsed.TotalMilliseconds, 2);
            }
        });
    }

    private static CityDto ToDto(Location l) =>
        new(l.Id, l.Name, l.Latitude ?? 0, l.Longitude ?? 0, l.Region ?? "", l.Kind == LocationKind.Depot,
            l.Kind switch { LocationKind.Depot => "hub", LocationKind.Landmark => "landmark", _ => "city" }, l.Category, l.CityId);

    private static IReadOnlyList<LegDto> Legs(PlannerService s, IReadOnlyList<int> path)
    {
        var legs = new List<LegDto>(Math.Max(0, path.Count - 1));
        for (int i = 0; i + 1 < path.Count; i++)
        {
            int a = path[i], b = path[i + 1];
            double km = s.Map.Roads.Neighbors(a).Where(e => e.To == b).Min(e => e.Weight);
            legs.Add(new LegDto(a, b, km, s.Map.RoadName(a, b)));
        }
        return legs;
    }
}
