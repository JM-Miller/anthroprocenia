namespace Anthro.Core;

public sealed partial class Campaign
{

    private void AiTurn(int actor)
    {
        ResolveInheritedCouncilOrders(actor);
        var metric = TurnMetricStart();
        PlanProgression(actor);
        TurnMetric("AI progression", metric);
        metric = TurnMetricStart();
        RefreshExploration(actor);
        TurnMetric("AI exploration", metric);
        metric = TurnMetricStart();
        PlanRandomDiplomacy(actor);
        TurnMetric("AI random diplomacy", metric);
        metric = TurnMetricStart();
        PlanAiDiplomacy(actor);
        PlanAiSettlements(actor);
        TurnMetric("AI settlement planning", metric);
        metric = TurnMetricStart();
        ExecuteAiUnitOrders(actor);
        TurnMetric("AI movement", metric);
    }

    private void PlanAiDiplomacy(int actor)
    {
        double aggression = TuningMultiplier(State.AiAggression);
        int interval = State.AiAggression == TuningLevel.Low ? 10 : 5;
        int targets = (int)(2 * aggression);
        if (State.SystemsEnabled && State.Turn % interval == actor % interval)
        {
            var capital = Capital(State, actor);
            bool atWar = AiHasWars(actor);
            if (capital is not null)
                foreach (int other in State.Settlements.Where(c => c.Owner != actor &&
                    State.Distance(c.Plot, capital.Plot) <= 12).Select(c => c.Owner).Distinct()
                    .OrderBy(n => AreHostile(State, actor, n) ? 0 : 1)
                    .ThenBy(n => SystemsHash(State.Seed, actor * 307 + n, State.Turn)).Take(targets))
                {
                    if (AreHostile(State, actor, other))
                    {
                        if (AiReadyForPeace(actor, other))
                            ProposeTreaty(actor, other, DiplomaticTreaty.Peace);
                    }
                    else if (!atWar && !AiHasWars(other))
                    {
                        bool subject = CanProposeSubjugation(actor, other).Success &&
                            ProposeSubjugation(actor, other).Success;
                        // Normal AI retains its peaceful diplomacy; higher levels also initiate conquest.
                        if (!subject && aggression > 1 && State.Nations[actor].OverlordId is null &&
                            Strength(actor) >= Strength(other) &&
                            SystemsHash(State.Seed, actor * 397 + other, State.Turn) % 100 < 25 * (aggression / 2))
                            atWar = ProposeTreaty(actor, other, DiplomaticTreaty.War).Success;
                    }
                }
        }
    }

    private bool AiHasWars(int actor) => State.Relations.Any(r => !r.Peace && (r.Actor == actor || r.Other == actor)) ||
        !State.DefaultPeace && State.Nations.Any(n => n.Id != actor && AreHostile(State, actor, n.Id));

    private bool AiReadyForPeace(int actor, int target)
    {
        var relation = Relation(State, actor, target);
        int delay = (int)(ProposalCooldown * Math.Max(1, TuningMultiplier(State.AiAggression)));
        return (relation is null || State.Turn - relation.LastChangedTurn >= delay) &&
            (State.Nations[actor].OverlordId is not int ruler || !AreHostile(State, ruler, target));
    }

    private void PlanAiSettlements(int actor)
    {
        foreach (var city in State.Settlements.Where(c => c.Owner == actor).OrderBy(c => c.Id))
        {
            int remaining = 3 - State.Settlements.Count(c => c.Owner == actor);
            int founders = State.Units.Count(u => u.Owner == actor && u.Kind == UnitKind.Founder) +
                State.Settlements.Where(c => c.Owner == actor).Sum(c =>
                    (c.Project == Project.Founder || c.Project == Project.UnitType &&
                        UnitRoster.Get(c.ProjectUnitTypeId).Role == UnitRole.Settler ? 1 : 0) +
                    c.ProductionQueue.Count(o => o.Project == Project.Founder || o.Project == Project.UnitType &&
                        UnitRoster.Get(o.DefinitionId).Role == UnitRole.Settler));
            bool expand = remaining > founders && city.Population >= 2;
            if (expand && city.Project is Project.None or Project.Guard)
                Queue(actor, city.Id, Project.Founder);
            if ((city.Project == Project.Founder || city.Project == Project.UnitType &&
                UnitRoster.Get(city.ProjectUnitTypeId).Domain is UnitDomain.Coast or UnitDomain.Ocean) &&
                CanPurchase(actor, city.Id).Success && Purchase(actor, city.Id).Success)
                continue;
            if (city.Project != Project.None)
                continue;
            var recruitment = State.Nations[actor].CivilizationId.Length == 0 ? null : AiRecruitType(actor, city);
            if (!expand && recruitment?.Domain is UnitDomain.Coast or UnitDomain.Ocean && QueueUnitType(actor, city.Id, recruitment.Id).Success)
                continue;
            bool heritage = State.Nations[actor].CivilizationId.Length > 0 && !city.KitBuildings.Contains(State.Nations[actor].CivilizationId);
            var project = expand ? Project.Founder : heritage ? Project.CivilizationBuilding :
                !city.Granary ? Project.Granary : !city.Market ? Project.Market :
                State.Units.Count(u => u.Owner == actor) < 5 ? Project.Guard : Project.None;
            if (project != Project.None)
                Queue(actor, city.Id, project);
            else
            {
                var municipal = AvailableStructures(actor, city.Id).FirstOrDefault(s => s.LegacyProject is null);
                if (municipal is not null)
                    QueueStructure(actor, city.Id, municipal.Id);
            }

            if (project == Project.Guard && State.Nations[actor].CivilizationId.Length > 0)
            {
                var type = AiRecruitType(actor, city);
                if (type is not null)
                    QueueUnitType(actor, city.Id, type.Id);
            }
        }

    }

