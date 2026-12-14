using Anthro.Core;
using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private sealed record TitleMapLabel(string Name, MapLetter[] Letters, Rectangle Bounds);
    private readonly List<TitleMapLabel> titleMapLabels = [];
    private string[] titleLabelNames = [];
    private readonly List<string> titleLabelFailures = [];
    private const double TitleLabelHeight = .4, TitleLabelSpacing = 1;
    private double titleLabelFontHeight;

    private void BuildTitleMapLabels(World world, Rectangle map, Color[] pixels, int width)
    {
        titleLabelFontHeight = font.Height(1, modern: true);
        Vector2 Position(int plot) => new(
            map.X + (plot % world.Width + .5f + (plot / world.Width & 1) * .5f) / world.Width * map.Width,
            map.Y + (plot / world.Width + .5f) / world.Height * map.Height);
        var features = world.Features.Where(f => f.Kind is MapFeatureKind.Region or MapFeatureKind.Subregion &&
                f.Plots.Any(p => world.Tiles[p].IsLand))
            .OrderBy(f => f.Plots.Count).ThenBy(f => f.Id, StringComparer.Ordinal).ToArray();
        titleLabelNames = features.Select(f => f.Name).ToArray();
        foreach (var feature in features)
        {
            var points = feature.Plots.Where(p => world.Tiles[p].IsLand).Select(Position).ToArray();
            Vector2 centroid = points.Aggregate(Vector2.Zero, (sum, p) => sum + p) / points.Length;
            double xx = 0, yy = 0, xy = 0;
            foreach (var point in points)
            {
                Vector2 d = point - centroid;
                xx += d.X * d.X; yy += d.Y * d.Y; xy += d.X * d.Y;
            }
            double angle = .5 * Math.Atan2(2 * xy, xx - yy);
            double[] angles = new[] { angle }.Concat(Enumerable.Range(-6, 13).Select(i => i * Math.PI / 12)).Distinct().ToArray();
            var members = feature.Plots.ToHashSet();
            double parent = SubtileGeometry.ParentWidthFeet(world);
            bool islandChain = feature.Kind == MapFeatureKind.Region && feature.Name.EndsWith("Islands", StringComparison.Ordinal) ||
                feature.ParentId == "pacific-islands";
            var chainBounds = new Rectangle((int)points.Min(p => p.X) - 2, (int)points.Min(p => p.Y) - 2,
                (int)Math.Ceiling(points.Max(p => p.X) - points.Min(p => p.X)) + 5,
                (int)Math.Ceiling(points.Max(p => p.Y) - points.Min(p => p.Y)) + 5);
            Vector2 anchor = Position(MapCartography.TerritoryAnchor(world, feature.Plots));
            var centers = new[] { centroid, anchor }.Concat(points.SelectMany(p =>
                Enumerable.Range(-1, 3).SelectMany(x => Enumerable.Range(-1, 3).Select(y => p + new Vector2(x, y))))
                .OrderBy(p => Vector2.DistanceSquared(p, centroid))).ToArray();
            string name = feature.Name.ToUpperInvariant();
            var layouts = new List<string[]> { new[] { name } };
            int split = Enumerable.Range(1, name.Length - 1).Where(i => name[i] == ' ')
                .OrderBy(i => Math.Abs(i - name.Length / 2)).FirstOrDefault(-1);
            if (split > 0) layouts.Add([name[..split], name[(split + 1)..]]);
            TitleMapLabel? fitted = null;
            int insidePlacements = 0;
            var blockers = new HashSet<string>();
            foreach (var lines in layouts)
            {
                foreach (double stretch in new[] { .55, .5, .45, .4, .35, .3, .25, .2, .15 })
                {
                    foreach (double rotation in angles)
                    {
                        var letters = lines.SelectMany((line, row) =>
                        {
                            double natural = line.EnumerateRunes().Sum(r => font.Width(r.ToString(), 1, modern: true));
                            double target = natural * stretch + TitleLabelSpacing * (line.EnumerateRunes().Count() - 1);
                            double offset = (row - (lines.Length - 1) / 2d) * ((titleLabelFontHeight + 4) * TitleLabelHeight + 3);
                            return CountryLettering.Layout([line], s => font.Width(s, 1, modern: true), target, stretch, rotation, 0)
                                .Select(letter => letter with
                                {
                                    X = letter.X - offset * Math.Sin(rotation),
                                    Y = letter.Y + offset * Math.Cos(rotation), ScaleY = TitleLabelHeight
                                });
                        }).ToArray();
                        var localCorners = letters.SelectMany(letter => letter.Corners(.4, titleLabelFontHeight)).ToArray();
                        double localX = (localCorners.Min(p => p.X) + localCorners.Max(p => p.X)) / 2;
                        double localY = (localCorners.Min(p => p.Y) + localCorners.Max(p => p.Y)) / 2;
                        letters = letters.Select(letter => letter with { X = letter.X - localX, Y = letter.Y - localY }).ToArray();
                        foreach (var center in centers)
                        {
                            var placed = letters.Select(letter => letter with { X = letter.X + center.X, Y = letter.Y + center.Y }).ToArray();
                            if (!placed.All(Inside)) continue;
                            insidePlacements++;
                            var corners = placed.SelectMany(letter => letter.Corners(.4, titleLabelFontHeight)).ToArray();
                            var bounds = new Rectangle((int)Math.Floor(corners.Min(p => p.X)) - 3, (int)Math.Floor(corners.Min(p => p.Y)) - 3,
                                (int)Math.Ceiling(corners.Max(p => p.X) - corners.Min(p => p.X)) + 7,
                                (int)Math.Ceiling(corners.Max(p => p.Y) - corners.Min(p => p.Y)) + 7);
                            var collisions = titleMapLabels.Where(label => label.Bounds.Intersects(bounds)).ToArray();
                            if (collisions.Length > 0)
                            {
                                foreach (var collision in collisions) blockers.Add(collision.Name);
                                continue;
                            }
                            fitted = new(feature.Name, placed, bounds);
                            break;
                        }
                        if (fitted is not null) break;
                    }
                    if (fitted is not null) break;
                }
                if (fitted is not null) break;
            }
            if (fitted is null)
            {
                string failure = $"{feature.Name}: {insidePlacements} contained placements, blocked by {string.Join(", ", blockers)}.";
                titleLabelFailures.Add(failure);
                Console.WriteLine("[Menu map] " + failure);
                continue;
            }
            titleMapLabels.Add(fitted);
            DrawGradient(fitted);

            bool Inside(MapLetter letter)
            {
                var corners = letter.Corners(.4, titleLabelFontHeight);
                if (islandChain)
                    return corners.All(p => chainBounds.Contains(new Vector2((float)p.X, (float)p.Y)));
                for (int edge = 0; edge < 4; edge++)
                {
                    var a = corners[edge]; var b = corners[(edge + 1) % 4];
                    int steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)) / 2));
                    for (int step = 0; step <= steps; step++)
                    {
                        double x = a.X + (b.X - a.X) * step / steps, y = a.Y + (b.Y - a.Y) * step / steps;
                        int plot = SubtileGeometry.ParentPlot(world,
                            (x - map.X) / map.Width * parent * world.Width - parent / 2,
                            (y - map.Y) / map.Height * parent * Math.Sqrt(3) / 2 * world.Height - parent * Math.Sqrt(3) / 4);
                        if (!members.Contains(plot)) return false;
                    }
                }
                return true;
            }
        }

        void DrawGradient(TitleMapLabel label)
        {
            double angle = label.Letters[0].Angle, c = Math.Cos(angle), s = Math.Sin(angle);
            var corners = label.Letters.SelectMany(letter => letter.Corners(.4, titleLabelFontHeight))
                .Select(p => (X: p.X * c + p.Y * s, Y: -p.X * s + p.Y * c)).ToArray();
            double cx = (corners.Min(p => p.X) + corners.Max(p => p.X)) / 2;
            double cy = (corners.Min(p => p.Y) + corners.Max(p => p.Y)) / 2;
            double rx = (corners.Max(p => p.X) - corners.Min(p => p.X)) / 2 + 9;
            double ry = (corners.Max(p => p.Y) - corners.Min(p => p.Y)) / 2 + 7;
            var box = label.Bounds; box.Inflate(12, 12);
            for (int y = Math.Max(0, box.Top); y < Math.Min(900, box.Bottom); y++)
                for (int x = Math.Max(0, box.Left); x < Math.Min(width, box.Right); x++)
                {
                    double dx = (x * c + y * s - cx) / rx, dy = (-x * s + y * c - cy) / ry;
                    float opacity = (float)(.64 * Math.Exp(-2.5 * (dx * dx + dy * dy)));
                    pixels[y * width + x] = Color.Lerp(pixels[y * width + x], Color.Black, opacity);
                }
        }
    }

    private void DrawTitleMapLabels()
    {
        foreach (var label in titleMapLabels)
            foreach (var letter in label.Letters)
                font.Draw(batch, letter.Text, (float)letter.X, (float)letter.Y, new Color(240, 229, 201) * .72f, 1,
                    rotation: (float)letter.Angle, scale: new Vector2((float)letter.ScaleX, (float)letter.ScaleY), modern: true);
    }
}
