using ManzilMaps.Cli;
using ManzilMaps.Core.Domain;
using Spectre.Console;

// Manzil Maps — interactive console front-end.
//   dotnet run --project src/ManzilMaps.Cli            interactive menu
//   dotnet run --project src/ManzilMaps.Cli -- --demo  run every feature once with sample inputs (no prompts)

bool demo = args.Contains("--demo") || Console.IsInputRedirected;
int seed = args.SkipWhile(a => a != "--seed").Skip(1).Select(s => int.TryParse(s, out int v) ? v : 42).FirstOrDefault(42);

// When output is piped to a file there is no real terminal width; use a readable default.
if (Console.IsOutputRedirected || AnsiConsole.Profile.Width < 60) AnsiConsole.Profile.Width = 120;
Console.OutputEncoding = System.Text.Encoding.UTF8;

var map = CityMap.Generate(seed);
var planner = new RoutePlanner(map);
var screens = new Screens(planner, interactive: !demo);

AnsiConsole.Write(new FigletText("Manzil Maps").Color(Color.DeepSkyBlue1));
AnsiConsole.MarkupLine($"[grey]City logistics engine · {map.Locations.Count} locations · {map.Roads.EdgeCount} roads · {map.Depots.Count()} depots · seed {seed}[/]");
AnsiConsole.WriteLine();

var menu = new (string Title, Action Run)[]
{
    ("🗺   City map", screens.ShowMap),
    ("🧭  Shortest route        (Dijkstra · A* · Bellman–Ford)", screens.ShortestRoute),
    ("🚚  Plan a delivery tour  (Held–Karp DP · 2-opt)", screens.DeliveryTour),
    ("📦  Load the truck        (0/1 knapsack DP)", screens.LoadTruck),
    ("🔌  Cheapest network      (Kruskal · Prim)", screens.CheapestNetwork),
    ("🔎  Search locations      (Trie · Levenshtein · KMP)", screens.SearchLocations),
    ("📍  Nearest depot         (k-d tree)", screens.NearestDepot),
    ("🗓   Schedule tasks        (Topological sort)", screens.ScheduleTasks),
    ("↪   One-way street audit  (Tarjan SCC)", screens.OneWayAudit),
    ("📊  Distance matrix       (Floyd–Warshall)", screens.DistanceMatrix),
    ("⏱   Sorting benchmark     (Merge · Quick · Heap)", screens.SortingBenchmark),
};

if (demo)
{
    foreach (var (title, run) in menu)
    {
        AnsiConsole.Write(new Rule($"[bold deepskyblue1]{Markup.Escape(title)}[/]").LeftJustified());
        run();
        AnsiConsole.WriteLine();
    }
    return;
}

const string Exit = "🚪  Exit";
while (true)
{
    string choice = AnsiConsole.Prompt(new SelectionPrompt<string>()
        .Title("[bold]What would you like to do?[/]")
        .PageSize(15)
        .HighlightStyle(new Style(Color.DeepSkyBlue1))
        .AddChoices(menu.Select(m => m.Title).Append(Exit)));
    if (choice == Exit) break;

    AnsiConsole.Clear();
    AnsiConsole.Write(new Rule($"[bold deepskyblue1]{Markup.Escape(choice)}[/]").LeftJustified());
    try
    {
        menu.First(m => m.Title == choice).Run();
    }
    catch (Exception ex)
    {
        AnsiConsole.MarkupLine($"[red]Error:[/] {Markup.Escape(ex.Message)}");
    }
    AnsiConsole.WriteLine();
}
