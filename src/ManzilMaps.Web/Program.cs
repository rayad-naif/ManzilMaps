using ManzilMaps.Web;

// Manzil Maps Web — an ASP.NET Core host for the Pakistan route planner.
//   dotnet run --project src/ManzilMaps.Web      → http://localhost:5000
//
// The server is a thin JSON API over ManzilMaps.Core; the UI is a static single page (wwwroot) built on
// Leaflet. Map tiles are fetched by the browser from the chosen provider; everything else runs locally.

var builder = WebApplication.CreateBuilder(args);
// Cloud hosts (Render, Railway, …) tell the app which port to bind via $PORT; locally this is unset
// and the app keeps its default http://localhost:5000.
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
builder.Services.AddSingleton<PlannerService>();
builder.Services.Configure<MapsOptions>(builder.Configuration.GetSection("Maps"));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.NumberHandling =
    System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals);

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapManzilMapsApi();
app.Run();

/// <summary>Exposed so integration tests can host the app with WebApplicationFactory.</summary>
public partial class Program;
