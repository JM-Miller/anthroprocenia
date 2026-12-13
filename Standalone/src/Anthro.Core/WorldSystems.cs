using System.Text.Json.Serialization;
using System.Diagnostics.CodeAnalysis;

namespace Anthro.Core;

public enum MapFeatureKind { Continent, Region, Subregion, Island, Water, Mountain, River, NaturalWonder, Resource }
public enum DiplomaticTreaty { Peace, Alliance, Trade, War }

public sealed class MapFeature
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public MapFeatureKind Kind { get; set; }
    public int Plot { get; set; }
    public List<int> Plots { get; set; } = [];
    public KitBonus Bonus { get; set; } = new();
}

public sealed class DiplomaticRelation
{
    public bool MilitaryAccess { get; set; }
    public int PartyA { get; set; }
    public int PartyB { get; set; }
    [JsonIgnore] public int Actor { get => PartyA; set => PartyA = value; }
    [JsonIgnore] public int Other { get => PartyB; set => PartyB = value; }
    public bool Peace { get; set; }
    public bool Alliance { get; set; }
    public bool Trade { get; set; }
    public int LastChangedTurn { get; set; }
    public int LastProposalTurn { get; set; }
    public int NextProposalTurn { get; set; }
    public DiplomaticTreaty LastProposal { get; set; }
    public bool LastAccepted { get; set; }
}

public sealed class TradeRoute
{
    public int Actor { get; set; }
    public int Other { get; set; }
    public int FromCityId { get; set; }
    public int ToCityId { get; set; }
    public List<int> Plots { get; set; } = [];
    public int GoldPerRound { get; set; } = 1;
    public int LastYieldTurn { get; set; }
}

public sealed class MapDisaster
{
    public int Plot { get; set; }
    public string Name { get; set; } = "";
    public int Turn { get; set; }
    public int Severity { get; set; }
}

public sealed partial class World
{
    public bool SystemsEnabled { get; set; }
    public List<MapFeature> Features { get; set; } = [];
    public byte[] Explored { get; set; } = [];
    public List<DiplomaticRelation> Relations { get; set; } = [];
    public List<TradeRoute> TradeRoutes { get; set; } = [];
    public List<MapDisaster> Disasters { get; set; } = [];
    public int LastSystemsTurn { get; set; }
}

public sealed partial class Campaign
{
    private const int MaximumResources = 512;
    private const int MaximumRelations = 512;
    private const int MaximumTradeRoutes = 64;
    private const int TradeRoutesPerNation = 4;
    private const int ProposalCooldown = 5;

    private void InitializeWorldSystems()
    {
        if (State.Nations.Count <= 2 || State.Map == MapKind.Training) return;
        State.SystemsEnabled = true;
        State.Explored = new byte[(State.Tiles.Length + 7) / 8];
        GenerateGeographicFeatures(State);
        GenerateResources(State);
        RefreshExploration();
    }

    public static IReadOnlySet<int> VisiblePlots(World world)
    {
        if (!world.SystemsEnabled) return Enumerable.Range(0, world.Tiles.Length).ToHashSet();
        var visible = new HashSet<int>();
        var frontier = new Queue<(int Plot, int Remaining)>();
        var remaining = new Dictionary<int, int>();
        void Origin(int plot, int radius)
        {
            if (world.ValidPlot(plot)) frontier.Enqueue((plot, radius));
        }
        foreach (var unit in world.Units)
            if (unit.Owner == 0 && unit.Health > 0 && unit.TransportId is null)
                Origin(unit.Plot, SightRadius(unit) + SupplyPresence(world, unit).Sight);
        foreach (var city in world.Settlements)
            if (city.Owner == 0) Origin(city.Plot, 3);
        while (frontier.TryDequeue(out var next))
        {
            if (remaining.TryGetValue(next.Plot, out int seen) && seen >= next.Remaining) continue;
            remaining[next.Plot] = next.Remaining;
            visible.Add(next.Plot);
            if (next.Remaining > 0)
                foreach (int neighbor in world.Neighbors(next.Plot))
                    frontier.Enqueue((neighbor, next.Remaining - 1));
        }
        return visible;
    }

