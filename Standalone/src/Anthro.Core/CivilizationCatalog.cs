namespace Anthro.Core;

public sealed record KitBonus(int Gold = 0, int Food = 0, int Science = 0, int Production = 0,
    int Attack = 0, int Healing = 0, int FounderDiscount = 0, int GuardDiscount = 0, int RoadDiscount = 0);

public sealed record CivilizationDefinition(string Id, string Name, int EraId, string AbilityName,
    string UniqueUnitName, string UniqueBuildingName, string TraditionName, KitBonus Ability,
    KitBonus Unit, KitBonus Building, KitBonus Tradition, string Provenance);

public sealed record EraDefinition(int Id, string Name, int StartYear, int EndYear,
    IReadOnlyList<CivilizationDefinition> Civilizations);

/// <summary>Original standalone kits, imported exclusively from editable XML.</summary>
public static class CivilizationCatalog
{
    public static IReadOnlyList<EraDefinition> Eras => GameContent.Metadata.Eras;
    public static CivilizationDefinition Get(string id) =>
        id is not null && GameContent.Metadata.Civilizations.TryGetValue(id, out var civilization) ? civilization :
            throw new ArgumentException($"Unknown civilization id '{id ?? "<null>"}'. Use an Id from CivilizationCatalog.Eras.", nameof(id));

    public static int EraForYear(int year)
    {
        for (int i = 1; i < Eras.Count; i++)
            if (year < Eras[i].StartYear) return Eras[i - 1].Id;
        return Eras[^1].Id;
    }
}
