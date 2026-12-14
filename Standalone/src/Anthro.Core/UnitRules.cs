namespace Anthro.Core;

public sealed partial class Campaign
{
    public static int SightRadius(Unit unit) => unit.TransportId is not null ? 0 :
        unit.TypeId.Length == 0 ? 2 : UnitRoster.Get(unit.TypeId).Sight;
    public static UnitDefinition? UnitType(Unit unit) => unit.TypeId.Length == 0 ? null : UnitRoster.Get(unit.TypeId);

    public IReadOnlyList<UnitDefinition> AvailableUnitTypes(int actor, int cityId)
    {
        var city = State.Settlements.FirstOrDefault(c => c.Owner == actor && c.Id == cityId);
        if (actor < 0 || actor >= State.Nations.Count || city is null) return [];
        return UnitRoster.Types.Where(t => TypeUnlocked(actor, t) &&
            (t.Role != UnitRole.Settler || city.Population >= 2) && TypedSpawnPlot(city, t) is not null).ToArray();
    }

    public IReadOnlyList<UnitDefinition> AvailableProductionUnitTypes(int actor, int cityId)
    {
        var city = State.Settlements.FirstOrDefault(c => c.Owner == actor && c.Id == cityId);
        if (actor < 0 || actor >= State.Nations.Count || city is null) return [];
        return UnitRoster.Types.Where(t => TypeUnlocked(actor, t) &&
            (t.Role != UnitRole.Settler || city.Population >= 2) &&
            (t.Domain is not (UnitDomain.Coast or UnitDomain.Ocean) ||
                State.Neighbors(city.Plot).Prepend(city.Plot).Any(p => DomainAllows(State, t, p)))).ToArray();
    }

    internal static bool HasUnitDesign(Nation nation, UnitDefinition type) =>
        type.Role is UnitRole.Settler or UnitRole.FoodShipment || type.Id == "roster-15-0-0" ||
        nation.Unlocks.Contains(type.RequiredTechnology);

    private bool TypeUnlocked(int actor, UnitDefinition type) => type.Era <= State.Era &&
        HasUnitDesign(State.Nations[actor], type) &&
        (type.Region == UnitRegion.Global ||
            (type.Region == UnitRegion.NewWorld) == IsNewWorldCivilization(actor));
    public bool UnitTypeUnlocked(int actor, string typeId) => actor >= 0 && actor < State.Nations.Count &&
        UnitRoster.TryGet(typeId, out var type) && TypeUnlocked(actor, type);

    public CommandResult CanQueueUnitType(int actor, int cityId, string typeId)
    {
        var city = State.Settlements.FirstOrDefault(c => c.Owner == actor && c.Id == cityId);
        if (!CanAct(actor) || city is null) return CommandResult.Fail("Select your active settlement.");
        if (!UnitRoster.TryGet(typeId, out var type)) return CommandResult.Fail("Unknown roster type.");
        if (!TypeUnlocked(actor, type)) return CommandResult.Fail($"Requires {type.RequiredTechnology}, its era and matching homeland.");
        if (type.Role == UnitRole.Settler && city.Population < 2)
            return CommandResult.Fail("Settlers require two population.");
        if (TypedSpawnPlot(city, type) is null) return CommandResult.Fail("No legal unoccupied launch hex; ships need adjacent water or a river.");
        if (State.Units.Count >= 15000) return CommandResult.Fail("The campaign company limit has been reached.");
        return CommandResult.Ok($"Recruit {type.Name} for {UnitWorkCost(actor, typeId)} work.");
    }

    public CommandResult QueueUnitType(int actor, int cityId, string typeId)
    {
        var valid = CanQueueUnitType(actor, cityId, typeId);
        if (!valid.Success) return valid;
        var city = State.Settlements.First(c => c.Id == cityId);
        city.Project = Project.UnitType;
        city.ProjectUnitTypeId = typeId;
        city.ProjectEquipmentId = "";
        city.ProjectCivilizationId = "";
        city.ProjectStructureId = "";
        city.ProjectSite = null;
        return CommandResult.Ok($"{city.Name} recruits {UnitRoster.Get(typeId).Name}.");
    }

