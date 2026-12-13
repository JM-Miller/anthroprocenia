using Anthro.Core;

namespace Anthro.Client;

internal static class MapCartography
{
    internal static bool UseWhiteInk(byte red, byte green, byte blue)
    {
        static double Linear(byte channel)
        {
            double value = channel / 255d;
            return value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
        }
        double luminance = .2126 * Linear(red) + .7152 * Linear(green) + .0722 * Linear(blue);
        return 1.05 / (luminance + .05) > (luminance + .05) / .05;
    }

    internal static float FitHeightZoom(float baseRadius, int rows, int viewportHeight) =>
        viewportHeight / (baseRadius * (rows * 1.5f + .5f));

    internal static double WrapOffset(double offset, double period) =>
        offset - Math.Floor((offset + period / 2) / period) * period;

    internal static float ClampVerticalPan(float pan, float radius, int rows, int viewportHeight)
    {
        float margin = Math.Max(0, radius * (rows * 1.5f + .5f) - viewportHeight) / 2;
        return Math.Clamp(pan, -margin, margin);
    }

    internal static double ClampDetailY(double y, double radiusFeet, int rows, double pixelsPerFoot, int viewportHeight)
    {
        double half = viewportHeight / (2 * pixelsPerFoot);
        double top = -radiusFeet + half, bottom = (rows - 1) * 1.5 * radiusFeet + radiusFeet - half;
        return top > bottom ? (rows - 1) * .75 * radiusFeet : Math.Clamp(y, top, bottom);
    }

    internal static float ZoomBy(float zoom, double factor, float minimumZoom)
    {
        if (!float.IsFinite(zoom) || zoom <= 0) throw new ArgumentOutOfRangeException(nameof(zoom));
        if (!double.IsFinite(factor) || factor <= 0) throw new ArgumentOutOfRangeException(nameof(factor));
        if (!float.IsFinite(minimumZoom) || minimumZoom <= 0 || minimumZoom > 100000)
            throw new ArgumentOutOfRangeException(nameof(minimumZoom));
        return (float)Math.Clamp(zoom * factor, minimumZoom, 100000);
    }

    internal static bool TerritoryContainsPolygon(World world, IReadOnlyList<int> owners, int owner,
        IReadOnlyList<(double X, double Y)> polygon)
    {
        if (owner < 0 || owners.Count != world.Tiles.Length || polygon.Count < 3)
            throw new ArgumentException("Territory containment requires ownership and a convex polygon.");
        if (polygon.Any(p => !double.IsFinite(p.X) || !double.IsFinite(p.Y)))
            throw new ArgumentOutOfRangeException(nameof(polygon));
        double left = polygon.Min(p => p.X), right = polygon.Max(p => p.X);
        double top = polygon.Min(p => p.Y), bottom = polygon.Max(p => p.Y);
        if (top < -1 || bottom > (world.Height - 1) * 1.5 + 1) return false;
        double root3 = Math.Sqrt(3);
        List<(double X, double Y)> normals = [(1, 0), (1, root3), (1, -root3)];
        for (int i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            if (a != b) normals.Add((a.Y - b.Y, b.X - a.X));
        }
        var axes = normals.Select(n => (n.X, n.Y,
            Min: polygon.Min(p => p.X * n.X + p.Y * n.Y),
            Max: polygon.Max(p => p.X * n.X + p.Y * n.Y),
            Radius: Math.Max(Math.Abs(n.X) * root3 / 2 + Math.Abs(n.Y) / 2, Math.Abs(n.Y)))).ToArray();
        int firstRow = (int)Math.Floor((top - 1) / 1.5), lastRow = (int)Math.Ceiling((bottom + 1) / 1.5);
        for (int row = firstRow; row <= lastRow; row++)
        {
            double offset = .5 * ((row % 2 + 2) % 2);
            int firstColumn = (int)Math.Floor(left / root3 - offset - .5);
            int lastColumn = (int)Math.Ceiling(right / root3 - offset + .5);
            for (int column = firstColumn; column <= lastColumn; column++)
            {
                double cx = (column + offset) * root3, cy = row * 1.5;
                bool intersects = axes.All(axis =>
                {
                    double center = cx * axis.X + cy * axis.Y;
                    return axis.Max >= center - axis.Radius && axis.Min <= center + axis.Radius;
                });
                if (!intersects) continue;
                if (row < 0 || row >= world.Height ||
                    owners[row * world.Width + (column % world.Width + world.Width) % world.Width] != owner)
                    return false;
            }
        }
        return true;
    }

    internal static int TerritoryAnchor(World world, IReadOnlyCollection<int> plots)
    {
        if (plots.Count == 0) throw new ArgumentException("A territory needs at least one plot.", nameof(plots));
        if (plots.Any(plot => plot < 0 || plot >= world.Tiles.Length))
            throw new ArgumentOutOfRangeException(nameof(plots));
        var remaining = plots.ToHashSet();
        List<int> largest = [];
        while (remaining.Count > 0)
        {
            var frontier = new Queue<int>();
            int first = remaining.Min();
            frontier.Enqueue(first);
            remaining.Remove(first);
            List<int> component = [];
            while (frontier.TryDequeue(out int plot))
            {
                component.Add(plot);
                foreach (int neighbor in world.Neighbors(plot))
                    if (remaining.Remove(neighbor)) frontier.Enqueue(neighbor);
            }
            if (component.Count > largest.Count) largest = component;
        }
        double X(int plot) => plot % world.Width + .5 * (plot / world.Width % 2);
        double sin = 0, cos = 0;
        foreach (int plot in largest)
        {
            double angle = X(plot) * Math.Tau / world.Width;
            sin += Math.Sin(angle);
            cos += Math.Cos(angle);
        }
        double cx = sin * sin + cos * cos < 1e-12 ? X(largest[0]) :
            Math.Atan2(sin, cos) * world.Width / Math.Tau;
        double cy = largest.Average(plot => plot / world.Width);
        double Distance(int plot)
        {
            double dx = X(plot) - cx;
            dx -= Math.Round(dx / world.Width) * world.Width;
            double dy = (plot / world.Width - cy) * Math.Sqrt(3) / 2;
            return dx * dx + dy * dy;
        }
        // A centroid can lie in the sea or outside a concave realm.
        return largest.OrderBy(Distance).ThenBy(plot => plot).First();
    }
}
