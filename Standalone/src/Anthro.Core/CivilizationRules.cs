namespace Anthro.Core;

public sealed partial class Campaign
{
    private static readonly int[] LegacyYearsPerTurn = [50, 40, 40, 40, 25, 10, 5, 4, 2];
    // 2520 is divisible by every era's production period, preserving fractional work exactly.
    public const int ProductionPrecision = 2520;
    public int ProductionMonths => 12 * (int)Math.Round(Math.Sqrt(LegacyYearsPerTurn[State.Era]));

    private void InitializeCivilizations(int era, string? civilizationId, bool useCatalog)
    {
        if (era < 0 || era >= CivilizationCatalog.Eras.Count) throw new ArgumentOutOfRangeException(nameof(era));
        var definition = CivilizationCatalog.Eras[era];
        State.Era = era;
        State.Year = definition.StartYear;
        if (!useCatalog && civilizationId is null) return;
        var chosen = civilizationId is null ? definition.Civilizations[0] : CivilizationCatalog.Get(civilizationId);
        if (chosen.EraId != era) throw new ArgumentException("Choose a civilization belonging to the starting era.", nameof(civilizationId));
        AdoptCivilization(0, chosen);
        int chosenIndex = definition.Civilizations.ToList().FindIndex(c => c.Id == chosen.Id);
        for (int actor = 1; actor < State.Nations.Count; actor++)
            AdoptCivilization(actor, definition.Civilizations[(chosenIndex + actor) % definition.Civilizations.Count]);
    }

    private void AdoptCivilization(int actor, CivilizationDefinition civilization)
    {
        var nation = State.Nations[actor];
        if (nation.CivilizationId.Length > 0) nation.Traditions.Add(nation.CivilizationId);
        nation.CivilizationId = civilization.Id;
        ApplyCivilizationName(nation, civilization);
        foreach (var city in State.Settlements.Where(c => c.Owner == actor && c.Project == Project.UnitType))
            if (!TypeUnlocked(actor, UnitRoster.Get(city.ProjectUnitTypeId)))
            {
                city.Project = Project.None;
                city.ProjectUnitTypeId = "";
            }
        if (State.Nations.Count > 2) RegisterCivilizationUnlock(actor, civilization.Id);
    }

    public CommandResult ChooseCivilization(int actor, string civilizationId)
    {
        if (actor != 0 || !State.AwaitingCivilization || State.Winner is not null)
            return CommandResult.Fail("No succession choice awaits your people.");
        var civilization = CivilizationCatalog.Eras[State.Era].Civilizations.FirstOrDefault(c => c.Id == civilizationId);
        if (civilization is null) return CommandResult.Fail("Choose a civilization from the new era.");
        AdoptCivilization(actor, civilization);
        RefreshPeopleNames();
        State.AwaitingCivilization = false;
        Record($"{civilization.Name} inherit the settlements and traditions of their forebears.");
        return CommandResult.Ok("Your people enter a new era. Their settlements and earlier traditions endure.");
    }

    private void AdvanceCalendar()
    {
        if (State.Winner is not null) return;
        State.Month++;
        if (State.Month > 12)
        {
            State.Month = 1;
            State.Year++;
        }
        int next = CivilizationCatalog.EraForYear(State.Year);
        if (next == State.Era) return;
        State.Era = next;
        State.AwaitingCivilization = true;
        var choices = CivilizationCatalog.Eras[next].Civilizations;
        for (int actor = 1; actor < State.Nations.Count; actor++)
        {
            int selection = (int)(((uint)State.Seed + (uint)next + (uint)actor) % (uint)choices.Count);
            AdoptCivilization(actor, choices[selection]);
        }
        RefreshPeopleNames();
        Record($"{CivilizationCatalog.Eras[next].Name} dawns. Choose the next people to carry your chronicle.");
    }

    private static KitBonus Add(KitBonus a, KitBonus b) => new(
        a.Gold + b.Gold, a.Food + b.Food, a.Science + b.Science, a.Production + b.Production,
        a.Attack + b.Attack, a.Healing + b.Healing, a.FounderDiscount + b.FounderDiscount,
        a.GuardDiscount + b.GuardDiscount, a.RoadDiscount + b.RoadDiscount);