    public static bool IsExplored(World world, int plot) => world.ValidPlot(plot) &&
        (!world.SystemsEnabled || (plot / 8 < world.Explored.Length &&
            (world.Explored[plot / 8] & (1 << (plot & 7))) != 0));

    public void RefreshExploration()
    {
        if (!State.SystemsEnabled) return;
        if (State.Relations.Any(r => r.Trade)) RefreshTradeRoutes();
        foreach (int plot in VisiblePlots(State))
            State.Explored[plot / 8] |= (byte)(1 << (plot & 7));
    }

    private static DiplomaticRelation? Relation(World world, int actor, int other)
    {
        int first = Math.Min(actor, other), second = Math.Max(actor, other);
        return world.Relations.FirstOrDefault(r => r.Actor == first && r.Other == second);
    }

    private static bool ValidPair(World world, int actor, int other) =>
        actor >= 0 && other >= 0 && actor < world.Nations.Count && other < world.Nations.Count && actor != other;

    public static bool AreHostile(World world, int actor, int other) =>
        ValidPair(world, actor, other) && (!world.SystemsEnabled || Relation(world, actor, other)?.Peace != true);

    public static bool AreAllied(World world, int actor, int other) =>
        world.SystemsEnabled && ValidPair(world, actor, other) && Relation(world, actor, other)?.Alliance == true;

    public static bool HasTrade(World world, int actor, int other) =>
        world.SystemsEnabled && ValidPair(world, actor, other) && Relation(world, actor, other)?.Trade == true;

    private bool LivingNation(int actor) => State.Settlements.Any(c => c.Owner == actor) ||
        State.Units.Any(u => u.Owner == actor && u.Kind == UnitKind.Founder && u.Health > 0);

    public CommandResult ProposeTreaty(int actor, int target, DiplomaticTreaty treaty)
    {
        if (!State.SystemsEnabled || actor != 0 || !CanAct(actor) ||
            State.Era < 0 || State.Era >= CivilizationCatalog.Eras.Count ||
            !ValidPair(State, actor, target) || !Enum.IsDefined(treaty) ||
            !LivingNation(actor) || !LivingNation(target))
            return CommandResult.Fail("No diplomatic audience is available.");
        if (treaty is DiplomaticTreaty.Alliance or DiplomaticTreaty.War &&
            (State.Nations[actor].OverlordId == target || State.Nations[target].OverlordId == actor))
            return CommandResult.Fail("Release or negotiate independence before changing this oath.");
        var relation = Relation(State, actor, target);
        if (treaty == DiplomaticTreaty.War && AreHostile(State, actor, target))
            return CommandResult.Fail("Your peoples are already at war.");
        if (treaty != DiplomaticTreaty.War && relation is not null && State.Turn < relation.NextProposalTurn)
            return CommandResult.Fail($"Another audience is available on turn {relation.NextProposalTurn}.");
        if ((treaty == DiplomaticTreaty.Peace && relation?.Peace == true && !relation.Alliance) ||
            (treaty == DiplomaticTreaty.Alliance && relation?.Alliance == true) ||
            (treaty == DiplomaticTreaty.Trade && relation?.Trade == true))
            return CommandResult.Fail("That agreement is already in force.");
        if (relation is null && State.Relations.Count >= MaximumRelations)
            return CommandResult.Fail("The diplomatic ledger is full.");
        if (treaty == DiplomaticTreaty.Trade &&
            (Capital(State, actor) is null || Capital(State, target) is null ||
             State.TradeRoutes.Count >= MaximumTradeRoutes ||
             State.Relations.Count(r => r.Trade && (r.Actor == actor || r.Other == actor)) >= TradeRoutesPerNation ||
             State.Relations.Count(r => r.Trade && (r.Actor == target || r.Other == target)) >= TradeRoutesPerNation))
            return CommandResult.Fail("Trade needs two capitals and an available route at each end.");

        relation ??= NewRelation(actor, target);
        if (!State.Relations.Contains(relation)) State.Relations.Add(relation);
        relation.LastProposal = treaty;
        relation.LastProposalTurn = State.Turn;
        relation.NextProposalTurn = (int)Math.Min(int.MaxValue, (long)State.Turn + ProposalCooldown);
        long ours = Strength(actor), theirs = Strength(target);
        int chance = (int)Math.Clamp(50L + (ours - theirs) * 30 / Math.Max(1L, ours + theirs), 20L, 80L);
        bool accepted = treaty == DiplomaticTreaty.War ||
            SystemsHash(State.Seed, actor * 307 + target, State.Turn / ProposalCooldown) % 100 < chance;
        relation.LastAccepted = accepted;
        if (!accepted)
        {
            Record($"{State.Nations[target].Name} decline the {treaty.ToString().ToLowerInvariant()} proposal.");
            return CommandResult.Fail($"The proposal was declined. Another audience is available on turn {relation.NextProposalTurn}.");
        }
        relation.LastChangedTurn = State.Turn;
        if (treaty == DiplomaticTreaty.War)
        {
            relation.Peace = relation.Alliance = relation.Trade = relation.MilitaryAccess = false;
        }
        else
        {
            relation.Peace = true;
            if (treaty == DiplomaticTreaty.Peace) relation.Alliance = false;
            if (treaty == DiplomaticTreaty.Alliance) relation.Alliance = true;
            if (treaty == DiplomaticTreaty.Trade) relation.Trade = true;
        }
        ReconcileSubjectWars();
        RefreshTradeRoutes();
        Record($"{State.Nations[actor].Name} and {State.Nations[target].Name}: {treaty.ToString().ToUpperInvariant()}.");
        return CommandResult.Ok(treaty == DiplomaticTreaty.War ? "War is declared." : "The agreement is accepted.");
    }

