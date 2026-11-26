using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using ManzilMaps.Core.Algorithms.Graphs;
using ManzilMaps.Core.Domain;

namespace ManzilMaps.Tests;

public class PakistanMapTests
{
    private readonly CityMap _map = PakistanMap.Build();

    [Fact]
    public void Network_IsConnectedWithRealCoordinates()
    {
        Assert.Equal(1, Traversal.ConnectedComponents(_map.Roads).Count);
        Assert.All(_map.Locations, l =>
        {
            Assert.True(l.IsGeographic);
            Assert.InRange(l.Latitude!.Value, 23.5, 37.1);   // Pakistan's latitude span
            Assert.InRange(l.Longitude!.Value, 60.8, 77.9);
        });
        Assert.Contains(_map.Depots, d => d.Name == "Karachi");
    }

    [Fact]
    public void Haversine_MatchesKnownDistance()
    {
        // Great-circle Karachi ↔ Lahore is ≈ 1,030 km.
        Assert.InRange(_map["Karachi"].DistanceTo(_map["Lahore"]), 1010, 1050);
        Assert.Equal(0, Geo.HaversineKm(30, 70, 30, 70), 9);
    }

    [Fact]
    public void EveryRoad_IsAtLeastTheGreatCircleDistance()
    {
        foreach (var e in _map.Roads.Edges())
            Assert.True(e.Weight >= _map.Locations[e.From].DistanceTo(_map.Locations[e.To]),
                $"{_map.Locations[e.From].Name}–{_map.Locations[e.To].Name} is shorter than the straight line");
    }

    [Fact]
    public void AStar_MatchesDijkstraBetweenAllHubs()
    {
        var hubs = _map.Depots.ToList();
        foreach (var a in hubs)
            foreach (var b in hubs)
            {
                var d = ShortestPath.Dijkstra(_map.Roads, a.Id, b.Id);
                var s = ShortestPath.AStar(_map.Roads, a.Id, b.Id, v => _map.Locations[v].DistanceTo(b));
                Assert.Equal(d.Cost, s.Cost, 6);
                Assert.True(s.VerticesExplored <= d.VerticesExplored);
            }
    }

    [Theory]
    [InlineData("Karachi", "Lahore", 1150, 1350)]
    [InlineData("Lahore", "Islamabad", 300, 400)]
    [InlineData("Karachi", "Quetta", 620, 760)]
    [InlineData("Islamabad", "Peshawar", 140, 200)]
    public void RouteLengths_AreRealistic(string from, string to, double min, double max)
    {
        var r = new RoutePlanner(_map).FindRoute(_map[from], _map[to]);
        Assert.InRange(r.Cost, min, max);
    }

    [Fact]
    public void Highways_AreNamed()
    {
        Assert.Equal("M-2", _map.RoadName(_map["Islamabad"].Id, _map["Lahore"].Id));
        Assert.Equal("M-2", _map.RoadName(_map["Lahore"].Id, _map["Islamabad"].Id));
        Assert.Null(_map.RoadName(_map["Karachi"].Id, _map["Gilgit"].Id));
    }

    [Fact]
    public void NearestDepotGeo_MatchesLinearHaversineScan()
    {
        var planner = new RoutePlanner(_map);
        var rng = new Random(4);
        for (int i = 0; i < 200; i++)
        {
            double lat = 24 + rng.NextDouble() * 12, lon = 61 + rng.NextDouble() * 15;
            var expected = _map.Depots.MinBy(d => Geo.HaversineKm(lat, lon, d.Latitude!.Value, d.Longitude!.Value))!;
            Assert.Equal(expected, planner.NearestDepotsGeo(lat, lon, 1, out _)[0].Depot);
        }
    }
}

public class WebApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _http = factory.CreateClient();

    [Fact]
    public async Task HomePage_IsServed()
    {
        string html = await _http.GetStringAsync("/");
        Assert.Contains("Manzil Maps", html);
        Assert.Contains("lib/leaflet/leaflet.js", html);
    }

    [Fact]
    public async Task Map_ReturnsCitiesAndRoads()
    {
        var doc = await _http.GetFromJsonAsync<JsonElement>("/api/map");
        Assert.Equal(PakistanMap.Build().Locations.Count, doc.GetProperty("cities").GetArrayLength());
        Assert.True(doc.GetProperty("roads").GetArrayLength() > 60);
    }

    [Fact]
    public async Task Route_AllAlgorithmsAgree()
    {
        var doc = await _http.GetFromJsonAsync<JsonElement>("/api/route?from=Karachi&to=Peshawar");
        var costs = doc.GetProperty("results").EnumerateArray().Select(r => r.GetProperty("costKm").GetDouble()).ToList();
        Assert.Equal(3, costs.Count);
        Assert.All(costs, c => Assert.Equal(costs[0], c, 6));
        double legSum = doc.GetProperty("legs").EnumerateArray().Sum(l => l.GetProperty("km").GetDouble());
        Assert.Equal(costs[0], legSum, 6);
    }

    [Fact]
    public async Task Route_UnknownCity_Returns400WithSuggestion()
    {
        var res = await _http.GetAsync("/api/route?from=Karachy&to=Lahore");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("Karachi", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Tour_ReturnsOptimalClosedTour()
    {
        var res = await _http.PostAsJsonAsync("/api/tour", new { depot = "Lahore", stops = new[] { "Multan", "Sialkot", "Faisalabad", "Islamabad" } });
        res.EnsureSuccessStatusCode();
        var doc = await res.Content.ReadFromJsonAsync<JsonElement>();
        var order = doc.GetProperty("exact").GetProperty("order").EnumerateArray().Select(e => e.GetInt32()).ToList();
        Assert.Equal(order[0], order[^1]);
        Assert.Equal(6, order.Count);
        Assert.True(doc.GetProperty("heuristic").GetProperty("lengthKm").GetDouble() >= doc.GetProperty("exact").GetProperty("lengthKm").GetDouble() - 1e-6);
    }

    [Fact]
    public async Task Knapsack_DpBeatsOrTiesGreedy()
    {
        var res = await _http.PostAsJsonAsync("/api/knapsack", new { capacity = 100 });
        var doc = await res.Content.ReadFromJsonAsync<JsonElement>();
        int dp = doc.GetProperty("dp").GetProperty("totalValue").GetInt32();
        int greedy = doc.GetProperty("greedy").GetProperty("totalValue").GetInt32();
        Assert.True(dp > greedy);
        Assert.True(doc.GetProperty("dp").GetProperty("totalWeight").GetInt32() <= 100);
    }

    [Theory]
    [InlineData("/api/mst")]
    [InlineData("/api/search?q=abad")]
    [InlineData("/api/scc")]
    [InlineData("/api/schedule")]
    [InlineData("/api/matrix")]
    [InlineData("/api/sort?n=1000")]
    [InlineData("/api/nearest?lat=33.9&lon=73.4")]
    [InlineData("/api/config")]
    public async Task Endpoints_Respond(string url) => (await _http.GetAsync(url)).EnsureSuccessStatusCode();

    [Fact]
    public async Task Nearest_RejectsBadCoordinates() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.GetAsync("/api/nearest?lat=200&lon=0")).StatusCode);
}
