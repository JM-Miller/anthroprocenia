using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private Texture2D? titleEarth, titleGradient;
    private int titleEarthBuilds, titleSubregionEdges, titleBorderPixels, titleIsolatedBorderPixels;

    private void DrawTitleEarth()
    {
        if (titleEarth is null) BuildTitleEarth();
        batch.Draw(titleEarth!, new Rectangle(0, 0, 1280, 900), Color.White);
        DrawTitleMapLabels();
        batch.Draw(titleGradient!, new Rectangle(0, 0, 1280, 900), Color.White);
    }

    private void BuildTitleEarth()
    {
        const int width = 1280, height = 900;
        var map = new Rectangle(0, (height - (int)(width / EarthProjection.AspectRatio)) / 2,
            width, (int)(width / EarthProjection.AspectRatio));
        var coverage = new Color[earthCoverage!.Width * earthCoverage.Height];
        earthCoverage.GetData(coverage);
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                bool land = Land(x, y);
                uint grain = unchecked((uint)(x * 374761393 + y * 668265263));
                grain = unchecked((grain ^ (grain >> 13)) * 1274126177);
                float noise = (grain % 19 - 9f) / 255;
                float fibers = MathF.Sin(y * 1.7f) * .012f + MathF.Sin(x * .39f) * .007f;
                var paper = new Vector3(.76f, .64f, .44f) + new Vector3(noise + fibers);
                Color color = new(paper);
                if (land)
                {
                    bool coast = !Land(x - 1, y) || !Land(x + 1, y) || !Land(x, y - 1) || !Land(x, y + 1);
                    color = Color.Lerp(color, new Color(78, 60, 34), coast ? .82f : .44f);
                }
                pixels[y * width + x] = color;
            }

        // Use the atlas's own divisions and trace a sparse one-mile band around their shared edges.
        var world = Campaign.Create(7241, MapKind.FullScaleEarth, players: 2, foundersOnly: true).State;
        var regions = GeographicMembership(world).Regions;
        double parent = SubtileGeometry.ParentWidthFeet(world);
        double spanX = parent * world.Width, spanY = parent * Math.Sqrt(3) / 2 * world.Height;
        double mile = SubtileGeometry.WidthsFeet[(int)SubtileScale.OneMile];
        var candidates = new HashSet<(long Q, long R)>();
        foreach (int plot in Enumerable.Range(0, regions.Length).Where(p => regions[p] >= 0))
        {
            var a = SubtileGeometry.PlotCenter(world, plot);
            foreach (int other in world.Neighbors(plot))
            {
                if (regions[other] == regions[plot] || !world.Tiles[other].IsLand) continue;
                var b = SubtileGeometry.PlotCenter(world, other);
                double bx = b.XFeet + Math.Round((a.XFeet - b.XFeet) / spanX) * spanX;
                double dx = bx - a.XFeet, dy = b.YFeet - a.YFeet;
                double length = Math.Sqrt(dx * dx + dy * dy);
                double tx = -dy / length * parent / (2 * Math.Sqrt(3));
                double ty = dx / length * parent / (2 * Math.Sqrt(3));
                double mx = (a.XFeet + bx) / 2, my = (a.YFeet + b.YFeet) / 2;
                int steps = (int)Math.Ceiling(parent / Math.Sqrt(3) / (mile / 2));
                for (int step = 0; step <= steps; step++)
                    for (int side = -1; side <= 1; side++)
                    {
                        double t = 2d * step / steps - 1;
                        candidates.Add(SubtileGeometry.CellAt(SubtileScale.OneMile,
                            mx + tx * t + side * dx / length * mile,
                            my + ty * t + side * dy / length * mile));
                    }
            }
        }
        (long Q, long R)[] directions = [(1, 0), (-1, 0), (0, -1), (1, -1), (-1, 1), (0, 1)];
        var owners = new Dictionary<(long Q, long R), int>();
        var outline = new float[pixels.Length];
        foreach (var cell in candidates)
        {
            var a = SubtileGeometry.Center(SubtileScale.OneMile, cell.Q, cell.R);
            int owner = RegionAt(cell);
            if (owner < 0) continue;
            foreach (var direction in directions)
            {
                var neighbor = (cell.Q + direction.Q, cell.R + direction.R);
                var b = SubtileGeometry.Center(SubtileScale.OneMile, neighbor.Item1, neighbor.Item2);
                int other = RegionAt(neighbor);
                if (other == owner || !FineLand(b.XFeet, b.YFeet)) continue;
                if (other >= 0 && owner > other) continue;
                titleSubregionEdges++;
                double mx = (a.XFeet + b.XFeet) / 2, my = (a.YFeet + b.YFeet) / 2;
                double tx = -(b.YFeet - a.YFeet) / (2 * Math.Sqrt(3));
                double ty = (b.XFeet - a.XFeet) / (2 * Math.Sqrt(3));
                DrawEdge(Project(mx - tx, my - ty), Project(mx + tx, my + ty));
            }
        }
        for (int i = 0; i < outline.Length; i++)
            if (outline[i] > 0)
            {
                pixels[i] = Color.Lerp(pixels[i], new Color(49, 34, 15), outline[i]);
                titleBorderPixels++;
                int x = i % width, y = i / width;
                bool connected = false;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if ((dx != 0 || dy != 0) && x + dx >= 0 && x + dx < width &&
                            y + dy >= 0 && y + dy < height && outline[(y + dy) * width + x + dx] > 0)
                            connected = true;
                if (!connected) titleIsolatedBorderPixels++;
            }
        BuildTitleMapLabels(world, map, pixels, width);
        var gradient = new Color[pixels.Length];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float edge = MathF.Pow(Math.Clamp(MathF.Max(MathF.Abs(x - 640) / 640, MathF.Abs(y - 450) / 450), 0, 1), 3);
                float center = MathF.Exp(-MathF.Pow((x - 640) / 280f, 4)) * .6f;
                gradient[y * width + x] = GlassBackground * Math.Clamp(center + edge * .78f, 0, .94f);
            }
        titleEarth = new Texture2D(GraphicsDevice, width, height);
        titleEarth.SetData(pixels);
        titleGradient = new Texture2D(GraphicsDevice, width, height);
        titleGradient.SetData(gradient);
        titleEarthBuilds++;

        bool Land(int x, int y) => x >= 0 && x < width && y >= map.Top && y < map.Bottom &&
            coverage[(y - map.Top) * earthCoverage.Height / map.Height * earthCoverage.Width +
                x * earthCoverage.Width / width].A > 128;
        bool FineLand(double x, double y) => projectedEarth!.AtFeet(world, x, y) is not (Terrain.Ocean or Terrain.Coast);
        int RegionAt((long Q, long R) cell)
        {
            if (owners.TryGetValue(cell, out int owner)) return owner;
            var p = SubtileGeometry.Center(SubtileScale.OneMile, cell.Q, cell.R);
            int plot = SubtileGeometry.ParentPlot(world, p.XFeet, p.YFeet);
            owner = plot >= 0 && FineLand(p.XFeet, p.YFeet) ? regions[plot] : -1;
            owners.Add(cell, owner);
            return owner;
        }
        Vector2 Project(double x, double y) => new(
            (float)((x + parent / 2) / spanX * map.Width + map.X),
            (float)((y + parent * Math.Sqrt(3) / 4) / spanY * map.Height + map.Y));

        void DrawEdge(Vector2 a, Vector2 b)
        {
            var delta = b - a;
            float length = delta.LengthSquared();
            for (int y = Math.Max(map.Top, (int)Math.Floor(Math.Min(a.Y, b.Y) - 1));
                y <= Math.Min(map.Bottom - 1, (int)Math.Ceiling(Math.Max(a.Y, b.Y) + 1)); y++)
                for (int x = Math.Max(0, (int)Math.Floor(Math.Min(a.X, b.X) - 1));
                    x <= Math.Min(width - 1, (int)Math.Ceiling(Math.Max(a.X, b.X) + 1)); x++)
                {
                    if (!Land(x, y)) continue;
                    var point = new Vector2(x + .5f, y + .5f);
                    float t = length == 0 ? 0 : Math.Clamp(Vector2.Dot(point - a, delta) / length, 0, 1);
                    float opacity = Math.Clamp(1.1f - Vector2.Distance(point, a + delta * t), 0, 1);
                    outline[y * width + x] = Math.Max(outline[y * width + x], opacity);
                }
        }
    }
}