    private static DiplomaticRelation NewRelation(int actor, int target) =>
        new() { Actor = Math.Min(actor, target), Other = Math.Max(actor, target) };

    private long Strength(int actor) => State.Units.Where(u => u.Owner == actor && u.Health > 0)
        .Sum(u => u.Kind == UnitKind.Guard ? (long)Math.Clamp(u.Health, 0, 100) : 25L) +
        State.Settlements.Where(c => c.Owner == actor).Sum(c => 50L + Math.Clamp((long)c.Population, 0, 10000) * 10);

    private static Settlement? Capital(World world, int actor) =>
        world.Settlements.Where(c => c.Owner == actor).MinBy(c => c.Id);

    private void RefreshTradeRoutes()
    {
        var routes = new List<TradeRoute>();
        var counts = new int[State.Nations.Count];
        foreach (var relation in State.Relations.Where(r => r.Peace && r.Trade).OrderBy(r => r.Actor).ThenBy(r => r.Other))
        {
            if (routes.Count >= MaximumTradeRoutes) break;
            if (counts[relation.Actor] >= TradeRoutesPerNation || counts[relation.Other] >= TradeRoutesPerNation) continue;
            var from = Capital(State, relation.Actor);
            var to = Capital(State, relation.Other);
            if (from is null || to is null) continue;
            var prior = State.TradeRoutes.FirstOrDefault(r => r.Actor == relation.Actor && r.Other == relation.Other);
            routes.Add(new TradeRoute
            {
                Actor = relation.Actor, Other = relation.Other, FromCityId = from.Id, ToCityId = to.Id,
                Plots = prior is not null && prior.FromCityId == from.Id && prior.ToCityId == to.Id ?
                    prior.Plots : ApproximatePath(State, [from.Plot, to.Plot]),
                LastYieldTurn = prior?.LastYieldTurn ?? State.Turn
            });
            counts[relation.Actor]++;
            counts[relation.Other]++;
        }
        State.TradeRoutes = routes;
    }

