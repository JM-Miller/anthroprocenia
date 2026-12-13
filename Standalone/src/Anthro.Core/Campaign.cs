namespace Anthro.Core;

public sealed partial class Campaign
{
    public static readonly string[] ResearchNames = ConstructionCatalog.LegacyResearch.Select(r => r.Name).ToArray();
    public static readonly int[] ResearchCosts = ConstructionCatalog.LegacyResearch.Select(r => r.Cost).ToArray();
    public World State { get; private set; }
    private readonly List<World> history;
    public IReadOnlyList<World> History => history;

    internal Campaign(World state, List<World> snapshots)
    {
        State = state;
        history = snapshots;
    }

    public static Campaign Create(int seed, MapKind map = MapKind.Training, int width = 64, int height = 40,
        int era = 0, string? civilizationId = null, int players = 2)
    {
        if (players is < 2 or > 300) throw new ArgumentOutOfRangeException(nameof(players));
        var state = WorldMaps.Create(seed, map, width, height);
        state.Nations = Enumerable.Range(0, players).Select(id => new Nation
        {
            Id = id, Name = id == 0 ? "AURELIAN LEAGUE" : id == 1 ? "VERDANT UNION" : $"PEOPLE {id + 1}"
        }).ToList();
        var campaign = new Campaign(state, []);
        campaign.InitializeCivilizations(era, civilizationId, map != MapKind.Training);
        campaign.InitializeProgression();
        int first = 5 * state.Width + 2, second = 6 * state.Width + 15;
        var starts = map == MapKind.Training ? new List<int> { first, second } : campaign.HistoricalStarts();
        if (players > 2 && map == MapKind.Training)
        {
            int[] land = Enumerable.Range(0, state.Tiles.Length).Where(p => state.Tiles[p].IsLand &&
                state.Tiles[p].Terrain != Terrain.Snow).ToArray();
            int[] distances = land.Select(p => Math.Min(state.Distance(p, first), state.Distance(p, second))).ToArray();
            for (int actor = 2; actor < players; actor++)
            {
                int best = 0;
                for (int i = 1; i < land.Length; i++) if (distances[i] > distances[best]) best = i;
                if (distances[best] < 3)
                    throw new ArgumentException("This chart cannot support the requested peoples at legal founding distances. Choose a larger chart.", nameof(players));
                int start = land[best];
                starts.Add(start);
                for (int i = 0; i < land.Length; i++) distances[i] = Math.Min(distances[i], state.Distance(land[i], start));
            }
        }
        for (int actor = 0; actor < players; actor++)
            state.Nations[actor].HomelandPlot = starts[actor];
        campaign.RefreshPeopleNames();
        for (int actor = 0; actor < players; actor++)
        {
            int plot = starts[actor];
            // Legacy two-player fixtures retain established holds; actual campaigns begin with Founders.
            if (players == 2) campaign.AddSettlement(actor, plot, actor == 0 ? "FIRST HEARTH" : "RIVER HEARTH");
            else state.Units.Add(new Unit { Id = state.NextId++, Owner = actor, Plot = plot, Kind = UnitKind.Founder,
                CivilizationId = state.Nations[actor].CivilizationId });
            state.Units.Add(new Unit { Id = state.NextId++, Owner = actor, Plot = plot,
                CivilizationId = state.Nations[actor].CivilizationId });
        }
        campaign.InitializeWorldSystems();
        campaign.Record($"{players} peoples gather beneath the first banners.");
        campaign.Checkpoint();
        return campaign;
    }

    public static int Cost(Project project) => checked(ConstructionCatalog.BaseWorkCost(project) *
        (project == Project.Founder ? 8 : 4));

    public int Movement(Unit unit) => unit.TransportId is not null ? 0 :
        (UnitType(unit)?.Movement ?? 2) +
        ((UnitType(unit)?.Domain is null or UnitDomain.Land) && State.Tiles[unit.Plot].Road ? 1 : 0) + PackedMovementBonus(unit);
    private bool CanAct(int actor) => State.Winner is null && !State.AwaitingCivilization &&
        State.ActivePlayer == actor && actor >= 0 && actor < State.Nations.Count;
    private void Record(string message)
    {
        State.Chronicle.Add($"T{State.Turn}  {message}");
        if (State.Chronicle.Count > 80) State.Chronicle.RemoveAt(0);
    }

