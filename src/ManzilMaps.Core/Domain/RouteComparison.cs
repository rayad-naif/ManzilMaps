using ManzilMaps.Core.Algorithms.Graphs;

namespace ManzilMaps.Core.Domain;

/// <summary>The part of an alternative route that differs from the shortest one.</summary>
/// <param name="SplitAt">Last location both routes share before they separate.</param>
/// <param name="RejoinAt">First location where they meet again.</param>
/// <param name="ThisKm">Length of this route's detour between those two points.</param>
/// <param name="ShortestKm">Length of the shortest route between the same two points.</param>
/// <param name="ThisVia">Main places this route passes through on the detour.</param>
/// <param name="ShortestVia">Main places the shortest route passes through instead.</param>
/// <param name="ThisRoads">Named roads on this route's detour.</param>
/// <param name="ShortestRoads">Named roads the shortest route uses instead.</param>
public sealed record Divergence(Location SplitAt, Location RejoinAt, double ThisKm, double ShortestKm,
    IReadOnlyList<Location> ThisVia, IReadOnlyList<Location> ShortestVia,
    IReadOnlyList<string> ThisRoads, IReadOnlyList<string> ShortestRoads);

/// <summary>One candidate route, ranked against the others.</summary>
/// <param name="Rank">1 = shortest.</param>
/// <param name="Path">Locations in order.</param>
/// <param name="Km">Total length.</param>
/// <param name="ExtraKm">How much longer than the shortest route (0 for the shortest).</param>
/// <param name="Roads">Named roads used, in order, without repeats.</param>
/// <param name="Divergence">Where and how it differs from the shortest route (null for the shortest).</param>
/// <param name="Explanation">Plain-language reason for its rank.</param>
public sealed record RouteOption(int Rank, IReadOnlyList<Location> Path, double Km, double ExtraKm,
    IReadOnlyList<string> Roads, Divergence? Divergence, string Explanation);

/// <summary>All the alternatives found between two places, shortest first.</summary>
/// <param name="Options">Ranked routes; <c>Options[0]</c> is the shortest.</param>
/// <param name="CandidatesExamined">Raw paths Yen's algorithm produced (including near-duplicates that were merged).</param>
/// <param name="DijkstraRuns">Dijkstra searches Yen's algorithm needed.</param>
public sealed record RouteComparison(IReadOnlyList<RouteOption> Options, int CandidatesExamined, int DijkstraRuns);

/// <summary>Builds <see cref="RouteComparison"/>s from Yen's k-shortest-paths.</summary>
public static class RouteComparer
{
    /// <summary>
    /// Finds up to <paramref name="alternatives"/> genuinely different routes and explains their ranking.
    /// </summary>
    /// <remarks>
    /// Yen's algorithm yields paths in order of length. Paths that only differ in which small local stops they
    /// pass (e.g. two landmarks inside the same city) are treated as the same route: two paths are "different"
    /// only if their sequence of <i>major</i> places differs. At most <paramref name="maxCandidates"/> raw paths are examined.
    /// </remarks>
    /// <param name="map">The map.</param>
    /// <param name="from">Start.</param>
    /// <param name="to">Destination.</param>
    /// <param name="alternatives">Maximum number of distinct routes to return.</param>
    /// <param name="isMajor">Which locations define a route's identity (default: all).</param>
    /// <param name="maxCandidates">Cap on raw Yen paths to examine.</param>
    public static RouteComparison Compare(CityMap map, Location from, Location to, int alternatives = 5,
        Func<Location, bool>? isMajor = null, int maxCandidates = 60)
    {
        isMajor ??= _ => true;
        var stats = new YenStats();
        var distinct = new List<PathResult>();
        var signatures = new HashSet<string>();
        int examined = 0;

        // A landmark can only leave its city through the city centre. So for trips between two different cities
        // the problem splits exactly into: local leg + highway route between the two centres + local leg.
        // Running Yen on the centres yields genuinely different highway choices instead of hundreds of trivial
        // "pass a different landmark first" variations.
        int fromHub = from.CityId ?? from.Id, toHub = to.CityId ?? to.Id;
        if (fromHub == toHub) isMajor = _ => true; // inside one city every landmark-level variation is a real alternative
        bool split = fromHub != toHub && (fromHub != from.Id || toHub != to.Id);
        PathResult? head = null, tail = null;
        if (split)
        {
            head = ShortestPath.Dijkstra(map.Roads, from.Id, fromHub);
            tail = ShortestPath.Dijkstra(map.Roads, toHub, to.Id);
            stats.DijkstraRuns += 2;
            if (!head.Found || !tail.Found) return new RouteComparison([], 0, stats.DijkstraRuns);
        }

        // Same city (or plain city-to-city): search between the actual endpoints.
        int yenFrom = split ? fromHub : from.Id, yenTo = split ? toHub : to.Id;
        foreach (PathResult raw in KShortestPaths.Yen(map.Roads, yenFrom, yenTo, stats))
        {
            examined++;
            PathResult p = split
                ? new PathResult(raw.Algorithm,
                    head!.Path.Concat(raw.Path.Skip(1)).Concat(tail!.Path.Skip(1)).ToList(),
                    head.Cost + raw.Cost + tail.Cost, raw.VerticesExplored)
                : raw;
            string sig = string.Join(',', p.Path.Where(v => v == from.Id || v == to.Id || isMajor(map.Locations[v])));
            if (signatures.Add(sig)) distinct.Add(p);
            if (distinct.Count == alternatives || examined >= maxCandidates) break;
        }
        if (distinct.Count == 0) return new RouteComparison([], examined, stats.DijkstraRuns);

        PathResult best = distinct[0];
        var options = new List<RouteOption>(distinct.Count);
        for (int r = 0; r < distinct.Count; r++)
        {
            PathResult p = distinct[r];
            var locs = p.Path.Select(v => map.Locations[v]).ToList();
            var roads = RoadsAlong(map, p.Path, 0, p.Path.Count - 1);
            if (r == 0)
            {
                string why = distinct.Count > 1
                    ? $"Shortest at {FormatKm(p.Cost)}. Dijkstra proves no road sequence is shorter, and every alternative below " +
                      $"was found by forcing a detour off this route and came out longer (next best: +{FormatKm(distinct[1].Cost - p.Cost)})."
                    : $"Shortest at {FormatKm(p.Cost)}, and the only sensible way: no other route exists that isn't just a variation of it.";
                options.Add(new RouteOption(1, locs, p.Cost, 0, roads, null, why));
                continue;
            }

            Divergence d = Diverge(map, best.Path, p.Path, isMajor);
            double extra = p.Cost - best.Cost;
            options.Add(new RouteOption(r + 1, locs, p.Cost, extra, roads, d, Explain(d, extra, best.Cost, from, to)));
        }
        return new RouteComparison(options, examined, stats.DijkstraRuns);
    }

