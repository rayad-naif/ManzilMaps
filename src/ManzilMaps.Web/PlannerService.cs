using System.Diagnostics;
using ManzilMaps.Core.Algorithms.Graphs;
using ManzilMaps.Core.Domain;

namespace ManzilMaps.Web;

/// <summary>Optional keys for commercial map providers. Free providers need no configuration.</summary>
public sealed class MapsOptions
{
    /// <summary>Google Maps JavaScript API key (enables Google roadmap/satellite/hybrid/terrain layers).</summary>
    public string GoogleMapsApiKey { get; set; } = "";

    /// <summary>Apple MapKit JS JWT (enables the Apple Maps view).</summary>
    public string AppleMapKitToken { get; set; } = "";
}

/// <summary>
/// Owns the single <see cref="CityMap"/> and <see cref="RoutePlanner"/> for the process.
/// The planner's LRU cache is not thread-safe, so cached route queries are serialised with a lock;
/// everything else is read-only and safe to call concurrently.
/// </summary>
public sealed class PlannerService
{
    private readonly object _routeLock = new();

    /// <summary>Builds the Pakistan maps and planner once at startup.</summary>
    public PlannerService()
    {
        Map = PakistanMap.Build(includeLandmarks: true);
        Highways = PakistanMap.Build(includeLandmarks: false);
        Planner = new RoutePlanner(Map, cacheCapacity: 512);
    }

    /// <summary>Cities, landmarks, highways and city roads. Used for routing, search and tours.</summary>
    public CityMap Map { get; }

    /// <summary>
    /// Cities and highways only (same city ids as <see cref="Map"/>). Used for whole-network analysis
    /// (MST, one-way audit, distance matrix) where in-city streets would only add noise.
    /// </summary>
    public CityMap Highways { get; }

    /// <summary>The planner façade.</summary>
    public RoutePlanner Planner { get; }

    /// <summary>Thread-safe cached route lookup.</summary>
    public PathResult CachedRoute(Location from, Location to, out long hits, out long misses)
    {
        lock (_routeLock)
        {
            var r = Planner.FindRoute(from, to);
            hits = Planner.RouteCache.Hits;
            misses = Planner.RouteCache.Misses;
            return r;
        }
    }

    /// <summary>Resolves a name or numeric id to a location.</summary>
    public Location Resolve(string nameOrId)
    {
        if (int.TryParse(nameOrId, out int id) && (uint)id < (uint)Map.Locations.Count) return Map.Locations[id];
        if (Map.TryFind(nameOrId.Trim(), out Location l)) return l;
        var guess = Planner.FuzzySearch(nameOrId, 1);
        throw new KeyNotFoundException(guess.Count > 0
            ? $"Unknown city '{nameOrId}'. Did you mean '{guess[0].Location.Name}'?"
            : $"Unknown city '{nameOrId}'.");
    }

    /// <summary>Runs <paramref name="f"/> once to warm up, then <paramref name="repeat"/> times; returns mean µs.</summary>
    public static (T Result, double Micros) Time<T>(Func<T> f, int repeat)
    {
        T result = f();
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < repeat; i++) result = f();
        return (result, sw.Elapsed.TotalMicroseconds / repeat);
    }
}
