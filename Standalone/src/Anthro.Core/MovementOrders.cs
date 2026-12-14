namespace Anthro.Core;

public sealed partial class Campaign
{
    public IReadOnlyList<int> MovementPath(int actor, int unitId, int target)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor && u.TransportId is null);
        return unit is null ? [] : FindMovementPath(unit, unit.Plot, target);
    }

    private IReadOnlyList<int> FindMovementPath(Unit unit, int start, int target)
    {
        int actor = unit.Owner, unitId = unit.Id;
        if (!State.ValidPlot(target) || !UnitDomainAllows(unit, target) ||
            !CanEnterTerritory(State, actor, target)) return [];
        var distance = new int[State.Tiles.Length];
        Array.Fill(distance, int.MaxValue);
        var previous = new int[distance.Length];
        Array.Fill(previous, -1);
        var frontier = new PriorityQueue<int, int>();
        var blocked = State.Units.Where(u => u.TransportId is null && u.Id != unitId && SameCompany(unit, u) &&
            !AreHostile(State, actor, u.Owner)).Select(u => u.Plot).ToHashSet();
        var enemies = State.Units.Where(u => u.TransportId is null && AreHostile(State, actor, u.Owner)).Select(u => u.Plot)
            .Concat(State.Settlements.Where(c => AreHostile(State, actor, c.Owner)).Select(c => c.Plot)).ToHashSet();
        if (blocked.Contains(target) || enemies.Contains(target) && !FightingUnit(unit)) return [];
        distance[start] = 0;
        frontier.Enqueue(start, State.Distance(start, target));
        while (frontier.TryDequeue(out int plot, out _))
        {
            if (plot == target)
            {
                var path = new List<int> { target };
                while (previous[path[^1]] >= 0) path.Add(previous[path[^1]]);
                path.Reverse();
                return path;
            }
            foreach (int neighbor in State.Neighbors(plot))
            {
                if (blocked.Contains(neighbor) || enemies.Contains(neighbor) && neighbor != target ||
                    !UnitDomainAllows(unit, neighbor) || !CanEnterTerritory(State, actor, neighbor) ||
                    UnitMoveCost(unit, neighbor) > MovementAt(unit, plot, State.Turn)) continue;
                int cost = distance[plot] + UnitMoveCost(unit, neighbor);
                if (cost >= distance[neighbor]) continue;
                distance[neighbor] = cost;
                previous[neighbor] = plot;
                frontier.Enqueue(neighbor, cost + State.Distance(neighbor, target));
            }
        }
        return [];
    }

    public IReadOnlyList<int> MovementRoute(int actor, int unitId, int? previewTarget = null, bool append = false)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor && u.TransportId is null);
        if (unit is null) return [];
        var targets = previewTarget is int next && !append ? new List<int> { next } :
            unit.TargetPlot < 0 ? [] : new List<int> { unit.TargetPlot };
        if (previewTarget is null || append) targets.AddRange(unit.MovementQueue);
        if (append && previewTarget is int preview) targets.Add(preview);
        var route = new List<int> { unit.Plot };
        foreach (int target in targets)
        {
            var leg = FindMovementPath(unit, route[^1], target);
            if (leg.Count == 0) return [];
            route.AddRange(leg.Skip(1));
        }
        return route;
    }

    public IReadOnlyList<(int Plot, int Turn)> MovementArrivalTurns(int actor, int unitId, IReadOnlyList<int> route)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor && u.TransportId is null);
        if (unit is null || route.Count == 0 || route[0] != unit.Plot) return [];
        var arrivals = new List<(int Plot, int Turn)>();
        int turn = 1, remaining = unit.Moves;
        for (int i = 1; i < route.Count; i++)
        {
            int cost = UnitMoveCost(unit, route[i]);
            if (cost > remaining)
            {
                turn++;
                remaining = MovementAt(unit, route[i - 1], State.Turn + turn - 1);
            }
            if (cost > remaining) return [];
            remaining -= cost;
            arrivals.Add((route[i], turn));
            if (State.Units.Any(u => u.TransportId is null && u.Plot == route[i] && AreHostile(State, actor, u.Owner)) ||
                State.Settlements.Any(c => c.Plot == route[i] && AreHostile(State, actor, c.Owner))) remaining = 0;
        }
        return arrivals;
    }

    public CommandResult SetMovementTarget(int actor, int unitId, int target, bool append = false)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor);
        if (!CanAct(actor) || unit is null || unit.TransportId is not null)
            return CommandResult.Fail("Select an active company on the map.");
        if (append && unit.MovementQueue.Count >= 32)
            return CommandResult.Fail("A movement route holds at most 32 queued destinations.");
        int start = append && unit.TargetPlot >= 0 ? unit.MovementQueue.LastOrDefault(unit.TargetPlot) : unit.Plot;
        var path = FindMovementPath(unit, start, target);
        if (path.Count == 0) return CommandResult.Fail("No legal route reaches this tile under the current borders and movement domain.");
        unit.StandingOrder = UnitStandingOrder.None;
        if (append && unit.TargetPlot >= 0)
        {
            if (start == target) return CommandResult.Fail("This destination is already at the end of the route.");
            unit.MovementQueue.Add(target);
        }
        else
        {
            unit.MovementQueue.Clear();
            unit.TargetPlot = target == unit.Plot ? -1 : target;
        }
        return FollowMovementTarget(unit);
    }

    private CommandResult FollowMovementTarget(Unit unit)
    {
        while (unit.TargetPlot >= 0 && unit.Moves > 0 && State.Units.Contains(unit))
        {
            var path = MovementPath(unit.Owner, unit.Id, unit.TargetPlot);
            if (path.Count < 2)
            {
                unit.TargetPlot = -1;
                unit.MovementQueue.Clear();
                return CommandResult.Fail("The movement route is no longer available; its queued destinations are canceled.");
            }
            if (UnitMoveCost(unit, path[1]) > unit.Moves) break;
            var result = Move(unit.Owner, unit.Id, path[1]);
            if (!result.Success) { unit.TargetPlot = -1; unit.MovementQueue.Clear(); return result; }
            if (unit.Plot == unit.TargetPlot)
            {
                unit.TargetPlot = unit.MovementQueue.Count == 0 ? -1 : unit.MovementQueue[0];
                if (unit.MovementQueue.Count > 0) unit.MovementQueue.RemoveAt(0);
            }
        }
        return CommandResult.Ok(unit.TargetPlot < 0 ? "The company reaches its destination." : "The company advances; its route continues next turn.");
    }

    public int Movement(Unit unit) => MovementAt(unit, unit.Plot, State.Turn);
    private int MovementAt(Unit unit, int plot, int turn) => unit.TransportId is not null ? 0 :
        Math.Max(1, (UnitType(unit)?.Movement ?? 2) - (State.Nations[unit.Owner].LeaderVacantUntil > turn ? 1 : 0)) +
        ((UnitType(unit)?.Domain is null or UnitDomain.Land) && State.Tiles[plot].Road ? 1 : 0) + PackedMovementBonus(unit, plot);

    public CommandResult Move(int actor, int id, int target)
    {
        var valid = CanMove(actor, id, target);
        if (!valid.Success)
            return valid;
        var unit = State.Units.First(u => u.Id == id && u.Owner == actor);
        unit.StandingOrder = UnitStandingOrder.None;
        if (unit.TypeId.Length > 0 || State.Units.Any(u => u.TransportId is null && u.TypeId.Length > 0 && u.Plot == target))
            return TypedMove(unit, target);
        int cost = MovementCost(State.Tiles[target]);
        var enemies = State.Units.Where(u => u.TransportId is null && AreHostile(State, actor, u.Owner) && u.Plot == target).OrderBy(u => u.Kind).ThenBy(u => u.Id).ToArray();
        if (enemies.Length == 0 && AttackSettlementTile(unit, target))
            return CommandResult.Ok("The company attacks the settlement's defenses.");
        if (enemies.Length > 0)
        {
            if (unit.Kind != UnitKind.Guard)
                return CommandResult.Fail("Founders cannot attack.");
            var defender = enemies[0];
            int damage = defender.Kind == UnitKind.Founder ? 100 : 40 + AttackBonus(unit);
            int retaliation = defender.Kind == UnitKind.Founder ? 0 : 20 + AttackBonus(defender) / 2;
            ConsumeWeapons(unit, Math.Min(defender.Health, damage));
            ConsumeWeapons(defender, Math.Min(unit.Health, retaliation));
            defender.Health -= damage;
            unit.Health -= retaliation;
            unit.Moves = 0;
            Record($"{State.Nations[actor].Name}: battle at hex {target}.");
            if (defender.Health <= 0)
                RemoveCompany(defender);
            if (unit.Health <= 0)
                RemoveCompany(unit);
            if (unit.Health > 0 && !State.Settlements.Any(c => AreHostile(State, actor, c.Owner) && SettlementDefendsPlot(c, target)) && !State.Units.Any(u => u.TransportId is null && AreHostile(State, actor, u.Owner) && u.Plot == target))
            {
                unit.PreviousPlot = unit.Plot;
                unit.PreviousMoveTurn = State.Turn;
                unit.Plot = target;
                FollowCargo(unit);
                Capture(unit);
            }

            if (actor == 0)
                RefreshExploration();
            else
                ObserveContact(actor, unit.Plot);
            return CommandResult.Ok($"Battle resolved. Enemy lost {damage} health.");
        }

        unit.PreviousPlot = unit.Plot;
        unit.PreviousMoveTurn = State.Turn;
        unit.Plot = target;
        FollowCargo(unit);
        unit.Moves -= cost;
        Capture(unit);
        if (actor == 0)
            RefreshExploration();
        else
            ObserveContact(actor, unit.Plot);
        return CommandResult.Ok("The company advances.");
    }

    public CommandResult Road(int actor, int unitId)
    {
        var valid = CanRoad(actor, unitId);
        if (!valid.Success)
            return valid;
        var unit = State.Units.First(u => u.Id == unitId && u.Owner == actor);
        int cost = RoadCost(actor);
        if (unit.Moves == 0 || State.Nations[actor].Gold < cost)
            return CommandResult.Fail($"Roads require {cost} gold and remaining movement.");
        State.Nations[actor].Gold -= cost;
        State.Tiles[unit.Plot].Road = true;
        unit.StandingOrder = UnitStandingOrder.None;
        unit.Moves = 0;
        return CommandResult.Ok("A road is laid. Companies beginning here receive +1 movement.");
    }
}
