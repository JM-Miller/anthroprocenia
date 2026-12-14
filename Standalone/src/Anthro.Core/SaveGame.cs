using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Anthro.Core;

public static class SaveGame
{
    private const long MaximumBytes = 192L * 1024 * 1024;
    private sealed class Envelope
    {
        public int Version { get; set; } = 1;
        public World State { get; set; } = new();
        public List<World> History { get; set; } = [];
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        TypeInfoResolver = CompactStateResolver()
    };

    private static DefaultJsonTypeInfoResolver CompactStateResolver()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            object? defaults = info.Type == typeof(World) ? new World() :
                info.Type == typeof(Tile) ? new Tile() :
                info.Type == typeof(Nation) ? new Nation() :
                info.Type == typeof(Settlement) ? new Settlement() :
                info.Type == typeof(Unit) ? new Unit() :
                info.Type == typeof(MapFeature) ? new MapFeature() :
                info.Type == typeof(DiplomaticRelation) ? new DiplomaticRelation() :
                info.Type == typeof(TradeRoute) ? new TradeRoute() :
                info.Type == typeof(MapDisaster) ? new MapDisaster() :
                info.Type == typeof(PlacedStructure) ? new PlacedStructure() : null;
            if (defaults is null) return;
            foreach (var property in info.Properties)
            {
                if (property.Get is null) continue;
                if (property.Set is null) { property.ShouldSerialize = (_, _) => false; continue; }
                object? initial = property.Get(defaults);
                // Compare with constructor defaults: omitting CLR zero would restore Moves=2 or Health=100 incorrectly.
                property.ShouldSerialize = (_, value) => !Equals(value, initial) &&
                    !(value is System.Collections.ICollection { Count: 0 } && initial is System.Collections.ICollection { Count: 0 });
            }
        });
        return resolver;
    }
    private static readonly IReadOnlyDictionary<string, CivilizationDefinition> Civilizations =
        CivilizationCatalog.Eras.SelectMany(e => e.Civilizations).ToDictionary(c => c.Id, StringComparer.Ordinal);
    private static readonly IReadOnlyDictionary<string, HistoricalPeople> Peoples =
        HistoricalGeography.RelatedPeoples.ToDictionary(p => p.Id, StringComparer.Ordinal);

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AnthroproceniaStandalone", "campaign.json");

    public static World Clone(World world) =>
        JsonSerializer.Deserialize<World>(JsonSerializer.SerializeToUtf8Bytes(world, Options), Options)
        ?? throw new InvalidDataException("A world snapshot could not be reconstructed.");

    public static void Write(Campaign campaign, string path)
    {
        Validate(campaign.State);
        foreach (var snapshot in campaign.History) Validate(snapshot);
        string full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        string temporary = full + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, new Envelope { Version = 4, State = campaign.State, History = campaign.History.ToList() }, Options);
                if (stream.Length > MaximumBytes)
                    throw new InvalidDataException("The campaign exceeds the supported save size; the previous save was preserved.");
                stream.Flush(true);
            }
            if (File.Exists(full)) File.Replace(temporary, full, full + ".bak");
            else File.Move(temporary, full);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    public static Campaign Read(string path)
    {
        if (new FileInfo(path).Length > MaximumBytes) throw new InvalidDataException("The save exceeds the supported size.");
        Envelope envelope;
        try
        {
            using var stream = File.OpenRead(path);
            envelope = JsonSerializer.Deserialize<Envelope>(stream, Options)
                ?? throw new InvalidDataException("The save is empty.");
        }
        catch (JsonException error) { throw new InvalidDataException("The save contains invalid campaign data.", error); }
        if (envelope.Version is not (1 or 2 or 3 or 4)) throw new InvalidDataException("Unsupported save version.");
        Validate(envelope.State, envelope.Version < 3, envelope.Version < 4);
        if (envelope.History is null || envelope.History.Count is < 1 or > 40)
            throw new InvalidDataException("Invalid Chronicle history.");
        int turn = 0, year = int.MinValue, month = 1;
        foreach (var snapshot in envelope.History)
        {
            Validate(snapshot, envelope.Version < 3, envelope.Version < 4);
            if (snapshot.Seed != envelope.State.Seed || snapshot.Map != envelope.State.Map || snapshot.GameSpeed != envelope.State.GameSpeed ||
                snapshot.FogOfWarEnabled != envelope.State.FogOfWarEnabled ||
                snapshot.DisasterFrequency != envelope.State.DisasterFrequency || snapshot.DisasterDamage != envelope.State.DisasterDamage ||
                snapshot.AiAggression != envelope.State.AiAggression ||
                snapshot.Width != envelope.State.Width || snapshot.Height != envelope.State.Height ||
                snapshot.Turn <= turn || snapshot.Turn > envelope.State.Turn ||
                snapshot.Year < year || snapshot.Year == year && snapshot.Month < month ||
                snapshot.Year > envelope.State.Year ||
                snapshot.Year == envelope.State.Year && snapshot.Month > envelope.State.Month)
                throw new InvalidDataException("The Chronicle does not match this campaign.");
            turn = snapshot.Turn;
            year = snapshot.Year;
            month = snapshot.Month;
        }
        if (envelope.Version == 1)
        {
            UpgradeWorkPrecision(envelope.State);
            foreach (var snapshot in envelope.History) UpgradeWorkPrecision(snapshot);
        }
        if (envelope.Version < 3)
        {
            Campaign.UpgradeProductionResearch(envelope.State);
            foreach (var snapshot in envelope.History) Campaign.UpgradeProductionResearch(snapshot);
        }
        if (envelope.Version < 4)
        {
            UpgradeSettlementHealth(envelope.State);
            foreach (var snapshot in envelope.History) UpgradeSettlementHealth(snapshot);
            Validate(envelope.State);
            foreach (var snapshot in envelope.History) Validate(snapshot);
        }
        Campaign.UpgradeGeographicHierarchy(envelope.State);
        foreach (var snapshot in envelope.History) Campaign.UpgradeGeographicHierarchy(snapshot);
        Validate(envelope.State);
        foreach (var snapshot in envelope.History) Validate(snapshot);
        NormalizePeopleNames(envelope.State);
        foreach (var snapshot in envelope.History) NormalizePeopleNames(snapshot);
        return new Campaign(envelope.State, envelope.History);
    }

    private static void UpgradeWorkPrecision(World world)
    {
        const int oldPrecision = 2520;
        if (world.Settlements.Any(c => c.ProductionRemainder >= oldPrecision) ||
            world.Nations.Any(n => n.ScienceRemainder >= oldPrecision || n.CultureRemainder >= oldPrecision))
            throw new InvalidDataException("Invalid legacy fractional reserves.");
        foreach (var city in world.Settlements) city.ProductionRemainder *= 100;
        foreach (var nation in world.Nations)
        {
            nation.ScienceRemainder *= 100;
            nation.CultureRemainder *= 100;
        }

    }

    private static void UpgradeSettlementHealth(World world)
    {
        foreach (var city in world.Settlements)
            foreach (var wall in ConstructionCatalog.Structures.Where(s => Campaign.IsSettlementWall(s.Id) && Campaign.HasStructure(city, s)))
                city.Health += city.PlacedStructures.FirstOrDefault(s => s.Id == wall.Id)?.Health ?? wall.DefenseHealth;
    }

    private static void NormalizePeopleNames(World world)
    {
        if (world.AwaitingCivilization && world.Nations[0].CivilizationId.Length > 0 &&
            !CivilizationLineages.Successors(world.Nations[0].CivilizationId).Any(l => Civilizations[l.SuccessorId].EraId == world.Era))
        {
            world.AwaitingCivilization = false;
            world.Chronicle.Add("No successor is recorded in this era; your current people retain their inheritance.");
            if (world.Chronicle.Count > 80) world.Chronicle.RemoveAt(0);
        }
        SettlementNames.Normalize(world);
        if (world.SystemsEnabled)
        {
            var visible = Campaign.VisiblePlots(world);
            foreach (int owner in world.Units.Where(u => u.TransportId is null && visible.Contains(u.Plot)).Select(u => u.Owner)
                .Concat(world.Settlements.Where(c => visible.Contains(c.Plot)).Select(c => c.Owner))
                .Concat(world.Relations.Where(r => r.Actor == 0).Select(r => r.Other)).Distinct())
                if (owner != 0 && !world.MetNations.Contains(owner)) world.MetNations.Add(owner);
        }
        foreach (var nation in world.Nations)
            if (nation.HistoricalPeopleId.Length > 0)
                nation.Name = Peoples[nation.HistoricalPeopleId].DisplayName;
            else if (nation.CivilizationId.Length > 0 && nation.Name == Civilizations[nation.CivilizationId].Name)
                nation.Name = HistoricalGeography.PeopleName(nation.Name);
        var names = Campaign.NationDisplayNames(world);
        foreach (var nation in world.Nations) nation.Name = names[nation.Id];
    }

    private static void Validate(World world, bool legacyResearch = false, bool legacyHealth = false)
    {
        if (world is null || world.Width is < 18 or > 249 || world.Height is < 12 or > 249 ||
            !Enum.IsDefined(world.Map) ||
            !Enum.IsDefined(world.DisasterFrequency) || !Enum.IsDefined(world.DisasterDamage) || !Enum.IsDefined(world.AiAggression) ||
            world.Map == MapKind.ColossalEarth && (world.Width != 128 || world.Height != 128) ||
            world.Map == MapKind.FullScaleEarth && (world.Width != 249 || world.Height != 249) ||
            world.Era is < 0 or > 8 || world.Year < CivilizationCatalog.Eras[0].StartYear ||
            !Campaign.GameSpeeds.Contains(world.GameSpeed) ||
            world.Month is < 1 or > 12 ||
            CivilizationCatalog.EraForYear(world.Year) != world.Era || world.AwaitingCivilization && world.Era == 0 ||
            world.Turn < 1 || world.ActivePlayer != 0 ||
            world.Winner is int winner && (winner < 0 || world.Nations is null || winner >= world.Nations.Count) || world.Tiles is null ||
            world.Tiles.Length != world.Width * world.Height ||
            world.Tiles.Any(t => t is null || !Enum.IsDefined(t.Terrain)) ||
            world.Nations is null || world.Nations.Count is < 2 or > 2500 ||
            world.Settlements is null || world.Settlements.Count > 7500 ||
            world.Units is null || world.Units.Count > 15000 || world.Chronicle is null ||
            world.Chronicle.Count > 80 || world.Chronicle.Any(s => string.IsNullOrEmpty(s) || s.Length > 512))
            throw new InvalidDataException("Invalid world structure.");
        if (world.Nations.Where((n, i) => n is null || n.Id != i || string.IsNullOrWhiteSpace(n.Name) ||
            n.Name.Length > 64 || n.Gold < 0 || n.Science < 0 || n.Research is < 0 or > 3 ||
            n.ScienceRemainder is < 0 or >= Campaign.ProductionPrecision || n.CultureRemainder is < 0 or >= Campaign.ProductionPrecision ||
            n.CivilizationId is null || n.HistoricalPeopleId is null ||
            n.HistoricalPeopleId.Length > 0 && !Peoples.ContainsKey(n.HistoricalPeopleId) ||
            n.HomelandPlot != -1 && !world.ValidPlot(n.HomelandPlot) ||
            n.Traditions is null || n.Traditions.Count > 8 ||
            n.Traditions.Distinct().Count() != n.Traditions.Count ||
            n.Traditions.Any(id => id is null || !Civilizations.TryGetValue(id, out var c) || c.EraId >= world.Era) ||
            n.CivilizationId.Length > 0 && (!Civilizations.TryGetValue(n.CivilizationId, out var civilization) ||
                civilization.EraId > world.Era || i == 0 && world.AwaitingCivilization &&
                    civilization.EraId >= world.Era)).Any())
            throw new InvalidDataException("Invalid nation state.");
        if (world.Nations.Where(n => n.HistoricalPeopleId.Length > 0).Select(n => n.HistoricalPeopleId).Distinct().Count() !=
            world.Nations.Count(n => n.HistoricalPeopleId.Length > 0))
            throw new InvalidDataException("Historical peoples cannot be duplicated within a campaign.");
        var ids = new HashSet<int>();
        foreach (var city in world.Settlements)
            if (city is null || city.Id < 1 || !ids.Add(city.Id) || city.Owner < 0 || city.Owner >= world.Nations.Count ||
                !world.ValidPlot(city.Plot) || !world.Tiles[city.Plot].IsLand ||
                string.IsNullOrWhiteSpace(city.Name) || city.Name.Length > 64 ||
                city.Population is < 1 or > 10000 || city.Food < 0 || city.Production < 0 ||
                city.ProductionRemainder is < 0 or >= Campaign.ProductionPrecision ||
                city.Unrest is < 0 or > 3 || !Enum.IsDefined(city.Project) ||
                city.KitBuildings is null || city.KitBuildings.Count > Civilizations.Count ||
                city.KitBuildings.Distinct().Count() != city.KitBuildings.Count ||
                city.KitBuildings.Any(id => id is null || !Civilizations.TryGetValue(id, out var c) || c.EraId > world.Era) ||
                city.ProjectCivilizationId is null ||
                city.Project == Project.CivilizationBuilding && (
                    !Civilizations.TryGetValue(city.ProjectCivilizationId, out var projectCivilization) ||
                    projectCivilization.EraId > world.Era || city.KitBuildings.Contains(city.ProjectCivilizationId)) ||
                city.Project != Project.CivilizationBuilding && city.ProjectCivilizationId.Length > 0 ||
                city.Project == Project.Granary && city.Granary || city.Project == Project.Market && city.Market)
                throw new InvalidDataException("Invalid settlement state.");
        if (world.Settlements.Select(c => c.Plot).Distinct().Count() != world.Settlements.Count)
            throw new InvalidDataException("Settlements overlap.");
        var displayNames = Campaign.NationDisplayNames(world);
        foreach (var nation in world.Nations.Where(n => n.HistoricalPeopleId.Length > 0))
        {
            var people = Peoples[nation.HistoricalPeopleId];
            if (nation.Name != people.Name && nation.Name != people.DisplayName &&
                nation.Name != displayNames[nation.Id] && !Campaign.LegacyCapitalName(world, nation))
                throw new InvalidDataException("Invalid historical people's name.");
        }
        foreach (var unit in world.Units)
            if (unit is null || unit.Id < 1 || !ids.Add(unit.Id) || unit.Owner < 0 || unit.Owner >= world.Nations.Count ||
                !world.ValidPlot(unit.Plot) ||
                unit.CivilizationId is null || unit.CivilizationId.Length > 0 && (
                    !Civilizations.TryGetValue(unit.CivilizationId, out var civilization) || civilization.EraId > world.Era) ||
                unit.PreviousPlot != -1 && !world.ValidPlot(unit.PreviousPlot) ||
                unit.TargetPlot != -1 && !world.ValidPlot(unit.TargetPlot) ||
                unit.MovementQueue is null || unit.MovementQueue.Count > 32 ||
                unit.MovementQueue.Count > 0 && unit.TargetPlot < 0 ||
                unit.MovementQueue.Any(plot => !world.ValidPlot(plot)) ||
                unit.PreviousMoveTurn < -1 || unit.PreviousMoveTurn > world.Turn ||
                (unit.PreviousPlot == -1) != (unit.PreviousMoveTurn == -1) ||
                !Enum.IsDefined(unit.Kind) || !Enum.IsDefined(unit.StandingOrder) ||
                unit.StandingOrder != UnitStandingOrder.None && (unit.TargetPlot >= 0 || unit.MovementQueue.Count > 0) ||
                unit.Health is < 1 or > 100 || unit.Moves < 0)
                throw new InvalidDataException("Invalid unit state.");
        if (ids.Count == 0 || world.NextId <= ids.Max()) throw new InvalidDataException("The entity identity counter is invalid.");
        Campaign.ValidateSavedProgression(world);
        Campaign.ValidateResearchQueues(world);
        Campaign.ValidateWorldSystems(world);
        Campaign.ValidateSavedRoster(world);
        Campaign.ValidateStrategicSystems(world);
        Campaign.ValidateConstruction(world, legacyResearch);
        Campaign.ValidateSettlementDefense(world, legacyHealth);
        Campaign.ValidateProductionQueues(world, legacyResearch);
        Campaign.ValidateDiplomaticDeals(world);
    }
}