    private World? yieldWorld;
    private (int Id, int Owner, int Plot)[] yieldCities = [];
    private Dictionary<int, KitBonus> featureYields = [];
    private int yieldFeatureCount = -1;

    private KitBonus WorldSystemsBonus(Settlement city)
    {
        if (!State.SystemsEnabled) return new();
        if (!ReferenceEquals(yieldWorld, State) || yieldFeatureCount != State.Features.Count ||
            !yieldCities.SequenceEqual(State.Settlements.Select(c => (c.Id, c.Owner, c.Plot))))
        {
            yieldWorld = State;
            yieldFeatureCount = State.Features.Count;
            yieldCities = State.Settlements.Select(c => (c.Id, c.Owner, c.Plot)).ToArray();
            featureYields = [];
            foreach (var feature in State.Features.Where(f => f.Kind is MapFeatureKind.Resource or MapFeatureKind.NaturalWonder))
            {
                var nearest = State.Settlements.Select(c => (City: c, Distance: State.Distance(c.Plot, feature.Plot)))
                    .Where(c => c.Distance <= 2).OrderBy(c => c.Distance).ThenBy(c => c.City.Id).FirstOrDefault().City;
                if (nearest is null) continue;
                var prior = featureYields.GetValueOrDefault(nearest.Id) ?? new();
                featureYields[nearest.Id] = new KitBonus(
                    Math.Min(6, prior.Gold + feature.Bonus.Gold), Math.Min(6, prior.Food + feature.Bonus.Food),
                    Math.Min(6, prior.Science + feature.Bonus.Science), Math.Min(6, prior.Production + feature.Bonus.Production));
            }
        }
        return featureYields.GetValueOrDefault(city.Id) ?? new();
    }

    private void ResolveWorldSystems()
    {
        if (!State.SystemsEnabled || State.Turn <= State.LastSystemsTurn) return;
        State.LastSystemsTurn = State.Turn;
        RefreshTradeRoutes();
        foreach (var route in State.TradeRoutes)
        {
            if (route.LastYieldTurn >= State.Turn) continue;
            foreach (int actor in new[] { route.Actor, route.Other })
                State.Nations[actor].Gold = (int)Math.Min(int.MaxValue, (long)State.Nations[actor].Gold + route.GoldPerRound);
            route.LastYieldTurn = State.Turn;
        }
        ResolveDisaster();
        RefreshExploration();
    }

    private void ResolveDisaster()
    {
        uint hash = SystemsHash(State.Seed, State.Turn, 997);
        if (State.Turn % 4 != 0 || hash % 3 != 0) return;
        int[] inhabited = State.Settlements.Select(c => c.Plot).Concat(State.Units.Select(u => u.Plot))
            .Distinct().Order().ToArray();
        int plot = inhabited.Length > 0 && (hash & 4) == 0 ?
            inhabited[(int)(hash % (uint)inhabited.Length)] : (int)(hash % (uint)State.Tiles.Length);
        if (!State.Tiles[plot].IsLand) return;
        int severity = 1 + (int)(SystemsHash(State.Seed, State.Turn, plot) % 3);
        string name = State.Tiles[plot].Terrain switch
        {
            Terrain.Desert or Terrain.Plains => "Drought",
            Terrain.Mountain or Terrain.Hills => "Earth tremor",
            Terrain.Forest or Terrain.Jungle => "Wildfire",
            Terrain.Tundra or Terrain.Snow => "Winter storm",
            _ => "Flood"
        };
        State.Disasters.Add(new MapDisaster { Plot = plot, Name = name, Turn = State.Turn, Severity = severity });
        if (State.Disasters.Count > 32) State.Disasters.RemoveRange(0, State.Disasters.Count - 32);
        foreach (var unit in State.Units.Where(u => State.Distance(u.Plot, plot) <= 1))
            unit.Health = (int)Math.Max(1L, (long)unit.Health - severity * 5);
        foreach (var city in State.Settlements.Where(c => State.Distance(c.Plot, plot) <= 1))
        {
            city.Food = (int)Math.Max(0L, (long)city.Food - severity);
            city.Production = (int)Math.Max(0L, (long)city.Production - severity);
        }
        Record($"{name} strikes hex {plot} (severity {severity}).");
    }