    private void AddSettlement(int owner, int plot, string name)
    {
        State.Settlements.Add(new Settlement { Id = State.NextId++, Owner = owner, Plot = plot, Name = name });
        State.Tiles[plot].Road = true;
    }

    public CommandResult Move(int actor, int id, int target)
    {
        var valid = CanMove(actor, id, target);
        if (!valid.Success) return valid;
        var unit = State.Units.First(u => u.Id == id && u.Owner == actor);
        if (unit.TypeId.Length > 0 || State.Units.Any(u => u.TransportId is null && u.TypeId.Length > 0 && u.Plot == target))
            return TypedMove(unit, target);
        int cost = MovementCost(State.Tiles[target]);
        var enemies = State.Units.Where(u => u.TransportId is null && AreHostile(State, actor, u.Owner) && u.Plot == target).OrderBy(u => u.Kind).ThenBy(u => u.Id).ToArray();
        if (enemies.Length > 0)
        {
            if (unit.Kind != UnitKind.Guard) return CommandResult.Fail("Founders cannot attack.");
            var defender = enemies[0];
            int damage = defender.Kind == UnitKind.Founder ? 100 : 40 + AttackBonus(unit);
            int retaliation = defender.Kind == UnitKind.Founder ? 0 : 20 + AttackBonus(defender) / 2;
            ConsumeWeapons(unit, Math.Min(defender.Health, damage));
            ConsumeWeapons(defender, Math.Min(unit.Health, retaliation));
            defender.Health -= damage;
            unit.Health -= retaliation;
            unit.Moves = 0;
            Record($"{State.Nations[actor].Name}: battle at hex {target}.");
            if (defender.Health <= 0) RemoveCompany(defender);
            if (unit.Health <= 0) RemoveCompany(unit);
            if (unit.Health > 0 && !State.Units.Any(u => u.Owner != actor && u.Plot == target))
            {
                unit.PreviousPlot = unit.Plot;
                unit.PreviousMoveTurn = State.Turn;
                unit.Plot = target;
                FollowCargo(unit);
                Capture(unit);
            }
            if (actor == 0) RefreshExploration();
            return CommandResult.Ok($"Battle resolved. Enemy lost {damage} health.");
        }
        unit.PreviousPlot = unit.Plot;
        unit.PreviousMoveTurn = State.Turn;
        unit.Plot = target;
        FollowCargo(unit);
        unit.Moves -= cost;
        Capture(unit);
        if (actor == 0) RefreshExploration();
        return CommandResult.Ok("The company advances.");
    }

    private void Capture(Unit unit)
    {
        var city = State.Settlements.FirstOrDefault(c => c.Plot == unit.Plot && c.Owner != unit.Owner);
        if (city is null || !CapturingUnit(unit) || !AreHostile(State, unit.Owner, city.Owner)) return;
        int oldOwner = city.Owner;
        city.Owner = unit.Owner;
        city.Unrest = 3;
        city.Production = 0;
        city.ProductionRemainder = 0;
        city.Project = Project.None;
        city.ProjectStructureId = "";
        city.ProjectCivilizationId = "";
        city.ProjectEquipmentId = "";
        city.ProjectUnitTypeId = "";
        Record($"{city.Name} falls to {State.Nations[unit.Owner].Name}.");
        if (!State.Settlements.Any(c => c.Owner == oldOwner))
        {
            if (!State.Units.Any(u => u.Owner == oldOwner && u.Kind == UnitKind.Founder))
                State.Units.RemoveAll(u => u.Owner == oldOwner);
            bool rivalsRemain = State.Settlements.Any(c => c.Owner != unit.Owner) ||
                State.Units.Any(u => u.Owner != unit.Owner && u.Kind == UnitKind.Founder);
            if (!rivalsRemain)
            {
                State.Winner = unit.Owner;
                Record($"{State.Nations[unit.Owner].Name} prevails.");
            }
        }
    }

