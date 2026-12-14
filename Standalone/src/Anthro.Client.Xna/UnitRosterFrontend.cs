using Anthro.Core;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private bool UnitOnMap(Unit unit) => unit.TransportId is null;
    private string UnitStatsLine(Unit unit) =>
        $"ATK {campaign.EffectiveAttack(unit)} DEF {Campaign.EffectiveDefense(unit)} RNG {Campaign.AttackRange(unit)} ARM {Campaign.UnitType(unit)?.Armor ?? 0}";
    private string SettlementWorkLine(Settlement city)
    {
        string name = DisplayWorkName(Campaign.ProjectName(city));
        if (name.Length > 23) name = name[..22] + "…";
        return city.Project == Project.None ? "NO WORK ORDERED" :
            $"{name} ~{campaign.ProductionTurnsRemaining(city)} TURNS";
    }

    private string CompanyRecord(Unit unit)
    {
        var type = Campaign.UnitType(unit);
        string supply = !Live ? " Recorded supply state." : !View.SystemsEnabled ? "" :
            campaign.IsSupplied(unit) ? " Provisions or friendly territory protect this company." :
                " Outside friendly protection: provisions are needed against attrition.";
        string passenger = unit.TransportId is int carrierId
            ? $" Aboard {Campaign.UnitName(View.Units.Single(u => u.Id == carrierId))}." : "";
        if (type is null) return supply + passenger;
        string cargo = $" Cargo {View.Units.Count(u => u.TransportId == unit.Id && !Campaign.IsCivilianCargo(u))}/{type.CargoCapacity} military; " +
            $"{View.Units.Count(u => u.TransportId == unit.Id && Campaign.IsCivilianCargo(u))}/{type.SupplyCapacity} civilian.";
        string effects = type.Role == UnitRole.WeaponShipment ? " Delivery consumes shipment: +2 to +6 equipment attack, capped at +12." :
            type.SupplyValue > 0 ? $" Delivery consumes empty company: +{type.SupplyValue} settlement work." : "";
        if (type.CanBuild) effects += " Builds roads; repairs +20 health for 2 gold.";
        if (type.Role == UnitRole.Settler) effects += " Founds settlements.";
        if (type.Role == UnitRole.Raider) effects += " Pillages roads: up to 5 stolen gold, once per turn.";
        return $"{type.Domain}/{type.Role}; moves {type.Movement}, sight {type.Sight}; " +
            $"anti-mounted +{type.AntiMounted}, siege +{type.SiegeBonus}, piercing {type.ArmorPiercing}." +
            cargo + effects + supply + passenger + $" Recruit {campaign.UnitWorkCost(unit.Owner, type.Id)}W; needs {type.RequiredTechnology}.";
    }
    private string UnitIcon(Unit unit)
    {
        var type = Campaign.UnitType(unit);
        if (type is null) return unit.Kind == UnitKind.Founder ? "founder" : "guard";
        return UnitIcon(type);
    }
    private static string UnitIcon(UnitDefinition type)
    {
        if (type.Domain is UnitDomain.Coast or UnitDomain.Ocean or UnitDomain.Air) return "world";
        return type.Role switch
        {
            UnitRole.Settler => "founder",
            UnitRole.Signal => "diplomacy",
            UnitRole.SupplyLine => "stonework",
            UnitRole.FoodShipment => "seeds",
            UnitRole.Supply or UnitRole.CargoShip or UnitRole.MaterialShipment => "gold",
            UnitRole.ToolShipment or UnitRole.WeaponShipment or UnitRole.Engineer or UnitRole.Siege => "stonework",
            UnitRole.Recon => "world",
            _ => "guard"
        };
    }

    private void AddRosterOrders(List<(string Caption, Action Activate)> actions, Unit? unit,
        Settlement? city, bool canOrder)
    {
        static string Label(string text, int limit = 27) => text.Length <= limit ? text : text[..(limit - 1)] + "…";
        void Order(string text, Func<CommandResult> execute) =>
            actions.Add((text, () => ExecuteSelection(execute)));
        if (!canOrder) return;
        if (unit?.Owner == 0 && UnitOnMap(unit))
        {
            foreach (var hold in View.Settlements)
            {
                int targetCity = hold.Id;
                if (campaign.CanBombardSettlement(0, unit.Id, targetCity).Success)
                    Order($"BOMBARD: {Label(hold.Name, 22)}", () => campaign.BombardSettlement(0, unit.Id, targetCity));
            }
            foreach (var target in View.Units.Where(u => u.Id != unit.Id).OrderBy(u => u.Id))
            {
                int targetId = target.Id;
                string label = Label(DisplayWorkName(Campaign.UnitName(target)), 22);
                if (campaign.CanRangedAttack(0, unit.Id, targetId).Success)
                    Order($"FIRE: {label}", () => campaign.RangedAttack(0, unit.Id, targetId));
                if (campaign.CanLoad(0, unit.Id, targetId).Success)
                    Order($"BOARD: {label}", () => campaign.LoadUnit(0, unit.Id, targetId));
                if (campaign.CanDeliver(0, unit.Id, targetId).Success)
                    Order($"EQUIP: {label}", () => campaign.DeliverSupply(0, unit.Id, targetId));
                if (campaign.CanRepair(0, unit.Id, targetId).Success)
                    Order($"REPAIR: {label}", () => campaign.Repair(0, unit.Id, targetId));
            }
            if (campaign.CanRepair(0, unit.Id, unit.Id).Success)
                Order("REPAIR SELF - 2 GOLD", () => campaign.Repair(0, unit.Id, unit.Id));
            foreach (var hold in View.Settlements.Where(c => c.Owner == 0).OrderBy(c => c.Id))
            {
                int cityId = hold.Id;
                if (campaign.CanDeliver(0, unit.Id, cityId).Success)
                    Order($"SUPPLY: {Label(hold.Name, 22)}", () => campaign.DeliverSupply(0, unit.Id, cityId));
            }
            foreach (int plot in View.Neighbors(unit.Plot).Prepend(unit.Plot).Distinct())
            {
                int destination = plot;
                if (campaign.CanPillage(0, unit.Id, plot).Success)
                    Order("PILLAGE", () => campaign.Pillage(0, unit.Id, destination));
                foreach (var cargo in View.Units.Where(u => u.TransportId == unit.Id).OrderBy(u => u.Id))
                {
                    int cargoId = cargo.Id;
                    if (campaign.CanUnload(0, cargoId, plot).Success)
                        Order($"LAND {Label(DisplayWorkName(Campaign.UnitName(cargo)), 13)}",
                            () => campaign.UnloadUnit(0, cargoId, destination));
                }
            }
        }
        else if (city?.Owner == 0 && unit is null)
        {
            foreach (var type in campaign.AvailableProductionUnitTypes(0, city.Id)
                .OrderByDescending(t => t.Era).ThenBy(t => t.Role).ThenBy(t => t.Id, StringComparer.Ordinal))
            {
                string typeId = type.Id;
                Order($"{Label(DisplayWorkName(type.Name), 23)} ~{campaign.ProductionOrderTurns(city, new(Project.UnitType, typeId))} TURNS",
                    () => campaign.EnqueueProduction(0, city.Id, new(Project.UnitType, typeId)));
            }

        }
    }

    private static string DisplayWorkName(string name)
    {
        name = GameContent.DisplayName(name);
        int colon = name.IndexOf(':');
        return colon < 0 ? name : name[(colon + 1)..].TrimStart();
    }

    private string WorkChoice(Settlement city, string name, ProductionOrder order) =>
        $"{DisplayWorkName(name)} ~{campaign.ProductionOrderTurns(city, order)} TURNS";

    private string WorkChoiceDescription(Settlement city, ProductionOrder order) =>
        $"Requires {campaign.ProductionOrderWork(city, order):0.###} work. " +
        $"Estimate uses {campaign.SettlementWorkRate(city)} work per {campaign.ProductionMonths} turns and current unrest; waiting orders may delay its start.";
}
