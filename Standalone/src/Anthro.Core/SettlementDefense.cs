namespace Anthro.Core;

public sealed partial class Campaign
{
    public static bool IsSettlementWall(string id) => ConstructionCatalog.TryGet(id, out var definition) &&
        definition.Kind == StructureKind.Building && definition.DefenseHealth > 0;

    public static int MaximumSettlementHealth(Settlement city) => 100 + ConstructionCatalog.Structures
        .Where(s => IsSettlementWall(s.Id) && HasStructure(city, s)).Sum(s => s.DefenseHealth);

    public static bool SettlementDefendsPlot(Settlement city, int plot)
    {
        if (city.Plot == plot && city.Health > 0) return true;
        foreach (var structure in city.PlacedStructures)
            if (structure.Site.Plot == plot && structure.Health > 0 && !IsSettlementWall(structure.Id))
                return true;
        return false;
    }

    public static int TileDefense(World world, int plot) => world.Settlements
        .Sum(c => (c.Plot == plot ? c.Health : 0) +
            c.PlacedStructures.Where(s => s.Site.Plot == plot && !IsSettlementWall(s.Id)).Sum(s => s.Health));

    public static bool CanCaptureSettlement(World world, Settlement city, int actor) =>
        city.Health == 0 && AreHostile(world, actor, city.Owner) &&
        !world.Units.Any(u => u.Health > 0 && u.Owner == city.Owner && u.Plot == city.Plot) &&
        !city.PlacedStructures.Any(s => s.Site.Plot == city.Plot && s.Health > 0 && !IsSettlementWall(s.Id));

    public CommandResult PlaceProduction(int actor, int cityId, BuildSite? site)
    {
        var city = State.Settlements.FirstOrDefault(c => c.Id == cityId && c.Owner == actor);
        if (!CanAct(actor) || city is null ||
            city.Project is not (Project.Structure or Project.Granary or Project.Market or Project.CivilizationBuilding))
            return CommandResult.Fail("Choose a building, district, quarter or improvement first.");
        if (site is not null && !ValidBuildSite(State, city, site))
            return CommandResult.Fail("Choose a one-mile parcel on land within this settlement's own territory.");
        city.ProjectSite = site;
        return CommandResult.Ok(site is null ? "Construction returns to the settlement center." : "The construction parcel is selected.");
    }

    private static bool ValidBuildSite(World world, Settlement city, BuildSite site) =>
        double.IsFinite(site.XFeet) && double.IsFinite(site.YFeet) && world.ValidPlot(site.Plot) &&
        world.Tiles[site.Plot].IsLand && TerritorySettlement(world, site.Plot)?.Id == city.Id &&
        TerritoryOwner(world, site.Plot) == city.Owner &&
        SubtileGeometry.ParentPlot(world, site.XFeet, site.YFeet) == site.Plot;

    private void ReconcileConstructionSites()
    {
        foreach (var city in State.Settlements)
        {
            if (city.ProjectSite is not null && !ValidBuildSite(State, city, city.ProjectSite))
            {
                city.ProjectSite = null;
                Record($"{city.Name}'s construction returns to its center after the frontier changes.");
            }
            for (int i = 0; i < city.ProductionQueue.Count; i++)
                if (city.ProductionQueue[i].Site is { } site && !ValidBuildSite(State, city, site))
                {
                    city.ProductionQueue[i] = city.ProductionQueue[i] with { Site = null };
                    Record($"{city.Name}'s queued construction returns to its center after the frontier changes.");
                }
        }
    }

    private void CompletePlacement(Settlement city)
    {
        if (city.Project is not (Project.Structure or Project.Granary or Project.Market or Project.CivilizationBuilding)) return;
        string id = city.Project == Project.CivilizationBuilding ? "heritage:" + city.ProjectCivilizationId :
            city.Project == Project.Structure ? city.ProjectStructureId : ConstructionCatalog.ForProject(city.Project).Id;
        int health = ConstructionCatalog.TryGet(id, out var definition) ? definition.DefenseHealth : 0;
        var center = SubtileGeometry.PlotCenter(State, city.Plot);
        var site = city.ProjectSite ?? new BuildSite(city.Plot, center.XFeet, center.YFeet);
        city.PlacedStructures.Add(new() { Id = id, Site = site, Health = health, MaximumHealth = health });
        if (IsSettlementWall(id)) city.Health = checked(city.Health + health);
    }

    private bool AttackSettlementTile(Unit unit, int target)
    {
        var city = State.Settlements.FirstOrDefault(c => AreHostile(State, unit.Owner, c.Owner) &&
            SettlementDefendsPlot(c, target));
        if (city is null || !FightingUnit(unit)) return false;
        int damage = Math.Max(10, EffectiveAttack(unit) + (UnitType(unit)?.SiegeBonus ?? 0));
        if (UnitType(unit)?.Role == UnitRole.Siege) damage = checked(damage * 2);
        ConsumeWeapons(unit, damage);
        foreach (var work in city.PlacedStructures.Where(s => s.Site.Plot == target && s.Health > 0 && !IsSettlementWall(s.Id)))
        {
            int absorbed = Math.Min(damage, work.Health);
            work.Health -= absorbed;
            damage -= absorbed;
        }
        if (city.Plot == target) city.Health = Math.Max(0, city.Health - damage);
        unit.Moves = 0;
        Record($"{UnitName(unit)} attacks the defenses of {city.Name}.");
        if (city.Plot == target && CanCaptureSettlement(State, city, unit.Owner) && CapturingUnit(unit))
        {
            unit.PreviousPlot = unit.Plot;
            unit.PreviousMoveTurn = State.Turn;
            unit.Plot = target;
            FollowCargo(unit);
            Capture(unit);
        }
        return true;
    }

