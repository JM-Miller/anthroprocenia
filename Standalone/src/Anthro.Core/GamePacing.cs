namespace Anthro.Core;

public sealed partial class Campaign
{
    public static IReadOnlyList<int> GameSpeeds { get; } = Array.AsReadOnly(new[] { 1, 4, 12, 24, 36, 48, 60 });

    public int ScaleCost(int cost) => checked((int)(((long)cost + State.GameSpeed - 1) / State.GameSpeed));
    private long ScaledCostUnits(int cost) => ((long)cost * ProductionPrecision + State.GameSpeed - 1) / State.GameSpeed;
    private long ScaledWorkUnits(int cost) => ((long)cost * (ProductionPrecision / 5) + State.GameSpeed - 1) / State.GameSpeed;
    public decimal ResearchCostRequired(string id) => (decimal)ScaledCostUnits(ProgressionCatalog.Get(id).Cost) / ProductionPrecision;
    private static long ResearchFundsUnits(Nation nation, bool civic) => civic ?
        (long)nation.Culture * ProductionPrecision + nation.CultureRemainder :
        (long)nation.Science * ProductionPrecision + nation.ScienceRemainder;
    public static decimal ResearchReserves(Nation nation, bool civic) => (decimal)ResearchFundsUnits(nation, civic) / ProductionPrecision;
    private void SpendResearch(Nation nation, bool civic, int cost)
    {
        long remaining = ResearchFundsUnits(nation, civic) - ScaledCostUnits(cost);
        if (remaining < 0) throw new InvalidOperationException("Research funds cannot cover this unlock.");
        if (civic) { nation.Culture = (int)(remaining / ProductionPrecision); nation.CultureRemainder = (int)(remaining % ProductionPrecision); }
        else { nation.Science = (int)(remaining / ProductionPrecision); nation.ScienceRemainder = (int)(remaining % ProductionPrecision); }
    }
    private static long ProductionUnits(Settlement city) => (long)city.Production * ProductionPrecision + city.ProductionRemainder;
    public static decimal ProductionWorkAccrued(Settlement city) => (decimal)ProductionUnits(city) / ProductionPrecision;
    private long ProductionCostUnits(Settlement city) =>
        ScaledWorkUnits(UnscaledProjectCost(city));
    public decimal ProductionWorkRequired(Settlement city) => (decimal)ProductionCostUnits(city) / ProductionPrecision;
    public int PurchaseCost(Settlement city) =>
        checked((int)((Math.Max(0, ProductionCostUnits(city) - ProductionUnits(city)) * 4 +
        ProductionPrecision - 1) / ProductionPrecision));

    public int SettlementWorkRate(Settlement city)
    {
        var nation = State.Nations[city.Owner];
        return Math.Max(1, 2 + city.Population / 2 + (nation.Research >= 2 ? 1 : 0) +
            SettlementBonus(city).Production - (nation.LeaderVacantUntil > State.Turn ? 1 : 0));
    }

    private long SettlementWorkUnits(Settlement city) =>
        2L * ProductionPrecision + (long)SettlementWorkRate(city) * (ProductionPrecision / ProductionMonths);

    public (decimal Work, int Gold, int Knowledge, int Culture, int Food) SettlementYields(Settlement city)
    {
        if (city.Unrest > 0) return (0, 0, 0, 0, 0);
        var nation = State.Nations[city.Owner];
        var bonus = SettlementBonus(city);
        return ((decimal)SettlementWorkUnits(city) / ProductionPrecision,
            3 + city.Population + bonus.Gold,
            city.Population + (nation.Research >= 3 ? 2 : 0) + bonus.Science,
            city.Population, 2 + (nation.Research >= 1 ? 1 : 0) + bonus.Food);
    }

    private int WorkTurns(Settlement city, long remaining)
    {
        long rate = SettlementWorkUnits(city);
        return checked((int)((Math.Max(0, remaining) + rate - 1) / rate));
    }

    public int ProductionTurnsRemaining(Settlement city) => city.Project == Project.None ? 0 :
        checked(city.Unrest + WorkTurns(city, ProductionCostUnits(city) - ProductionUnits(city)));