    public CommandResult Found(int actor, int id)
    {
        var valid = CanFound(actor, id);
        if (!valid.Success) return valid;
        var unit = State.Units.First(u => u.Id == id && u.Owner == actor);
        string civilization = State.Nations[actor].CivilizationId;
        IReadOnlyList<string> names = civilization.Length == 0 ? new[] { "FIRST HEARTH", "RIVER HEARTH", "HILL HEARTH" } :
            SettlementNames.ForCivilization(civilization);
        string peopleId = State.Nations[actor].HistoricalPeopleId;
        if (peopleId.Length > 0)
            names = HistoricalGeography.ForPeople(peopleId).Settlements.Concat(names).Distinct().ToArray();
        string name = names.FirstOrDefault(n => State.Settlements.All(c => c.Owner != actor || c.Name != n))
            ?? names[State.Settlements.Count(c => c.Owner == actor) % names.Count];
        AddSettlement(actor, unit.Plot, name);
        State.Units.Remove(unit);
        if (actor == 0) RefreshExploration();
        Record($"{name} is founded.");
        return CommandResult.Ok($"{name} takes root.");
    }

    public CommandResult Queue(int actor, int cityId, Project project)
    {
        var valid = CanQueue(actor, cityId, project);
        if (!valid.Success) return valid;
        var city = State.Settlements.First(c => c.Id == cityId && c.Owner == actor);
        if (project == Project.CivilizationBuilding)
        {
            string civilization = State.Nations[actor].CivilizationId;
            city.ProjectCivilizationId = civilization;
        }
        else city.ProjectCivilizationId = "";
        city.Project = project;
        city.ProjectEquipmentId = "";
        city.ProjectUnitTypeId = "";
        city.ProjectStructureId = "";
        return CommandResult.Ok($"{city.Name} prepares {project.ToString().ToUpperInvariant()}.");
    }

    public CommandResult Purchase(int actor, int cityId)
    {
        var valid = CanPurchase(actor, cityId);
        if (!valid.Success) return valid;
        var city = State.Settlements.First(c => c.Id == cityId && c.Owner == actor);
        int price = Math.Max(0, ProjectCost(city) - city.Production) * 4;
        if (State.Nations[actor].Gold < price) return CommandResult.Fail($"This commission costs {price} gold.");
        if (!CanSpawn(city)) return CommandResult.Fail("Move the existing company away before commissioning another.");
        State.Nations[actor].Gold -= price;
        Complete(city);
        return CommandResult.Ok($"Commission fulfilled for {price} gold.");
    }

    public CommandResult Road(int actor, int unitId)
    {
        var valid = CanRoad(actor, unitId);
        if (!valid.Success) return valid;
        var unit = State.Units.First(u => u.Id == unitId && u.Owner == actor);
        int cost = RoadCost(actor);
        if (unit.Moves == 0 || State.Nations[actor].Gold < cost)
            return CommandResult.Fail($"Roads require {cost} gold and remaining movement.");
        State.Nations[actor].Gold -= cost;
        State.Tiles[unit.Plot].Road = true;
        unit.Moves = 0;
        return CommandResult.Ok("A road is laid. Companies beginning here receive +1 movement.");
    }

    private bool CanSpawn(Settlement city) =>
        (city.Project != Project.Structure || CanQueueStructure(city.Owner, city.Id, city.ProjectStructureId).Success) &&
        (city.Project is not (Project.Guard or Project.Founder or Project.UnitType) || State.Units.Count < 15000) &&
        (city.Project == Project.UnitType ? TypedSpawnPlot(city, UnitRoster.Get(city.ProjectUnitTypeId)) is not null &&
            (UnitRoster.Get(city.ProjectUnitTypeId).Role != UnitRole.Settler || city.Population >= 2) :
        city.Project is not (Project.Guard or Project.Founder) ||
        !State.Units.Any(u => u.TransportId is null && u.Plot == city.Plot && u.Kind ==
            (city.Project == Project.Guard ? UnitKind.Guard : UnitKind.Founder)));