    public CommandResult BombardSettlement(int actor, int unitId, int cityId)
    {
        var legal = CanBombardSettlement(actor, unitId, cityId);
        if (!legal.Success) return legal;
        var attacker = State.Units.First(u => u.Id == unitId);
        attacker.StandingOrder = UnitStandingOrder.None;
        var settlement = State.Settlements.First(c => c.Id == cityId);
        AttackSettlementTile(attacker, settlement.Plot);
        return CommandResult.Ok("The settlement's defenses are bombarded.");
    }

    public CommandResult CanBombardSettlement(int actor, int unitId, int cityId)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor);
        var city = State.Settlements.FirstOrDefault(c => c.Id == cityId);
        if (!CanAct(actor) || unit is null || city is null || unit.Moves < 1 || unit.TransportId is not null ||
            !FightingUnit(unit) || AttackRange(unit) < 2 ||
            State.Distance(unit.Plot, city.Plot) > AttackRange(unit) || !AreHostile(State, actor, city.Owner) ||
            TileDefense(State, city.Plot) == 0)
            return CommandResult.Fail("Choose a hostile fortified settlement within ranged reach.");
        return CommandResult.Ok("Bombard the settlement's defenses.");
    }

    internal static void ValidateSettlementDefense(World world, bool legacyHealth = false)
    {
        // if (world.TileOwners is null || world.TileOwners.Count > world.Tiles.Length ||
        //     world.TileOwners.Any(p => !world.ValidPlot(p.Key) || p.Value < 0 || p.Value >= world.Nations.Count ||
        //         world.Settlements.Any(c => c.Plot == p.Key)))
        //     throw new InvalidDataException("Invalid territorial concessions.");
        foreach (var city in world.Settlements)
        {
            if (city.Health < 0 || city.Health > (legacyHealth ? 100 : MaximumSettlementHealth(city)) || city.PlacedStructures is null ||
                city.PlacedStructures.Count > ConstructionCatalog.Structures.Count + city.KitBuildings.Count ||
                city.PlacedStructures.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count() != city.PlacedStructures.Count ||
                city.ProjectSite is not null && (!ValidBuildSite(world, city, city.ProjectSite) ||
                    city.Project is not (Project.Structure or Project.Granary or Project.Market or Project.CivilizationBuilding)))
                throw new InvalidDataException("Invalid settlement defenses or construction parcel.");
            foreach (var work in city.PlacedStructures)
            {
                bool heritage = work.Id?.StartsWith("heritage:", StringComparison.Ordinal) == true &&
                    city.KitBuildings.Contains(work.Id[9..]);
                if (work.Id is null || work.Site is null || !double.IsFinite(work.Site.XFeet) ||
                    !double.IsFinite(work.Site.YFeet) || !world.ValidPlot(work.Site.Plot) ||
                    SubtileGeometry.ParentPlot(world, work.Site.XFeet, work.Site.YFeet) != work.Site.Plot ||
                    !(heritage || ConstructionCatalog.TryGet(work.Id, out var definition) && HasStructure(city, definition)) ||
                    work.Health < 0 || work.Health > work.MaximumHealth ||
                    work.MaximumHealth != (heritage ? 0 : ConstructionCatalog.Get(work.Id).DefenseHealth))
                    throw new InvalidDataException("Invalid placed municipal work.");
            }
        }
    }

    private void AddSettlement(int owner, int plot, string name)
    {
        State.TileOwners.Remove(plot);
        State.Settlements.Add(new Settlement { Id = State.NextId++, Owner = owner, Plot = plot, Name = name });
        State.Tiles[plot].Road = true;
    }

    private void Capture(Unit unit)
    {
        var city = State.Settlements.FirstOrDefault(c => c.Plot == unit.Plot && c.Owner != unit.Owner);
        if (city is null || !CapturingUnit(unit) || !CanCaptureSettlement(State, city, unit.Owner))
            return;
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
        city.ProjectSite = null;
        city.Health = 25;
        city.ProductionQueue.Clear();
        ReconcileConstructionSites();
        RefreshPeopleNames();
        Record($"{city.Name} falls to {State.Nations[unit.Owner].Name}.");
        if (!State.Settlements.Any(c => c.Owner == oldOwner))
        {
            if (!State.Units.Any(u => u.Owner == oldOwner && u.Kind == UnitKind.Founder))
                State.Units.RemoveAll(u => u.Owner == oldOwner);
            bool rivalsRemain = State.Settlements.Any(c => c.Owner != unit.Owner) || State.Units.Any(u => u.Owner != unit.Owner && u.Kind == UnitKind.Founder);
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
        if (!valid.Success)
            return valid;
        var unit = State.Units.First(u => u.Id == id && u.Owner == actor);
        string name = SettlementNames.Next(State, actor);
        AddSettlement(actor, unit.Plot, name);
        ReconcileConstructionSites();
        State.Units.Remove(unit);
        RefreshPeopleNames();
        if (actor == 0)
            RefreshExploration();
        Record($"{name} is founded.");
        return CommandResult.Ok($"{name} takes root.");
    }
}
