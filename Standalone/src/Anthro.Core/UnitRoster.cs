namespace Anthro.Core;

public enum UnitDomain { Land, Coast, Ocean, Air }
public enum UnitRole { Ranged, Infantry, AntiMounted, Mounted, Heavy, Siege, Settler, Signal, Supply,
    CargoShip, Warship, Transport, Recon, Engineer, Support, Militia, Raider, WeaponShipment, MaterialShipment, ToolShipment,
    SupplyLine, FoodShipment }
public enum UnitRegion { Global, OldWorld, NewWorld }

/// <summary>Original prototype values, not the rules or statistics of a commercial game.</summary>
public sealed record UnitDefinition(string Id, string Name, int Era, UnitDomain Domain, UnitRole Role,
    int Movement, int Attack, int Defense, int Range, int WorkCost, int Armor, int AntiMounted,
    int SiegeBonus, int ArmorPiercing, int CargoCapacity, int SupplyCapacity, int SupplyValue,
    int Sight, bool CanBuild, UnitRegion Region, string RequiredTechnology)
{
    public int Cohort { get; init; }
    public bool CanFight => Attack > 0;
    public bool IsMounted => Domain == UnitDomain.Land && Region != UnitRegion.NewWorld &&
        (Role == UnitRole.Mounted && Era < 8 || Role == UnitRole.Heavy && Era < 7);
    public bool IsShipment => Role is UnitRole.WeaponShipment or UnitRole.MaterialShipment or UnitRole.ToolShipment or UnitRole.FoodShipment;
    public UnitKind LegacyKind => Role == UnitRole.Settler ? UnitKind.Founder : UnitKind.Guard;
}

public static class UnitRoster
{
    public static IReadOnlyList<UnitDefinition> Types => GameContent.Metadata.Units;
    public static bool TryGet(string? id, out UnitDefinition definition) =>
        GameContent.Metadata.UnitsById.TryGetValue(id ?? "", out definition!);
    public static UnitDefinition Get(string id) => TryGet(id, out var type) ? type :
        throw new ArgumentException($"Unknown unit type '{id}'.", nameof(id));
}
