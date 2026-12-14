namespace Anthro.Client;

internal readonly record struct MapLetter(string Text, double X, double Y, double Angle,
    double ScaleX, double ScaleY, double Advance)
{
    internal (double X, double Y)[] Corners(double padding = 2, double height = 25)
    {
        double c = Math.Cos(Angle), s = Math.Sin(Angle), ox = X, oy = Y;
        (double X, double Y) Point(double x, double y) => (ox + x * c - y * s, oy + x * s + y * c);
        return [Point(-padding, -4 * ScaleY - padding), Point(Advance * ScaleX + padding, -4 * ScaleY - padding),
            Point(Advance * ScaleX + padding, height * ScaleY + padding), Point(-padding, height * ScaleY + padding)];
    }

    internal bool Contains(double x, double y)
    {
        double dx = x - X, dy = y - Y, c = Math.Cos(Angle), s = Math.Sin(Angle);
        double lx = dx * c + dy * s, ly = -dx * s + dy * c;
        return lx >= -2 && lx <= Advance * ScaleX + 2 && ly >= -4 * ScaleY - 2 && ly <= 25 * ScaleY + 2;
    }
}

internal static class CountryLettering
{
    internal static MapLetter[] FitToTerritory(MapLetter[] letters, Func<MapLetter, bool> contains)
    {
        if (letters.Length == 0) return [];
        var corners = letters.SelectMany(letter => letter.Corners()).ToArray();
        double cx = (corners.Min(p => p.X) + corners.Max(p => p.X)) / 2;
        double cy = (corners.Min(p => p.Y) + corners.Max(p => p.Y)) / 2;
        double minimum = Math.Min(1, .35 / letters.Max(letter => letter.ScaleY));
        MapLetter[] At(double factor) => letters.Select(letter => letter with
        {
            X = (letter.X - cx) * factor, Y = (letter.Y - cy) * factor,
            ScaleX = letter.ScaleX * factor, ScaleY = letter.ScaleY * factor
        }).ToArray();
        double previous = 1;
        for (double factor = 1; ; factor = Math.Max(minimum, factor * .85))
        {
            var candidate = At(factor);
            if (candidate.All(contains))
            {
                double low = factor, high = previous;
                for (int step = 0; step < 8; step++)
                {
                    double middle = (low + high) / 2;
                    var larger = At(middle);
                    if (larger.All(contains)) { low = middle; candidate = larger; }
                    else high = middle;
                }
                return candidate;
            }
            if (factor == minimum) return [];
            previous = factor;
        }
    }

    internal static MapLetter[] ProminentLayout(string name, Func<string, double> measure,
        IReadOnlyList<(double X, double Y)> territory, double area, bool arched)
    {
        if (territory.Count < 4 || area < 160) return [];
        double natural = measure(name);
        if (natural <= 0) return [];
        double xx = territory.Sum(p => p.X * p.X), yy = territory.Sum(p => p.Y * p.Y);
        double xy = territory.Sum(p => p.X * p.Y);
        double angle = Math.Clamp(.5 * Math.Atan2(2 * xy, xx - yy), -Math.PI / 6, Math.PI / 6);
        double c = Math.Cos(angle), s = Math.Sin(angle);
        double extent = territory.Max(p => p.X * c + p.Y * s) - territory.Min(p => p.X * c + p.Y * s);
        string[] lines = [name];
        int[] spaces = Enumerable.Range(1, Math.Max(0, name.Length - 1)).Where(i => name[i] == ' ').ToArray();
        if (spaces.Length > 0 && (natural > extent || name.Length > 24))
        {
            int split = spaces.MinBy(i => Math.Abs(measure(name[..i]) - measure(name[(i + 1)..])));
            lines = [name[..split], name[(split + 1)..]];
        }
        double longest = lines.Max(measure);
        double scale = Math.Clamp(Math.Sqrt(area / (longest * 29 * lines.Length)) * .85, 2.2, 4.2);
        double width = Math.Clamp(extent * .9, longest * scale, longest * scale * 1.7);
        return Layout(lines, measure, width, scale, angle, arched ? Math.Clamp(width * .09, 12, 42) : 0);
    }

    internal static MapLetter[] Layout(IReadOnlyList<string> lines, Func<string, double> measure,
        double width, double scale, double angle, double arch)
    {
        if (lines.Count is < 1 or > 2 || width <= 0 || scale <= 0 ||
            !double.IsFinite(width + scale + angle + arch))
            throw new ArgumentException("Country lettering needs one or two lines and finite positive dimensions.");
        var metrics = lines.Select(line => line.EnumerateRunes().Select(r => r.ToString()).ToArray()).ToArray();
        var widths = metrics.Select(line => line.Select(measure).ToArray()).ToArray();
        double longest = widths.Max(row => row.Sum());
        if (widths.Any(row => row.Sum() <= 0)) throw new ArgumentException("Country lines must contain lettering.");
        List<MapLetter> result = [];
        double c = Math.Cos(angle), s = Math.Sin(angle);
        for (int row = 0; row < lines.Count; row++)
        {
            double natural = widths[row].Sum(), target = width * Math.Sqrt(natural / longest);
            double sx = Math.Min(scale, target / natural);
            double gap = metrics[row].Length < 2 ? 0 : (target - natural * sx) / (metrics[row].Length - 1);
            double x = -target / 2;
            for (int i = 0; i < metrics[row].Length; i++)
            {
                double glyphWidth = widths[row][i] * sx;
                double center = x + glyphWidth / 2, t = center / target;
                double y = (row - (lines.Count - 1) / 2d) * 29 * scale - arch * (1 - 4 * t * t);
                double tangent = Math.Atan(8 * arch * center / (target * target));
                double theta = angle + tangent;
                double ax = center * c - y * s - glyphWidth / 2 * Math.Cos(theta);
                double ay = center * s + y * c - glyphWidth / 2 * Math.Sin(theta);
                if (!string.IsNullOrWhiteSpace(metrics[row][i]))
                    result.Add(new(metrics[row][i], ax, ay, theta, sx, scale, widths[row][i]));
                x += glyphWidth + gap;
            }
        }
        return result.ToArray();
    }
}
