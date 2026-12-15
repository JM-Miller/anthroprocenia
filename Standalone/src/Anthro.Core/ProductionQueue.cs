namespace Anthro.Core;

public sealed partial class Campaign
{
    public static string OrderName(ProductionOrder order) => order.Project switch
    {
        Project.Structure => ConstructionCatalog.Get(order.DefinitionId).Name,
        Project.UnitType => UnitRoster.Get(order.DefinitionId).Name,
        Project.CivilizationBuilding => CivilizationCatalog.Get(order.DefinitionId).UniqueBuildingName,
        _ => order.Project.ToString()
    };

    public CommandResult EnqueueProduction(int actor, int cityId, ProductionOrder order)
    {
        var city = State.Settlements.FirstOrDefault(c => c.Id == cityId && c.Owner == actor);
        if (!CanAct(actor) || city is null) return CommandResult.Fail("Select your active settlement.");
        if (order.Project == Project.Structure && ConstructionCatalog.TryGet(order.DefinitionId, out var legacyDefinition) &&
            legacyDefinition.LegacyProject is Project legacy)
            order = order with { Project = legacy, DefinitionId = "" };
        if (city.ProductionQueue.Count >= 32) return CommandResult.Fail("The production queue holds at most 32 orders.");
        var valid = ValidateProductionOrder(State, city, order);
        if (!valid.Success) return valid;
        if (order.Project is not (Project.UnitType or Project.Guard or Project.Founder) &&
            (city.ProductionQueue.Any(o => o == order || o.Project == order.Project && o.DefinitionId == order.DefinitionId) ||
             city.Project == order.Project && (order.Project != Project.Structure || city.ProjectStructureId == order.DefinitionId)))
            return CommandResult.Fail("That municipal work is already queued or in progress.");
        city.ProductionQueue.Add(order);
        if (city.Project == Project.None) StartNextProduction(city);
        return CommandResult.Ok($"{OrderName(order)} joins {city.Name}'s production queue.");
    }

    public CommandResult EditProductionQueue(int actor, int cityId, int index, int? destination)
    {
        var city = State.Settlements.FirstOrDefault(c => c.Id == cityId && c.Owner == actor);
        if (!CanAct(actor) || city is null || index < 0 || index >= city.ProductionQueue.Count ||
            destination is int next && (next < 0 || next >= city.ProductionQueue.Count))
            return CommandResult.Fail("Choose an existing production queue entry.");
        var order = city.ProductionQueue[index];
        city.ProductionQueue.RemoveAt(index);
        if (destination is int position) city.ProductionQueue.Insert(position, order);
        return CommandResult.Ok(destination is null ? "The queued order is removed." : "The production queue is reordered.");
    }

    public CommandResult PlaceQueuedProduction(int actor, int cityId, int index, BuildSite? site)
    {
        var city = State.Settlements.FirstOrDefault(c => c.Id == cityId && c.Owner == actor);
        if (!CanAct(actor) || city is null || index < 0 || index >= city.ProductionQueue.Count)
            return CommandResult.Fail("Choose a queued construction order.");
        var order = city.ProductionQueue[index] with { Site = site };
        var valid = ValidateProductionOrder(State, city, order);
        if (!valid.Success) return valid;
        city.ProductionQueue[index] = order;
        return CommandResult.Ok("The queued construction parcel is selected.");
    }

