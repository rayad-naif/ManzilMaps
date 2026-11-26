using ManzilMaps.Core.DataStructures;

namespace ManzilMaps.Core.Domain;

/// <summary>
/// A built-in road network of Pakistan: major cities, border crossings and mountain towns, connected by the
/// motorways (M-) and national highways (N-) that link them.
/// </summary>
/// <remarks>
/// <para>City coordinates are real (WGS-84, rounded to ~1 km). Road lengths are <b>approximate</b> driving
/// distances. Where a commonly quoted figure exists it is used; otherwise the great-circle distance is
/// multiplied by a terrain factor (1.2 on the plains, up to 1.5 on mountain roads).</para>
/// <para>Every road is forced to be at least as long as the great-circle distance between its ends, so the
/// haversine A* heuristic stays admissible. This is checked by a unit test.</para>
/// <para>Roads are stored city-to-city, so on the map they are drawn as straight segments, not the real
/// road geometry.</para>
/// </remarks>
public static class PakistanMap
{
    private sealed record City(string Name, double Lat, double Lon, string Region, bool Hub = false);
    private sealed record Road(string A, string B, string Highway, double? Km = null, double Terrain = 1.2);

    private static readonly City[] Cities =
    [
        // Sindh
        new("Karachi", 24.8607, 67.0011, "Sindh", Hub: true),
        new("Hyderabad", 25.3960, 68.3578, "Sindh"),
        new("Thatta", 24.7461, 67.9235, "Sindh"),
        new("Mirpur Khas", 25.5276, 69.0111, "Sindh"),
        new("Nawabshah", 26.2442, 68.4100, "Sindh"),
        new("Dadu", 26.7319, 67.7750, "Sindh"),
        new("Larkana", 27.5570, 68.2264, "Sindh"),
        new("Sukkur", 27.7052, 68.8574, "Sindh", Hub: true),
        new("Jacobabad", 28.2769, 68.4514, "Sindh"),
        // Punjab
        new("Rahim Yar Khan", 28.4202, 70.2952, "Punjab"),
        new("Bahawalpur", 29.3956, 71.6836, "Punjab"),
        new("Multan", 30.1575, 71.5249, "Punjab", Hub: true),
        new("Dera Ghazi Khan", 30.0459, 70.6403, "Punjab"),
        new("Sahiwal", 30.6682, 73.1114, "Punjab"),
        new("Okara", 30.8138, 73.4534, "Punjab"),
        new("Lahore", 31.5204, 74.3587, "Punjab", Hub: true),
        new("Wagah Border", 31.6047, 74.5728, "Punjab"),
        new("Kasur", 31.1187, 74.4502, "Punjab"),
        new("Sheikhupura", 31.7167, 73.9850, "Punjab"),
        new("Faisalabad", 31.4504, 73.1350, "Punjab", Hub: true),
        new("Jhang", 31.2681, 72.3181, "Punjab"),
        new("Sargodha", 32.0836, 72.6711, "Punjab"),
        new("Mianwali", 32.5839, 71.5370, "Punjab"),
        new("Gujranwala", 32.1877, 74.1945, "Punjab"),
        new("Sialkot", 32.4945, 74.5229, "Punjab"),
        new("Gujrat", 32.5739, 74.0789, "Punjab"),
        new("Jhelum", 32.9425, 73.7257, "Punjab"),
        new("Rawalpindi", 33.5651, 73.0169, "Punjab"),
        new("Attock", 33.7660, 72.3609, "Punjab"),
        new("Murree", 33.9070, 73.3943, "Punjab"),
        // Islamabad Capital Territory
        new("Islamabad", 33.6844, 73.0479, "Islamabad", Hub: true),
        // Khyber Pakhtunkhwa
        new("Peshawar", 34.0151, 71.5249, "Khyber Pakhtunkhwa", Hub: true),
        new("Torkham Border", 34.1325, 71.0915, "Khyber Pakhtunkhwa"),
        new("Nowshera", 34.0153, 71.9747, "Khyber Pakhtunkhwa"),
        new("Mardan", 34.1986, 72.0404, "Khyber Pakhtunkhwa"),
        new("Mingora (Swat)", 34.7717, 72.3600, "Khyber Pakhtunkhwa"),
        new("Chitral", 35.8518, 71.7864, "Khyber Pakhtunkhwa"),
        new("Kohat", 33.5869, 71.4429, "Khyber Pakhtunkhwa"),
        new("Bannu", 32.9889, 70.6056, "Khyber Pakhtunkhwa"),
        new("Dera Ismail Khan", 31.8626, 70.9019, "Khyber Pakhtunkhwa"),
        new("Abbottabad", 34.1688, 73.2215, "Khyber Pakhtunkhwa"),
        new("Mansehra", 34.3302, 73.1968, "Khyber Pakhtunkhwa"),
        new("Besham", 34.9300, 72.8800, "Khyber Pakhtunkhwa"),
        new("Naran", 34.9087, 73.6508, "Khyber Pakhtunkhwa"),
        // Azad Jammu & Kashmir
        new("Muzaffarabad", 34.3700, 73.4711, "Azad Kashmir"),
        // Gilgit-Baltistan
        new("Chilas", 35.4206, 74.0960, "Gilgit-Baltistan"),
        new("Gilgit", 35.9208, 74.3089, "Gilgit-Baltistan", Hub: true),
        new("Hunza (Karimabad)", 36.3167, 74.6500, "Gilgit-Baltistan"),
        new("Khunjerab Pass", 36.8500, 75.4278, "Gilgit-Baltistan"),
        new("Skardu", 35.2971, 75.6333, "Gilgit-Baltistan"),
        // Balochistan
        new("Quetta", 30.1798, 66.9750, "Balochistan", Hub: true),
        new("Chaman Border", 30.9210, 66.4597, "Balochistan"),
        new("Zhob", 31.3410, 69.4490, "Balochistan"),
        new("Loralai", 30.3705, 68.5980, "Balochistan"),
        new("Sibi", 29.5430, 67.8773, "Balochistan"),
        new("Kalat", 29.0258, 66.5900, "Balochistan"),
        new("Khuzdar", 27.8000, 66.6167, "Balochistan"),
        new("Hub", 25.0500, 66.8800, "Balochistan"),
        new("Ormara", 25.2088, 64.6357, "Balochistan"),
        new("Gwadar", 25.1264, 62.3225, "Balochistan", Hub: true),
        new("Turbat", 26.0023, 63.0440, "Balochistan"),
        new("Panjgur", 26.9644, 64.0903, "Balochistan"),
        new("Dalbandin", 28.8885, 64.4062, "Balochistan"),
        new("Taftan Border", 28.9667, 61.5667, "Balochistan"),
    ];

