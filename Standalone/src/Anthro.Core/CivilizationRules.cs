namespace Anthro.Core;

public sealed partial class Campaign
{
    private static readonly int[] LegacyYearsPerTurn = [50, 40, 40, 40, 25, 10, 5, 4, 2];
    // The extra two decimal places preserve the hundredfold work discount.
    public const int ProductionPrecision = 252000;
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
        var occurrences = new Dictionary<string, int> { [chosen.Id] = 1 };
        for (int actor = 1; actor < State.Nations.Count; actor++)
        {
            var kit = definition.Civilizations[(chosenIndex + actor) % definition.Civilizations.Count];
            AdoptCivilization(actor, kit);
            int occurrence = occurrences.GetValueOrDefault(kit.Id);
            occurrences[kit.Id] = occurrence + 1;
            var identities = HistoricalIdentities.ForCivilization(kit.Id);
            int identity = occurrence - 1;
            if (identity >= 0 && identity < identities.Count)
            {
                if (State.Nations.All(n => n.HistoricalPeopleId != identities[identity].Id))
                {
                    State.Nations[actor].HistoricalPeopleId = identities[identity].Id;
                    ApplyCivilizationName(State.Nations[actor], kit);
                }
            }
        }
    }

    private void AdoptCivilization(int actor, CivilizationDefinition civilization)
    {
        var nation = State.Nations[actor];
        if (nation.CivilizationId.Length > 0) nation.Traditions.Add(nation.CivilizationId);
        nation.CivilizationId = civilization.Id;
        ApplyCivilizationName(nation, civilization);
        foreach (var city in State.Settlements.Where(c => c.Owner == actor))
        {
            for (int i = city.ProductionQueue.Count - 1; i >= 0; i--)
            {
                var order = city.ProductionQueue[i];
                if (order.Project == Project.CivilizationBuilding)
                {
                    if (!HasProgression(actor) || ProgressionCompleted(actor, $"civic-{civilization.EraId}-0"))
                        city.ProductionQueue[i] = order with { DefinitionId = civilization.Id };
                    else
                    {
                        city.ProductionQueue.RemoveAt(i);
                        Record($"{city.Name} withdraws heritage construction awaiting its new people's founding civic.");
                    }
                }
                if (order.Project == Project.UnitType && !TypeUnlocked(actor, UnitRoster.Get(order.DefinitionId)))
                {
                    city.ProductionQueue.RemoveAt(i);
                    Record($"{city.Name} withdraws a recruitment order unavailable to its new people.");
                }
            }
        }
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
        var civilization = CivilizationSuccessors(actor).FirstOrDefault(c => c.Id == civilizationId);
        if (civilization is null) return CommandResult.Fail("Choose a recorded successor of your current people in this era.");
        AdoptCivilization(actor, civilization);
        RefreshPeopleNames();
        State.AwaitingCivilization = false;
        Record($"{civilization.Name} inherit the settlements and traditions of their forebears.");
        return CommandResult.Ok("Your people enter a new era. Their settlements and earlier traditions endure.");
    }

    public IReadOnlyList<CivilizationDefinition> CivilizationSuccessors(int actor)
    {
        if (actor < 0 || actor >= State.Nations.Count) throw new ArgumentOutOfRangeException(nameof(actor));
        string current = State.Nations[actor].CivilizationId;
        if (current.Length == 0) return CivilizationCatalog.Eras[State.Era].Civilizations;
        return CivilizationLineages.Successors(current).Select(l => CivilizationCatalog.Get(l.SuccessorId))
            .Where(c => c.EraId == State.Era).DistinctBy(c => c.Id).OrderBy(c => c.Name, StringComparer.Ordinal).ToArray();
    }

    private void AdvanceCalendar()
    {
        if (State.Winner is not null) return;
        int months = State.Month - 1 + State.GameSpeed;
        State.Month = months % 12 + 1;
        State.Year += months / 12;
        int next = CivilizationCatalog.EraForYear(State.Year);
        if (next == State.Era) return;
        State.Era = next;
        State.AwaitingCivilization = CivilizationSuccessors(0).Count > 0;
        for (int actor = 1; actor < State.Nations.Count; actor++)
        {
            var choices = CivilizationSuccessors(actor);
            if (choices.Count == 0) continue;
            int selection = (int)(((uint)State.Seed + (uint)next + (uint)actor) % (uint)choices.Count);
            AdoptCivilization(actor, choices[selection]);
        }
        RefreshPeopleNames();
        Record(State.AwaitingCivilization ?
            $"{CivilizationCatalog.Eras[next].Name} dawns. Choose a successor to carry your chronicle." :
            $"{CivilizationCatalog.Eras[next].Name} dawns. Your current people retain their inheritance.");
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

    public decimal ProjectCost(Settlement city) => ProductionWorkRequired(city);

    private int UnscaledProjectCost(Settlement city)
    {
        if (city.Project == Project.UnitType)
        {
            var type = UnitRoster.Get(city.ProjectUnitTypeId);
            return UnscaledWork(city.Owner, type.WorkCost, type.Role == UnitRole.Settler);
        }
        if (city.Project == Project.Structure) return UnscaledWork(city.Owner, ConstructionCatalog.Get(city.ProjectStructureId).WorkCost, false);
        var bonus = NationalBonus(city.Owner);
        int raw = city.Project switch
        {
            Project.CivilizationBuilding => ConstructionCatalog.BaseWorkCost(city.Project),
            // Project.Founder => Math.Max(4, ConstructionCatalog.BaseWorkCost(city.Project) - bonus.FounderDiscount),
            // Project.Guard => Math.Max(4, ConstructionCatalog.BaseWorkCost(city.Project) + ProgressionUnitCost(city) - bonus.GuardDiscount -
            //     (State.Nations[city.Owner].CivilizationId.Length == 0 ? 0 :
            //         CivilizationCatalog.Get(State.Nations[city.Owner].CivilizationId).Unit.GuardDiscount)),
            _ => ConstructionCatalog.BaseWorkCost(city.Project)
        };
        return UnscaledWork(city.Owner, raw, city.Project == Project.Founder);
    }

    private decimal ScaleWork(int actor, int raw, bool founder) =>
        (decimal)ScaledWorkUnits(UnscaledWork(actor, raw, founder)) / ProductionPrecision;
    private int UnscaledWork(int actor, int raw, bool founder) => checked(raw * (founder
        ? 8 * Math.Max(1, State.Settlements.Count(c => c.Owner == actor)) : 4));
    public decimal UnitWorkCost(int actor, string typeId)
    {
        var type = UnitRoster.Get(typeId);
        return ScaleWork(actor, type.WorkCost, type.Role == UnitRole.Settler);
    }

    public int RoadCost(int actor) => ScaleCost(checked(20 * Math.Max(1, 5 - NationalBonus(actor).RoadDiscount)));
    public static string UnitName(Unit unit) => unit.TypeId.Length > 0 ? UnitRoster.Get(unit.TypeId).Name :
        unit.Kind == UnitKind.Guard && unit.CivilizationId.Length > 0 ?
        CivilizationCatalog.Get(unit.CivilizationId).UniqueUnitName : unit.Kind == UnitKind.Founder ? "Settler" : "Brawler";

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
