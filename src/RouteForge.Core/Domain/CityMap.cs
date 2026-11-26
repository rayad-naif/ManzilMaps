using RouteForge.Core.Algorithms.Graphs;
using RouteForge.Core.DataStructures;

namespace RouteForge.Core.Domain;

/// <summary>What a location is used for.</summary>
public enum LocationKind
{
    /// <summary>An ordinary stop (shop, home, office…).</summary>
    Stop,
    /// <summary>A warehouse that trucks start from.</summary>
    Depot,
}

/// <summary>A point on the map. Coordinates are in kilometres on a flat plane.</summary>
/// <param name="Id">Vertex id in the road graph.</param>
/// <param name="Name">Unique display name.</param>
/// <param name="X">East–west position (km).</param>
/// <param name="Y">North–south position (km).</param>
/// <param name="Kind">Role of the location.</param>
public sealed record Location(int Id, string Name, double X, double Y, LocationKind Kind = LocationKind.Stop)
{
    /// <summary>Straight-line (Euclidean) distance to another location in km.</summary>
    /// <param name="other">The other location.</param>
    public double DistanceTo(Location other) => Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y));
}

/// <summary>
/// A city: named locations connected by a road graph. Roads are never shorter than the straight
/// line between their ends, which keeps the Euclidean A* heuristic admissible.
/// </summary>
public sealed class CityMap
{
    private readonly Dictionary<string, Location> _byName = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a map from locations and an undirected road graph over their ids.</summary>
    /// <param name="locations">Locations, where <c>locations[i].Id == i</c>.</param>
    /// <param name="roads">Undirected road graph with one vertex per location.</param>
    public CityMap(IReadOnlyList<Location> locations, WeightedGraph roads)
    {
        if (roads.VertexCount != locations.Count) throw new ArgumentException("Graph and location count differ.");
        if (roads.IsDirected) throw new ArgumentException("Road graph must be undirected.", nameof(roads));
        for (int i = 0; i < locations.Count; i++)
        {
            if (locations[i].Id != i) throw new ArgumentException($"Location at index {i} has id {locations[i].Id}.");
            if (!_byName.TryAdd(locations[i].Name, locations[i])) throw new ArgumentException($"Duplicate name '{locations[i].Name}'.");
        }
        Locations = locations;
        Roads = roads;
    }

    /// <summary>All locations, indexed by id.</summary>
    public IReadOnlyList<Location> Locations { get; }

    /// <summary>The undirected road network (weights in km).</summary>
    public WeightedGraph Roads { get; }

    /// <summary>Locations that are depots.</summary>
    public IEnumerable<Location> Depots => Locations.Where(l => l.Kind == LocationKind.Depot);

    /// <summary>Finds a location by exact (case-insensitive) name.</summary>
    /// <param name="name">Location name.</param>
    /// <param name="location">The location if found.</param>
    public bool TryFind(string name, out Location location) => _byName.TryGetValue(name, out location!);

    /// <summary>Finds a location by name or throws.</summary>
    /// <param name="name">Location name.</param>
    public Location this[string name] => TryFind(name, out Location l) ? l : throw new KeyNotFoundException($"Unknown location '{name}'.");

    /// <summary>
    /// Generates a reproducible, fully connected city. Each location is linked to its nearest
    /// neighbours (found with a k-d tree), and leftover components are bridged by their closest pair.
    /// </summary>
    /// <param name="seed">Random seed; the same seed always yields the same city.</param>
    /// <param name="size">Number of locations (at most the number of built-in names unless extra are generated).</param>
    /// <param name="neighbours">Roads per location toward its nearest neighbours.</param>
    public static CityMap Generate(int seed = 42, int size = 40, int neighbours = 3)
    {
        var rng = new Random(seed);
        var locations = new List<Location>(size);
        for (int i = 0; i < size; i++)
        {
            string name = i < SampleNames.Length ? SampleNames[i] : $"Block {i - SampleNames.Length + 1}";
            var kind = i % 10 == 0 ? LocationKind.Depot : LocationKind.Stop;
            locations.Add(new Location(i, name, Math.Round(rng.NextDouble() * 30, 2), Math.Round(rng.NextDouble() * 20, 2), kind));
        }

        var graph = new WeightedGraph(size);
        var kd = new KdTree<int>(locations.Select(l => (l.X, l.Y, l.Id)));
        foreach (Location loc in locations)
        {
            foreach (var (other, _) in kd.KNearest(loc.X, loc.Y, neighbours + 1))
            {
                if (other == loc.Id || graph.HasEdge(loc.Id, other)) continue;
                graph.AddEdge(loc.Id, other, RoadLength(loc, locations[other], rng));
            }
        }

        // Bridge any disconnected islands: join each component to the closest vertex outside it.
        while (true)
        {
            var (count, comp) = Traversal.ConnectedComponents(graph);
            if (count <= 1) break;
            (int a, int b, double d) best = (-1, -1, double.MaxValue);
            for (int i = 0; i < size; i++)
                for (int j = 0; j < size; j++)
                    if (comp[i] == 0 && comp[j] != 0)
                    {
                        double d = locations[i].DistanceTo(locations[j]);
                        if (d < best.d) best = (i, j, d);
                    }
            graph.AddEdge(best.a, best.b, RoadLength(locations[best.a], locations[best.b], rng));
        }

        return new CityMap(locations, graph);
    }

    /// <summary>
    /// Builds a directed version of the network where some roads are one-way, for strongly-connected-component analysis.
    /// </summary>
    /// <param name="seed">Random seed controlling which roads become one-way.</param>
    /// <param name="oneWayRatio">Fraction of roads that become one-way (0..1).</param>
    public WeightedGraph BuildOneWayNetwork(int seed = 7, double oneWayRatio = 0.6)
    {
        var rng = new Random(seed);
        var directed = new WeightedGraph(Roads.VertexCount, directed: true);
        foreach (Edge e in Roads.Edges())
        {
            if (rng.NextDouble() < oneWayRatio)
            {
                if (rng.Next(2) == 0) directed.AddEdge(e.From, e.To, e.Weight);
                else directed.AddEdge(e.To, e.From, e.Weight);
            }
            else
            {
                directed.AddEdge(e.From, e.To, e.Weight);
                directed.AddEdge(e.To, e.From, e.Weight);
            }
        }
        return directed;
    }

    /// <summary>Road length: straight-line distance times a detour factor in [1.0, 1.35], rounded to 10 m.</summary>
    private static double RoadLength(Location a, Location b, Random rng) =>
        Math.Round(a.DistanceTo(b) * (1.0 + rng.NextDouble() * 0.35) + 0.005, 2);

    private static readonly string[] SampleNames =
    [
        "Central Depot", "Harbor Point", "Old Town", "Maple Square", "Riverside", "Cedar Heights", "Union Station",
        "Market Street", "Lakeside Mall", "Northgate", "Eastfield Depot", "Willow Park", "Granite Hill", "Sunset Plaza",
        "Pinecrest", "Bayview", "Copper Row", "Elm Gardens", "Foundry Lane", "Glass Works", "Westbrook Depot",
        "Ivy Court", "Juniper Mill", "Kingsway", "Lantern Bridge", "Meadowlands", "Nightingale Ave", "Orchard Rise",
        "Parkside", "Quarry Gate", "Southport Depot", "Rose Terrace", "Silver Dock", "Tannery Yard", "University Hill",
        "Valley Cross", "Waterfront", "Ash Grove", "Beacon Tower", "Clocktower",
    ];
}