    private int? TypedSpawnPlot(Settlement city, UnitDefinition type)
    {
        IEnumerable<int> plots = type.Domain is UnitDomain.Coast or UnitDomain.Ocean
            ? State.Neighbors(city.Plot).Prepend(city.Plot).Order() : [city.Plot];
        foreach (int plot in plots)
            if (DomainAllows(State, type, plot) &&
                !State.Units.Any(u => u.TransportId is null && u.Plot == plot &&
                    (u.Owner != city.Owner || u.TypeId == type.Id)))
                return plot;
        return null;
    }

    public static bool DomainAllows(World world, UnitDefinition type, int plot)
    {
        if (!world.ValidPlot(plot)) return false;
        var terrain = world.Tiles[plot];
        bool river = world.SystemsEnabled && world.Features.Any(f => f.Kind == MapFeatureKind.River &&
            (f.Plot == plot || f.Plots.Contains(plot)));
        return type.Domain switch
        {
            UnitDomain.Land => terrain.IsLand,
            UnitDomain.Coast => terrain.Terrain == Terrain.Coast || river,
            UnitDomain.Ocean => !terrain.IsLand || river,
            UnitDomain.Air => true,
            _ => false
        };
    }

    private bool UnitDomainAllows(Unit unit, int plot) => UnitType(unit) is { } type
        ? DomainAllows(State, type, plot) : State.Tiles[plot].IsLand;
    private int UnitMoveCost(Unit unit, int target) => UnitType(unit)?.Domain is UnitDomain.Coast or UnitDomain.Ocean or UnitDomain.Air
        ? 1 : MovementCost(State.Tiles[target]);
    private bool SameCompany(Unit a, Unit b) => a.TypeId.Length > 0 || b.TypeId.Length > 0
        ? a.TypeId == b.TypeId : a.Kind == b.Kind;
    private bool FightingUnit(Unit unit) => unit.TypeId.Length == 0 ? unit.Kind == UnitKind.Guard : UnitRoster.Get(unit.TypeId).CanFight;
    private bool CapturingUnit(Unit unit) => FightingUnit(unit) &&
        (UnitType(unit)?.Domain is null or UnitDomain.Land);
    public int EffectiveAttack(Unit unit) => FightingUnit(unit)
        ? (UnitType(unit)?.Attack ?? 26) + AttackBonus(unit) + unit.SupplyAttackBonus + PackedCombatBonus(unit) : 0;
    public static int EffectiveDefense(Unit unit) => UnitType(unit)?.Defense ?? (unit.Kind == UnitKind.Guard ? 16 : 0);
    public static int AttackRange(Unit unit) => UnitType(unit)?.Range ?? 1;

    private void FollowCargo(Unit carrier)
    {
        foreach (var cargo in State.Units.Where(u => u.TransportId == carrier.Id))
        {
            cargo.Plot = carrier.Plot;
            cargo.Moves = 0;
            FollowCargo(cargo);
        }
    }

    private void RemoveCompany(Unit unit)
    {
        foreach (var cargo in State.Units.Where(u => u.TransportId == unit.Id).ToArray()) RemoveCompany(cargo);
        State.Units.Remove(unit);
    }

    public int CombatDamage(Unit attacker, Unit defender, bool settlement = false)
    {
        var a = UnitType(attacker);
        var d = UnitType(defender);
        int attack = EffectiveAttack(attacker);
        if (d?.IsMounted == true)
            attack += a?.AntiMounted ?? 0;
        if (settlement) attack += a?.SiegeBonus ?? 0;
        int defense = EffectiveDefense(defender);
        int armor = Math.Max(0, (d?.Armor ?? 0) - (a?.ArmorPiercing ?? 0));
        return Math.Clamp(24 + attack - defense / 2 - armor, 4, 95);
    }

