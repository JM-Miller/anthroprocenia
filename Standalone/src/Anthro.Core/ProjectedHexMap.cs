namespace Anthro.Core;

public readonly record struct ProjectedHexCell(long Column, long Row, double XFeet, double YFeet, int ParentPlot, Terrain Terrain);

/// <summary>Sparse, read-only geographic detail. Never creates or replaces gameplay tiles.</summary>
public sealed class ProjectedHexMap
{
    public const int Dimension = 24900;
    private readonly record struct Run(ushort Start, ushort Length, Terrain Terrain);
    private readonly Run[][] rows;
    private ProjectedHexMap(Run[][] rows) => this.rows = rows;

    public static ProjectedHexMap Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (new string(reader.ReadChars(4)) != "AHX1" ||
            reader.ReadUInt32() != Dimension || reader.ReadUInt32() != Dimension)
            throw new InvalidDataException("Unsupported projected hex geography.");
        var rows = new Run[Dimension][];
        int total = 0;
        for (int row = 0; row < Dimension; row++)
        {
            int count = reader.ReadUInt16();
            total += count;
            if (count > 4096 || total > 2_000_000)
                throw new InvalidDataException("Projected geography exceeds its sparse storage budget.");
            var runs = new Run[count];
            int end = 0;
            for (int i = 0; i < count; i++)
            {
                ushort start = reader.ReadUInt16(), length = reader.ReadUInt16();
                var terrain = (Terrain)reader.ReadByte();
                if (start < end || length == 0 || start + length > Dimension ||
                    !Enum.IsDefined(terrain) || terrain is Terrain.Ocean or Terrain.Coast)
                    throw new InvalidDataException("Invalid projected land span.");
                runs[i] = new(start, length, terrain);
                end = start + length;
            }
            rows[row] = runs;
        }
        if (reader.BaseStream.ReadByte() != -1)
            throw new InvalidDataException("Unexpected trailing projected geography.");
        return new(rows);
    }

    public Terrain TerrainAt(long column, long row)
    {
        if (row < 0 || row >= Dimension) return Terrain.Ocean;
        column = (column % Dimension + Dimension) % Dimension;
        var spans = rows[row];
        int first = 0, last = spans.Length - 1;
        while (first <= last)
        {
            int middle = first + (last - first) / 2;
            var span = spans[middle];
            if (column < span.Start) last = middle - 1;
            else if (column >= span.Start + span.Length) first = middle + 1;
            else return span.Terrain;
        }
        return Terrain.Ocean;
    }

    public Terrain Sample(double x, double y)
    {
        var (column, row) = Coordinates(x, y);
        return TerrainAt(column, row);
    }

    private static (long Column, long Row) Coordinates(double x, double y)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y))
            throw new ArgumentOutOfRangeException(nameof(x), "Projected coordinates must be finite.");
        if (y < 0 || y > 1) return (0, -1);
        x -= Math.Floor(x);
        double r = y * Dimension - .5, q = x * Dimension - .5 - r / 2;
        double cubeY = -q - r;
        long iq = (long)Math.Round(q), ir = (long)Math.Round(r), iy = (long)Math.Round(cubeY);
        double dq = Math.Abs(iq - q), dr = Math.Abs(ir - r), dy = Math.Abs(iy - cubeY);
        if (dq > dr && dq > dy) iq = -ir - iy;
        else if (dr > dy) ir = -iq - iy;
        return (iq + (ir - (ir & 1)) / 2, ir);
    }

    public static double WidthFeet(World world) => SubtileGeometry.ParentWidthFeet(world) * world.Width / Dimension;

    public Terrain AtFeet(World world, double xFeet, double yFeet)
    {
        double parent = SubtileGeometry.ParentWidthFeet(world);
        return Sample((xFeet + parent / 2) / (parent * world.Width),
            (yFeet + parent * Math.Sqrt(3) / 4) / (parent * Math.Sqrt(3) / 2 * world.Height));
    }

    public ProjectedHexCell CellAtFeet(World world, double xFeet, double yFeet)
    {
        double parent = SubtileGeometry.ParentWidthFeet(world);
        var (column, row) = Coordinates((xFeet + parent / 2) / (parent * world.Width),
            (yFeet + parent * Math.Sqrt(3) / 4) / (parent * Math.Sqrt(3) / 2 * world.Height));
        return Cell(world, column, row);
    }

    public ProjectedHexCell Cell(World world, long column, long row)
    {
        double parent = SubtileGeometry.ParentWidthFeet(world), width = WidthFeet(world);
        double step = width * Math.Sqrt(3) / 2 * world.Height / world.Width;
        double x = -parent / 2 + (column + .5 + (row & 1) / 2d) * width;
        double y = -parent * Math.Sqrt(3) / 4 + (row + .5) * step;
        return new(column, row, x, y, SubtileGeometry.ParentPlot(world, x, y), TerrainAt(column, row));
    }

    public static (long Column, long Row) Neighbor(long column, long row, int direction) => direction switch
    {
        0 => (column + 1, row), 1 => (column - 1, row),
        2 => (column + (row & 1), row - 1), 3 => (column + (row & 1) - 1, row - 1),
        4 => (column + (row & 1), row + 1), 5 => (column + (row & 1) - 1, row + 1),
        _ => throw new ArgumentOutOfRangeException(nameof(direction))
    };

    public IEnumerable<ProjectedHexCell> VisibleCells(World world, double xFeet, double yFeet, double widthFeet, double heightFeet)
    {
        if (!double.IsFinite(xFeet) || !double.IsFinite(yFeet) || !double.IsFinite(widthFeet) ||
            !double.IsFinite(heightFeet) || widthFeet <= 0 || heightFeet <= 0)
            throw new ArgumentOutOfRangeException(nameof(widthFeet), "Use a finite positive projected viewport.");
        double parent = SubtileGeometry.ParentWidthFeet(world), width = WidthFeet(world);
        double step = width * Math.Sqrt(3) / 2 * world.Height / world.Width;
        if (Math.Abs(xFeet) > 1e15 || Math.Abs(yFeet) > 1e15 || widthFeet / width > 8190 || heightFeet / step > 8190)
            throw new ArgumentOutOfRangeException(nameof(widthFeet), "Projected viewport exceeds safe hex coordinates.");
        double ox = -parent / 2, oy = -parent * Math.Sqrt(3) / 4;
        long firstRow = (long)Math.Floor((yFeet - heightFeet / 2 - oy) / step - .5) - 1;
        long lastRow = (long)Math.Ceiling((yFeet + heightFeet / 2 - oy) / step - .5) + 1;
        long columns = (long)Math.Ceiling(widthFeet / width) + 5;
        if (lastRow - firstRow > 8192 || columns > 8192 || (lastRow - firstRow + 1) * columns > 8192)
            throw new ArgumentOutOfRangeException(nameof(widthFeet), "Projected viewport exceeds 8192 visible hex candidates.");
        return Enumerate();

        IEnumerable<ProjectedHexCell> Enumerate()
        {
            for (long row = Math.Max(0, firstRow); row <= Math.Min(Dimension - 1, lastRow); row++)
            {
                double shift = .5 + (row & 1) / 2d;
                long first = (long)Math.Floor((xFeet - widthFeet / 2 - ox) / width - shift) - 1;
                long last = (long)Math.Ceiling((xFeet + widthFeet / 2 - ox) / width - shift) + 1;
                for (long column = first; column <= last; column++)
                {
                    double x = ox + (column + shift) * width, y = oy + (row + .5) * step;
                    yield return new(column, row, x, y, SubtileGeometry.ParentPlot(world, x, y), TerrainAt(column, row));
                }
            }
        }
    }
}
