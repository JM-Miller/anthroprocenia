namespace Anthro.Core;

internal static class WorldMaps
{
    public static World Create(int seed, MapKind map, int width, int height)
    {
        if (!Enum.IsDefined(map)) throw new ArgumentOutOfRangeException(nameof(map));
        if (map is MapKind.ColossalEarth or MapKind.FullScaleEarth) return Earth(seed, map);
        if (map == MapKind.Training) { width = 18; height = 12; }
        if (width is < 18 or > 249 || height is < 12 or > 249)
            throw new ArgumentOutOfRangeException(nameof(width), "Supported dimensions are 18..249 by 12..249.");
        var world = new World { Seed = seed, Map = map, Width = width, Height = height };
        world.Tiles = Enumerable.Range(0, width * height).Select(plot =>
        {
            uint hash = unchecked((uint)(plot * 747796405) ^ (uint)seed);
            hash = unchecked((hash ^ (hash >> 16)) * 2246822519u);
            int x = plot % width, y = plot / width;
            bool land;
            if (map == MapKind.Training)
                land = !(y < 2 || y > 9 || (x is 8 or 9 && y is 4 or 5) || (y is 2 or 9 && hash % 4 == 0));
            else
            {
                double nx = (x + .5) / width, ny = (y + .5) / height;
                double shift = ((uint)seed % 1000 / 1000d - .5) * .045;
                double coast = .85 + hash % 100 / 330d;
                bool Ellipse(double cx, double cy, double rx, double ry) =>
                    Math.Pow((nx - cx - shift) / rx, 2) + Math.Pow((ny - cy) / ry, 2) < coast;
                land = Ellipse(.22, .28, .14, .20) || Ellipse(.28, .66, .085, .24) ||
                    Ellipse(.69, .28, .235, .17) || Ellipse(.60, .57, .105, .24) ||
                    Ellipse(.85, .77, .075, .10) || Ellipse(.37, .13, .04, .075);
                // Unbroken ocean meridians prevent both direct and wrapped Old/New World land bridges.
                if (x == 0 || x == width - 1 || x == (int)(width * .44)) land = false;
            }
            Terrain terrain = !land ? Terrain.Ocean :
                hash % 7 == 0 ? Terrain.Hills : hash % 3 == 0 ? Terrain.Forest : Terrain.Grass;
            if (land && map == MapKind.Earthlike)
            {
                double latitude = Math.Abs((y + .5) / height * 2 - 1);
                terrain = latitude > .80 ? Terrain.Snow : latitude > .64 ? Terrain.Tundra :
                    hash % 19 == 0 ? Terrain.Mountain :
                    latitude is > .25 and < .48 && hash % 3 == 0 ? Terrain.Desert :
                    latitude < .22 && hash % 3 == 0 ? Terrain.Jungle :
                    hash % 23 == 0 ? Terrain.Marsh : hash % 5 == 0 ? Terrain.Plains : terrain;
            }
            return new Tile { Terrain = terrain };
        }).ToArray();
        foreach (int plot in Enumerable.Range(0, world.Tiles.Length))
            if (!world.Tiles[plot].IsLand && world.Neighbors(plot).Any(p => world.Tiles[p].IsLand))
                world.Tiles[plot].Terrain = Terrain.Coast;
        return world;
    }

    private static World Earth(int seed, MapKind map)
    {
        var definition = GameContent.Metadata.EarthMaps[map];
        return new World
        {
            Seed = seed, Map = map, Width = definition.Width, Height = definition.Height,
            Tiles = definition.Tiles.Select(terrain => new Tile { Terrain = terrain }).ToArray()
        };
    }
}