    private CommandResult TypedMove(Unit unit, int target)
    {
        var defender = State.Units.Where(u => u.TransportId is null && u.Plot == target &&
            AreHostile(State, unit.Owner, u.Owner)).OrderByDescending(FightingUnit).ThenBy(u => u.Id).FirstOrDefault();
        if (defender is not null)
        {
            int damage = CombatDamage(unit, defender, State.Settlements.Any(c => c.Plot == target));
            int retaliation = FightingUnit(defender) ? CombatDamage(defender, unit) / 2 : 0;
            ConsumeWeapons(unit, Math.Min(defender.Health, damage));
            ConsumeWeapons(defender, Math.Min(unit.Health, retaliation));
            defender.Health -= damage;
            unit.Health -= retaliation;
            unit.Moves = 0;
            if (defender.Health <= 0) RemoveCompany(defender);
            if (unit.Health <= 0) RemoveCompany(unit);
            if (unit.Health > 0 && !State.Settlements.Any(c => AreHostile(State, unit.Owner, c.Owner) &&
                    SettlementDefendsPlot(c, target)) &&
                !State.Units.Any(u => u.TransportId is null && u.Plot == target && AreHostile(State, unit.Owner, u.Owner)))
            {
                unit.PreviousPlot = unit.Plot;
                unit.PreviousMoveTurn = State.Turn;
                unit.Plot = target;
                FollowCargo(unit);
                Capture(unit);
            }
            RefreshExploration();
            return CommandResult.Ok($"Battle resolved: {damage} damage, {retaliation} retaliation.");
        }
        if (AttackSettlementTile(unit, target))
            return CommandResult.Ok("The company attacks the settlement's defenses.");
        unit.PreviousPlot = unit.Plot;
        unit.PreviousMoveTurn = State.Turn;
        unit.Plot = target;
        unit.Moves -= UnitMoveCost(unit, target);
        FollowCargo(unit);
        Capture(unit);
        RefreshExploration();
        return CommandResult.Ok("The roster company advances.");
    }

