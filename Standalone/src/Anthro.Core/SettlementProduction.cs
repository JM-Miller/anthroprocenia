namespace Anthro.Core;

public sealed partial class Campaign
{

    public CommandResult Queue(int actor, int cityId, Project project)
    {
        var valid = CanQueue(actor, cityId, project);
        if (!valid.Success)
            return valid;
        var city = State.Settlements.First(c => c.Id == cityId && c.Owner == actor);
        if (project == Project.CivilizationBuilding)
        {
            string civilization = State.Nations[actor].CivilizationId;
            city.ProjectCivilizationId = civilization;
        }
        else
            city.ProjectCivilizationId = "";
        city.Project = project;
        city.ProjectEquipmentId = "";
        city.ProjectUnitTypeId = "";
        city.ProjectStructureId = "";
        city.ProjectSite = null;
        return CommandResult.Ok($"{city.Name} prepares {project.ToString().ToUpperInvariant()}.");
    }

    public CommandResult Purchase(int actor, int cityId)
    {
        var valid = CanPurchase(actor, cityId);
        if (!valid.Success)
            return valid;
        var city = State.Settlements.First(c => c.Id == cityId && c.Owner == actor);
        int price = PurchaseCost(city);
        if (State.Nations[actor].Gold < price)
            return CommandResult.Fail($"This commission costs {price} gold.");
        if (!CanSpawn(city))
            return CommandResult.Fail("Move the existing company away before commissioning another.");
        State.Nations[actor].Gold -= price;
        Complete(city);
        return CommandResult.Ok($"Commission fulfilled for {price} gold.");
    }

    private bool CanSpawn(Settlement city) => (city.Project != Project.Structure || CanQueueStructure(city.Owner, city.Id, city.ProjectStructureId).Success) && (city.Project is not (Project.Guard or Project.Founder or Project.UnitType) || State.Units.Count < 15000) && (city.Project == Project.UnitType ? TypedSpawnPlot(city, UnitRoster.Get(city.ProjectUnitTypeId))is not null && (UnitRoster.Get(city.ProjectUnitTypeId).Role != UnitRole.Settler || city.Population >= 2) : city.Project is not (Project.Guard or Project.Founder) || !State.Units.Any(u => u.TransportId is null && u.Plot == city.Plot && u.Kind == (city.Project == Project.Guard ? UnitKind.Guard : UnitKind.Founder)));

    private void Complete(Settlement city)
    {
        Record("!!!!!!11111!!!!!!");
        long remaining = Math.Max(0, ProductionUnits(city) - ProductionCostUnits(city));
        CompletePlacement(city);
        switch (city.Project)
        {
            case Project.UnitType:
                var type = UnitRoster.Get(city.ProjectUnitTypeId);
                State.Units.Add(new Unit { Id = State.NextId++, Owner = city.Owner, Plot = TypedSpawnPlot(city, type)!.Value, Kind = type.LegacyKind, TypeId = type.Id, Moves = 0, CivilizationId = State.Nations[city.Owner].CivilizationId });
                break;
            case Project.Guard:
            case Project.Founder:
                State.Units.Add(new Unit { Id = State.NextId++, Owner = city.Owner, Plot = city.Plot, Kind = city.Project == Project.Guard ? UnitKind.Guard : UnitKind.Founder, Moves = 0, CivilizationId = State.Nations[city.Owner].CivilizationId, EquipmentId = city.Project == Project.Guard ? city.ProjectEquipmentId : "" });
                break;
            case Project.Granary:
                city.Granary = true;
                break;
            case Project.Market:
                city.Market = true;
                break;
            case Project.CivilizationBuilding:
                city.KitBuildings.Add(city.ProjectCivilizationId);
                break;
            case Project.Structure:
                city.Structures.Add(city.ProjectStructureId);
                break;
        }

        string completed = ProjectName(city);
        Record($"{city.Name} completes {completed}.");
        city.Project = Project.None;
        city.ProjectCivilizationId = "";
        city.ProjectEquipmentId = "";
        city.ProjectUnitTypeId = "";
        city.ProjectStructureId = "";
        city.ProjectSite = null;
        city.Production = checked((int)(remaining / ProductionPrecision));
        city.ProductionRemainder = (int)(remaining % ProductionPrecision);
        StartNextProduction(city);
    }

    private void Economy(int actor)
    {
        var nation = State.Nations[actor];
        foreach (var city in State.Settlements.Where(c => c.Owner == actor).OrderBy(c => c.Id))
        {
            StartNextProduction(city);
            if (city.Unrest > 0)
            {
                city.Unrest--;
                continue;
            }

            var yields = SettlementYields(city);
            nation.Gold += yields.Gold;
            nation.Science += yields.Knowledge;
            nation.Culture += yields.Culture;
            city.Food += yields.Food;
            if (city.Food >= 6 + city.Population * 2)
            {
                city.Food -= 6 + city.Population * 2;
                city.Population++;
                Record($"{city.Name} grows to {city.Population} households.");
            }

            if (city.Project == Project.None)
                continue;
            long accumulated = city.ProductionRemainder + SettlementWorkUnits(city);
            city.Production += checked((int)(accumulated / ProductionPrecision));
            city.ProductionRemainder = (int)(accumulated % ProductionPrecision);
            while (city.Project != Project.None && ProductionUnits(city) >= ProductionCostUnits(city) 
            // && CanSpawn(city)
            )
                Complete(city);
        }

        if (nation.Unlocks.Count == 0 && nation.Research < ResearchCosts.Length &&
            ResearchFundsUnits(nation, false) >= ScaledCostUnits(ResearchCosts[nation.Research]))
        {
            SpendResearch(nation, false, ResearchCosts[nation.Research]);
            Record($"{nation.Name} learns {ResearchNames[nation.Research]}.");
            nation.Research++;
        }

        ResolveProgression(actor);
    }

    public static readonly string[] ResearchNames = ConstructionCatalog.LegacyResearch.Select(r => r.Name).ToArray();

    public static readonly int[] ResearchCosts = ConstructionCatalog.LegacyResearch.Select(r => r.Cost).ToArray();

    public static int Cost(Project project) => checked(ConstructionCatalog.BaseWorkCost(project) * (project == Project.Founder ? 8 : 4));
}