    private static Settlement OrderProject(Settlement city, ProductionOrder order) => new()
    {
        Owner = city.Owner, Project = order.Project,
        ProjectEquipmentId = order.Project == Project.UnitType ? order.DefinitionId : "",
        // ProjectEquipmentId = order.Project == Project.Guard ? order.DefinitionId : "",
        ProjectUnitTypeId = order.Project == Project.UnitType ? order.DefinitionId : "",
        ProjectStructureId = order.Project == Project.Structure ? order.DefinitionId : "",
        ProjectCivilizationId = order.Project == Project.CivilizationBuilding ? order.DefinitionId : ""
    };

    public decimal ProductionOrderWork(Settlement city, int index) =>
        ProductionOrderWork(city, city.ProductionQueue[index]);

    public decimal ProductionOrderWork(Settlement city, ProductionOrder order) =>
        ProductionWorkRequired(OrderProject(city, order));

    public int ProductionOrderTurns(Settlement city, ProductionOrder order) =>
        checked(city.Unrest + WorkTurns(city, ProductionCostUnits(OrderProject(city, order))));

    public int ProductionQueueTurnsRemaining(Settlement city, int index)
    {
        if (index < 0 || index >= city.ProductionQueue.Count) throw new ArgumentOutOfRangeException(nameof(index));
        long required = city.Project == Project.None ? 0 : ProductionCostUnits(city);
        for (int i = 0; i <= index; i++)
            required = checked(required + ProductionCostUnits(OrderProject(city, city.ProductionQueue[i])));
        return checked(city.Unrest + Math.Max(1, WorkTurns(city, required - ProductionUnits(city))));
    }

    public int ResearchYieldPerTurn(int actor, bool civic)
    {
        var nation = State.Nations[actor];
        int yield = civic && HasProgression(actor) ? 2 + State.Era / 3 : 0;
        foreach (var city in State.Settlements.Where(c => c.Owner == actor && c.Unrest == 0))
            yield += civic ? city.Population :
                city.Population + (nation.Research >= 3 ? 2 : 0) + SettlementBonus(city).Science;
        return yield;
    }

    public int? ResearchTurnsRemaining(int actor, string id)
    {
        var node = ProgressionCatalog.Get(id);
        if (node.Tree is not (ProgressionTree.Technology or ProgressionTree.Civic))
            throw new ArgumentException("Select a technology or civic.", nameof(id));
        if (ProgressionCompleted(actor, id)) return 0;
        var nation = State.Nations[actor];
        long remaining = Math.Max(0, ScaledCostUnits(node.Cost) - ResearchFundsUnits(nation, node.Tree == ProgressionTree.Civic));
        if (remaining == 0) return 1;
        int rate = ResearchYieldPerTurn(actor, node.Tree == ProgressionTree.Civic);
        long units = (long)rate * ProductionPrecision;
        return rate <= 0 ? null : checked((int)((remaining + units - 1) / units));
    }

    public int? ResearchQueueTurnsRemaining(int actor, ProgressionTree tree, int index)
    {
        if (tree is not (ProgressionTree.Technology or ProgressionTree.Civic))
            throw new ArgumentException("Select a technology or civic queue.", nameof(tree));
        var nation = State.Nations[actor];
        var queue = ResearchQueue(nation, tree);
        if (index < 0 || index >= queue.Count) throw new ArgumentOutOfRangeException(nameof(index));
        long funds = ResearchFundsUnits(nation, tree == ProgressionTree.Civic);
        long rate = (long)ResearchYieldPerTurn(actor, tree == ProgressionTree.Civic) * ProductionPrecision;
        string active = ActiveResearch(nation, tree);
        int turns = 0;
        foreach (string id in (active.Length == 0 ? Enumerable.Empty<string>() : new[] { active })
            .Concat(queue.Take(index + 1)))
        {
            long cost = ScaledCostUnits(ProgressionCatalog.Get(id).Cost);
            if (rate == 0 && funds < cost) return null;
            int wait = rate == 0 ? 1 : checked((int)Math.Max(1, (Math.Max(0, cost - funds) + rate - 1) / rate));
            funds = checked(funds + rate * wait - cost);
            turns = checked(turns + wait);
        }
        return turns;
    }
}
