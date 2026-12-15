namespace Anthro.Core;

public sealed partial class Campaign
{
    public static bool HasStructure(Settlement city, StructureDefinition definition) =>
        definition.LegacyProject == Project.Granary ? city.Granary :
        definition.LegacyProject == Project.Market ? city.Market : city.Structures.Contains(definition.Id);

    public IReadOnlyList<StructureDefinition> AvailableStructures(int actor, int cityId) =>
        ConstructionCatalog.Structures.Where(s => CanQueueStructure(actor, cityId, s.Id).Success).ToArray();

    public CommandResult CanQueueStructure(int actor, int cityId, string structureId)
    {
        var city = State.Settlements.FirstOrDefault(c => c.Owner == actor && c.Id == cityId);
        if (!CanAct(actor) || city is null) return CommandResult.Fail("Select one of your active settlements.");
        if (!ConstructionCatalog.TryGet(structureId, out var definition)) return CommandResult.Fail("Unknown municipal work.");
        if (HasStructure(city, definition)) return CommandResult.Fail("This hold already has that municipal work.");
        if (definition.Era > State.Era || definition.RequiredNode.Length > 0 &&
            !State.Nations[actor].Unlocks.Contains(definition.RequiredNode))
            return CommandResult.Fail("This municipal work needs its era and research.");
        if (definition.RequiredStructures.Any(id => !HasStructure(city, ConstructionCatalog.Get(id))))
            return CommandResult.Fail("Complete the required buildings or districts first.");
        return CommandResult.Ok($"Raise {definition.Name} for {StructureWorkCost(actor, structureId)} work.");
    }

    public decimal StructureWorkCost(int actor, string structureId) =>
        ScaleWork(actor, ConstructionCatalog.Get(structureId).WorkCost, false);

    public CommandResult QueueStructure(int actor, int cityId, string structureId)
    {
        var valid = CanQueueStructure(actor, cityId, structureId);
        if (!valid.Success) return valid;
        var city = State.Settlements.First(c => c.Id == cityId);
        var definition = ConstructionCatalog.Get(structureId);
        if (definition.LegacyProject is Project legacy) return Queue(actor, cityId, legacy);
        city.Project = Project.Structure;
        city.ProjectStructureId = structureId;
        city.ProjectCivilizationId = "";
        city.ProjectEquipmentId = "";
        city.ProjectUnitTypeId = "";
        city.ProjectSite = null;
        return CommandResult.Ok($"{city.Name} prepares {definition.Name}.");
    }

    public static string ProjectName(Settlement city) => city.Project switch
    {
        Project.UnitType => UnitRoster.Get(city.ProjectUnitTypeId).Name,
        Project.Structure => ConstructionCatalog.Get(city.ProjectStructureId).Name,
        // Project.Granary or Project.Market => ConstructionCatalog.ForProject(city.Project).Name,
        Project.CivilizationBuilding => CivilizationCatalog.Get(city.ProjectCivilizationId).UniqueBuildingName,
        // Project.Guard => "Brawler",
        // Project.Founder => "Settler",
        _ => city.Project.ToString()
    };

    private KitBonus ConstructionBonus(Settlement city)
    {
        KitBonus bonus = new();
        foreach (var definition in ConstructionCatalog.Structures)
            if (HasStructure(city, definition)) bonus = Add(bonus, definition.Bonus);
        return bonus;
    }

    internal static void ValidateConstruction(World world, bool legacyResearch = false)
    {
        foreach (var city in world.Settlements)
        {
            if (city.Structures is null || city.Structures.Count > ConstructionCatalog.Structures.Count ||
                city.Structures.Distinct(StringComparer.Ordinal).Count() != city.Structures.Count ||
                city.ProjectStructureId is null ||
                city.Project != Project.Structure && city.ProjectStructureId.Length != 0)
                throw new InvalidDataException("Invalid settlement municipal works.");
            foreach (string id in city.Structures)
            {
                if (!ConstructionCatalog.TryGet(id, out var definition) || definition.LegacyProject is not null ||
                    definition.Era > world.Era ||
                    definition.RequiredStructures.Any(required => !HasStructure(city, ConstructionCatalog.Get(required))))
                    throw new InvalidDataException($"Invalid built municipal work '{id}'.");
            }
            if (city.Project == Project.Structure &&
                (!ConstructionCatalog.TryGet(city.ProjectStructureId, out var project) ||
                    project.LegacyProject is not null || project.Era > world.Era || HasStructure(city, project) ||
                    !legacyResearch && project.RequiredNode.Length > 0 && !world.Nations[city.Owner].Unlocks.Contains(project.RequiredNode) ||
                    project.RequiredStructures.Any(required => !HasStructure(city, ConstructionCatalog.Get(required))) ||
                    city.ProjectUnitTypeId.Length != 0 || city.ProjectEquipmentId.Length != 0 ||
                    city.ProjectCivilizationId.Length != 0))
                throw new InvalidDataException("Invalid municipal production order.");
        }
    }
}