    public KitBonus NationalBonus(int actor)
    {
        var nation = State.Nations[actor];
        KitBonus bonus = nation.CivilizationId.Length == 0 ? new() : CivilizationCatalog.Get(nation.CivilizationId).Ability;
        foreach (string tradition in nation.Traditions)
            bonus = Add(bonus, CivilizationCatalog.Get(tradition).Tradition);
        return Add(bonus, ProgressionBonus(actor));
    }

    public KitBonus SettlementBonus(Settlement city)
    {
        var bonus = NationalBonus(city.Owner);
        foreach (string building in city.KitBuildings) bonus = Add(bonus, CivilizationCatalog.Get(building).Building);
        return Add(Add(bonus, WorldSystemsBonus(city)), ConstructionBonus(city));
    }

    private KitBonus UnitBonus(Unit unit) => unit.Kind != UnitKind.Guard || unit.CivilizationId.Length == 0 ?
        new() : CivilizationCatalog.Get(unit.CivilizationId).Unit;
    private int AttackBonus(Unit unit) => NationalBonus(unit.Owner).Attack + UnitBonus(unit).Attack + EquipmentAttack(unit);
    private int HealingBonus(Unit unit) => NationalBonus(unit.Owner).Healing + UnitBonus(unit).Healing;

    public int ProjectCost(Settlement city)
    {
        if (city.Project == Project.UnitType) return UnitWorkCost(city.Owner, city.ProjectUnitTypeId);
        if (city.Project == Project.Structure) return StructureWorkCost(city.Owner, city.ProjectStructureId);
        var bonus = NationalBonus(city.Owner);
        int raw = city.Project switch
        {
            Project.CivilizationBuilding => ConstructionCatalog.BaseWorkCost(city.Project),
            Project.Founder => Math.Max(4, ConstructionCatalog.BaseWorkCost(city.Project) - bonus.FounderDiscount),
            Project.Guard => Math.Max(4, ConstructionCatalog.BaseWorkCost(city.Project) + ProgressionUnitCost(city) - bonus.GuardDiscount -
                (State.Nations[city.Owner].CivilizationId.Length == 0 ? 0 :
                    CivilizationCatalog.Get(State.Nations[city.Owner].CivilizationId).Unit.GuardDiscount)),
            _ => ConstructionCatalog.BaseWorkCost(city.Project)
        };
        return ScaleWork(city.Owner, raw, city.Project == Project.Founder);
    }

    private int ScaleWork(int actor, int raw, bool founder) => checked(raw * (founder
        ? 8 * Math.Max(1, State.Settlements.Count(c => c.Owner == actor)) : 4));
    public int UnitWorkCost(int actor, string typeId)
    {
        var type = UnitRoster.Get(typeId);
        return ScaleWork(actor, type.WorkCost, type.Role == UnitRole.Settler);
    }

    public int RoadCost(int actor) => Math.Max(1, 5 - NationalBonus(actor).RoadDiscount);
    public static string UnitName(Unit unit) => unit.TypeId.Length > 0 ? UnitRoster.Get(unit.TypeId).Name :
        unit.Kind == UnitKind.Guard && unit.CivilizationId.Length > 0 ?
        CivilizationCatalog.Get(unit.CivilizationId).UniqueUnitName : unit.Kind.ToString();

    public static string DescribeBonus(KitBonus bonus)
    {
        var terms = new List<string>();
        if (bonus.Gold != 0) terms.Add($"Gold +{bonus.Gold}");
        if (bonus.Food != 0) terms.Add($"Food +{bonus.Food}");
        if (bonus.Science != 0) terms.Add($"Knowledge +{bonus.Science}");
        if (bonus.Production != 0) terms.Add($"Work +{bonus.Production}");
        if (bonus.Attack != 0) terms.Add($"Attack +{bonus.Attack}");
        if (bonus.Healing != 0) terms.Add($"Healing +{bonus.Healing}");
        if (bonus.FounderDiscount != 0) terms.Add($"Founder work -{bonus.FounderDiscount}");
        if (bonus.GuardDiscount != 0) terms.Add($"Guard work -{bonus.GuardDiscount}");
        if (bonus.RoadDiscount != 0) terms.Add($"Road gold -{bonus.RoadDiscount}");
        return terms.Count == 0 ? "No additional yield" : string.Join(", ", terms);
    }
}