    private void ExecuteAiUnitOrders(int actor)
    {
        var companies = State.Units.Where(u => u.Owner == actor && u.StandingOrder == UnitStandingOrder.None).ToArray();
        aiCarriers = companies.Where(u => u.TransportId is null &&
            UnitType(u) is { } type && (type.CargoCapacity > 0 || type.SupplyCapacity > 0)).ToArray();
        aiPassengers = aiCarriers.Any(u => UnitType(u)?.Domain is UnitDomain.Coast or UnitDomain.Ocean)
            ? companies.Where(u => u.TransportId is null && State.Tiles[u.Plot].IsLand &&
                UnitType(u)?.Domain is null or UnitDomain.Land).ToArray() : [];
        foreach (int id in companies.OrderByDescending(u => u.Kind).ThenBy(u => u.Id).Select(u => u.Id).ToArray())
        {
            for (int step = 0; step < 3 && State.Winner is null; step++)
            {
                var unit = State.Units.FirstOrDefault(u => u.Id == id);
                if (unit is null || unit.Moves == 0 || unit.TransportId is not null)
                    break;
                if (unit.Kind == UnitKind.Founder)
                {
                    var foundingMetric = TurnMetricStart();
                    var founded = Found(actor, id);
                    TurnMetric("AI founding", foundingMetric);
                    if (founded.Success) break;
                }
                if (AiLogisticsOrder(actor, unit))
                    break;
                if (unit.TypeId.Length > 0 && AiRosterOrder(actor, unit))
                    break;
                int? next = NextStep(unit);
                if (next is null || !Move(actor, id, next.Value).Success)
                    break;
            }
        }

    }

    private int? NextStep(Unit unit)
    {
        bool naval = UnitType(unit)?.Domain is UnitDomain.Coast or UnitDomain.Ocean;
        bool navalCargo = naval && State.Units.Any(u => u.TransportId == unit.Id);
        if (unit.Kind == UnitKind.Guard && !navalCargo && (State.DefaultPeace && State.Relations.All(r => r.Peace) || !State.Units.Any(u => u.TransportId is null && AreHostile(State, unit.Owner, u.Owner)) && !State.Settlements.Any(c => AreHostile(State, unit.Owner, c.Owner))))
            return WanderStep(unit);
        var queue = new Queue<int>();
        var previous = new Dictionary<int, int>
        {
            [unit.Plot] = -1
        };
        queue.Enqueue(unit.Plot);
        int? destination = null;
        var friendly = State.Units.Where(u => u.TransportId is null && !AreHostile(State, unit.Owner, u.Owner) && u.Id != unit.Id && SameCompany(u, unit)).Select(u => u.Plot).ToHashSet();
        var enemies = State.Units.Where(u => u.TransportId is null && AreHostile(State, unit.Owner, u.Owner)).Select(u => u.Plot).ToHashSet();
        var enemyCities = State.Settlements.Where(c => AreHostile(State, unit.Owner, c.Owner)).Select(c => c.Plot).ToHashSet();
        while (queue.TryDequeue(out int plot))
        {
            if (previous.Count > 512)
                break;
            bool goal = unit.Kind == UnitKind.Founder ? State.Settlements.All(c => State.Distance(c.Plot, plot) >= 3) && !enemies.Contains(plot) : enemyCities.Contains(plot) || enemies.Contains(plot);
            if (naval && !goal)
                goal = State.Neighbors(plot).Any(p => enemyCities.Contains(p) || enemies.Contains(p));
            if (plot != unit.Plot && goal)
            {
                destination = plot;
                break;
            }

            foreach (int neighbor in State.Neighbors(plot).OrderBy(p => SystemsHash(State.Seed, unit.Id + p, State.Turn)))
            {
                if (!UnitDomainAllows(unit, neighbor) || previous.ContainsKey(neighbor) || friendly.Contains(neighbor) || !CanEnterTerritory(State, unit.Owner, neighbor))
                    continue;
                if (unit.Kind == UnitKind.Founder && (enemies.Contains(neighbor) || enemyCities.Contains(neighbor)))
                    continue;
                previous[neighbor] = plot;
                queue.Enqueue(neighbor);
            }
        }

        if (destination is null)
            return WanderStep(unit);
        int result = destination.Value;
        while (previous[result] != unit.Plot)
            result = previous[result];
        return result;
    }

    private int? WanderStep(Unit unit) => State.Neighbors(unit.Plot).Where(p => CanMove(unit.Owner, unit.Id, p).Success).OrderBy(p => p == unit.PreviousPlot ? 1 : 0).ThenBy(p => SystemsHash(State.Seed, unit.Id * 397 + p, State.Turn)).Select(p => (int? )p).FirstOrDefault();
}