    private static readonly Road[] Roads =
    [
        // Motorways
        new("Karachi", "Hyderabad", "M-9", 165),
        new("Islamabad", "Peshawar", "M-1", 155),
        new("Lahore", "Islamabad", "M-2", 375),
        new("Lahore", "Faisalabad", "M-3", 185),
        new("Faisalabad", "Multan", "M-4", 241),
        new("Multan", "Sukkur", "M-5", 392),
        new("Lahore", "Sialkot", "M-11", 103),
        new("Sargodha", "Islamabad", "M-2 (Kot Momin link)", 250),
        new("Gwadar", "Turbat", "M-8", 175),
        new("Peshawar", "Mingora (Swat)", "M-16 Swat Expressway", 160),
        // N-5 Grand Trunk corridor: Karachi → Torkham
        new("Karachi", "Thatta", "N-5", 98),
        new("Thatta", "Hyderabad", "N-5", 115),
        new("Hyderabad", "Nawabshah", "N-5", 135),
        new("Nawabshah", "Sukkur", "N-5", 200),
        new("Sukkur", "Rahim Yar Khan", "N-5", 175),
        new("Rahim Yar Khan", "Bahawalpur", "N-5", 190),
        new("Bahawalpur", "Multan", "N-5", 95),
        new("Multan", "Sahiwal", "N-5", 210),
        new("Sahiwal", "Okara", "N-5", 45),
        new("Okara", "Lahore", "N-5", 115),
        new("Lahore", "Gujranwala", "N-5 GT Road", 70),
        new("Gujranwala", "Gujrat", "N-5 GT Road", 50),
        new("Gujrat", "Jhelum", "N-5 GT Road", 55),
        new("Jhelum", "Rawalpindi", "N-5 GT Road", 115),
        new("Rawalpindi", "Attock", "N-5 GT Road", 80),
        new("Attock", "Nowshera", "N-5 GT Road", 60),
        new("Nowshera", "Peshawar", "N-5 GT Road", 45),
        new("Peshawar", "Torkham Border", "N-5 Khyber Pass", 55),
        // Local links
        new("Rawalpindi", "Islamabad", "Murree Road", 15),
        new("Islamabad", "Murree", "N-75", 60),
        new("Lahore", "Wagah Border", "GT Road", 30),
        new("Lahore", "Kasur", "N-5 (Ferozepur Rd)", 55),
        new("Lahore", "Sheikhupura", "N-60", 40),
        new("Gujranwala", "Sialkot", "Sialkot Road", 55),
        new("Hyderabad", "Mirpur Khas", "N-20 area road", 65),
        new("Larkana", "Sukkur", "N-55 link", 80),
        new("Nowshera", "Mardan", "N-45", 30),
        new("Mardan", "Mingora (Swat)", "N-95 Malakand", 100, 1.4),
        new("Faisalabad", "Jhang", "N-70 area road", 80),
        new("Faisalabad", "Sargodha", "Sargodha Road", 95),
        new("Faisalabad", "Sheikhupura", "Sheikhupura Road", 110),
        new("Sargodha", "Mianwali", "Sargodha–Mianwali Road", 140),
        new("Jhang", "Multan", "N-70", null, 1.25),
        // Karakoram Highway (N-35) and the north
        new("Islamabad", "Abbottabad", "N-35 Hazara Motorway", 120),
        new("Abbottabad", "Mansehra", "N-35 KKH", 25),
        new("Mansehra", "Muzaffarabad", "N-15", 75, 1.4),
        new("Mansehra", "Besham", "N-35 KKH", 120, 1.45),
        new("Mansehra", "Naran", "N-15 Kaghan Valley", 120, 1.5),
        new("Naran", "Chilas", "N-15 Babusar Pass (summer)", 115, 1.5),
        new("Besham", "Chilas", "N-35 KKH", 200, 1.5),
        new("Mingora (Swat)", "Besham", "Shangla Pass road", 90, 1.5),
        new("Chilas", "Gilgit", "N-35 KKH", 130, 1.45),
        new("Gilgit", "Hunza (Karimabad)", "N-35 KKH", 100, 1.4),
        new("Hunza (Karimabad)", "Khunjerab Pass", "N-35 KKH", 150, 1.5),
        new("Gilgit", "Skardu", "S-1 Skardu Road", 210, 1.5),
        new("Mingora (Swat)", "Chitral", "N-45 Lowari Tunnel", 230, 1.5),
        // Indus Highway (N-55) and the west
        new("Peshawar", "Kohat", "N-55 Indus Highway", 60),
        new("Kohat", "Bannu", "N-55 Indus Highway", 125),
        new("Bannu", "Dera Ismail Khan", "N-55 Indus Highway", 140),
        new("Dera Ismail Khan", "Dera Ghazi Khan", "N-55 Indus Highway", 230),
        new("Dera Ghazi Khan", "Jacobabad", "N-55 Indus Highway", null, 1.25),
        new("Jacobabad", "Larkana", "N-55 link", 70),
        new("Larkana", "Dadu", "N-55 Indus Highway", 100),
        new("Dadu", "Hyderabad", "N-55 Indus Highway", 215),
        new("Dera Ghazi Khan", "Multan", "N-70", 95),
        new("Mianwali", "Bannu", "Mianwali–Bannu Road", 130),
        new("Dera Ismail Khan", "Zhob", "N-50", 210, 1.45),
        new("Dera Ghazi Khan", "Loralai", "N-70 Fort Munro", null, 1.5),
        // Balochistan
        new("Karachi", "Hub", "N-25", 20),
        new("Hub", "Khuzdar", "N-25 RCD Highway", 360, 1.3),
        new("Khuzdar", "Kalat", "N-25 RCD Highway", 140),
        new("Kalat", "Quetta", "N-25 RCD Highway", 150),
        new("Quetta", "Chaman Border", "N-25", 120, 1.4),
        new("Quetta", "Sibi", "N-65 Bolan Pass", 160, 1.4),
        new("Sibi", "Jacobabad", "N-65", 160),
        new("Quetta", "Loralai", "N-50", null, 1.4),
        new("Loralai", "Zhob", "N-50", null, 1.4),
        new("Quetta", "Dalbandin", "N-40", 340),
        new("Dalbandin", "Taftan Border", "N-40", 300),
        new("Hub", "Ormara", "N-10 Makran Coastal Highway", 310),
        new("Ormara", "Gwadar", "N-10 Makran Coastal Highway", 300),
        new("Turbat", "Panjgur", "N-85", null, 1.35),
        new("Panjgur", "Khuzdar", "N-85 / M-8", null, 1.35),
    ];

