using Anthro.Core;
using System.Text.Json;

internal static class ProjectedMapChecks
{
    public static void Run(Action<bool, string> check)
    {
        var geographicCampaign = Campaign.Create(7241, MapKind.FullScaleEarth, players: 2, foundersOnly: true);
        var geographic = geographicCampaign.State;
        var features = geographic.Features.ToDictionary(f => f.Id);
        foreach (var kind in new[] { MapFeatureKind.Continent, MapFeatureKind.Subcontinent, MapFeatureKind.Region, MapFeatureKind.Subregion })
        {
            var counts = new int[geographic.Tiles.Length];
            foreach (var division in geographic.Features.Where(f => f.Kind == kind))
                foreach (int plot in division.Plots) counts[plot]++;
            check(counts.All(n => n == 1), $"{kind} membership covers each land and ocean tile exactly once.");
        }
        check(geographic.Features.Where(f => f.Kind is MapFeatureKind.Subcontinent or MapFeatureKind.Region or MapFeatureKind.Subregion)
            .All(f => features.TryGetValue(f.ParentId, out var parent) && f.Plots.All(parent.Plots.ToHashSet().Contains)),
            "Every geographic child lies wholly within its named parent.");
        Campaign.ValidateWorldSystems(geographic);
        var flat = new World { Width = geographic.Width, Height = geographic.Height, Map = geographic.Map,
            Seed = geographic.Seed, SystemsEnabled = true, Tiles = geographic.Tiles.Select(t => new Tile
            {
                Terrain = t.Terrain is Terrain.Mountain or Terrain.Hills ? Terrain.Grass : t.Terrain
            }).ToArray() };
        Campaign.UpgradeGeographicHierarchy(flat);
        check(geographic.Features.Where(f => f.Kind == MapFeatureKind.Region).Any(f =>
            !f.Plots.SequenceEqual(flat.Features.Single(g => g.Id == f.Id).Plots)),
            "Geographic divisions respond to mountain/highland barriers instead of fixed latitude/longitude cutoffs.");
        var child = geographic.Features.First(f => f.Kind == MapFeatureKind.Subregion);
        string parentId = child.ParentId;
        child.ParentId = "missing-parent";
        bool badParent = false;
        try { Campaign.ValidateWorldSystems(geographic); }
        catch (InvalidDataException) { badParent = true; }
        child.ParentId = parentId;
        check(badParent, "Invalid geographic parents are rejected rather than silently leaving orphaned divisions.");
        string political = JsonSerializer.Serialize(new { geographic.Units, geographic.Settlements, geographic.TileOwners, geographic.Nations });
        geographic.Features.RemoveAll(f => f.Kind == MapFeatureKind.Subcontinent);
        Campaign.UpgradeGeographicHierarchy(geographic);
        check(political == JsonSerializer.Serialize(new { geographic.Units, geographic.Settlements, geographic.TileOwners, geographic.Nations }),
            "Upgrading geographic hierarchy preserves all political ownership, companies and settlements.");
        Campaign.ValidateWorldSystems(geographic);
        geographic.FogOfWarEnabled = false;
        string archive = Path.Combine(Path.GetTempPath(), $"anthro-geography-{Guid.NewGuid():N}.json");
        try
        {
            foreach (var snapshot in geographicCampaign.History) snapshot.FogOfWarEnabled = false;
            SaveGame.Write(geographicCampaign, archive);
            var restored = SaveGame.Read(archive);
            check(!restored.State.FogOfWarEnabled && restored.State.Features.Any(f => f.Kind == MapFeatureKind.Subcontinent),
                "Complete geographic hierarchy and the campaign's fog choice survive archive round trips.");
        }
        finally { if (File.Exists(archive)) File.Delete(archive); }
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            @"..\..\..\..\..\src\Anthro.Client.Xna\Assets\Maps\EarthVisualHexes.bin"));
        using var stream = File.OpenRead(path);
        var map = ProjectedHexMap.Read(stream);
        check(stream.Length < 8_000_000, "The 620-million-cell visual geography uses less than 8 MB of sparse data.");
        Terrain At(double longitude, double latitude)
        {
            var point = EarthProjection.Project(longitude, latitude);
            return map.Sample(point.X, point.Y);
        }
        check(At(-105, 39.7) is not Terrain.Ocean && At(-140, 0) == Terrain.Ocean &&
            At(-87, 44) == Terrain.Ocean, "Projected fine geography distinguishes continental land, Pacific water and Lake Michigan.");
        var world = new World { Width = 249, Height = 249, Map = MapKind.FullScaleEarth,
            Tiles = Enumerable.Range(0, 249 * 249).Select(_ => new Tile { Terrain = Terrain.Grass }).ToArray() };
        string before = JsonSerializer.Serialize(world);
        double parent = SubtileGeometry.ParentWidthFeet(world), mile = ProjectedHexMap.WidthFeet(world);
        var point = EarthProjection.Project(-123, 38);
        double x = -parent / 2 + point.X * parent * world.Width;
        double y = -parent * Math.Sqrt(3) / 4 + point.Y * parent * world.Height * Math.Sqrt(3) / 2;
        var cells = map.VisibleCells(world, x, y, mile * 80, mile * 50).ToArray();
        check(Math.Abs(mile / 5280 - 1) < .001 && cells.Length is > 1000 and < 8192 &&
            cells.Any(c => c.Terrain == Terrain.Ocean) && cells.Any(c => c.Terrain != Terrain.Ocean),
            "Close coastal views enumerate bounded nominal one-mile hexes on both sides of the projected coastline.");
        check(cells.All(c => map.AtFeet(world, c.XFeet, c.YFeet) == c.Terrain &&
            c.ParentPlot == SubtileGeometry.ParentPlot(world, c.XFeet, c.YFeet)) &&
            JsonSerializer.Serialize(world) == before && world.Tiles.Length == 249 * 249,
            "Fine geographic sampling preserves the original gameplay grid, picking and world state.");
        check(cells.All(c => map.TerrainAt(c.Column + ProjectedHexMap.Dimension, c.Row) == c.Terrain),
            "Projected visual geography wraps across the dateline without changing its terrain.");
        check(cells.All(c => map.CellAtFeet(world, c.XFeet, c.YFeet) == c),
            "Fine political sampling uses the same cell centers, terrain and parent ownership as the visible mesh.");
        bool connected = true;
        foreach (long row in new[] { 80L, 81L })
            for (int direction = 0; direction < 6; direction++)
            {
                var neighbor = ProjectedHexMap.Neighbor(100, row, direction);
                var a = map.Cell(world, 100, row);
                var b = map.Cell(world, neighbor.Column, neighbor.Row);
                double dx = b.XFeet - a.XFeet, dy = b.YFeet - a.YFeet;
                bool reciprocal = Enumerable.Range(0, 6).Any(d =>
                    ProjectedHexMap.Neighbor(neighbor.Column, neighbor.Row, d) == (100, row));
                connected &= reciprocal && Math.Abs((dx * dx + dy * dy) / (mile * mile) - 1) < 1e-8;
            }
        check(connected && JsonSerializer.Serialize(world) == before,
            "Fine borders have six reciprocal shared-edge neighbors on odd/even rows without modifying the gameplay grid.");
        var rectangular = new World { Width = 192, Height = 128, Map = MapKind.Earthlike };
        double rectParent = SubtileGeometry.ParentWidthFeet(rectangular);
        var rectCells = map.VisibleCells(rectangular,
            -rectParent / 2 + point.X * rectParent * rectangular.Width,
            -rectParent * Math.Sqrt(3) / 4 + point.Y * rectParent * rectangular.Height * Math.Sqrt(3) / 2,
            mile * 40, mile * 30).ToArray();
        check(rectCells.Length < 8192 && rectCells.All(c => map.AtFeet(rectangular, c.XFeet, c.YFeet) == c.Terrain),
            "Rectangular Earthlike charts retain the same projected fine lattice and parent coordinate mapping.");
        bool rejected = false;
        try { _ = map.VisibleCells(world, x, y, mile * 1000, mile * 1000); }
        catch (ArgumentOutOfRangeException) { rejected = true; }
        check(rejected, "Oversized fine-grid viewports fail before generating a planet-sized mesh.");
        var extents = new HistoricalExtentCatalog(Path.Combine(Path.GetDirectoryName(path)!, "..", "Civilizations", "Extents"));
        check(extents.Entries.All(e => e.Value.Kind == "Unavailable" ? extents.ReadMask(e.Key).Length == 0 :
            extents.ReadMask(e.Key).Length == HistoricalExtentCatalog.Width * HistoricalExtentCatalog.Height),
            "Every kit has an integrity-checked sourced mask or an explicit unavailable state, without loading a world-sized atlas.");
        bool Inside(string id, double longitude, double latitude)
        {
            var location = EarthProjection.Project(longitude, latitude);
            byte[] mask = extents.ReadMask(id);
            return mask[(int)(location.Y * HistoricalExtentCatalog.Height) * HistoricalExtentCatalog.Width +
                (int)(location.X * HistoricalExtentCatalog.Width)] > 0;
        }
        check(extents.Entries["e2-romans"].PeakYear is < -449 &&
            Inside("e2-romans", 12.5, 41.9) && !Inside("e2-romans", 23.7, 38),
            "Rome's early-classical chart shows its dated local territory, not the later imperial maximum.");
        check(Inside("e5-inca", -75, -14) && !Inside("e5-inca", 12.5, 41.9) &&
            Inside("e8-soviets", 37.6, 55.8) && !Inside("e8-soviets", 2.3, 48.9),
            "Inca and Soviet charts contain their actual sourced continental polygons rather than homeland-radius circles.");
        check(extents.Entries["e5-kainenkehaka"].Kind == "Culture" &&
            extents.Entries["e5-kainenkehaka"].PeakYear is null &&
            extents.Entries["e5-kainenkehaka"].Caption.Contains("Undated") &&
            Inside("e5-kainenkehaka", -74, 45),
            "Mohawk artwork uses a sourced, clearly undated cultural range, not the entire confederacy's state territory.");
        check(extents.Entries["e5-silla"].Kind == "Unavailable" && extents.Entries["e6-qin"].Kind == "Unavailable" &&
            extents.Entries["e5-silla"].Caption.Contains("No dated extent"),
            "Anachronistic kits explicitly lack dated geography instead of receiving out-of-era or invented borders.");
        check(Inside("e8-taiwanese", 120.8, 24.1) && !Inside("e8-taiwanese", 116.4, 39.9),
            "Taiwan's chart excludes the earlier mainland Republic of China.");
    }
}
