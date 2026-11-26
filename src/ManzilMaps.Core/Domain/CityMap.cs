using ManzilMaps.Core.Algorithms.Graphs;
using ManzilMaps.Core.DataStructures;

namespace ManzilMaps.Core.Domain;

/// <summary>What a location is used for.</summary>
public enum LocationKind
{
    /// <summary>An ordinary stop (shop, home, office…).</summary>
    Stop,
    /// <summary>A warehouse that trucks start from.</summary>
    Depot,
    /// <summary>A named place inside a city (mosque, fort, hospital, station…).</summary>
    Landmark,
}

/// <summary>
/// A point on the map. <see cref="X"/>/<see cref="Y"/> are planar kilometres (used by the k-d tree);
/// real-world locations also carry <see cref="Latitude"/>/<see cref="Longitude"/>.
/// </summary>
/// <param name="Id">Vertex id in the road graph.</param>
/// <param name="Name">Unique display name.</param>
/// <param name="X">East–west position (km).</param>
/// <param name="Y">North–south position (km).</param>
/// <param name="Kind">Role of the location.</param>
/// <param name="Latitude">Degrees north, for real-world maps.</param>
/// <param name="Longitude">Degrees east, for real-world maps.</param>
/// <param name="Region">Province / territory, for real-world maps.</param>
/// <param name="Category">For landmarks: what kind of place it is (e.g. "Mosque", "Hospital").</param>
/// <param name="CityId">For landmarks: id of the city it belongs to.</param>
public sealed record Location(int Id, string Name, double X, double Y, LocationKind Kind = LocationKind.Stop,
    double? Latitude = null, double? Longitude = null, string? Region = null, string? Category = null, int? CityId = null)
{
    /// <summary>True when the location has real geographic coordinates.</summary>
    public bool IsGeographic => Latitude.HasValue && Longitude.HasValue;

    /// <summary>
    /// Straight-line distance in km: great-circle (haversine) for geographic locations, Euclidean otherwise.
    /// Either way it is a lower bound on road distance, so it is a valid A* heuristic.
    /// </summary>
    /// <param name="other">The other location.</param>
    public double DistanceTo(Location other) => IsGeographic && other.IsGeographic
        ? Geo.HaversineKm(Latitude!.Value, Longitude!.Value, other.Latitude!.Value, other.Longitude!.Value)
        : Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y));
}

/// <summary>Geographic helpers.</summary>
public static class Geo
{
    /// <summary>Mean Earth radius in km.</summary>
    public const double EarthRadiusKm = 6371.0088;

    /// <summary>Reference latitude for the planar projection (centre of Pakistan).</summary>
    public const double ReferenceLatitude = 30.0;

    /// <summary>
    /// Great-circle distance via the haversine formula:
    /// <c>2R·asin(√(sin²(Δφ/2) + cos φ₁ cos φ₂ sin²(Δλ/2)))</c>. Numerically stable for small distances.
    /// </summary>
    /// <param name="lat1">Latitude of the first point (degrees).</param>
    /// <param name="lon1">Longitude of the first point (degrees).</param>
    /// <param name="lat2">Latitude of the second point (degrees).</param>
    /// <param name="lon2">Longitude of the second point (degrees).</param>
    public static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        double toRad = Math.PI / 180;
        double dLat = (lat2 - lat1) * toRad, dLon = (lon2 - lon1) * toRad;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                 + Math.Cos(lat1 * toRad) * Math.Cos(lat2 * toRad) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    /// <summary>
    /// Equirectangular projection to planar km around <see cref="ReferenceLatitude"/>. Accurate to a few percent
    /// across Pakistan, which is enough for the k-d tree to shortlist candidates (results are then ranked by haversine).
    /// </summary>
    /// <param name="latitude">Degrees north.</param>
    /// <param name="longitude">Degrees east.</param>
    public static (double X, double Y) Project(double latitude, double longitude)
    {
        double kmPerDegree = EarthRadiusKm * Math.PI / 180;
        return (longitude * kmPerDegree * Math.Cos(ReferenceLatitude * Math.PI / 180), latitude * kmPerDegree);
    }
}

/// <summary>
/// A city: named locations connected by a road graph. Roads are never shorter than the straight
/// line between their ends, which keeps the Euclidean A* heuristic admissible.
/// </summary>
public sealed class CityMap
{
    private readonly Dictionary<string, Location> _byName = new(StringComparer.OrdinalIgnoreCase);

    private readonly IReadOnlyDictionary<(int, int), string> _roadNames;

    /// <summary>Creates a map from locations and an undirected road graph over their ids.</summary>
    /// <param name="locations">Locations, where <c>locations[i].Id == i</c>.</param>
    /// <param name="roads">Undirected road graph with one vertex per location.</param>
    /// <param name="roadNames">Optional names (e.g. "M-2") keyed by <c>(min id, max id)</c>.</param>
    /// <param name="name">Display name of the map.</param>
    public CityMap(IReadOnlyList<Location> locations, WeightedGraph roads,
        IReadOnlyDictionary<(int, int), string>? roadNames = null, string name = "Generated city")
    {
        _roadNames = roadNames ?? new Dictionary<(int, int), string>();
        Name = name;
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

    /// <summary>Display name of the map.</summary>
    public string Name { get; }

    /// <summary>The name of the road between two adjacent locations, or null if it has none.</summary>
    /// <param name="a">One end.</param>
    /// <param name="b">The other end.</param>
    public string? RoadName(int a, int b) => _roadNames.TryGetValue((Math.Min(a, b), Math.Max(a, b)), out string? n) ? n : null;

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
