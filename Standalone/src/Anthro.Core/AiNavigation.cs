namespace Anthro.Core;

public sealed partial class Campaign
{
    private Unit[] aiCarriers = [];
    private Unit[] aiPassengers = [];
    private World? landmassWorld;
    private Tile[]? landmassTiles;
    private int landmassTurn = -1;
    private int[] landmasses = [];
    private int[] landingCoasts = [];

    private void EnsureLandmasses()
    {
        if (ReferenceEquals(landmassWorld, State) && ReferenceEquals(landmassTiles, State.Tiles) &&
            landmassTurn == State.Turn) return;
        landmassWorld = State;
        landmassTiles = State.Tiles;
        landmassTurn = State.Turn;
        landmasses = new int[State.Tiles.Length];
        Array.Fill(landmasses, -1);
        var frontier = new Queue<int>();
        var coasts = new List<int>();
        int component = 0;
        for (int plot = 0; plot < State.Tiles.Length; plot++)
        {
            if (!State.Tiles[plot].IsLand || landmasses[plot] >= 0) continue;
            landmasses[plot] = component++;
            frontier.Enqueue(plot);
            while (frontier.TryDequeue(out int land))
            {
                bool coastal = false;
                foreach (int neighbor in State.Neighbors(land))
                {
                    if (!State.Tiles[neighbor].IsLand) { coastal = true; continue; }
                    if (landmasses[neighbor] >= 0) continue;
                    landmasses[neighbor] = landmasses[land];
                    frontier.Enqueue(neighbor);
                }
                if (coastal) coasts.Add(land);
            }
        }
        landingCoasts = coasts.ToArray();
    }

    private int EmbarkationLand(Unit cargo)
    {
        if (cargo.EmbarkedLandPlot >= 0) return cargo.EmbarkedLandPlot;
        if (!State.ValidPlot(cargo.EmbarkedPlot)) return -1;
        // Older saves recorded the pickup sea hex, not the passenger's departure shore.
        return State.Tiles[cargo.EmbarkedPlot].IsLand ? cargo.EmbarkedPlot :
            State.Neighbors(cargo.EmbarkedPlot).Where(p => State.Tiles[p].IsLand).Order().FirstOrDefault(-1);
    }

    private bool AiLandingSite(Unit cargo, int plot, bool naval)
    {
        if (!State.Tiles[plot].IsLand || !UnitDomainAllows(cargo, plot) ||
            !CanEnterTerritory(State, cargo.Owner, plot) ||
            State.Units.Any(u => u.TransportId is null && u.Plot == plot &&
                (u.Owner != cargo.Owner || SameCompany(u, cargo))) ||
            State.Settlements.Any(c => c.Plot == plot && c.Owner != cargo.Owner)) return false;
        if ((cargo.Kind == UnitKind.Founder || Packed(cargo).Any(u => u.Kind == UnitKind.Founder)) &&
            (State.Settlements.Any(c => State.Distance(c.Plot, plot) < 3) ||
                TerritoryOwner(State, plot) is int owner && owner >= 0 && owner != cargo.Owner)) return false;
        if (!naval) return true;
        EnsureLandmasses();
        int origin = EmbarkationLand(cargo);
        return origin >= 0 && landmasses[origin] != landmasses[plot];
    }

    private bool TryAiUnload(int actor, Unit carrier)
    {
        bool naval = UnitType(carrier)?.Domain is UnitDomain.Coast or UnitDomain.Ocean;
        bool unloaded = false;
        foreach (var cargo in Packed(carrier).OrderByDescending(u => u.Kind).ThenBy(u => u.Id).ToArray())
            foreach (int plot in State.Neighbors(carrier.Plot)
                .OrderBy(p => SystemsHash(State.Seed, cargo.Id + p, State.Turn)))
                if (CanUnload(actor, cargo.Id, plot).Success && AiLandingSite(cargo, plot, naval))
                {
                    var result = UnloadUnit(actor, cargo.Id, plot);
                    if (!result.Success) { Record(result.Message); continue; }
                    unloaded = true;
                    break;
                }
        if (unloaded && naval) carrier.TargetPlot = -1;
        return unloaded;
    }

