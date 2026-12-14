using Anthro.Core;
using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private bool CountrySealContained(int owner, int plot, Vector2 offset, int size)
    {
        double cx = (plot % View.Width + (plot / View.Width & 1) * .5) * Math.Sqrt(3) +
            offset.X / (Radius * HorizontalScale);
        double cy = plot / View.Width * 1.5 + offset.Y / Radius;
        double rx = (size + 2) / (2d * Radius * HorizontalScale), ry = (size + 2) / (2d * Radius);
        (double X, double Y)[] polygon = [(cx - rx, cy - ry), (cx + rx, cy - ry), (cx + rx, cy + ry), (cx - rx, cy + ry)];
        if (!MapCartography.TerritoryContainsPolygon(View, labelOwnerMask, owner, polygon)) return false;
        if (!ProjectedEarth) return true;
        double radius = ParentRadiusFeet;
        for (int y = 0; y <= size + 2; y++)
            for (int x = 0; x <= size + 2; x++)
            {
                double fx = (cx - rx + x / (Radius * HorizontalScale)) * radius;
                double fy = (cy - ry + y / Radius) * radius;
                if (FineTerritoryOwner(projectedEarth!.CellAtFeet(View, fx, fy)) != owner) return false;
            }
        return true;
    }

    private bool TryCountrySeal(int owner, List<int> plots, int anchor, out Rectangle bounds)
    {
        string name = View.Nations[owner].Name;
        bool labels = Layer("countryLabels");
        if (!countrySealPlans.TryGetValue(owner, out var cached) || cached.Name != name || cached.Labels != labels)
        {
            Vector2 offset = Vector2.Zero;
            if (labels && countryLetterPlans.TryGetValue(owner, out var letters) && letters.Letters.Length > 0)
                offset.Y = (float)letters.Letters.Max(letter => letter.Corners().Max(p => p.Y)) + 12;
            cached = (name, labels, anchor, offset, 0);
            foreach (int size in new[] { 12, 10, 8, 6, 4 })
            {
                if (CountrySealContained(owner, anchor, offset, size))
                {
                    cached = (name, labels, anchor, offset, size);
                    break;
                }
                foreach (int candidate in plots.OrderBy(p => cityPlots.Contains(p)).ThenBy(p => p != anchor).ThenBy(p => p))
                    if (CountrySealContained(owner, candidate, Vector2.Zero, size))
                    {
                        cached = (name, labels, candidate, Vector2.Zero, size);
                        break;
                    }
                if (cached.Size > 0) break;
            }
            countrySealPlans[owner] = cached;
        }
        Vector2 center = Center(cached.Plot) + cached.Offset;
        bounds = new Rectangle((int)center.X - cached.Size / 2, (int)center.Y - cached.Size / 2, cached.Size, cached.Size);
        if (cached.Size == 0 || !MapArea.Contains(bounds)) return false;
        if (ProjectedEarth)
            for (int y = bounds.Top; y < bounds.Bottom; y++)
                for (int x = bounds.Left; x < bounds.Right; x++)
                {
                    double fx = (x + .5 - Origin.X) * ParentRadiusFeet / (Radius * HorizontalScale);
                    double fy = (y + .5 - Origin.Y) * ParentRadiusFeet / Radius;
                    if (FineTerritoryOwner(projectedEarth!.CellAtFeet(View, fx, fy)) != owner) return false;
                }
        return true;
    }
}
