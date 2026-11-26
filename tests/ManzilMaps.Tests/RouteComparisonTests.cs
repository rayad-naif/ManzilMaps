using ManzilMaps.Core.Algorithms.Graphs;
using ManzilMaps.Core.Domain;

namespace ManzilMaps.Tests;

public class RouteComparisonTests
{
    private static readonly PakistanMap.LandmarkRecord[] TestLandmarks =
    [
        new("Lahore", "Badshahi Mosque", "Mosque", 31.5880, 74.3100),
        new("Lahore", "Lahore Fort", "Fort", 31.5883, 74.3154),
        new("Lahore", "Minar-e-Pakistan", "Monument", 31.5925, 74.3095),
        new("Lahore", "Railway Station", "Railway station", 31.5772, 74.3376),
        new("Karachi", "Mazar-e-Quaid", "Shrine", 24.8753, 67.0400),
        new("Karachi", "Railway Station", "Railway station", 24.8460, 67.0050),
    ];
    private readonly CityMap _map = PakistanMap.Build(TestLandmarks);
    private readonly CityMap _highways = PakistanMap.Build(includeLandmarks: false);

    [Fact]
    public void Landmarks_AreAddedAfterCitiesWithUniqueNames()
    {
        int cities = _highways.Locations.Count;
        Assert.Equal(cities + TestLandmarks.Length, _map.Locations.Count);
        Assert.All(_map.Locations.Take(cities), l => Assert.NotEqual(LocationKind.Landmark, l.Kind));
        Assert.True(_map.TryFind("Railway Station, Lahore", out var lhr));
        Assert.True(_map.TryFind("Railway Station, Karachi", out _));
        Assert.True(_map.TryFind("Lahore Fort", out _)); // already contains the city name: not renamed
        Assert.Equal(_map["Lahore"].Id, lhr.CityId);
        Assert.Equal(1, Traversal.ConnectedComponents(_map.Roads).Count);
    }

    [Fact]
    public void CityRoads_KeepAStarAdmissible()
    {
        foreach (var e in _map.Roads.Edges())
            Assert.True(e.Weight >= _map.Locations[e.From].DistanceTo(_map.Locations[e.To]));
    }

    [Fact]
    public void Comparison_IsSortedAndFirstIsDijkstraOptimum()
    {
        var from = _map["Badshahi Mosque, Lahore"];
        var to = _map["Mazar-e-Quaid, Karachi"];
        var cmp = RouteComparer.Compare(_map, from, to, 5, l => l.Kind != LocationKind.Landmark);

        Assert.True(cmp.Options.Count >= 3);
        Assert.Equal(ShortestPath.Dijkstra(_map.Roads, from.Id, to.Id).Cost, cmp.Options[0].Km, 6);
        for (int i = 1; i < cmp.Options.Count; i++)
        {
            Assert.True(cmp.Options[i].Km >= cmp.Options[i - 1].Km - 1e-9);
            Assert.Equal(cmp.Options[i].Km - cmp.Options[0].Km, cmp.Options[i].ExtraKm, 6);
            Assert.NotNull(cmp.Options[i].Divergence);
            Assert.Contains("longer", cmp.Options[i].Explanation);
        }
        foreach (var o in cmp.Options)
        {
            Assert.Equal(from, o.Path[0]);
            Assert.Equal(to, o.Path[^1]);
            Assert.Equal(o.Path.Count, o.Path.Distinct().Count());               // loop-free
            for (int i = 0; i + 1 < o.Path.Count; i++) Assert.True(_map.Roads.HasEdge(o.Path[i].Id, o.Path[i + 1].Id));
        }
        // Alternatives must differ in their city-level route, not just in landmarks passed.
        var cityRoutes = cmp.Options.Select(o => string.Join(">", o.Path.Where(l => l.Kind != LocationKind.Landmark).Select(l => l.Id))).ToList();
        Assert.Equal(cityRoutes.Count, cityRoutes.Distinct().Count());
    }

    [Fact]
    public void Divergence_DescribesTheDetourCorrectly()
    {
        var cmp = RouteComparer.Compare(_highways, _highways["Islamabad"], _highways["Gilgit"], 3);
        var second = cmp.Options[1];
        var d = second.Divergence!;
        Assert.Equal(second.Km - cmp.Options[0].Km, d.ThisKm - d.ShortestKm, 6); // the detour accounts for all the extra distance
        Assert.Contains(d.SplitAt, second.Path);
        Assert.Contains(d.RejoinAt, second.Path);
        Assert.Contains(d.SplitAt, cmp.Options[0].Path);
        Assert.Contains(d.RejoinAt, cmp.Options[0].Path);
    }

    [Fact]
    public void SameCityRoute_StaysInsideTheCity()
    {
        var from = _map["Badshahi Mosque, Lahore"];
        var to = _map["Railway Station, Lahore"];
        var cmp = RouteComparer.Compare(_map, from, to, 4, l => l.Kind != LocationKind.Landmark);
        Assert.True(cmp.Options.Count >= 3, "landmarks link to each other, so there are in-city alternatives");
        Assert.All(cmp.Options, o => { Assert.Equal(from, o.Path[0]); Assert.Equal(to, o.Path[^1]); });
        Assert.Equal(ShortestPath.Dijkstra(_map.Roads, from.Id, to.Id).Cost, cmp.Options[0].Km, 6);
        Assert.True(cmp.Options[0].Km > from.DistanceTo(to));
        Assert.All(cmp.Options, o => Assert.All(o.Path, l => Assert.True(l.Id == _map["Lahore"].Id || l.CityId == _map["Lahore"].Id)));
        Assert.True(cmp.Options[0].Km < 10);
    }
}
