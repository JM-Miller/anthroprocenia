namespace Anthro.Core;

public enum SubtileScale { TenMiles, OneMile, FiveHundredFeet, FiftyFeet, FiveFeet }

public readonly record struct SubtileCell(
    SubtileScale Scale, long Q, long R, double XFeet, double YFeet, int ParentPlot);

public sealed record TownscapePart(
    string Id, string Kind, int CityId, double XFeet, double YFeet,
    double WidthFeet, double HeightFeet, int Owner, string Name);

/// <summary>Read-only, nominal geographic geometry. All lengths are across flats, in feet.</summary>
public static class SubtileGeometry
{
    private const double Sqrt3 = 1.7320508075688772935;
    private const double CircumferenceFeet = 24901.4609 * 5280;
    private const long IndexLimit = 1L << 50;
    private const int CandidateLimit = 4096;
    private const double Margin = 16;

    public static IReadOnlyList<double> WidthsFeet { get; } =
        Array.AsReadOnly(new double[] { 52800, 5280, 500, 50, 5 });

    public static double ParentWidthFeet(World world)
    {
        ValidateWorld(world);
        return CircumferenceFeet / world.Width;
    }

    public static (double XFeet, double YFeet) PlotCenter(World world, int plot)
    {
        double width = ParentWidthFeet(world);
        if (plot < 0 || plot >= (long)world.Width * world.Height)
            throw new ArgumentOutOfRangeException(nameof(plot));
        int row = plot / world.Width;
        return ((plot % world.Width + .5 * (row & 1)) * width, row * width * Sqrt3 / 2);
    }

    public static int ParentPlot(World world, double xFeet, double yFeet)
    {
        double width = ParentWidthFeet(world);
        Finite(xFeet, nameof(xFeet));
        Finite(yFeet, nameof(yFeet));
        if (yFeet < -width / Sqrt3 ||
            yFeet > (world.Height - 1) * width * Sqrt3 / 2 + width / Sqrt3)
            return -1;
        var (q, r) = AxialAt(width, Mod(xFeet, CircumferenceFeet), yFeet);
        if (r < 0 || r >= world.Height) return -1;
        long column = q + (r - (r & 1)) / 2;
        return (int)(r * world.Width + (column % world.Width + world.Width) % world.Width);
    }

    public static (long Q, long R) CellAt(SubtileScale scale, double xFeet, double yFeet) =>
        AxialAt(Width(scale), xFeet, yFeet);

    public static (double XFeet, double YFeet) Center(SubtileScale scale, long q, long r)
    {
        double width = Width(scale);
        ValidateIndex(q, nameof(q));
        ValidateIndex(r, nameof(r));
        return (width * (q + r / 2.0), width * Sqrt3 / 2 * r);
    }

    public static IEnumerable<SubtileCell> VisibleCells(World world, SubtileScale scale,
        double centerXFeet, double centerYFeet, double widthFeet, double heightFeet)
    {
        ValidateWorld(world);
        var box = View(centerXFeet, centerYFeet, widthFeet, heightFeet);
        double width = Width(scale), rowStep = width * Sqrt3 / 2;
        long first = Index(Math.Ceiling((box.Bottom - width / Sqrt3) / rowStep));
        long last = Index(Math.Floor((box.Top + width / Sqrt3) / rowStep));
        if (last - first + 1 > CandidateLimit)
            throw new ArgumentOutOfRangeException(nameof(heightFeet), "View exceeds 4096 hex candidates.");
        long candidates = 0;
        for (long r = first; r <= last; r++)
        {
            var (left, right) = Columns(r);
            candidates += Math.Max(0, right - left + 1);
            if (candidates > CandidateLimit)
                throw new ArgumentOutOfRangeException(nameof(widthFeet), "View exceeds 4096 hex candidates.");
        }
        return Enumerate();

        (long Left, long Right) Columns(long r) =>
            (Index(Math.Ceiling(box.Left / width - .5 - r / 2.0)),
             Index(Math.Floor(box.Right / width + .5 - r / 2.0)));

        IEnumerable<SubtileCell> Enumerate()
        {
            for (long r = first; r <= last; r++)
            {
                var (left, right) = Columns(r);
                for (long q = left; q <= right; q++)
                {
                    var (x, y) = Center(scale, q, r);
                    // AABB candidates include the sloping corners of a pointy hex.
                    double dx = Math.Max(0, Math.Max(box.Left - x, x - box.Right));
                    double dy = Math.Max(0, Math.Max(box.Bottom - y, y - box.Top));
                    if (dx + Sqrt3 * dy > width) continue;
                    yield return new(scale, q, r, x, y, ParentPlot(world, x, y));
                }
            }
        }
    }

