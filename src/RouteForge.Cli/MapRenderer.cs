using RouteForge.Core.Domain;
using Spectre.Console;

namespace RouteForge.Cli;

/// <summary>Draws the city on a Spectre.Console pixel canvas.</summary>
internal static class MapRenderer
{
    private const int Width = 90, Height = 40;   // canvas pixels
    private const double WorldW = 30, WorldH = 20; // km

    /// <summary>Renders roads (grey), an optional highlighted route (yellow), stops and depots.</summary>
    public static Canvas Render(CityMap map, IReadOnlyList<Location>? route = null)
    {
        var canvas = new Canvas(Width, Height) { Scale = false };

        foreach (var e in map.Roads.Edges())
            Line(canvas, map.Locations[e.From], map.Locations[e.To], Color.Grey23);

        if (route is not null)
            for (int i = 0; i + 1 < route.Count; i++)
                Line(canvas, route[i], route[i + 1], Color.Yellow);

        foreach (Location l in map.Locations)
        {
            var (x, y) = ToPixel(l);
            canvas.SetPixel(x, y, l.Kind == LocationKind.Depot ? Color.Red : Color.DeepSkyBlue1);
        }
        if (route is { Count: > 0 })
        {
            var (sx, sy) = ToPixel(route[0]);
            var (tx, ty) = ToPixel(route[^1]);
            canvas.SetPixel(sx, sy, Color.Lime);
            canvas.SetPixel(tx, ty, Color.Fuchsia);
        }
        return canvas;
    }

    private static (int X, int Y) ToPixel(Location l) =>
        ((int)Math.Round(l.X / WorldW * (Width - 1)), (int)Math.Round((1 - l.Y / WorldH) * (Height - 1)));

    /// <summary>Bresenham's line algorithm: integer-only rasterisation, one pixel per step on the major axis.</summary>
    private static void Line(Canvas canvas, Location a, Location b, Color color)
    {
        var (x0, y0) = ToPixel(a);
        var (x1, y1) = ToPixel(b);
        int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
        int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;
        while (true)
        {
            canvas.SetPixel(x0, y0, color);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }
}
