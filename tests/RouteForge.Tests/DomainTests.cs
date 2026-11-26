using RouteForge.Core.Algorithms.Graphs;
using RouteForge.Core.Domain;

namespace RouteForge.Tests;

public class DomainTests
{
    private readonly CityMap _map = CityMap.Generate();
    private RoutePlanner Planner => new(_map);

    [Fact]
    public void GeneratedCity_IsDeterministicAndConnected()
    {
        var again = CityMap.Generate();
        Assert.Equal(_map.Locations, again.Locations);
        Assert.Equal(_map.Roads.EdgeCount, again.Roads.EdgeCount);
        Assert.Equal(1, Traversal.ConnectedComponents(_map.Roads).Count);
        Assert.Equal(4, _map.Depots.Count());
    }

    [Fact]
    public void RoadsAreNeverShorterThanStraightLine()
    {
        foreach (var e in _map.Roads.Edges())
            Assert.True(e.Weight + 0.01 >= _map.Locations[e.From].DistanceTo(_map.Locations[e.To]));
    }

    [Fact]
    public void Planner_AllAlgorithmsAgreeAndCacheHits()
    {
        var p = Planner;
        Location a = _map["Harbor Point"], b = _map["Clocktower"];
        var results = Enum.GetValues<RouteAlgorithm>().Select(alg => p.FindRoute(a, b, alg)).ToList();
        Assert.All(results, r => Assert.Equal(results[0].Cost, r.Cost, 9));

        p.FindRoute(a, b, RouteAlgorithm.AStar);
        Assert.Equal(1, p.RouteCache.Hits);
    }

    [Fact]
    public void Planner_DeliveryPlanVisitsEveryStop()
    {
        var p = Planner;
        Location depot = _map["Central Depot"];
        var stops = new[] { "Old Town", "Bayview", "Kingsway", "Waterfront", "Pinecrest", "Glass Works" }.Select(n => _map[n]).ToList();

        DeliveryPlan exact = p.PlanDelivery(depot, stops, exact: true);
        DeliveryPlan heuristic = p.PlanDelivery(depot, stops, exact: false);

        Assert.True(exact.Tour.IsOptimal);
        Assert.True(heuristic.Tour.Length >= exact.Tour.Length - 1e-9);
        Assert.Equal(depot, exact.StreetPath[0]);
        Assert.Equal(depot, exact.StreetPath[^1]);
        foreach (Location s in stops) Assert.Contains(s, exact.StreetPath);

        // Consecutive street locations must be joined by a road.
        for (int i = 0; i + 1 < exact.StreetPath.Count; i++)
            Assert.True(_map.Roads.HasEdge(exact.StreetPath[i].Id, exact.StreetPath[i + 1].Id));
    }

    [Fact]
    public void Planner_SearchFeatures()
    {
        var p = Planner;
        Assert.Equal(new[] { "Maple Square", "Market Street", "Meadowlands" }, p.Autocomplete("m").Select(l => l.Name));
        Assert.Equal(new[] { "Market Street" }, p.Autocomplete("MARK").Select(l => l.Name));
        Assert.Equal("Riverside", p.FuzzySearch("rivresid")[0].Location.Name);
        Assert.Equal("Kingsway", p.FuzzySearch("kingswya")[0].Location.Name);
    }

    [Fact]
    public void Planner_NearestDepotMatchesLinearScan()
    {
        var p = Planner;
        var expected = _map.Depots.MinBy(d => Math.Sqrt((d.X - 12) * (d.X - 12) + (d.Y - 4) * (d.Y - 4)));
        Assert.Equal(expected, p.NearestDepots(12, 4, 1, out _)[0].Depot);
    }

    [Fact]
    public void ScheduleTasks_RespectsDependencies()
    {
        WorkTask[] tasks =
        [
            new("Deliver", ["Load truck", "Plan route"]),
            new("Load truck", ["Pick items"]),
            new("Pick items", []),
            new("Plan route", []),
        ];
        Assert.True(RoutePlanner.ScheduleTasks(tasks, out var order, out var cyclic));
        Assert.Empty(cyclic);
        Assert.True(order.ToList().IndexOf("Pick items") < order.ToList().IndexOf("Load truck"));
        Assert.Equal("Deliver", order[^1]);
    }

    [Fact]
    public void OneWayNetwork_HasSeveralStronglyConnectedComponents()
    {
        var sccs = DirectedGraphAnalysis.StronglyConnectedComponents(_map.BuildOneWayNetwork());
        Assert.Equal(_map.Locations.Count, sccs.Sum(c => c.Count));
        Assert.True(sccs.Count > 1);
    }
}