    public static SubtileScale ChooseScale(double pixelsPerFoot, double horizontalScale,
        double transitionPixels = 760)
    {
        Positive(pixelsPerFoot, nameof(pixelsPerFoot));
        Positive(horizontalScale, nameof(horizontalScale));
        Positive(transitionPixels, nameof(transitionPixels));
        int level = 0;
        while (level < WidthsFeet.Count - 1 &&
               WidthsFeet[level] * pixelsPerFoot * horizontalScale >= transitionPixels)
            level++;
        return (SubtileScale)level;
    }

    public static IEnumerable<TownscapePart> TownscapeParts(World world,
        double centerXFeet, double centerYFeet, double widthFeet, double heightFeet, double seconds)
    {
        double parentWidth = ParentWidthFeet(world);
        var box = View(centerXFeet, centerYFeet, widthFeet, heightFeet, Margin);
        Finite(seconds, nameof(seconds));
        // Prevent unbounded duplicate wrap copies, while allowing seam-spanning views.
        if (widthFeet / CircumferenceFeet > CandidateLimit - 2)
            throw new ArgumentOutOfRangeException(nameof(widthFeet), "Too many horizontal world copies.");
        return Enumerate();

        bool Intersects(double x, double y, double w, double h) =>
            x + w / 2 >= box.Left && x - w / 2 <= box.Right &&
            y + h / 2 >= box.Bottom && y - h / 2 <= box.Top;

        IEnumerable<TownscapePart> Enumerate()
        {
            foreach (var city in world.Settlements)
                foreach (var work in city.PlacedStructures)
                {
                    double x = work.Site.XFeet + Math.Round((centerXFeet - work.Site.XFeet) / CircumferenceFeet) * CircumferenceFeet;
                    double y = work.Site.YFeet;
                    if (!Intersects(x, y, 130, 110)) continue;
                    string name = work.Id.StartsWith("heritage:", StringComparison.Ordinal)
                        ? CivilizationCatalog.Get(work.Id[9..]).UniqueBuildingName : ConstructionCatalog.Get(work.Id).Name;
                    string kind = work.Id == "granary" ? "granary" : work.Id == "market" ? "market" :
                        work.Id.StartsWith("heritage:", StringComparison.Ordinal) ? "heritage" : "municipal";
                    yield return new($"city:{city.Id}:placed:{work.Id}", kind, city.Id, x, y, 130, 110, city.Owner, name);
                }
            foreach (var city in world.Settlements)
            {
                if (city.Population is < 0 or > 10000)
                    throw new ArgumentOutOfRangeException(nameof(world), "Settlement population must be 0..10000.");
                var (baseX, cy) = PlotCenter(world, city.Plot);
                int side = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(city.Population)));
                int rows = Math.Max(1, (city.Population + side - 1) / side);
                double startX = -(side - 1) * 32.0;
                double startY = 180;
                double extentX = Math.Max(side * 32.0 + 80,
                    Math.Max(city.KitBuildings.Count, city.Structures.Count) * 160.0 + 160);
                double extentY = rows * 72.0 + 460;
                if (cy + extentY < box.Bottom || cy - extentY > box.Top) continue;
                long firstCopy = Index(Math.Ceiling((box.Left - extentX - baseX) / CircumferenceFeet));
                long lastCopy = Index(Math.Floor((box.Right + extentX - baseX) / CircumferenceFeet));
                for (long copy = firstCopy; copy <= lastCopy; copy++)
                {
                    double cx = baseX + copy * CircumferenceFeet;
                    foreach (var part in CityParts(city, cx, cy, side, rows, startX, startY))
                        yield return part;
                }
            }