    private static uint SystemsHash(int seed, int a, int b)
    {
        uint value = unchecked((uint)seed ^ (uint)a * 747796405u ^ (uint)b * 2891336453u);
        value = unchecked((value ^ (value >> 16)) * 2246822519u);
        return value ^ (value >> 13);
    }

    private static int GeographicPlot(World world, double longitude, double latitude)
    {
        var (x, y) = EarthProjection.Project(longitude, latitude);
        return Math.Clamp((int)(y * world.Height), 0, world.Height - 1) * world.Width +
            Math.Clamp((int)(x * world.Width), 0, world.Width - 1);
    }

    private static List<int> ApproximatePath(World world, IEnumerable<int> controls)
    {
        var path = new List<int>();
        foreach (int goal in controls)
        {
            if (path.Count == 0) { path.Add(goal); continue; }
            int current = path[^1];
            int budget = world.Width + world.Height + 2;
            while (current != goal && budget-- > 0)
            {
                int next = world.Neighbors(current).MinBy(p => world.Distance(p, goal));
                if (world.Distance(next, goal) >= world.Distance(current, goal)) break;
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
        GeographicArea[] regions =
        [
            new("n-america-west", "Western North America", -170, -105, 12, 73),
            new("n-america-east", "Eastern North America", -105, -30, 12, 85),
            new("s-america-north", "Northern South America", -83, -34, -15, 12),
            new("s-america-south", "Southern South America", -83, -34, -60, -15),
            new("europe-west", "Western Europe", -25, 16, 35, 72),
            new("europe-east", "Eastern Europe", 16, 45, 35, 72),
            new("africa-north", "Northern Africa", -20, 52, 15, 37),
            new("africa-central", "Central Africa", -20, 52, -15, 15),
            new("africa-south", "Southern Africa", 10, 52, -36, -15),
            new("asia-west", "Western Asia", 25, 65, 12, 42),
            new("asia-central", "Central Asia", 45, 100, 38, 58),
            new("asia-north", "Northern Asia", 45, 180, 58, 85),
            new("asia-south", "Southern Asia", 65, 100, 5, 38),
            new("asia-east", "Eastern Asia", 100, 150, 20, 58),
            new("asia-southeast", "Southeast Asia", 95, 155, -11, 20),
            new("australia", "Australia", 110, 155, -45, -11),
            new("pacific-islands", "Pacific Islands", 155, 180, -55, 20),
            new("antarctic", "Antarctic Interior", -180, 180, -90, -60)
        ];
        GeographicArea[] subregions =
        [
            new("alaska", "Alaska", -170, -130, 54, 72),
            new("great-plains", "Great Plains", -112, -94, 29, 55),
            new("mesoamerica", "Mesoamerica", -105, -77, 7, 24),
            new("amazon", "Amazon Basin", -78, -47, -15, 5),
            new("patagonia", "Patagonia", -76, -63, -56, -39),
            new("iberia", "Iberia", -10, 4, 36, 44),
            new("scandinavia", "Scandinavia", 4, 32, 55, 72),
            new("balkans", "Balkans", 13, 30, 36, 47),
            new("sahara", "Sahara", -17, 35, 16, 31),
            new("nile-valley", "Nile Valley", 29, 35, 10, 31),
            new("congo", "Congo Basin", 12, 31, -10, 5),
            new("ethiopian-highlands", "Ethiopian Highlands", 35, 43, 4, 16),
            new("arabia", "Arabian Peninsula", 35, 60, 12, 32),
            new("iran", "Iranian Plateau", 44, 64, 25, 40),
            new("ganges", "Ganges Plain", 75, 92, 22, 30),
            new("deccan", "Deccan Plateau", 73, 82, 8, 22),
            new("tibet", "Tibetan Plateau", 78, 100, 28, 37),
            new("north-china", "North China Plain", 110, 122, 32, 41),
            new("mekong", "Mekong Basin", 99, 108, 9, 25),
            new("outback", "Australian Interior", 120, 142, -31, -18)
        ];
        var regionPlots = regions.Select(_ => new List<int>()).ToArray();
        var subregionPlots = subregions.Select(_ => new List<int>()).ToArray();
        for (int p = 0; p < world.Tiles.Length; p++)
        {
            if (!world.Tiles[p].IsLand) continue;
            var (lon, lat) = EarthProjection.Unproject((p % world.Width + .5) / world.Width, (p / world.Width + .5) / world.Height);
            int continent = lat < -60 ? 6 : lon < -30 ? (lat >= 12 ? 0 : 1) :
                lon > 110 && lat < -10 ? 5 : lon >= -20 && lon < 53 && lat < 37 && lat > -36 ? 3 :
                lon < 45 && lat >= 35 ? 2 : 4;
            continentPlots[continent].Add(p);
            for (int i = 0; i < regions.Length; i++)
                if (InArea(regions[i], lon, lat)) { regionPlots[i].Add(p); break; }
            for (int i = 0; i < subregions.Length; i++)
                if (InArea(subregions[i], lon, lat)) { subregionPlots[i].Add(p); break; }
        }
        for (int i = 0; i < continents.Length; i++)
            AddMembership(world, $"continent-{i}", continents[i], MapFeatureKind.Continent, continentPlots[i]);
        for (int i = 0; i < regions.Length; i++)
            AddMembership(world, regions[i].Id, regions[i].Name, MapFeatureKind.Region, regionPlots[i]);
        for (int i = 0; i < subregions.Length; i++)
            AddMembership(world, subregions[i].Id, subregions[i].Name, MapFeatureKind.Subregion, subregionPlots[i]);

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
                    if (world.Tiles[p].IsLand != land) continue;
                    int candidate = world.Distance(p, plot);
                    if (candidate < distance) { nearest = p; distance = candidate; }
                }
                if (nearest < 0) return;
                plot = nearest;
            }
            world.Features.Add(new MapFeature { Id = id, Name = name, Kind = kind, Plot = plot, Bonus = bonus ?? new() });
        }
        GeographicArea[] islands =
        [
            new("greenland", "Greenland", -74, -12, 59, 85),
            new("britain", "Great Britain", -8, 2, 50, 59),
            new("madagascar", "Madagascar", 43, 51, -26, -11),
            new("japan", "Japanese Islands", 129, 146, 30, 46),
            new("new-guinea", "New Guinea", 130, 151, -11, 0),
            new("new-zealand", "New Zealand", 165, 179, -48, -34)
        ];
        foreach (var island in islands)
        {
            var members = new List<int>();
            for (int p = 0; p < world.Tiles.Length; p++)
            {
                if (!world.Tiles[p].IsLand) continue;
                var (lon, lat) = EarthProjection.Unproject((p % world.Width + .5) / world.Width, (p / world.Width + .5) / world.Height);
                if (InArea(island, lon, lat)) members.Add(p);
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
            if (path.Count == 0) return;
            world.Features.Add(new MapFeature
            {
                Id = id, Name = name, Kind = MapFeatureKind.River, Plot = path[path.Count / 2], Plots = path
            });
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
    }

    private static bool InArea(GeographicArea area, double lon, double lat) =>
        lon >= area.West && lon < area.East && lat >= area.South && lat < area.North;

    private static void AddMembership(World world, string id, string name, MapFeatureKind kind, List<int> plots)
    {
        if (plots.Count > 0)
            world.Features.Add(new MapFeature { Id = id, Name = name, Kind = kind, Plot = plots[plots.Count / 2], Plots = plots });
    }

    private static void GenerateResources(World world)
    {
        int[] land = Enumerable.Range(0, world.Tiles.Length).Where(p => world.Tiles[p].IsLand &&
            world.Tiles[p].Terrain is not (Terrain.Snow or Terrain.Mountain))
            .OrderBy(p => SystemsHash(world.Seed, p, 73)).ThenBy(p => p).ToArray();
        var wonders = world.Features.Where(f => f.Kind == MapFeatureKind.NaturalWonder).Select(f => f.Plot).ToHashSet();
        foreach (int plot in land.Where(p => !wonders.Contains(p)).Take(Math.Min(MaximumResources, Math.Max(1, land.Length / 35))))
        {
            var (name, bonus) = world.Tiles[plot].Terrain switch
            {
                Terrain.Grass or Terrain.Plains or Terrain.Marsh => ("Grain", new KitBonus(Food: 1)),
                Terrain.Forest or Terrain.Jungle => ("Timber", new KitBonus(Production: 1)),
                Terrain.Hills => ("Copper", new KitBonus(Production: 1, Gold: 1)),
                Terrain.Desert => ("Salt", new KitBonus(Gold: 1)),
                _ => ("Medicinal plants", new KitBonus(Science: 1))
            };
            world.Features.Add(new MapFeature
            {
                Id = $"resource-{plot}", Name = name, Kind = MapFeatureKind.Resource, Plot = plot, Bonus = bonus
            });
        }
    }

    public static void ValidateWorldSystems(World world)
    {
        static void Require([DoesNotReturnIf(false)] bool valid, string message)
        {
            if (!valid) throw new InvalidDataException($"Invalid world systems: {message}.");
        }
        Require(world is not null, "null world");
        Require(world!.Width > 0 && world.Height > 0 && (long)world.Width * world.Height <= 249L * 249 &&
            world.Tiles is not null && world.Tiles.Length == (long)world.Width * world.Height, "dimensions");
        Require(world.Features is not null && world.Explored is not null && world.Relations is not null &&
            world.TradeRoutes is not null && world.Disasters is not null && world.Nations is not null &&
            world.Settlements is not null && world.Units is not null, "null collection");
        Require(world.Tiles.All(t => t is not null) && world.Nations!.All(n => n is not null) &&
            world.Settlements!.All(c => c is not null) && world.Units!.All(u => u is not null), "null world member");
        Require(world.Turn >= 1 && world.LastSystemsTurn >= 0 && world.LastSystemsTurn <= world.Turn, "resolution turn");
        int bytes = (world.Tiles.Length + 7) / 8;
        Require(world.Explored!.Length == bytes || (!world.SystemsEnabled && world.Explored.Length == 0), "exploration length");
        if (world.Explored.Length > 0 && world.Tiles.Length % 8 != 0)
            Require((world.Explored[^1] & ~((1 << (world.Tiles.Length % 8)) - 1)) == 0, "exploration padding");
        Require(world.Features!.Count <= 768, "feature count");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var resources = new HashSet<int>();
        long memberships = 0;
        foreach (var feature in world.Features)
        {
            Require(feature is not null, "null feature");
            Require(!string.IsNullOrWhiteSpace(feature!.Id) && feature.Id.Length <= 80 && ids.Add(feature.Id) &&
                !string.IsNullOrWhiteSpace(feature.Name) && feature.Name.Length <= 120, "feature identity");
            Require(Enum.IsDefined(feature.Kind) && world.ValidPlot(feature.Plot) && feature.Plots is not null &&
                feature.Plots.Count <= world.Tiles.Length * 2, "feature plots");
            Require(feature.Plots!.All(world.ValidPlot), "feature member plot");
            if (feature.Kind is MapFeatureKind.Continent or MapFeatureKind.Region or MapFeatureKind.Subregion or MapFeatureKind.Island)
                Require(feature.Plots.Count > 0 && feature.Plots.Contains(feature.Plot) &&
                    feature.Plots.Distinct().Count() == feature.Plots.Count &&
                    feature.Plots.All(p => world.Tiles[p].IsLand), "land membership");
            memberships += feature.Plots.Count;
            Require(memberships <= (long)world.Tiles.Length * 5, "feature membership count");
            var bonus = feature.Bonus;
            Require(bonus is not null, "null bonus");
            Require(bonus!.Gold is >= 0 and <= 2 && bonus.Food is >= 0 and <= 2 &&
                bonus.Science is >= 0 and <= 2 && bonus.Production is >= 0 and <= 2 &&
                bonus.Attack == 0 && bonus.Healing == 0 && bonus.FounderDiscount == 0 &&
                bonus.GuardDiscount == 0 && bonus.RoadDiscount == 0, "feature bonus");
            bool economic = feature.Kind is MapFeatureKind.Resource or MapFeatureKind.NaturalWonder;
            Require(economic || bonus == new KitBonus(), "non-economic bonus");
            Require(!economic || bonus.Gold + bonus.Food + bonus.Science + bonus.Production is >= 1 and <= 2, "economic bonus");
            if (feature.Kind == MapFeatureKind.Resource)
                Require(resources.Add(feature.Plot) && world.Tiles[feature.Plot].IsLand, "resource placement");
        }
        Require(resources.Count <= MaximumResources &&
            world.Features.Count(f => f.Kind == MapFeatureKind.NaturalWonder) <= 32, "resource or wonder count");
        Require(world.Relations!.Count <= MaximumRelations, "relation count");
        var pairs = new HashSet<(int Actor, int Other)>();
        foreach (var relation in world.Relations)
        {
            Require(relation is not null, "null relation");
            Require(ValidPair(world, relation!.Actor, relation.Other) && relation.Actor < relation.Other &&
                pairs.Add((relation.Actor, relation.Other)), "relation participants");
            Require(relation.Peace || (!relation.Alliance && !relation.Trade), "hostile treaty");
            Require(Enum.IsDefined(relation.LastProposal) && relation.LastChangedTurn >= 0 &&
                relation.LastChangedTurn <= world.Turn && relation.LastProposalTurn >= 0 &&
                relation.LastProposalTurn <= world.Turn && relation.NextProposalTurn >= relation.LastProposalTurn &&
                relation.NextProposalTurn <= (long)relation.LastProposalTurn + ProposalCooldown, "relation turn");
        }
        Require(world.TradeRoutes!.Count <= MaximumTradeRoutes, "trade route count");
        pairs.Clear();
        var routeCounts = new int[world.Nations!.Count];
        foreach (var route in world.TradeRoutes)
        {
            Require(route is not null, "null trade route");
            Require(ValidPair(world, route!.Actor, route.Other) && route.Actor < route.Other &&
                pairs.Add((route.Actor, route.Other)) && HasTrade(world, route.Actor, route.Other), "trade participants");
            var from = world.Settlements!.FirstOrDefault(c => c.Id == route.FromCityId && c.Owner == route.Actor);
            var to = world.Settlements.FirstOrDefault(c => c.Id == route.ToCityId && c.Owner == route.Other);
            Require(from is not null && to is not null && route.FromCityId != route.ToCityId, "trade capitals");
            Require(route.Plots is not null && route.Plots.Count is > 0 &&
                route.Plots.Count <= world.Width + world.Height + 3 && route.Plots.All(world.ValidPlot), "trade path");
            Require(route.Plots![0] == from!.Plot && route.Plots[^1] == to!.Plot, "trade endpoints");
            Require(route.GoldPerRound == 1 && route.LastYieldTurn >= 0 && route.LastYieldTurn <= world.Turn, "trade yield");
            Require(++routeCounts[route.Actor] <= TradeRoutesPerNation && ++routeCounts[route.Other] <= TradeRoutesPerNation, "trade capacity");
        }
        Require(world.Disasters!.Count <= 32, "disaster count");
        foreach (var disaster in world.Disasters)
        {
            Require(disaster is not null, "null disaster");
            Require(world.ValidPlot(disaster!.Plot) && !string.IsNullOrWhiteSpace(disaster.Name) && disaster.Name.Length <= 80 &&
                disaster.Severity is >= 1 and <= 3 && disaster.Turn >= 1 && disaster.Turn <= world.Turn, "disaster event");
        }
    }
}
