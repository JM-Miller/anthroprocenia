using System.Text.Json;
using System.Text.Json.Serialization;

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
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    private static readonly IReadOnlyDictionary<string, CivilizationDefinition> Civilizations =
        CivilizationCatalog.Eras.SelectMany(e => e.Civilizations).ToDictionary(c => c.Id, StringComparer.Ordinal);
    private static readonly IReadOnlyDictionary<string, HistoricalPeople> Peoples =
        HistoricalGeography.RelatedPeoples.ToDictionary(p => p.Id, StringComparer.Ordinal);

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AnthroproceniaStandalone", "campaign.json");

    public static World Clone(World world) =>
        JsonSerializer.Deserialize<World>(JsonSerializer.Serialize(world, Options), Options)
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
                JsonSerializer.Serialize(stream, new Envelope { State = campaign.State, History = campaign.History.ToList() }, Options);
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
            envelope = JsonSerializer.Deserialize<Envelope>(File.ReadAllText(path), Options)
                ?? throw new InvalidDataException("The save is empty.");
        }
        catch (JsonException error) { throw new InvalidDataException("The save contains invalid campaign data.", error); }
        if (envelope.Version != 1) throw new InvalidDataException("Unsupported save version.");
        Validate(envelope.State);
        if (envelope.History is null || envelope.History.Count is < 1 or > 40)
            throw new InvalidDataException("Invalid Chronicle history.");
        int turn = 0, year = int.MinValue, month = 1;
        foreach (var snapshot in envelope.History)
        {
            Validate(snapshot);
            if (snapshot.Seed != envelope.State.Seed || snapshot.Map != envelope.State.Map ||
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
        NormalizePeopleNames(envelope.State);
        foreach (var snapshot in envelope.History) NormalizePeopleNames(snapshot);
        return new Campaign(envelope.State, envelope.History);
    }

    private static void NormalizePeopleNames(World world)
    {
        foreach (var nation in world.Nations)
            if (nation.HistoricalPeopleId.Length > 0)
                nation.Name = Peoples[nation.HistoricalPeopleId].DisplayName;
            else if (nation.CivilizationId.Length > 0 && nation.Name == Civilizations[nation.CivilizationId].Name)
                nation.Name = HistoricalGeography.PeopleName(nation.Name);
    }

    private static void Validate(World world)
    {
        if (world is null || world.Width is < 18 or > 249 || world.Height is < 12 or > 249 ||
            !Enum.IsDefined(world.Map) || world.Map == MapKind.ColossalEarth && (world.Width != 128 || world.Height != 128) ||
            world.Map == MapKind.FullScaleEarth && (world.Width != 249 || world.Height != 249) ||
            world.Era is < 0 or > 8 || world.Year < CivilizationCatalog.Eras[0].StartYear ||
            world.Month is < 1 or > 12 ||
            CivilizationCatalog.EraForYear(world.Year) != world.Era || world.AwaitingCivilization && world.Era == 0 ||
            world.Turn < 1 || world.ActivePlayer != 0 ||
            world.Winner is int winner && (winner < 0 || world.Nations is null || winner >= world.Nations.Count) || world.Tiles is null ||
            world.Tiles.Length != world.Width * world.Height ||
            world.Tiles.Any(t => t is null || !Enum.IsDefined(t.Terrain)) ||
            world.Nations is null || world.Nations.Count is < 2 or > 300 ||
            world.Settlements is null || world.Settlements.Count > 900 ||
            world.Units is null || world.Units.Count > 15000 || world.Chronicle is null ||
            world.Chronicle.Count > 80 || world.Chronicle.Any(s => string.IsNullOrEmpty(s) || s.Length > 512))
            throw new InvalidDataException("Invalid world structure.");
        if (world.Nations.Where((n, i) => n is null || n.Id != i || string.IsNullOrWhiteSpace(n.Name) ||
            n.Name.Length > 64 || n.Gold < 0 || n.Science < 0 || n.Research is < 0 or > 3 ||
            n.CivilizationId is null || n.HistoricalPeopleId is null ||
            n.HistoricalPeopleId.Length > 0 && (!Peoples.TryGetValue(n.HistoricalPeopleId, out var people) ||
                n.Name != people.Name && n.Name != people.DisplayName) ||
            n.HomelandPlot != -1 && !world.ValidPlot(n.HomelandPlot) ||
            n.Traditions is null || n.Traditions.Count > 8 ||
            n.Traditions.Distinct().Count() != n.Traditions.Count ||
            n.Traditions.Any(id => id is null || !Civilizations.TryGetValue(id, out var c) || c.EraId >= world.Era) ||
            n.CivilizationId.Length > 0 && (!Civilizations.TryGetValue(n.CivilizationId, out var civilization) ||
                civilization.EraId != (i == 0 && world.AwaitingCivilization ? world.Era - 1 : world.Era))).Any())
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
        foreach (var unit in world.Units)
            if (unit is null || unit.Id < 1 || !ids.Add(unit.Id) || unit.Owner < 0 || unit.Owner >= world.Nations.Count ||
                !world.ValidPlot(unit.Plot) ||
                unit.CivilizationId is null || unit.CivilizationId.Length > 0 && (
                    !Civilizations.TryGetValue(unit.CivilizationId, out var civilization) || civilization.EraId > world.Era) ||
                unit.PreviousPlot != -1 && !world.ValidPlot(unit.PreviousPlot) ||
                unit.PreviousMoveTurn < -1 || unit.PreviousMoveTurn > world.Turn ||
                (unit.PreviousPlot == -1) != (unit.PreviousMoveTurn == -1) ||
                !Enum.IsDefined(unit.Kind) || unit.Health is < 1 or > 100 || unit.Moves < 0)
                throw new InvalidDataException("Invalid unit state.");
        if (ids.Count == 0 || world.NextId <= ids.Max()) throw new InvalidDataException("The entity identity counter is invalid.");
        Campaign.ValidateSavedProgression(world);
        Campaign.ValidateWorldSystems(world);
        Campaign.ValidateSavedRoster(world);
        Campaign.ValidateStrategicSystems(world);
        Campaign.ValidateConstruction(world);
    }
}