    private void Complete(Settlement city)
    {
        switch (city.Project)
        {
            case Project.UnitType:
                var type = UnitRoster.Get(city.ProjectUnitTypeId);
                State.Units.Add(new Unit { Id = State.NextId++, Owner = city.Owner,
                    Plot = TypedSpawnPlot(city, type)!.Value, Kind = type.LegacyKind, TypeId = type.Id,
                    Moves = 0, CivilizationId = State.Nations[city.Owner].CivilizationId });
                break;
            case Project.Guard:
            case Project.Founder:
                State.Units.Add(new Unit { Id = State.NextId++, Owner = city.Owner, Plot = city.Plot,
                    Kind = city.Project == Project.Guard ? UnitKind.Guard : UnitKind.Founder, Moves = 0,
                    CivilizationId = State.Nations[city.Owner].CivilizationId,
                    EquipmentId = city.Project == Project.Guard ? city.ProjectEquipmentId : "" });
                break;
            case Project.Granary: city.Granary = true; break;
            case Project.Market: city.Market = true; break;
            case Project.CivilizationBuilding: city.KitBuildings.Add(city.ProjectCivilizationId); break;
            case Project.Structure: city.Structures.Add(city.ProjectStructureId); break;
        }
        string completed = city.Project == Project.Guard && State.Nations[city.Owner].CivilizationId.Length > 0 ?
            CivilizationCatalog.Get(State.Nations[city.Owner].CivilizationId).UniqueUnitName : ProjectName(city);
        Record($"{city.Name} completes {completed}.");
        city.Project = Project.None;
        city.ProjectCivilizationId = "";
        city.ProjectEquipmentId = "";
        city.ProjectUnitTypeId = "";
        city.ProjectStructureId = "";
        city.Production = 0;
        city.ProductionRemainder = 0;
    }

    private void Economy(int actor)
    {
        var nation = State.Nations[actor];
        foreach (var city in State.Settlements.Where(c => c.Owner == actor).OrderBy(c => c.Id))
        {
            if (city.Unrest > 0) { city.Unrest--; continue; }
            var bonus = SettlementBonus(city);
            nation.Gold += 3 + city.Population + bonus.Gold;
            nation.Science += city.Population + (nation.Research >= 3 ? 2 : 0) + bonus.Science;
            nation.Culture += city.Population;
            city.Food += 2 + (nation.Research >= 1 ? 1 : 0) + bonus.Food;
            if (city.Food >= 6 + city.Population * 2)
            {
                city.Food -= 6 + city.Population * 2;
                city.Population++;
                Record($"{city.Name} grows to {city.Population} households.");
            }
            if (city.Project == Project.None) continue;
            int work = 2 + city.Population / 2 + (nation.Research >= 2 ? 1 : 0) + bonus.Production;
            int accumulated = city.ProductionRemainder + work * (ProductionPrecision / ProductionMonths);
            city.Production += accumulated / ProductionPrecision;
            city.ProductionRemainder = accumulated % ProductionPrecision;
            if (city.Production >= ProjectCost(city) && CanSpawn(city)) Complete(city);
        }
        if (nation.Unlocks.Count == 0 && nation.Research < ResearchCosts.Length && nation.Science >= ResearchCosts[nation.Research])
        {
            nation.Science -= ResearchCosts[nation.Research];
            Record($"{nation.Name} learns {ResearchNames[nation.Research]}.");
            nation.Research++;
        }
        ResolveProgression(actor);
    }

    public CommandResult EndTurn(bool autoplay = false)
    {
        if (!CanAct(0)) return CommandResult.Fail("This campaign has concluded.");
        ResolveSubjugationYields();
        if (autoplay) AiTurn(0);
        Economy(0);
        for (int actor = 1; actor < State.Nations.Count && State.Winner is null; actor++)
        {
            State.ActivePlayer = actor;
            AiTurn(actor);
            Economy(actor);
        }
        State.ActivePlayer = 0;
        ApplySupplyAttrition();
        State.Turn++;
        foreach (var unit in State.Units)
        {
            unit.Moves = Movement(unit);
            if (State.Settlements.Any(c => c.Owner == unit.Owner && c.Plot == unit.Plot))
                unit.Health = Math.Min(100, unit.Health + 10 + HealingBonus(unit));
        }
        AdvanceCalendar();
        ResolveWorldSystems();
        Checkpoint();
        return CommandResult.Ok(State.Winner is null ? "A new month dawns." : $"{State.Nations[State.Winner.Value].Name} prevails.");
    }