    private static CommandResult ValidateProductionOrder(World world, Settlement city, ProductionOrder? order, bool legacyResearch = false)
    {
        if (order is null || order.DefinitionId is null || !Enum.IsDefined(order.Project) || order.Project == Project.None)
            return CommandResult.Fail("Choose a valid production order.");
        bool valid = order.Project switch
        {
            Project.Structure => ConstructionCatalog.TryGet(order.DefinitionId, out var definition) &&
                definition.Era <= world.Era && !HasStructure(city, definition) &&
                (legacyResearch || definition.RequiredNode.Length == 0 || world.Nations[city.Owner].Unlocks.Contains(definition.RequiredNode)),
            Project.UnitType => UnitRoster.TryGet(order.DefinitionId, out var type) && type.Era <= world.Era &&
                HasUnitDesign(world.Nations[city.Owner], type) &&
                (type.Region == UnitRegion.Global || (type.Region == UnitRegion.NewWorld) ==
                    ProgressionCatalog.IsNewWorld(world.Nations[city.Owner])),
            Project.CivilizationBuilding => order.DefinitionId == world.Nations[city.Owner].CivilizationId &&
                order.DefinitionId.Length > 0 && !city.KitBuildings.Contains(order.DefinitionId) &&
                (legacyResearch || world.Nations[city.Owner].Unlocks.Count == 0 || world.Nations[city.Owner].Unlocks.Contains(
                    $"civic-{CivilizationCatalog.Get(order.DefinitionId).EraId}-0")),
            Project.Granary => order.DefinitionId.Length == 0 && !city.Granary,
            Project.Market => order.DefinitionId.Length == 0 && !city.Market,
            Project.Guard => order.DefinitionId.Length == 0 || world.Nations[city.Owner].Unlocks.Contains(order.DefinitionId) &&
                ProgressionCatalog.Nodes.Any(n => n.Id == order.DefinitionId && n.Tree == ProgressionTree.Unit),
            Project.Founder => order.DefinitionId.Length == 0,
            _ => false
        };
        if (!valid || order.Site is not null && (order.Project is not
            (Project.Structure or Project.Granary or Project.Market or Project.CivilizationBuilding) ||
            !ValidBuildSite(world, city, order.Site)))
            return CommandResult.Fail("This production order or construction parcel is unavailable.");
        return CommandResult.Ok("The production order is available.");
    }

    private void StartNextProduction(Settlement city)
    {
        if (city.Project != Project.None || city.ProductionQueue.Count == 0) return;
        var next = city.ProductionQueue[0];
        CommandResult result = next.Project switch
        {
            Project.Structure => QueueStructure(city.Owner, city.Id, next.DefinitionId),
            Project.UnitType => QueueUnitType(city.Owner, city.Id, next.DefinitionId),
            // Project.Guard when next.DefinitionId.Length > 0 => QueueUnit(city.Owner, city.Id, next.DefinitionId),
            _ => Queue(city.Owner, city.Id, next.Project)
        };
        if (!result.Success)
        {
            Record($"{city.Name}'s production queue waits: {result.Message}");
            return;
        }
        city.ProjectSite = next.Site;
        city.ProductionQueue.RemoveAt(0);
    }

    internal static void ValidateProductionQueues(World world, bool legacyResearch = false)
    {
        foreach (var city in world.Settlements)
            if (city.ProductionQueue is null || city.ProductionQueue.Count > 32 ||
                city.ProductionQueue.Any(o => !ValidateProductionOrder(world, city, o, legacyResearch).Success))
                throw new InvalidDataException("Invalid production queue.");
    }

    internal static void UpgradeProductionResearch(World world)
    {
        foreach (var city in world.Settlements)
        {
            var active = city.Project switch
            {
                Project.Structure => new ProductionOrder(city.Project, city.ProjectStructureId, city.ProjectSite),
                Project.CivilizationBuilding => new ProductionOrder(city.Project, city.ProjectCivilizationId, city.ProjectSite),
                _ => null
            };
            bool withdrawn = false;
            if (active is not null && !ValidateProductionOrder(world, city, active).Success)
            {
                city.Project = Project.None;
                city.ProjectStructureId = city.ProjectCivilizationId = "";
                city.ProjectSite = null;
                withdrawn = true;
            }
            withdrawn |= city.ProductionQueue.RemoveAll(order => !ValidateProductionOrder(world, city, order).Success) > 0;
            if (!withdrawn) continue;
            world.Chronicle.Add($"T{world.Turn}  {city.Name} withdraws construction awaiting newly required arts; its gathered work is retained.");
            if (world.Chronicle.Count > 80) world.Chronicle.RemoveAt(0);
        }
    }
}
