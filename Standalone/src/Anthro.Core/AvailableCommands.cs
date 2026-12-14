namespace Anthro.Core;

public sealed partial class Campaign
{
    public CommandResult CanMove(int actor, int id, int target)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == id && u.Owner == actor);
        if (!CanAct(actor) || unit is null || unit.TransportId is not null) return CommandResult.Fail("This company cannot receive your orders.");
        if (!State.ValidPlot(target) || !State.Neighbors(unit.Plot).Contains(target))
            return CommandResult.Fail("Choose an adjacent hex.");
        if (!UnitDomainAllows(unit, target)) return CommandResult.Fail("This hex is outside the company's movement domain.");
        if (!CanEnterTerritory(State, actor, target))
            return CommandResult.Fail("Negotiate Open Borders before entering this people's territory.");
        int cost = UnitMoveCost(unit, target);
        if (unit.Moves < cost) return CommandResult.Fail("Insufficient movement.");
        bool enemy = State.Units.Any(u => u.TransportId is null && u.Plot == target && AreHostile(State, actor, u.Owner)) ||
            State.Settlements.Any(c => (c.Plot == target || SettlementDefendsPlot(c, target)) &&
                AreHostile(State, actor, c.Owner));
        if (enemy && !FightingUnit(unit)) return CommandResult.Fail("Civilian companies cannot attack.");
        if (!enemy && State.Units.Any(u => u.TransportId is null && u.Plot == target && SameCompany(u, unit) && !AreHostile(State, actor, u.Owner)))
            return CommandResult.Fail("A company of this kind already occupies that hex.");
        return CommandResult.Ok("March or attack.");
    }

    public static int MovementCost(Tile tile) => tile.Terrain is Terrain.Forest or Terrain.Hills or
        Terrain.Mountain or Terrain.Jungle or Terrain.Marsh ? 2 : 1;

    public CommandResult CanFound(int actor, int id)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == id && u.Owner == actor);
        if (!CanAct(actor) || unit?.Kind != UnitKind.Founder || unit.TransportId is not null)
            return CommandResult.Fail("Select one of your Founders first.");
        if (unit.Moves < 1) return CommandResult.Fail("The Founders must rest until the next turn.");
        if (!State.Tiles[unit.Plot].IsLand || State.Settlements.Any(c => State.Distance(c.Plot, unit.Plot) < 3))
            return CommandResult.Fail("Found at least three hexes from every existing settlement.");
        if (State.SystemsEnabled && TerritoryOwner(State, unit.Plot) is int owner && owner >= 0 && owner != actor)
            return CommandResult.Fail("A settlement cannot be founded within another people's territory.");
        if (State.Settlements.Count(c => c.Owner == actor) >= 3)
            return CommandResult.Fail("Three settlements already answer your banners.");
        return CommandResult.Ok("Found a settlement.");
    }

    public CommandResult CanQueue(int actor, int cityId, Project project)
    {
        var city = State.Settlements.FirstOrDefault(c => c.Id == cityId && c.Owner == actor);
        if (!CanAct(actor) || city is null) return CommandResult.Fail("Select one of your settlements.");
        if (!Enum.IsDefined(project) || project is Project.None or Project.UnitType or Project.Structure)
            return CommandResult.Fail("Choose a valid project; roster recruitment and municipal work need a definition.");
        if (project == Project.Granary && city.Granary || project == Project.Market && city.Market)
            return CommandResult.Fail("This settlement already has that building.");
        if (project is Project.Granary or Project.Market &&
            !CanQueueStructure(actor, cityId, ConstructionCatalog.ForProject(project).Id).Success)
            return CommandResult.Fail("This building needs its era and required municipal works.");
        if (project == Project.Founder && city.Population < 2)
            return CommandResult.Fail("Founders require at least two population.");
        if (project == Project.CivilizationBuilding && (State.Nations[actor].CivilizationId.Length == 0 ||
            city.KitBuildings.Contains(State.Nations[actor].CivilizationId)))
            return CommandResult.Fail("This settlement already holds that heritage building, or has no such tradition.");
        if (project == Project.CivilizationBuilding && HasProgression(actor) &&
            !ProgressionCompleted(actor, $"civic-{CivilizationCatalog.Get(State.Nations[actor].CivilizationId).EraId}-0"))
            return CommandResult.Fail("Learn your people's founding civic before raising its heritage building.");
        return CommandResult.Ok("Choose this work.");
    }

    public CommandResult CanPurchase(int actor, int cityId)
    {
        var city = State.Settlements.FirstOrDefault(c => c.Id == cityId && c.Owner == actor);
        if (!CanAct(actor) || city is null) return CommandResult.Fail("Select one of your settlements.");
        if (city.Unrest > 0) return CommandResult.Fail("Purchases must wait until unrest ends.");
        if (city.Project == Project.None) return CommandResult.Fail("Choose a project before purchasing.");
        if (city.Project == Project.Founder && city.Population < 2)
            return CommandResult.Fail("Founders require at least two population.");
        if (!CanSpawn(city)) return CommandResult.Fail("Move the existing company away before commissioning another.");
        int price = PurchaseCost(city);
        if (State.Nations[actor].Gold < price) return CommandResult.Fail("The treasury cannot cover this commission.");
        return CommandResult.Ok($"Commission for {price} gold.");
    }

    public CommandResult CanRoad(int actor, int unitId)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor);
        if (!CanAct(actor) || unit is null || unit.TransportId is not null ||
            unit.TypeId.Length > 0 && UnitType(unit)?.CanBuild != true)
            return CommandResult.Fail("Select an active builder (or legacy company).");
        if (!State.Tiles[unit.Plot].IsLand) return CommandResult.Fail("Roads require land.");
        if (State.Tiles[unit.Plot].Road) return CommandResult.Fail("A road already crosses this hex.");
        if (unit.Moves == 0 || State.Nations[actor].Gold < RoadCost(actor))
            return CommandResult.Fail("Roads require gold and remaining movement.");
        return CommandResult.Ok($"Lay road - {RoadCost(actor)} gold.");
    }

    public CommandResult Wait(int actor, int unitId)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor);
        if (!CanAct(actor) || unit is null || unit.TransportId is not null || unit.Moves == 0)
            return CommandResult.Fail("This company cannot receive another order this turn.");
        unit.Moves = 0;
        unit.StandingOrder = UnitStandingOrder.None;
        return CommandResult.Ok("The company rests until the next turn.");
    }
}