    private void AiTurn(int actor)
    {
        ReconcileSubjectWars();
        PlanProgression(actor);
        foreach (var city in State.Settlements.Where(c => c.Owner == actor).OrderBy(c => c.Id))
        {
            if (city.Project != Project.None) continue;
            bool expand = State.Settlements.Count(c => c.Owner == actor) < 3 &&
                State.Units.All(u => u.Owner != actor || u.Kind != UnitKind.Founder);
            bool heritage = State.Nations[actor].CivilizationId.Length > 0 &&
                !city.KitBuildings.Contains(State.Nations[actor].CivilizationId);
            var project = expand ? Project.Founder : heritage ? Project.CivilizationBuilding : !city.Granary ? Project.Granary :
                !city.Market ? Project.Market : State.Units.Count(u => u.Owner == actor) < 5 ? Project.Guard : Project.None;
            if (project != Project.None) Queue(actor, city.Id, project);
            else
            {
                var municipal = AvailableStructures(actor, city.Id).FirstOrDefault(s => s.LegacyProject is null);
                if (municipal is not null) QueueStructure(actor, city.Id, municipal.Id);
            }
            if (project == Project.Guard && State.Nations[actor].CivilizationId.Length > 0)
            {
                var type = AiRecruitType(actor, city);
                if (type is not null) QueueUnitType(actor, city.Id, type.Id);
            }
        }
        foreach (int id in State.Units.Where(u => u.Owner == actor).OrderByDescending(u => u.Kind).ThenBy(u => u.Id).Select(u => u.Id).ToArray())
        {
            for (int step = 0; step < 3 && State.Winner is null; step++)
            {
                var unit = State.Units.FirstOrDefault(u => u.Id == id);
                if (unit is null || unit.Moves == 0 || unit.TransportId is not null) break;
                if (AiLogisticsOrder(actor, unit)) break;
                if (unit.Kind == UnitKind.Founder && Found(actor, id).Success) break;
                if (unit.TypeId.Length > 0 && AiRosterOrder(actor, unit)) break;
                int? next = NextStep(unit);
                if (next is null || !Move(actor, id, next.Value).Success) break;
            }
        }
    }

    private int? NextStep(Unit unit)
    {
        var queue = new Queue<int>();
        var previous = new Dictionary<int, int> { [unit.Plot] = -1 };
        queue.Enqueue(unit.Plot);
        int? destination = null;
        var friendly = State.Units.Where(u => u.TransportId is null && !AreHostile(State, unit.Owner, u.Owner) && u.Id != unit.Id && SameCompany(u, unit)).Select(u => u.Plot).ToHashSet();
        var enemies = State.Units.Where(u => u.TransportId is null && AreHostile(State, unit.Owner, u.Owner)).Select(u => u.Plot).ToHashSet();
        var enemyCities = State.Settlements.Where(c => AreHostile(State, unit.Owner, c.Owner)).Select(c => c.Plot).ToHashSet();
        bool naval = UnitType(unit)?.Domain is UnitDomain.Coast or UnitDomain.Ocean;
        bool foundingCargo = naval && State.Units.Any(u => u.Kind == UnitKind.Founder &&
            (u.TransportId == unit.Id || State.Units.Any(line => line.TransportId == unit.Id && u.TransportId == line.Id)));
        if (unit.Kind == UnitKind.Guard && enemies.Count == 0 && enemyCities.Count == 0 && !foundingCargo) return null;
        while (queue.TryDequeue(out int plot))
        {
            if (previous.Count > 512) break;
            bool goal = unit.Kind == UnitKind.Founder
                ? State.Settlements.All(c => State.Distance(c.Plot, plot) >= 3) &&
                    !enemies.Contains(plot)
                : enemyCities.Contains(plot) || enemies.Contains(plot);
            if (naval && !goal)
                goal = State.Neighbors(plot).Any(p => enemyCities.Contains(p) || enemies.Contains(p) ||
                    foundingCargo && State.Tiles[p].IsLand &&
                    State.Settlements.All(c => State.Distance(c.Plot, p) >= 3) &&
                    !State.Units.Any(u => u.TransportId is null && u.Plot == p));
            if (plot != unit.Plot && goal) { destination = plot; break; }
            foreach (int neighbor in State.Neighbors(plot).Order())
            {
                if (!UnitDomainAllows(unit, neighbor) || previous.ContainsKey(neighbor) ||
                    friendly.Contains(neighbor)) continue;
                if (unit.Kind == UnitKind.Founder && (enemies.Contains(neighbor) || enemyCities.Contains(neighbor))) continue;
                previous[neighbor] = plot;
                queue.Enqueue(neighbor);
            }
        }
        if (destination is null) return null;
        int result = destination.Value;
        while (previous[result] != unit.Plot) result = previous[result];
        return result;
    }

    private void Checkpoint()
    {
        history.Add(SaveGame.Clone(State));
        if (history.Count > 40) history.RemoveAt(0);
    }
}
