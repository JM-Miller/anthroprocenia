namespace Anthro.Core;

public sealed partial class Campaign
{

    private static int GeographicPlot(World world, double longitude, double latitude)
    {
        var(x, y) = EarthProjection.Project(longitude, latitude);
        return Math.Clamp((int)(y * world.Height), 0, world.Height - 1) * world.Width + Math.Clamp((int)(x * world.Width), 0, world.Width - 1);
    }

    private static List<int> ApproximatePath(World world, IEnumerable<int> controls)
    {
        var path = new List<int>();
        foreach (int goal in controls)
        {
            if (path.Count == 0)
            {
                path.Add(goal);
                continue;
            }

            int current = path[^1];
            int budget = world.Width + world.Height + 2;
            while (current != goal && budget-- > 0)
            {
                int next = world.Neighbors(current).MinBy(p => world.Distance(p, goal));
                if (world.Distance(next, goal) >= world.Distance(current, goal))
                    break;
                path.Add(next);
                current = next;
            }
        }

        return path;
    }

    private sealed record GeographicArea(string Id, string Name, double West, double East, double South, double North);

    private static void GenerateGeographicFeatures(World world)
    {
        string[] continents = ["North America", "South America", "Europe", "Africa", "Asia", "Oceania", "Antarctica"];
        var continentPlots = continents.Select(_ => new List<int>()).ToArray();
        GeographicArea[] regions = [new("n-america-west", "Western North America", -170, -105, 12, 73), new("n-america-east", "Eastern North America", -105, -30, 12, 85), new("s-america-north", "Northern South America", -83, -34, -15, 12), new("s-america-south", "Southern South America", -83, -34, -60, -15), new("europe-west", "Western Europe", -25, 16, 35, 72), new("europe-east", "Eastern Europe", 16, 45, 35, 72), new("africa-north", "Northern Africa", -20, 52, 15, 37), new("africa-central", "Central Africa", -20, 52, -15, 15), new("africa-south", "Southern Africa", 10, 52, -36, -15), new("asia-west", "Western Asia", 25, 65, 12, 42), new("asia-central", "Central Asia", 45, 100, 38, 58), new("asia-north", "Northern Asia", 45, 180, 58, 85), new("asia-south", "Southern Asia", 65, 100, 5, 38), new("asia-east", "Eastern Asia", 100, 150, 20, 58), new("asia-southeast", "Southeast Asia", 95, 155, -11, 20), new("australia", "Australia", 110, 155, -45, -11), new("pacific-islands", "Pacific Islands", 155, 180, -55, 20), new("antarctic", "Antarctic Interior", -180, 180, -90, -60)];
        GeographicArea[] subregions = [new("alaska", "Alaska", -170, -130, 54, 72), new("great-plains", "Great Plains", -112, -94, 29, 55), new("mesoamerica", "Mesoamerica", -105, -77, 7, 24), new("amazon", "Amazon Basin", -78, -47, -15, 5), new("patagonia", "Patagonia", -76, -63, -56, -39), new("iberia", "Iberia", -10, 4, 36, 44), new("scandinavia", "Scandinavia", 4, 32, 55, 72), new("balkans", "Balkans", 13, 30, 36, 47), new("sahara", "Sahara", -17, 35, 16, 31), new("nile-valley", "Nile Valley", 29, 35, 10, 31), new("congo", "Congo Basin", 12, 31, -10, 5), new("ethiopian-highlands", "Ethiopian Highlands", 35, 43, 4, 16), new("arabia", "Arabian Peninsula", 35, 60, 12, 32), new("iran", "Iranian Plateau", 44, 64, 25, 40), new("ganges", "Ganges Plain", 75, 92, 22, 30), new("deccan", "Deccan Plateau", 73, 82, 8, 22), new("tibet", "Tibetan Plateau", 78, 100, 28, 37), new("north-china", "North China Plain", 110, 122, 32, 41), new("mekong", "Mekong Basin", 99, 108, 9, 25), new("outback", "Australian Interior", 120, 142, -31, -18)];
        for (int p = 0; p < world.Tiles.Length; p++)
        {
            if (!world.Tiles[p].IsLand)
                continue;
            var(lon, lat) = EarthProjection.Unproject((p % world.Width + .5) / world.Width, (p / world.Width + .5) / world.Height);
            int continent = lat < -60 ? 6 : lon < -30 ? (lat >= 12 ? 0 : 1) : lon > 110 && lat < -10 ? 5 : lon >= -20 && lon < 53 && lat < 37 && lat > -36 ? 3 : lon < 45 && lat >= 35 ? 2 : 4;
            continentPlots[continent].Add(p);
        }

        void Anchor(string id, string name, MapFeatureKind kind, double lon, double lat, KitBonus? bonus = null)
        {
            int plot = GeographicPlot(world, lon, lat);
            bool land = kind is not MapFeatureKind.Water;
            // Earthlike coastlines are generated; use the nearest matching tile, not a fictional water wonder.
            if (world.Tiles[plot].IsLand != land)
            {
                int nearest = -1, distance = int.MaxValue;
                for (int p = 0; p < world.Tiles.Length; p++)
                {
                    if (world.Tiles[p].IsLand != land)
                        continue;
                    int candidate = world.Distance(p, plot);
                    if (candidate < distance)
                    {
                        nearest = p;
                        distance = candidate;
                    }
                }

                if (nearest < 0)
                    return;
                plot = nearest;
            }

            world.Features.Add(new MapFeature { Id = id, Name = name, Kind = kind, Plot = plot, Bonus = bonus ?? new() });
        }

        GeographicArea[] islands = [new("greenland", "Greenland", -74, -12, 59, 85), new("britain", "Great Britain", -8, 2, 50, 59), new("madagascar", "Madagascar", 43, 51, -26, -11), new("japan", "Japanese Islands", 129, 146, 30, 46), new("new-guinea", "New Guinea", 130, 151, -11, 0), new("new-zealand", "New Zealand", 165, 179, -48, -34)];
        foreach (var island in islands)
        {
            var members = new List<int>();
            for (int p = 0; p < world.Tiles.Length; p++)
            {
                if (!world.Tiles[p].IsLand)
                    continue;
                var(lon, lat) = EarthProjection.Unproject((p % world.Width + .5) / world.Width, (p / world.Width + .5) / world.Height);
                if (InArea(island, lon, lat))
                    members.Add(p);
            }

            AddMembership(world, island.Id, island.Name, MapFeatureKind.Island, members);
        }

        Anchor("atlantic", "Atlantic Ocean", MapFeatureKind.Water, -35, 10);
        Anchor("pacific", "Pacific Ocean", MapFeatureKind.Water, -150, 5);
        Anchor("indian", "Indian Ocean", MapFeatureKind.Water, 76, -22);
        Anchor("arctic", "Arctic Ocean", MapFeatureKind.Water, 0, 85);
        Anchor("southern-ocean", "Southern Ocean", MapFeatureKind.Water, 45, -58);
        Anchor("mediterranean", "Mediterranean Sea", MapFeatureKind.Water, 18, 35);
        Anchor("caribbean", "Caribbean Sea", MapFeatureKind.Water, -75, 16);
        Anchor("himalaya", "Himalaya", MapFeatureKind.Mountain, 85, 29);
        Anchor("andes", "Andes", MapFeatureKind.Mountain, -70, -23);
        Anchor("rockies", "Rocky Mountains", MapFeatureKind.Mountain, -112, 45);
        Anchor("alps", "Alps", MapFeatureKind.Mountain, 10, 46);
        Anchor("atlas", "Atlas Mountains", MapFeatureKind.Mountain, -5, 32);
        Anchor("urals", "Ural Mountains", MapFeatureKind.Mountain, 60, 58);
        Anchor("everest", "Mount Everest", MapFeatureKind.NaturalWonder, 86.9, 28, new(Science: 2));
        Anchor("kilimanjaro", "Kilimanjaro", MapFeatureKind.NaturalWonder, 37.4, -3.1, new(Food: 1, Science: 1));
        Anchor("grand-canyon", "Grand Canyon", MapFeatureKind.NaturalWonder, -112.1, 36.1, new(Gold: 1, Science: 1));
        Anchor("uluru", "Uluru", MapFeatureKind.NaturalWonder, 131, -25.3, new(Gold: 1, Science: 1));
        Anchor("iguazu", "Iguazu Falls", MapFeatureKind.NaturalWonder, -54.4, -25.7, new(Food: 1, Production: 1));
        Anchor("baikal", "Lake Baikal", MapFeatureKind.NaturalWonder, 108, 53.5, new(Food: 1, Science: 1));
        void River(string id, string name, params (double Lon, double Lat)[] points)
        {
            var path = ApproximatePath(world, points.Select(p => GeographicPlot(world, p.Lon, p.Lat)));
            if (path.Count == 0)
                return;
            world.Features.Add(new MapFeature { Id = id, Name = name, Kind = MapFeatureKind.River, Plot = path[path.Count / 2], Plots = path });
        }

        River("nile", "Nile", (33, -1), (31, 10), (32, 20), (31, 30));
        River("amazon-river", "Amazon", (-73, -4), (-65, -4), (-55, -2), (-49, -1));
        River("mississippi", "Mississippi", (-95, 47), (-91, 40), (-90, 34), (-89, 29));
        River("yangtze", "Yangtze", (91, 33), (103, 29), (112, 30), (121, 32));
        River("ganges-river", "Ganges", (79, 30), (82, 26), (88, 25), (90, 23));
        River("danube", "Danube", (8, 48), (16, 48), (21, 45), (29, 45));
        River("congo-river", "Congo", (27, -11), (26, 0), (19, 1), (12, -6));
        River("mekong-river", "Mekong", (94, 33), (100, 23), (103, 18), (106, 10));
        River("tigris", "Tigris", (39, 38), (43, 35), (45, 32), (48, 30));
        River("indus", "Indus", (81, 32), (74, 35), (70, 29), (67, 24));
        GenerateGeographicHierarchy(world, continents, continentPlots, regions, subregions);
    }