    private bool AiVoyage(int actor, Unit carrier)
    {
        if (carrier.TargetPlot >= 0)
        {
            var continuing = FollowMovementTarget(carrier);
            if (continuing.Success) { TryAiUnload(actor, carrier); return true; }
            Record(continuing.Message);
        }
        EnsureLandmasses();
        var cargo = Packed(carrier).OrderByDescending(u => u.Kind).ThenBy(u => u.Id).ToArray();
        foreach (int land in landingCoasts.Where(p => cargo.All(u =>
                EmbarkationLand(u) is int origin && origin >= 0 && landmasses[origin] != landmasses[p]))
            .OrderBy(p => State.Distance(carrier.Plot, p)).ThenBy(p => p).Take(24))
        {
            if (!cargo.All(u => AiLandingSite(u, land, naval: true))) continue;
            foreach (int sea in State.Neighbors(land).Where(p => !State.Tiles[p].IsLand &&
                UnitDomainAllows(carrier, p) && CanEnterTerritory(State, actor, p))
                .OrderBy(p => State.Distance(carrier.Plot, p)).ThenBy(p => p))
            {
                if (MovementPath(actor, carrier.Id, sea).Count < 2) continue;
                var result = SetMovementTarget(actor, carrier.Id, sea);
                if (!result.Success) { Record(result.Message); continue; }
                TryAiUnload(actor, carrier);
                return true;
            }
        }
        int? next = WanderStep(carrier);
        if (next is int step)
        {
            var result = Move(actor, carrier.Id, step);
            if (!result.Success) Record(result.Message);
        }
        return true;
    }

    private bool AiRendezvous(int actor, Unit passenger)
    {
        if (passenger.LastDisembarkedTurn >= 0 && State.Turn - passenger.LastDisembarkedTurn < 2) return false;
        foreach (var carrier in aiCarriers.Where(u => UnitType(u)?.Domain is UnitDomain.Coast or UnitDomain.Ocean &&
                State.Units.Contains(u) && State.Distance(passenger.Plot, u.Plot) is > 1 and <= 10 &&
                CargoCompatibility(passenger, u).Success)
            .OrderBy(u => State.Distance(passenger.Plot, u.Plot)).ThenBy(u => u.Id).Take(3))
            foreach (int shore in State.Neighbors(carrier.Plot).Where(p => State.Tiles[p].IsLand)
                .OrderBy(p => State.Distance(passenger.Plot, p)).ThenBy(p => p))
            {
                if (MovementPath(actor, passenger.Id, shore).Count < 2) continue;
                var result = SetMovementTarget(actor, passenger.Id, shore);
                if (!result.Success) { Record(result.Message); continue; }
                if (CanLoad(actor, passenger.Id, carrier.Id).Success)
                {
                    result = LoadUnit(actor, passenger.Id, carrier.Id);
                    if (!result.Success) Record(result.Message);
                }
                return true;
            }
        return false;
    }

    private bool AiPickup(int actor, Unit carrier)
    {
        foreach (var passenger in aiPassengers.Where(u => u.TransportId is null && State.Units.Contains(u) &&
                State.Tiles[u.Plot].IsLand && State.Distance(carrier.Plot, u.Plot) <= 10 &&
                (u.LastDisembarkedTurn < 0 || State.Turn - u.LastDisembarkedTurn >= 2) &&
                CargoCompatibility(u, carrier).Success)
            .OrderByDescending(u => u.Kind).ThenBy(u => State.Distance(carrier.Plot, u.Plot)).ThenBy(u => u.Id).Take(3))
        {
            if (State.Distance(carrier.Plot, passenger.Plot) <= 1) return true;
            foreach (int sea in State.Neighbors(passenger.Plot).Where(p => !State.Tiles[p].IsLand &&
                UnitDomainAllows(carrier, p) && CanEnterTerritory(State, actor, p))
                .OrderBy(p => State.Distance(carrier.Plot, p)).ThenBy(p => p))
            {
                if (MovementPath(actor, carrier.Id, sea).Count < 2) continue;
                var result = SetMovementTarget(actor, carrier.Id, sea);
                if (!result.Success) { Record(result.Message); continue; }
                return true;
            }
        }
        return false;
    }
}
