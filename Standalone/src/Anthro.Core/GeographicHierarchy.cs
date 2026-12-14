namespace Anthro.Core;

public sealed partial class Campaign
{
    public static void UpgradeGeographicHierarchy(World world)
    {
        if (!world.SystemsEnabled || world.Features.Any(f => f.Kind == MapFeatureKind.Subcontinent)) return;
        var geography = new World { Width = world.Width, Height = world.Height, Map = world.Map,
            Seed = world.Seed, Tiles = world.Tiles };
        GenerateGeographicFeatures(geography);
        world.Features.RemoveAll(f => f.Kind is MapFeatureKind.Continent or MapFeatureKind.Region or MapFeatureKind.Subregion);
        world.Features.AddRange(geography.Features.Where(f =>
            f.Kind is MapFeatureKind.Continent or MapFeatureKind.Subcontinent or MapFeatureKind.Region or MapFeatureKind.Subregion));
    }

    private static void GenerateGeographicHierarchy(World world, string[] continentNames,
        List<int>[] continentLand, GeographicArea[] regions, GeographicArea[] subregions)
    {
        var continents = Enumerable.Repeat(-1, world.Tiles.Length).ToArray();
        var coastQueue = new Queue<int>();
        for (int i = 0; i < continentLand.Length; i++)
            foreach (int plot in continentLand[i])
            {
                continents[plot] = i;
                coastQueue.Enqueue(plot);
            }
        if (coastQueue.Count == 0) throw new InvalidDataException("Geography requires at least one land tile.");
        while (coastQueue.TryDequeue(out int plot))
            foreach (int other in world.Neighbors(plot))
                if (continents[other] < 0)
                {
                    continents[other] = continents[plot];
                    coastQueue.Enqueue(other);
                }
        int[] regionContinents = [0, 0, 1, 1, 2, 2, 3, 3, 3, 4, 4, 4, 4, 4, 4, 5, 5, 6];
        int[] regionGroups = [0, 0, 1, 1, 2, 2, 3, 4, 4, 5, 6, 6, 7, 8, 9, 10, 11, 12];
        string[] groupNames = ["Northern America", "South America", "Europe", "North Africa",
            "Sub-Saharan Africa", "Western Asia", "Inner Asia", "Indian Subcontinent",
            "East Asia", "Southeast Asia", "Australasia", "Pacific Islands", "Antarctica"];
        int[] groupContinents = [0, 1, 2, 3, 3, 4, 4, 4, 4, 4, 5, 5, 6];
        var regionSeeds = Seeds(regions, continents, regionContinents);
        int[] regionOwners = Flood(regions.Length, regionSeeds, continents, regionContinents);
        for (int i = 0; i < continentNames.Length; i++)
            Add($"continent-{i}", continentNames[i], MapFeatureKind.Continent, "", Members(continents, i));
        for (int i = 0; i < groupNames.Length; i++)
            Add($"subcontinent-{i}", groupNames[i], MapFeatureKind.Subcontinent, $"continent-{groupContinents[i]}",
                Enumerable.Range(0, regionOwners.Length).Where(p => regionGroups[regionOwners[p]] == i).ToList());
        for (int i = 0; i < regions.Length; i++)
            Add(regions[i].Id, regions[i].Name, MapFeatureKind.Region, $"subcontinent-{regionGroups[i]}", Members(regionOwners, i));

        var childAreas = subregions.ToList();
        var childParents = subregions.Select(area =>
        {
            int center = GeographicPlot(world, (area.West + area.East) / 2, (area.South + area.North) / 2);
            return regionOwners[center];
        }).ToList();
        string[] interiors = ["Cordillera", "Laurentia", "Guiana", "Pampas", "Atlantic Europe",
            "Sarmatia", "Maghreb", "Equatorial Africa", "Southern Africa", "Levant", "Transoxiana",
            "Siberia", "Hindustan", "Manchuria", "Sundaland", "Australian Interior",
            "Polynesia", "Antarctic Interior"];
        for (int i = 0; i < regions.Length; i++)
        {
            if (!regionOwners.Contains(i)) continue;
            childAreas.Add(regions[i] with { Id = regions[i].Id + "-interior", Name = interiors[i] });
            childParents.Add(i);
        }
        int[] childSeeds = Seeds(childAreas.ToArray(), regionOwners, childParents.ToArray());
        int[] childOwners = Flood(childAreas.Count, childSeeds, regionOwners, childParents.ToArray());
        var water = new Dictionary<(int Parent, string Name), List<int>>();
        for (int p = 0; p < world.Tiles.Length; p++)
        {
            if (world.Tiles[p].IsLand) continue;
            var (lon, lat) = EarthProjection.Unproject((p % world.Width + .5) / world.Width, (p / world.Width + .5) / world.Height);
            string sea = lat < -60 ? "Southern Ocean" : lat > 65 ? "Arctic Ocean" :
                lon is > -6 and < 37 && lat is > 30 and < 47 ? "Mediterranean Sea" :
                lon is > -90 and < -55 && lat is > 8 and < 26 ? "Caribbean Sea" :
                lon is > 20 and < 125 && lat < 30 ? "Indian Ocean" :
                lon is > -70 and < 20 ? "Atlantic Ocean" : "Pacific Ocean";
            var key = (regionOwners[p], sea);
            if (!water.TryGetValue(key, out var plots)) water.Add(key, plots = []);
            plots.Add(p);
        }
        for (int i = 0; i < childAreas.Count; i++)
            Add(childAreas[i].Id, childAreas[i].Name, MapFeatureKind.Subregion, regions[childParents[i]].Id,
                Members(childOwners, i).Where(p => world.Tiles[p].IsLand).ToList());
        foreach (var ((parent, name), plots) in water.OrderBy(p => p.Key.Parent).ThenBy(p => p.Key.Name, StringComparer.Ordinal))
            Add(regions[parent].Id + "-water-" + name.Replace(' ', '-').ToLowerInvariant(),
                name + " - " + regions[parent].Name, MapFeatureKind.Subregion, regions[parent].Id, plots);

        List<int> Members(int[] owners, int owner) => Enumerable.Range(0, owners.Length).Where(p => owners[p] == owner).ToList();
        void Add(string id, string name, MapFeatureKind kind, string parent, List<int> plots)
        {
            if (plots.Count == 0) return;
            world.Features.Add(new MapFeature { Id = id, Name = name, Kind = kind, ParentId = parent,
                Plot = plots[plots.Count / 2], Plots = plots });
        }
        int[] Seeds(GeographicArea[] areas, int[] parents, int[] expected, bool landOnly = false)
        {
            var used = new HashSet<int>();
            return areas.Select((area, i) =>
            {
                int center = GeographicPlot(world, (area.West + area.East) / 2, (area.South + area.North) / 2);
                int seed = Enumerable.Range(0, parents.Length).Where(p => parents[p] == expected[i] &&
                    !used.Contains(p) && (!landOnly || world.Tiles[p].IsLand))
                    .OrderBy(p => world.Tiles[p].IsLand ? 0 : 1).ThenBy(p => world.Distance(p, center)).ThenBy(p => p).FirstOrDefault(-1);
                if (seed >= 0) used.Add(seed);
                return seed;
            }).ToArray();
        }
        int[] Flood(int count, int[] seeds, int[] parents, int[] expected)
        {
            var rivers = world.Features.Where(f => f.Kind == MapFeatureKind.River).SelectMany(f => f.Plots).ToHashSet();
            var owners = Enumerable.Repeat(-1, parents.Length).ToArray();
            var costs = Enumerable.Repeat(double.PositiveInfinity, parents.Length).ToArray();
            var queue = new PriorityQueue<(int Plot, int Owner, double Cost), (double Cost, int Owner, int Plot)>();
            for (int i = 0; i < count; i++)
                if (seeds[i] >= 0)
                {
                    owners[seeds[i]] = i; costs[seeds[i]] = 0;
                    queue.Enqueue((seeds[i], i, 0), (0, i, seeds[i]));
                }
            while (queue.TryDequeue(out var current, out _))
            {
                if (owners[current.Plot] != current.Owner || costs[current.Plot] != current.Cost) continue;
                foreach (int other in world.Neighbors(current.Plot))
                {
                    if (parents[other] != expected[current.Owner]) continue;
                    double terrain = world.Tiles[other].Terrain switch { Terrain.Mountain => 8, Terrain.Hills => 3, Terrain.Ocean or Terrain.Coast => 2, _ => 1 };
                    double cost = current.Cost + terrain + (rivers.Contains(other) != rivers.Contains(current.Plot) ? 6 : 0);
                    if (cost > costs[other] || cost == costs[other] && current.Owner >= owners[other]) continue;
                    owners[other] = current.Owner; costs[other] = cost;
                    queue.Enqueue((other, current.Owner, cost), (cost, current.Owner, other));
                }
            }
            for (int p = 0; p < owners.Length; p++)
                if (owners[p] < 0)
                {
                    int owner = Enumerable.Range(0, count).Where(i => seeds[i] >= 0 && expected[i] == parents[p])
                        .OrderBy(i => world.Distance(p, seeds[i])).ThenBy(i => i).FirstOrDefault(-1);
                    if (owner < 0) throw new InvalidDataException("A geographic parent has no child division.");
                    owners[p] = owner;
                }
            return owners;
        }
    }
}