    private static Divergence Diverge(CityMap map, IReadOnlyList<int> best, IReadOnlyList<int> alt, Func<Location, bool> isMajor)
    {
        int prefix = 0;
        while (prefix < best.Count && prefix < alt.Count && best[prefix] == alt[prefix]) prefix++;
        int suffix = 0;
        while (suffix < best.Count - prefix && suffix < alt.Count - prefix && best[^(suffix + 1)] == alt[^(suffix + 1)]) suffix++;

        int split = prefix - 1;                      // last shared vertex index (same in both)
        int altRejoin = alt.Count - suffix, bestRejoin = best.Count - suffix;

        IReadOnlyList<Location> Via(IReadOnlyList<int> path, int a, int b) =>
            path.Skip(a + 1).Take(b - a - 1).Select(v => map.Locations[v]).Where(isMajor).ToList();

        return new Divergence(
            map.Locations[alt[split]], map.Locations[alt[altRejoin]],
            PathKm(map, alt, split, altRejoin), PathKm(map, best, split, bestRejoin),
            Via(alt, split, altRejoin), Via(best, split, bestRejoin),
            RoadsAlong(map, alt, split, altRejoin), RoadsAlong(map, best, split, bestRejoin));
    }

    private static string Explain(Divergence d, double extra, double bestKm, Location from, Location to)
    {
        string where = d.SplitAt.Id == from.Id && d.RejoinAt.Id == to.Id
            ? "It takes a completely different way"
            : d.SplitAt.Id == from.Id ? $"It leaves {from.Name} a different way and joins the shortest route at {d.RejoinAt.Name}"
            : d.RejoinAt.Id == to.Id ? $"It follows the shortest route to {d.SplitAt.Name}, then takes a different way to {to.Name}"
            : $"It follows the shortest route to {d.SplitAt.Name}, detours, and rejoins at {d.RejoinAt.Name}";

        string Describe(IReadOnlyList<Location> via, IReadOnlyList<string> roads)
        {
            var parts = new List<string>();
            if (via.Count > 0) parts.Add("via " + string.Join(", ", via.Take(4).Select(v => v.Name)) + (via.Count > 4 ? "…" : ""));
            if (roads.Count > 0) parts.Add("on " + string.Join(" / ", roads.Take(3)));
            return parts.Count > 0 ? " (" + string.Join(", ", parts) + ")" : "";
        }

        return $"+{FormatKm(extra)} ({extra / bestKm * 100:F1}%) longer. {where}. That section is {FormatKm(d.ThisKm)}{Describe(d.ThisVia, d.ThisRoads)}, " +
               $"while the shortest route covers the same stretch in {FormatKm(d.ShortestKm)}{Describe(d.ShortestVia, d.ShortestRoads)}.";
    }

    /// <summary>"60 m", "9.6 km", "1,266 km": precision that matches the size of the number.</summary>
    /// <param name="km">Distance in kilometres.</param>
    public static string FormatKm(double km) =>
        km < 1 ? $"{Math.Round(km * 1000):N0} m" : km < 20 ? $"{km:N1} km" : $"{km:N0} km";

    private static double PathKm(CityMap map, IReadOnlyList<int> path, int a, int b)
    {
        double km = 0;
        for (int i = a; i < b; i++) km += KShortestPaths.EdgeWeight(map.Roads, path[i], path[i + 1]);
        return km;
    }

    private static List<string> RoadsAlong(CityMap map, IReadOnlyList<int> path, int a, int b)
    {
        var roads = new List<string>();
        for (int i = a; i < b; i++)
        {
            string? name = map.RoadName(path[i], path[i + 1]);
            if (name is not null && (roads.Count == 0 || roads[^1] != name)) roads.Add(name);
        }
        return roads.Distinct().ToList();
    }
}
