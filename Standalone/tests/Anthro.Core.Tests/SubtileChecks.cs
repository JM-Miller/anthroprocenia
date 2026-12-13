using System.Text.Json;
using Anthro.Core;

internal static class SubtileChecks
{
    public static void Run(Action<bool, string> check)
    {
        var world = new World
        {
            Width = 128, Height = 128, Seed = 7241,
            Tiles = Enumerable.Range(0, 128 * 128).Select(_ => new Tile { Terrain = Terrain.Grass }).ToArray(),
            Nations = [new Nation { Id = 0, Name = "The Hearths" }]
        };
        var larger = new World { Width = 249, Height = 249 };
        check(Math.Abs(SubtileGeometry.ParentWidthFeet(world) / SubtileGeometry.ParentWidthFeet(larger) -
            249d / 128) < 1e-10, "Parent distances follow map width instead of assigning every chart 100-mile hexes.");
        foreach (var scale in Enum.GetValues<SubtileScale>())
        {
            foreach (var coordinate in new (long Q, long R)[] { (0, 0), (-1024, 77), (123456, -54321) })
            {
                var center = SubtileGeometry.Center(scale, coordinate.Q, coordinate.R);
                var neighbor = SubtileGeometry.Center(scale, coordinate.Q + 1, coordinate.R);
                check(SubtileGeometry.CellAt(scale, center.XFeet, center.YFeet) == coordinate &&
                    Math.Abs(neighbor.XFeet - center.XFeet - SubtileGeometry.WidthsFeet[(int)scale]) < 1e-5,
                    $"{scale} hex picking round-trips signed distant coordinates and the exact across-flats distance.");
            }
        }
        foreach (int plot in new[] { 0, 127, 128, 128 * 64 + 82, 128 * 128 - 1 })
        {
            var center = SubtileGeometry.PlotCenter(world, plot);
            double span = world.Width * SubtileGeometry.ParentWidthFeet(world);
            check(SubtileGeometry.ParentPlot(world, center.XFeet, center.YFeet) == plot &&
                SubtileGeometry.ParentPlot(world, center.XFeet + span, center.YFeet) == plot &&
                SubtileGeometry.ParentPlot(world, center.XFeet - span, center.YFeet) == plot,
                $"Parent picking retains plot {plot} through both wrapped chart edges.");
        }
        double rootRadius = SubtileGeometry.ParentWidthFeet(world) / Math.Sqrt(3);
        check(SubtileGeometry.ParentPlot(world, 0, -rootRadius * 3) == -1 &&
            SubtileGeometry.ParentPlot(world, 0, world.Height * rootRadius * 2) == -1,
            "Subtile picking does not wrap across either pole.");
        const double stretch = 1.36, threshold = 760;
        check(SubtileGeometry.ChooseScale(48 / (52800 * stretch), stretch, threshold) == SubtileScale.TenMiles,
            "Entering a townscape begins with ten-mile cells.");
        for (int level = 1; level < 5; level++)
        {
            double boundary = threshold / (SubtileGeometry.WidthsFeet[level - 1] * stretch);
            check((int)SubtileGeometry.ChooseScale(boundary * .999, stretch, threshold) == level - 1 &&
                (int)SubtileGeometry.ChooseScale(boundary * 1.001, stretch, threshold) == level,
                $"Detail switches to {((SubtileScale)level)} only when the previous hex fills the view.");
        }
        var distant = SubtileGeometry.PlotCenter(world, 128 * 60 + 100);
        var cells = SubtileGeometry.VisibleCells(world, SubtileScale.FiveFeet,
            distant.XFeet + .125, distant.YFeet + .375, 90, 60).ToArray();
        check(cells.Length is > 100 and < 4096 && cells.Select(c => (c.Q, c.R)).Distinct().Count() == cells.Length &&
            cells.All(c => c.Scale == SubtileScale.FiveFeet && c.ParentPlot >= 0),
            "Distant five-foot views generate a bounded unique visible grid, not a planet-sized allocation.");
        check(new[] { (-44d, -29d), (44d, 29d), (0d, 0d) }.All(offset =>
        {
            var pick = SubtileGeometry.CellAt(SubtileScale.FiveFeet,
                distant.XFeet + .125 + offset.Item1, distant.YFeet + .375 + offset.Item2);
            return cells.Any(c => c.Q == pick.Q && c.R == pick.R);
        }), "Visible five-foot enumeration covers both viewport corners and the center.");
        bool rejected = false;
        try { SubtileGeometry.VisibleCells(world, SubtileScale.FiveFeet, 0, 0, 1_000_000, 1_000_000); }
        catch (ArgumentOutOfRangeException) { rejected = true; }
        check(rejected, "Unsafe subtile requests fail before allocating or partially enumerating a giant grid.");

        var city = new Settlement { Id = 1, Owner = 0, Plot = 128 * 60 + 100, Name = "First Hearth", Population = 3 };
        world.Settlements.Add(city);
        string before = JsonSerializer.Serialize(world);
        var parts = SubtileGeometry.TownscapeParts(world, distant.XFeet, distant.YFeet, 4000, 4000, 12).ToArray();
        check(parts.Count(p => p.Kind == "house") == 3 &&
            parts.All(p => p.Kind is not ("granary" or "market" or "heritage")),
            "Readonly townscapes have one dwelling per actual household and no unbuilt public projects.");
        check(parts.SequenceEqual(SubtileGeometry.TownscapeParts(world, distant.XFeet, distant.YFeet, 4000, 4000, 12)) &&
            JsonSerializer.Serialize(world) == before,
            "Townscape detail is deterministic and cannot mutate the campaign or economy.");
        city.Granary = city.Market = true;
        city.KitBuildings.Add(CivilizationCatalog.Eras[0].Civilizations[0].Id);
        parts = SubtileGeometry.TownscapeParts(world, distant.XFeet, distant.YFeet, 4000, 4000, 12).ToArray();
        check(parts.Count(p => p.Kind == "granary") == 1 && parts.Count(p => p.Kind == "market") == 1 &&
            parts.Count(p => p.Kind == "heritage") == 1,
            "Completed Granary, Market and heritage projects appear exactly once in their townscape.");
        city.Population++;
        check(SubtileGeometry.TownscapeParts(world, distant.XFeet, distant.YFeet, 4000, 4000, 12)
            .Count(p => p.Kind == "house") == 4, "Real population growth adds exactly one dwelling without stored child tiles.");
    }
}