    /// <summary>A landmark record as stored in the embedded <c>pakistan-landmarks.json</c>.</summary>
    /// <param name="City">Name of the city it belongs to (must match a city in this map).</param>
    /// <param name="Name">Display name.</param>
    /// <param name="Category">Kind of place.</param>
    /// <param name="Lat">Latitude.</param>
    /// <param name="Lon">Longitude.</param>
    public sealed record LandmarkRecord(string City, string Name, string Category, double Lat, double Lon);

    /// <summary>Name given to the short roads that connect landmarks inside a city.</summary>
    public const string LocalRoad = "City road";

    /// <summary>
    /// Builds the Pakistan road network. Hubs (major logistics cities) are marked as depots.
    /// City ids are always <c>0 .. cityCount-1</c>; landmarks, if included, follow them.
    /// </summary>
    /// <param name="includeLandmarks">Add the embedded landmarks as extra vertices connected by city roads.</param>
    public static CityMap Build(bool includeLandmarks = true) =>
        Build(includeLandmarks ? LoadEmbeddedLandmarks() : []);

    /// <summary>Builds the network with the given landmarks.</summary>
    /// <remarks>
    /// Each landmark is linked to its city centre and to its two nearest landmarks in the same city, so routes
    /// inside a city have real alternatives. City-road length is the great-circle distance × 1.3 (streets aren't
    /// straight), with a 0.3 km minimum, which keeps every edge ≥ the A* heuristic.
    /// </remarks>
    /// <param name="landmarks">Landmarks to add.</param>
    public static CityMap Build(IReadOnlyList<LandmarkRecord> landmarks)
    {
        var locations = new List<Location>(Cities.Length + landmarks.Count);
        for (int i = 0; i < Cities.Length; i++)
        {
            City c = Cities[i];
            var (x, y) = Geo.Project(c.Lat, c.Lon);
            locations.Add(new Location(i, c.Name, x, y, c.Hub ? LocationKind.Depot : LocationKind.Stop, c.Lat, c.Lon, c.Region));
        }
        var cityIndex = locations.ToDictionary(l => l.Name, l => l.Id, StringComparer.OrdinalIgnoreCase);

        var usedNames = new HashSet<string>(cityIndex.Keys, StringComparer.OrdinalIgnoreCase);
        foreach (LandmarkRecord lm in landmarks)
        {
            if (!cityIndex.TryGetValue(lm.City, out int cityId)) throw new ArgumentException($"Landmark '{lm.Name}' refers to unknown city '{lm.City}'.");
            Location city = locations[cityId];
            // Make names unique and self-explanatory: "Railway Station" → "Railway Station, Multan".
            string name = lm.Name.Contains(CityShortName(city.Name), StringComparison.OrdinalIgnoreCase) ? lm.Name : $"{lm.Name}, {CityShortName(city.Name)}";
            if (!usedNames.Add(name)) continue; // duplicate entry — keep the first
            var (x, y) = Geo.Project(lm.Lat, lm.Lon);
            locations.Add(new Location(locations.Count, name, x, y, LocationKind.Landmark, lm.Lat, lm.Lon, city.Region, lm.Category, cityId));
        }

        var graph = new WeightedGraph(locations.Count);
        var names = new Dictionary<(int, int), string>();
        void Connect(int a, int b, double km, string road)
        {
            var key = (Math.Min(a, b), Math.Max(a, b));
            if (a == b || names.ContainsKey(key)) return;
            graph.AddEdge(a, b, km);
            names[key] = road;
        }

        foreach (Road r in Roads)
        {
            int a = cityIndex[r.A], b = cityIndex[r.B];
            double crowFlies = locations[a].DistanceTo(locations[b]);
            // Never shorter than the great-circle distance: keeps the A* heuristic admissible.
            Connect(a, b, Math.Round(Math.Max(r.Km ?? crowFlies * r.Terrain, crowFlies * 1.02), 1), r.Highway);
        }

        double CityRoadKm(Location a, Location b) => Math.Round(Math.Max(a.DistanceTo(b) * 1.3, 0.3), 2);
        foreach (var group in locations.Where(l => l.Kind == LocationKind.Landmark).GroupBy(l => l.CityId!.Value))
        {
            var members = group.ToList();
            Location centre = locations[group.Key];
            foreach (Location lm in members)
            {
                Connect(lm.Id, centre.Id, CityRoadKm(lm, centre), LocalRoad);
                foreach (Location near in members.Where(o => o.Id != lm.Id).OrderBy(o => o.DistanceTo(lm)).Take(2))
                    Connect(lm.Id, near.Id, CityRoadKm(lm, near), LocalRoad);
            }
        }
        return new CityMap(locations, graph, names, "Pakistan");
    }

    /// <summary>Reads the landmark list compiled into this assembly (empty if none is embedded).</summary>
    public static IReadOnlyList<LandmarkRecord> LoadEmbeddedLandmarks()
    {
        using Stream? stream = typeof(PakistanMap).Assembly.GetManifestResourceStream("ManzilMaps.Core.Data.pakistan-landmarks.json");
        if (stream is null) return [];
        return System.Text.Json.JsonSerializer.Deserialize<List<LandmarkRecord>>(stream,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
    }

    /// <summary>"Mingora (Swat)" → "Mingora", "Hunza (Karimabad)" → "Hunza".</summary>
    private static string CityShortName(string name) => name.Split(" (")[0].Replace(" Border", "");
}