            // Actual map road flags provide east-west visual connectors, not a pathfinding graph.
            double rowStep = parentWidth * Sqrt3 / 2;
            int firstRow = (int)Math.Clamp(Math.Ceiling((box.Bottom - 9) / rowStep), 0, world.Height);
            int lastRow = (int)Math.Clamp(Math.Floor((box.Top + 9) / rowStep), -1, world.Height - 1);
            for (int row = firstRow; row <= lastRow; row++)
            {
                double offset = .5 * (row & 1);
                long left = Index(Math.Ceiling(box.Left / parentWidth - .5 - offset));
                long right = Index(Math.Floor(box.Right / parentWidth + .5 - offset));
                for (long column = left; column <= right; column++)
                {
                    int plot = row * world.Width + (int)((column % world.Width + world.Width) % world.Width);
                    if (plot >= world.Tiles.Length || !world.Tiles[plot].Road) continue;
                    double x = (column + offset) * parentWidth, y = row * rowStep;
                    yield return new($"plot:{plot}:road", "road", -1, x, y, parentWidth, 18, -1, "Map road");
                }
            }
        }

        IEnumerable<TownscapePart> CityParts(Settlement city, double cx, double cy,
            int side, int rows, double startX, double startY)
        {
            TownscapePart Part(string id, string kind, double x, double y, double w, double h, string name) =>
                new($"city:{city.Id}:{id}", kind, city.Id, x, y, w, h, city.Owner, name);

            if (city.Granary && city.PlacedStructures.All(s => s.Id != "granary") && Intersects(cx - 100, cy - 120, 120, 70))
                yield return Part("granary", "granary", cx - 100, cy - 120, 120, 70,
                    ConstructionCatalog.ForProject(Project.Granary).Name);
            if (city.Market && city.PlacedStructures.All(s => s.Id != "market") && Intersects(cx + 100, cy - 120, 110, 90))
                yield return Part("market", "market", cx + 100, cy - 120, 110, 90,
                    ConstructionCatalog.ForProject(Project.Market).Name);
            for (int i = 0; i < city.KitBuildings.Count; i++)
            {
                double x = cx + i * 160, y = cy - 260;
                if (city.PlacedStructures.All(s => s.Id != "heritage:" + city.KitBuildings[i]) && Intersects(x, y, 100, 100))
                    yield return Part($"heritage:{city.KitBuildings[i]}", "heritage", x, y, 100, 100,
                        CivilizationCatalog.Get(city.KitBuildings[i]).UniqueBuildingName);
            }
            for (int i = 0; i < city.Structures.Count; i++)
            {
                var definition = ConstructionCatalog.Get(city.Structures[i]);
                if (city.PlacedStructures.Any(s => s.Id == definition.Id)) continue;
                double x = cx + i * 160, y = cy - 420;
                if (Intersects(x, y, 130, 110))
                    yield return Part($"structure:{definition.Id}", "municipal", x, y, 130, 110, definition.Name);
            }

            if (city.Population == 0) yield break;
            // Only local spatial indices are visited, even in a 10,000-household settlement.
            int firstCol = (int)Math.Clamp(Math.Ceiling((box.Left - cx - startX - 40) / 64), 0, side);
            int lastCol = (int)Math.Clamp(Math.Floor((box.Right - cx - startX + 40) / 64), -1, side - 1);
            int firstRow = (int)Math.Clamp(Math.Ceiling((box.Bottom - cy - startY - 40) / 72), 0, rows);
            int lastRow = (int)Math.Clamp(Math.Floor((box.Top - cy - startY + 40) / 72), -1, rows - 1);
            for (int row = firstRow; row <= lastRow; row++)
                for (int col = firstCol; col <= lastCol; col++)
                {
                    int index = row * side + col;
                    if (index >= city.Population) continue;
                    double x = cx + startX + col * 64, y = cy + startY + row * 72;
                    if (Intersects(x, y, 30, 35))
                        yield return Part($"house:{index}", "house", x, y, 30, 35, $"{city.Name} hearth");
                    if (index % 4 != 0) continue;
                    uint hash = Mix(unchecked((uint)world.Seed ^ (uint)city.Id * 747796405u ^ (uint)index));
                    double phase = Mod(seconds, 24) / 24;
                    phase = Mod(phase + hash / (double)uint.MaxValue, 1);
                    double px = x + (phase < .5 ? phase * 2 : 2 - phase * 2) * 48 - 24;
                    double py = y + 36;
                    if (Intersects(px, py, 2, 5.5))
                        yield return Part($"person:{index}", "person", px, py, 2, 5.5, "Walker");
                    if ((hash & 1) == 0 && Intersects(px, py + 1.5, 3, 2))
                        yield return Part($"hat:{index}", "hat", px, py + 1.5, 3, 2, "Walker hat");
                }

            double streetLeft = cx + startX - 32, streetBottom = cy + startY - 36;
            // Streets sit in the gaps between hearths; segments are clipped to the view.
            for (int row = Math.Max(0, firstRow - 1); row <= Math.Min(rows, lastRow + 1); row++)
            {
                double y = streetBottom + row * 72;
                double left = Math.Max(streetLeft, box.Left), right = Math.Min(streetLeft + side * 64, box.Right);
                if (right > left && Intersects((left + right) / 2, y, right - left, 12))
                    yield return Part($"street:h:{row}", "road", (left + right) / 2, y, right - left, 12, "Street");
            }
            for (int col = Math.Max(0, firstCol - 1); col <= Math.Min(side, lastCol + 1); col++)
            {
                double x = streetLeft + col * 64;
                double bottom = Math.Max(streetBottom, box.Bottom), top = Math.Min(streetBottom + rows * 72, box.Top);
                if (top > bottom && Intersects(x, (bottom + top) / 2, 12, top - bottom))
                    yield return Part($"street:v:{col}", "road", x, (bottom + top) / 2, 12, top - bottom, "Street");
            }
        }
    }

    private static double Width(SubtileScale scale)
    {
        if ((uint)scale >= WidthsFeet.Count) throw new ArgumentOutOfRangeException(nameof(scale));
        return WidthsFeet[(int)scale];
    }

    private static (long Q, long R) AxialAt(double width, double x, double y)
    {
        Finite(x, nameof(x));
        Finite(y, nameof(y));
        double r = y / (width * Sqrt3 / 2), q = x / width - r / 2, s = -q - r;
        double rq = Math.Round(q), rr = Math.Round(r), rs = Math.Round(s);
        double dq = Math.Abs(rq - q), dr = Math.Abs(rr - r), ds = Math.Abs(rs - s);
        if (dq > dr && dq > ds) rq = -rr - rs;
        else if (dr > ds) rr = -rq - rs;
        return (Index(rq), Index(rr));
    }

    private static long Index(double value)
    {
        if (!double.IsFinite(value) || value < -IndexLimit || value > IndexLimit)
            throw new ArgumentOutOfRangeException(nameof(value), "Hex/spatial indices must be within +/-2^50.");
        return (long)value;
    }

    private static void ValidateIndex(long value, string name)
    {
        if (value < -IndexLimit || value > IndexLimit)
            throw new ArgumentOutOfRangeException(name, "Hex indices must be within +/-2^50.");
    }

    private static void ValidateWorld(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (world.Width <= 0 || world.Height <= 0 || (long)world.Width * world.Height > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(world), "World dimensions must define valid Int32 plot indices.");
    }

    private static void Finite(double value, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, "Must be finite.");
    }

    private static void Positive(double value, string name)
    {
        Finite(value, name);
        if (value <= 0) throw new ArgumentOutOfRangeException(name, "Must be positive.");
    }

    private static (double Left, double Right, double Bottom, double Top) View(
        double x, double y, double width, double height, double margin = 0)
    {
        Finite(x, nameof(x));
        Finite(y, nameof(y));
        Positive(width, nameof(width));
        Positive(height, nameof(height));
        double left = x - width / 2 - margin, right = x + width / 2 + margin;
        double bottom = y - height / 2 - margin, top = y + height / 2 + margin;
        Finite(left, nameof(x));
        Finite(right, nameof(x));
        Finite(bottom, nameof(y));
        Finite(top, nameof(y));
        if (left >= right || bottom >= top)
            throw new ArgumentOutOfRangeException(nameof(width), "View is too small to represent at this origin.");
        return (left, right, bottom, top);
    }

    private static double Mod(double value, double divisor)
    {
        double remainder = value % divisor;
        return remainder < 0 ? remainder + divisor : remainder;
    }

    private static uint Mix(uint value)
    {
        value ^= value >> 16;
        value = unchecked(value * 0x7feb352du);
        value ^= value >> 15;
        value = unchecked(value * 0x846ca68bu);
        return value ^ (value >> 16);
    }
}