    public CommandResult CanRangedAttack(int actor, int unitId, int targetId)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor);
        var target = State.Units.FirstOrDefault(u => u.Id == targetId);
        if (!CanAct(actor) || unit is null || target is null || unit.TransportId is not null ||
            target.TransportId is not null || unit.Moves < 1 || !AreHostile(State, actor, target.Owner))
            return CommandResult.Fail("Choose an active company and a hostile company on the map.");
        var type = UnitType(unit);
        if (type is null || !type.CanFight || type.Range < 2 ||
            State.Distance(unit.Plot, target.Plot) > type.Range)
            return CommandResult.Fail("The target is outside this company's ranged reach.");
        return CommandResult.Ok($"Ranged attack: {CombatDamage(unit, target, State.Settlements.Any(c => c.Plot == target.Plot))} damage.");
    }

    public CommandResult RangedAttack(int actor, int unitId, int targetId)
    {
        var valid = CanRangedAttack(actor, unitId, targetId);
        if (!valid.Success) return valid;
        var unit = State.Units.First(u => u.Id == unitId);
        unit.StandingOrder = UnitStandingOrder.None;
        var target = State.Units.First(u => u.Id == targetId);
        int damage = CombatDamage(unit, target, State.Settlements.Any(c => c.Plot == target.Plot));
        ConsumeWeapons(unit, Math.Min(target.Health, damage));
        target.Health -= damage;
        unit.Moves = 0;
        if (target.Health <= 0) RemoveCompany(target);
        RefreshExploration();
        return CommandResult.Ok("Ranged fire resolved; the company has spent its movement.");
    }

    public CommandResult CanLoad(int actor, int unitId, int carrierId)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor);
        var carrier = State.Units.FirstOrDefault(u => u.Id == carrierId && u.Owner == actor);
        if (!CanAct(actor) || unit is null || carrier is null || unit == carrier ||
            unit.TransportId is not null || carrier.TransportId is not null ||
            unit.Moves < 1 || carrier.Moves < 1 || State.Distance(unit.Plot, carrier.Plot) > 1)
            return CommandResult.Fail("Loading requires nearby active companies of your people.");
        return CargoCompatibility(unit, carrier);
    }

    private CommandResult CargoCompatibility(Unit unit, Unit carrier)
    {
        var transport = UnitType(carrier);
        var cargo = UnitType(unit);
        bool shipment = IsCivilianCargo(unit);
        bool aircraftCarrier = transport?.Name == "Aircraft Carriers";
        bool nestedLine = cargo?.Role == UnitRole.SupplyLine && transport?.Domain is UnitDomain.Coast or UnitDomain.Ocean;
        if (transport is null || !nestedLine && State.Units.Any(u => u.TransportId == unit.Id) ||
            (!shipment && (aircraftCarrier ? cargo?.Domain != UnitDomain.Air :
                cargo?.Domain is UnitDomain.Coast or UnitDomain.Ocean or UnitDomain.Air)))
            return CommandResult.Fail("Nested transports and unsuitable cargo cannot embark.");
        int capacity = shipment ? transport.SupplyCapacity : transport.CargoCapacity;
        int aboard = State.Units.Count(u => u.TransportId == carrier.Id && IsCivilianCargo(u) == shipment);
        if (aboard >= capacity) return CommandResult.Fail("This carrier's matching cargo hold is full.");
        return CommandResult.Ok("Embark this company.");
    }

    public CommandResult LoadUnit(int actor, int unitId, int carrierId)
    {
        var valid = CanLoad(actor, unitId, carrierId);
        if (!valid.Success) return valid;
        var unit = State.Units.First(u => u.Id == unitId);
        var carrier = State.Units.First(u => u.Id == carrierId);
        unit.StandingOrder = carrier.StandingOrder = UnitStandingOrder.None;
        unit.EmbarkedLandPlot = State.Tiles[unit.Plot].IsLand ? unit.Plot : -1;
        unit.TransportId = carrierId;
        unit.EmbarkedPlot = carrier.Plot;
        unit.Plot = carrier.Plot;
        unit.Moves = 0;
        FollowCargo(unit);
        carrier.Moves--;
        RefreshExploration();
        return CommandResult.Ok("The company is aboard and cannot act independently.");
    }

    public CommandResult CanUnload(int actor, int unitId, int target)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor);
        var carrier = State.Units.FirstOrDefault(u => u.Id == unit?.TransportId && u.Owner == actor);
        if (!CanAct(actor) || unit is null || carrier is null || carrier.TransportId is not null || carrier.Moves < 1 ||
            !State.ValidPlot(target) || State.Distance(carrier.Plot, target) > 1 ||
            !UnitDomainAllows(unit, target) || State.Units.Any(u => u.TransportId is null &&
                u.Plot == target && (u.Owner != actor || SameCompany(u, unit))) ||
            State.Settlements.Any(c => c.Plot == target && c.Owner != actor))
            return CommandResult.Fail("Choose a legal nearby unoccupied landing hex; the carrier needs movement.");
        if (!CanEnterTerritory(State, actor, target))
            return CommandResult.Fail("Negotiate Open Borders before landing in this people's territory.");
        return CommandResult.Ok("Disembark here; troops rest until next turn.");
    }

    public CommandResult UnloadUnit(int actor, int unitId, int target)
    {
        var valid = CanUnload(actor, unitId, target);
        if (!valid.Success) return valid;
        var unit = State.Units.First(u => u.Id == unitId);
        var carrier = State.Units.First(u => u.Id == unit.TransportId);
        unit.StandingOrder = carrier.StandingOrder = UnitStandingOrder.None;
        carrier.Moves--;
        unit.TransportId = null;
        unit.EmbarkedPlot = -1;
        unit.EmbarkedLandPlot = -1;
        unit.LastDisembarkedTurn = State.Turn;
        unit.Plot = target;
        unit.Moves = 0;
        FollowCargo(unit);
        RefreshExploration();
        return CommandResult.Ok("The company disembarks.");
    }

    public CommandResult CanPillage(int actor, int unitId, int target)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor);
        if (!CanAct(actor) || unit is null || unit.TransportId is not null || unit.Moves < 1 ||
            UnitType(unit)?.Role != UnitRole.Raider || unit.LastPillageTurn == State.Turn ||
            !State.ValidPlot(target) || State.Distance(unit.Plot, target) > 1 ||
            !State.Settlements.Any(c => AreHostile(State, actor, c.Owner) && State.Distance(c.Plot, target) <= 1) ||
            !State.Tiles[target].Road)
            return CommandResult.Fail("Raiders need an adjacent hostile road and may pillage only once per turn.");
        return CommandResult.Ok("Pillage the road and seize up to five gold from the nearest hostile hold.");
    }

    public CommandResult Pillage(int actor, int unitId, int target)
    {
        var valid = CanPillage(actor, unitId, target);
        if (!valid.Success) return valid;
        var unit = State.Units.First(u => u.Id == unitId);
        var city = State.Settlements.Where(c => AreHostile(State, actor, c.Owner) && State.Distance(c.Plot, target) <= 1)
            .OrderBy(c => State.Distance(c.Plot, target)).ThenBy(c => c.Id).First();
        int loot = Math.Min(5, Math.Min(State.Nations[city.Owner].Gold, int.MaxValue - State.Nations[actor].Gold));
        State.Nations[city.Owner].Gold -= loot;
        State.Nations[actor].Gold += loot;
        State.Tiles[target].Road = false;
        State.Tiles[target].Pillaged = true;
        city.Production = Math.Max(0, city.Production - 2);
        unit.LastPillageTurn = State.Turn;
        unit.StandingOrder = UnitStandingOrder.None;
        unit.Moves = 0;
        return CommandResult.Ok($"Road pillaged; {loot} gold seized and up to two work disrupted.");
    }

    // Targets are entity IDs: weapons equip a company; other deliveries add settlement work.
    public CommandResult CanDeliver(int actor, int unitId, int targetId)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor);
        if (!CanAct(actor) || unit is null || unit.TransportId is not null || unit.Moves < 1 ||
            UnitType(unit) is not { SupplyValue: > 0 } type || State.Units.Any(u => u.TransportId == unitId))
            return CommandResult.Fail("Choose an active supply or shipment company.");
        if (type.Role == UnitRole.WeaponShipment)
        {
            var target = State.Units.FirstOrDefault(u => u.Id == targetId && u.Owner == actor);
            if (target is null || target == unit || target.TransportId is not null || !FightingUnit(target) ||
                target.SupplyAttackBonus >= 12 || State.Distance(unit.Plot, target.Plot) > 1)
                return CommandResult.Fail("Deliver weapons to a nearby combat company below the +12 equipment cap.");
        }
        else
        {
            var city = State.Settlements.FirstOrDefault(c => c.Id == targetId && c.Owner == actor);
            if (city is null || State.Distance(unit.Plot, city.Plot) > 1 || city.Unrest > 0 ||
                city.Production > int.MaxValue - type.SupplyValue)
                return CommandResult.Fail("Deliver supplies to a nearby peaceful friendly settlement.");
        }
        return CommandResult.Ok("Consume this shipment to deliver its supplies.");
    }

    public CommandResult DeliverSupply(int actor, int unitId, int targetId)
    {
        var valid = CanDeliver(actor, unitId, targetId);
        if (!valid.Success) return valid;
        var unit = State.Units.First(u => u.Id == unitId);
        var type = UnitRoster.Get(unit.TypeId);
        if (type.Role == UnitRole.WeaponShipment)
        {
            var target = State.Units.First(u => u.Id == targetId);
            target.SupplyAttackBonus = Math.Min(12, target.SupplyAttackBonus + 2 + type.Era / 2);
        }
        else
        {
            var city = State.Settlements.First(c => c.Id == targetId);
            city.Production += type.SupplyValue;
            if (type.Role == UnitRole.ToolShipment) State.Tiles[city.Plot].Road = true;
        }
        RemoveCompany(unit);
        RefreshExploration();
        return CommandResult.Ok("Supplies delivered; the empty supply company is consumed.");
    }

    public CommandResult CanRepair(int actor, int unitId, int targetId)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor);
        var target = State.Units.FirstOrDefault(u => u.Id == targetId && u.Owner == actor);
        if (!CanAct(actor) || unit is null || target is null || unit.TransportId is not null ||
            target.TransportId is not null || UnitType(unit)?.CanBuild != true || unit.Moves < 1 ||
            State.Nations[actor].Gold < 2 || target.Health >= 100 || State.Distance(unit.Plot, target.Plot) > 1)
            return CommandResult.Fail("Builders repair nearby damaged companies for two gold and their remaining movement.");
        return CommandResult.Ok("Repair +20 health for two gold.");
    }

    public CommandResult Repair(int actor, int unitId, int targetId)
    {
        var valid = CanRepair(actor, unitId, targetId);
        if (!valid.Success) return valid;
        State.Nations[actor].Gold -= 2;
        State.Units.First(u => u.Id == targetId).Health = Math.Min(100, State.Units.First(u => u.Id == targetId).Health + 20);
        State.Units.First(u => u.Id == unitId).Moves = 0;
        State.Units.First(u => u.Id == unitId).StandingOrder = UnitStandingOrder.None;
        return CommandResult.Ok("Repairs restore twenty health.");
    }

    private UnitDefinition? AiRecruitType(int actor, Settlement city)
    {
        var available = AvailableUnitTypes(actor, city.Id).ToArray();
        var naval = available.Where(t => (t.Domain is UnitDomain.Coast or UnitDomain.Ocean) && t.CargoCapacity > 0)
            .OrderByDescending(t => t.Era).ThenByDescending(t => t.CargoCapacity)
            .ThenBy(t => t.Id, StringComparer.Ordinal).FirstOrDefault();
        if (naval is not null && State.Units.Count(u => u.Owner == actor &&
            UnitType(u)?.Domain is UnitDomain.Coast or UnitDomain.Ocean) <
            Math.Max(2, State.Settlements.Count(c => c.Owner == actor) * 2))
            return naval;
        var threats = State.Units.Where(u => u.TransportId is null && AreHostile(State, actor, u.Owner) &&
            State.Distance(city.Plot, u.Plot) <= 6).ToArray();
        bool navalThreat = threats.Any(u => UnitType(u)?.Domain is UnitDomain.Coast or UnitDomain.Ocean);
        UnitRole desired = navalThreat ? UnitRole.Warship : threats.Any(u => UnitType(u)?.IsMounted == true)
            ? UnitRole.AntiMounted : State.Settlements.Any(c => AreHostile(State, actor, c.Owner) &&
                State.Distance(c.Plot, city.Plot) <= 4) ? UnitRole.Siege :
                (city.Id + actor + State.Turn) % 3 == 0 ? UnitRole.Infantry : UnitRole.Ranged;
        return available.Where(t => t.CanFight &&
            (t.Domain == UnitDomain.Land || navalThreat && t.Domain is UnitDomain.Coast or UnitDomain.Ocean))
            .OrderByDescending(t => t.Era).ThenBy(t => t.Role == desired ? 0 : 1)
            .ThenBy(t => t.Id, StringComparer.Ordinal).FirstOrDefault();
    }

    private bool AiRosterOrder(int actor, Unit unit)
    {
        foreach (var target in State.Units.Where(u => u.TransportId is null && AreHostile(State, actor, u.Owner))
            .OrderBy(u => State.Distance(unit.Plot, u.Plot)).ThenBy(u => u.Id).ToArray())
            if (CanRangedAttack(actor, unit.Id, target.Id).Success)
                return RangedAttack(actor, unit.Id, target.Id).Success;
        foreach (var city in State.Settlements.Where(c => AreHostile(State, actor, c.Owner)))
            if (CanBombardSettlement(actor, unit.Id, city.Id).Success)
                return BombardSettlement(actor, unit.Id, city.Id).Success;
        foreach (int target in State.Neighbors(unit.Plot).Prepend(unit.Plot).Order())
            if (CanPillage(actor, unit.Id, target).Success) return Pillage(actor, unit.Id, target).Success;
        foreach (var target in State.Units.Where(u => u.Owner == actor && u.Health < 100)
            .OrderBy(u => u.Health).ThenBy(u => u.Id).ToArray())
            if (CanRepair(actor, unit.Id, target.Id).Success) return Repair(actor, unit.Id, target.Id).Success;
        foreach (var city in State.Settlements.Where(c => c.Owner == actor).OrderBy(c => c.Id))
            if (CanDeliver(actor, unit.Id, city.Id).Success) return DeliverSupply(actor, unit.Id, city.Id).Success;
        return false;
    }

    public static void ValidateSavedRoster(World world)
    {
        foreach (var city in world.Settlements)
        {
            if (city.ProjectUnitTypeId is null || (city.Project == Project.UnitType
                    ? !UnitRoster.TryGet(city.ProjectUnitTypeId, out var type) || type.Era > world.Era ||
                        city.ProjectEquipmentId.Length > 0 || city.ProjectCivilizationId.Length > 0 ||
                        !HasUnitDesign(world.Nations[city.Owner], type) ||
                        type.Region != UnitRegion.Global && (type.Region == UnitRegion.NewWorld) !=
                            ProgressionCatalog.IsNewWorld(world.Nations[city.Owner])
                    : city.ProjectUnitTypeId.Length > 0))
                throw new InvalidDataException("Invalid typed recruitment project.");
        }
        var units = world.Units.ToDictionary(u => u.Id);
        if (world.Units.Any(u => u.TypeId is null || u.TypeId.Length > 0 && !UnitRoster.TryGet(u.TypeId, out _)))
            throw new InvalidDataException("Unknown roster company type.");
        foreach (var unit in world.Units)
        {
            if (unit.EmbarkedPlot != -1 && !world.ValidPlot(unit.EmbarkedPlot) ||
                unit.TransportId is null && unit.EmbarkedPlot != -1 ||
                unit.EmbarkedLandPlot != -1 && (!world.ValidPlot(unit.EmbarkedLandPlot) ||
                    !world.Tiles[unit.EmbarkedLandPlot].IsLand || unit.TransportId is null) ||
                unit.LastDisembarkedTurn < -1 || unit.LastDisembarkedTurn == 0 || unit.LastDisembarkedTurn > world.Turn)
                throw new InvalidDataException("Invalid naval voyage state.");
            if (unit.LastPillageTurn < -1 || unit.LastPillageTurn == 0 || unit.LastPillageTurn > world.Turn ||
                unit.SupplyAttackBonus is < 0 or > 12)
                throw new InvalidDataException("Invalid roster company fields.");
            UnitDefinition? type = null;
            if (unit.TypeId.Length > 0)
            {
                if (!UnitRoster.TryGet(unit.TypeId, out type!) || type.Era > world.Era ||
                    unit.Kind != type.LegacyKind || unit.EquipmentId.Length > 0 ||
                    unit.Moves > type.Movement + 3 + (type.Domain == UnitDomain.Land ? 1 : 0))
                    throw new InvalidDataException("Unknown or inconsistent roster company.");
            }
            else if (unit.Moves > 6) throw new InvalidDataException("Invalid legacy company movement.");
            if (unit.LastPillageTurn != -1 && type?.Role != UnitRole.Raider ||
                unit.SupplyAttackBonus > 0 && !(type?.CanFight ?? unit.Kind == UnitKind.Guard))
                throw new InvalidDataException("Invalid company pillage or supplied-equipment state.");
            if (unit.TransportId is int carrierId)
            {
                if (!units.TryGetValue(carrierId, out var carrier) || carrier.Id == unit.Id ||
                    carrier.Owner != unit.Owner || carrier.Plot != unit.Plot ||
                    unit.Moves != 0 || carrier.TypeId.Length == 0)
                    throw new InvalidDataException("Invalid transported company.");
                var transport = UnitRoster.Get(carrier.TypeId);
                bool line = type?.Role == UnitRole.SupplyLine && transport.Domain is UnitDomain.Coast or UnitDomain.Ocean;
                if (!line && world.Units.Any(u => u.TransportId == unit.Id) ||
                    carrier.TransportId is not null && transport.Role != UnitRole.SupplyLine)
                    throw new InvalidDataException("Invalid nested transport.");
                var seen = new HashSet<int> { unit.Id };
                var outer = carrier;
                while (outer.TransportId is int parent)
                {
                    if (!seen.Add(outer.Id) || !units.TryGetValue(parent, out outer!))
                        throw new InvalidDataException("Invalid transport chain.");
                }
                bool shipment = IsCivilianCargo(unit);
                bool aircraftCarrier = transport.Name == "Aircraft Carriers";
                if (!shipment && (aircraftCarrier ? type?.Domain != UnitDomain.Air :
                    type?.Domain is UnitDomain.Coast or UnitDomain.Ocean or UnitDomain.Air))
                    throw new InvalidDataException("Incompatible transported company.");
                int count = world.Units.Count(u => u.TransportId == carrier.Id && IsCivilianCargo(u) == shipment);
                if (count > (shipment ? transport.SupplyCapacity : transport.CargoCapacity))
                    throw new InvalidDataException("Cargo exceeds capacity.");
            }
            else if (type is null ? !world.Tiles[unit.Plot].IsLand : !DomainAllows(world, type, unit.Plot))
                throw new InvalidDataException("Company occupies terrain outside its domain.");
        }
    }
}