    private static bool InArea(GeographicArea area, double lon, double lat) => lon >= area.West && lon < area.East && lat >= area.South && lat < area.North;

    private static void AddMembership(World world, string id, string name, MapFeatureKind kind, List<int> plots)
    {
        if (plots.Count > 0)
            world.Features.Add(new MapFeature { Id = id, Name = name, Kind = kind, Plot = plots[plots.Count / 2], Plots = plots });
    }

    private static void GenerateResources(World world)
    {
        int[] land = Enumerable.Range(0, world.Tiles.Length).Where(p => world.Tiles[p].IsLand && world.Tiles[p].Terrain is not (Terrain.Snow or Terrain.Mountain)).OrderBy(p => SystemsHash(world.Seed, p, 73)).ThenBy(p => p).ToArray();
        var wonders = world.Features.Where(f => f.Kind == MapFeatureKind.NaturalWonder).Select(f => f.Plot).ToHashSet();
        foreach (int plot in land.Where(p => !wonders.Contains(p)).Take(Math.Min(MaximumResources, Math.Max(1, land.Length / 35))))
        {
            var(name, bonus) = world.Tiles[plot].Terrain switch
            {
                Terrain.Grass or Terrain.Plains or Terrain.Marsh => ("Grain", new KitBonus(Food: 1)),
                Terrain.Forest or Terrain.Jungle => ("Timber", new KitBonus(Production: 1)),
                Terrain.Hills => ("Copper", new KitBonus(Production: 1, Gold: 1)),
                Terrain.Desert => ("Salt", new KitBonus(Gold: 1)),
                _ => ("Medicinal plants", new KitBonus(Science: 1))};
            world.Features.Add(new MapFeature { Id = $"resource-{plot}", Name = name, Kind = MapFeatureKind.Resource, Plot = plot, Bonus = bonus });
        }
    }
}
