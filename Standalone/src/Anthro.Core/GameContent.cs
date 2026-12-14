using System.Collections.ObjectModel;
using System.Text;
using System.Xml.Linq;
using static Anthro.Core.XmlContent;

namespace Anthro.Core;

/// <summary>A complete, validated, immutable metadata snapshot; loading never changes global catalogs.</summary>
public sealed class MetadataContent
{
    public IReadOnlyList<EraDefinition> Eras { get; }
    public IReadOnlyDictionary<string, CivilizationDefinition> Civilizations { get; }
    public IReadOnlyList<UnitDefinition> Units { get; }
    public IReadOnlyList<CivilizationLineage> Lineages { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Settlements { get; }
    public IReadOnlyDictionary<string, HistoricalHomeland> Homelands { get; }
    public IReadOnlyList<HistoricalPeople> Peoples { get; }
    public IReadOnlyList<ProgressionNode> Progression { get; }
    public IReadOnlyDictionary<MapKind, EarthMapDefinition> EarthMaps { get; }
    internal IReadOnlyDictionary<string, UnitDefinition> UnitsById { get; }
    internal IReadOnlyDictionary<string, HistoricalPeople> PeopleById { get; }
    internal IReadOnlyDictionary<string, ProgressionNode> NodesById { get; }
    internal IReadOnlyDictionary<string, IReadOnlyList<CivilizationLineage>> Incoming { get; }
    internal IReadOnlyDictionary<string, IReadOnlyList<CivilizationLineage>> Outgoing { get; }

    internal MetadataContent(IReadOnlyList<EraDefinition> eras, IReadOnlyList<UnitDefinition> units,
        IReadOnlyList<CivilizationLineage> lineages, IReadOnlyDictionary<string, IReadOnlyList<string>> settlements,
        IReadOnlyDictionary<string, HistoricalHomeland> homelands, IReadOnlyList<HistoricalPeople> peoples,
        IReadOnlyList<ProgressionNode> progression, IReadOnlyDictionary<MapKind, EarthMapDefinition> maps)
    {
        Eras = eras; Units = units; Lineages = lineages; Settlements = settlements;
        Homelands = homelands; Peoples = peoples; Progression = progression; EarthMaps = maps;
        Civilizations = ReadOnly(eras.SelectMany(e => e.Civilizations).ToDictionary(c => c.Id, StringComparer.Ordinal));
        UnitsById = ReadOnly(units.ToDictionary(u => u.Id, StringComparer.Ordinal));
        PeopleById = ReadOnly(peoples.ToDictionary(p => p.Id, StringComparer.Ordinal));
        NodesById = ReadOnly(progression.ToDictionary(n => n.Id, StringComparer.Ordinal));
        Incoming = Group(lineages.GroupBy(l => l.SuccessorId));
        Outgoing = Group(lineages.GroupBy(l => l.PredecessorId));
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<CivilizationLineage>> Group(
        IEnumerable<IGrouping<string, CivilizationLineage>> groups) =>
        ReadOnly(groups.ToDictionary(g => g.Key,
            g => (IReadOnlyList<CivilizationLineage>)Array.AsReadOnly(g.ToArray()), StringComparer.Ordinal));

    internal static IReadOnlyDictionary<TKey, TValue> ReadOnly<TKey, TValue>(Dictionary<TKey, TValue> values)
        where TKey : notnull => new ReadOnlyDictionary<TKey, TValue>(values);
}

public sealed record EarthMapDefinition(int Width, int Height, IReadOnlyList<Terrain> Tiles);

/// <summary>Authoritative startup content. Missing or malformed XML is fatal; there is no fallback.</summary>
public static partial class GameContent
{
    private static readonly Lazy<MetadataContent> Default = new(() => Load());
    public static MetadataContent Metadata => Default.Value;

    public static string DisplayName(string name)
    {
        if (!name.Contains('(') && !name.Contains(')')) return name;
        var result = new StringBuilder(name.Length);
        int depth = 0;
        bool space = false;
        foreach (char character in name)
        {
            if (character == '(') { depth++; continue; }
            if (character == ')') { if (depth > 0) depth--; continue; }
            if (depth > 0) continue;
            if (char.IsWhiteSpace(character)) { space = result.Length > 0; continue; }
            if (space) result.Append(' ');
            space = false;
            result.Append(character);
        }
        return result.ToString();
    }

    public static void Validate()
    {
        _ = Metadata;
        ConstructionCatalog.Validate();
    }

    /// <summary>Loads an isolated directory without replacing the process-wide immutable snapshot.</summary>
    public static MetadataContent Load(string? directory = null)
    {
        var eras = ReadEras(directory);
        var civilizations = eras.SelectMany(e => e.Civilizations).ToDictionary(c => c.Id, StringComparer.Ordinal);
        var units = ReadUnits(directory, eras.Count);
        var lineages = ReadLineages(directory, civilizations);
        var settlements = ReadSettlements(directory, civilizations);
        var (homelands, peoples) = ReadGeography(directory, civilizations);
        var progression = ReadProgression(directory, eras, units, lineages);
        var maps = new Dictionary<MapKind, EarthMapDefinition>
        {
            [MapKind.ColossalEarth] = ReadMap("ColossalEarth.xml", directory),
            [MapKind.FullScaleEarth] = ReadMap("FullScaleEarth.xml", directory)
        };
        return new(eras, units, lineages, settlements, homelands, peoples, progression, MetadataContent.ReadOnly(maps));
    }

    private static IReadOnlyList<EraDefinition> ReadEras(string? directory)
    {
        var root = Root("Civilizations.xml", "Civilizations", directory);
        Schema(root, "", "Era");
        var result = new List<EraDefinition>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in root.Elements())
        {
            Schema(row, "Id Name StartYear EndYear", "Civilization");
            int id = Int(row, "Id", 0, 8), start = Int(row, "StartYear"), end = Int(row, "EndYear");
            if (id != result.Count || start >= end || result.Count > 0 && result[^1].EndYear != start)
                throw Error(row, "Era IDs must be consecutive 0..8 and chronological year intervals contiguous.");
            var civs = new List<CivilizationDefinition>();
            foreach (var c in row.Elements())
            {
                Schema(c, "Id Name EraId AbilityName UniqueUnitName UniqueBuildingName TraditionName Provenance",
                    "Ability", "Unit", "Building", "Tradition");
                string civId = Required(c, "Id");
                if (!ids.Add(civId)) throw Error(c, $"Duplicate civilization ID '{civId}'.");
                if (Int(c, "EraId", 0, 8) != id) throw Error(c, "Civilization EraId must match its enclosing era.");
                civs.Add(new(civId, Required(c, "Name"), id, Required(c, "AbilityName"),
                    DisplayName(Required(c, "UniqueUnitName")), DisplayName(Required(c, "UniqueBuildingName")), DisplayName(Required(c, "TraditionName")),
                    ReadBonus(Child(c, "Ability")), ReadBonus(Child(c, "Unit")), ReadBonus(Child(c, "Building")),
                    ReadBonus(Child(c, "Tradition")), Required(c, "Provenance")));
            }
            if (civs.Count == 0) throw Error(row, "Every era must define civilizations.");
            result.Add(new(id, Required(row, "Name"), start, end, civs.AsReadOnly()));
        }
        if (result.Count != 9) throw Error(root, "The campaign requires nine eras (0..8).");
        return result.AsReadOnly();
    }

    private static KitBonus ReadBonus(XElement row)
    {
        Schema(row, "Gold Food Science Production Attack Healing FounderDiscount GuardDiscount RoadDiscount");
        return Bonus(row);
    }

    private static IReadOnlyList<UnitDefinition> ReadUnits(string? directory, int eraCount)
    {
        var root = Root("Units.xml", "Units", directory);
        Schema(root, "", "Unit");
        var result = new List<UnitDefinition>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in root.Elements())
        {
            Schema(row, "Id Name Era Domain Role Movement Attack Defense Range WorkCost Armor AntiMounted SiegeBonus " +
                "ArmorPiercing CargoCapacity SupplyCapacity SupplyValue Sight CanBuild Region RequiredTechnology Cohort");
            string id = Required(row, "Id");
            if (!ids.Add(id)) throw Error(row, $"Duplicate unit ID '{id}'.");
            result.Add(new(id, DisplayName(Required(row, "Name")), Int(row, "Era", 0, eraCount - 1),
                Enum<UnitDomain>(row, "Domain"), Enum<UnitRole>(row, "Role"), Int(row, "Movement", 1),
                Int(row, "Attack", 0), Int(row, "Defense", 0), Int(row, "Range", 0), Int(row, "WorkCost", 1),
                Int(row, "Armor", 0), Int(row, "AntiMounted", 0), Int(row, "SiegeBonus", 0),
                Int(row, "ArmorPiercing", 0), Int(row, "CargoCapacity", 0), Int(row, "SupplyCapacity", 0),
                Int(row, "SupplyValue", 0), Int(row, "Sight", 0), Bool(row, "CanBuild"),
                Enum<UnitRegion>(row, "Region"), Required(row, "RequiredTechnology")) { Cohort = Int(row, "Cohort", 0) });
        }
        if (result.Count == 0) throw Error(root, "At least one unit is required.");
        return result.AsReadOnly();
    }

    private static IReadOnlyList<CivilizationLineage> ReadLineages(string? directory,
        IReadOnlyDictionary<string, CivilizationDefinition> civilizations)
    {
        var root = Root("Lineages.xml", "Lineages", directory);
        Schema(root, "", "Link");
        var result = new List<CivilizationLineage>();
        var seen = new HashSet<(string, string)>();
        foreach (var row in root.Elements())
        {
            Schema(row, "PredecessorId SuccessorId Kind Note");
            string from = Required(row, "PredecessorId"), to = Required(row, "SuccessorId");
            if (!civilizations.TryGetValue(from, out var predecessor) || !civilizations.TryGetValue(to, out var successor))
                throw Error(row, $"Unknown civilization reference '{from}' or '{to}'.");
            if (!seen.Add((from, to))) throw Error(row, $"Duplicate lineage '{from}' -> '{to}'.");
            if (predecessor.EraId >= successor.EraId) throw Error(row, "Lineages must advance in era; cycles are forbidden.");
            result.Add(new(from, to, Enum<CivilizationLinkKind>(row, "Kind"), Required(row, "Note")));
        }
        return result.AsReadOnly();
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ReadSettlements(string? directory,
        IReadOnlyDictionary<string, CivilizationDefinition> civilizations)
    {
        var root = Root("SettlementNames.xml", "SettlementNames", directory);
        Schema(root, "", "List");
        var result = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var row in root.Elements())
        {
            Schema(row, "CivilizationId", "Name");
            string id = Required(row, "CivilizationId");
            if (!civilizations.ContainsKey(id)) throw Error(row, $"Unknown civilization '{id}'.");
            if (!result.TryAdd(id, ReadNames(row, 36))) throw Error(row, $"Duplicate settlement list '{id}'.");
        }
        Coverage(root, civilizations.Keys, result.Keys, "settlement lists");
        return MetadataContent.ReadOnly(result);
    }

    private static IReadOnlyList<string> ReadNames(XElement row, int minimum)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new List<string>();
        foreach (var child in row.Elements("Name"))
        {
            Schema(child, "");
            string name = child.Value;
            if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || !seen.Add(name))
                throw Error(child, "Names must be nonempty, trimmed and distinct ignoring case.");
            names.Add(name);
        }
        if (names.Count < minimum) throw Error(row, $"At least {minimum} names are required.");
        return names.AsReadOnly();
    }

    private static void Coverage(XElement source, IEnumerable<string> expected, IEnumerable<string> actual, string label)
    {
        string[] missing = expected.Except(actual, StringComparer.Ordinal).ToArray();
        if (missing.Length != 0) throw Error(source, $"Missing {label}: {string.Join(", ", missing)}.");
    }

    private static (IReadOnlyDictionary<string, HistoricalHomeland>, IReadOnlyList<HistoricalPeople>) ReadGeography(
        string? directory, IReadOnlyDictionary<string, CivilizationDefinition> civilizations)
    {
        var root = Root("Geography.xml", "Geography", directory);
        Schema(root, "", "Homelands", "Peoples");
        var homesSection = Child(root, "Homelands");
        Schema(homesSection, "", "Homeland");
        var homes = new Dictionary<string, HistoricalHomeland>(StringComparer.Ordinal);
        foreach (var row in homesSection.Elements())
        {
            Schema(row, "CivilizationId Longitude Latitude Region");
            string id = Required(row, "CivilizationId");
            if (!civilizations.ContainsKey(id)) throw Error(row, $"Unknown civilization '{id}'.");
            if (!homes.TryAdd(id, new(id, Double(row, "Longitude", -180, 180),
                Double(row, "Latitude", -90, 90), Required(row, "Region")))) throw Error(row, $"Duplicate homeland '{id}'.");
        }
        Coverage(homesSection, civilizations.Keys, homes.Keys, "homelands");
        var regions = homes.Values.Select(h => h.Region).ToHashSet(StringComparer.Ordinal);
        var peopleSection = Child(root, "Peoples");
        Schema(peopleSection, "", "People");
        var peoples = new List<HistoricalPeople>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in peopleSection.Elements())
        {
            Schema(row, "Id Name Longitude Latitude Region", "Name");
            string id = Required(row, "Id"), name = Required(row, "Name"), region = Required(row, "Region");
            if (!id.StartsWith("people-", StringComparison.Ordinal) ||
                id.Any(c => c is not (>= 'a' and <= 'z' or >= '0' and <= '9' or '-')) || !ids.Add(id))
                throw Error(row, $"Invalid or duplicate people ID '{id}'.");
            if (name.Length > 64 || !names.Add(name)) throw Error(row, $"Invalid or duplicate people name '{name}'.");
            if (!regions.Contains(region)) throw Error(row, $"Unknown homeland region '{region}'.");
            peoples.Add(new(id, name, Double(row, "Longitude", -180, 180), Double(row, "Latitude", -90, 90),
                region, ReadNames(row, 1)));
        }
        if (peoples.Count == 0) throw Error(peopleSection, "At least one auxiliary people is required.");
        return (MetadataContent.ReadOnly(homes), peoples.AsReadOnly());
    }

    private static EarthMapDefinition ReadMap(string file, string? directory)
    {
        var root = Root(file, "Map", directory);
        Schema(root, "Width Height Symbols", "Row");
        int width = Int(root, "Width", 18, 249), height = Int(root, "Height", 12, 249);
        string symbols = Required(root, "Symbols");
        if (symbols.Length != System.Enum.GetValues<Terrain>().Length || symbols.Distinct().Count() != symbols.Length)
            throw Error(root, "Symbols must contain one distinct character for each Terrain value, in enum order.");
        var tiles = new List<Terrain>();
        var rows = root.Elements().ToArray();
        if (rows.Length != height) throw Error(root, $"Expected {height} map rows.");
        foreach (var row in rows)
        {
            Schema(row, "");
            if (row.Value.Length != width) throw Error(row, $"Expected {width} terrain symbols.");
            foreach (char symbol in row.Value)
            {
                int index = symbols.IndexOf(symbol);
                if (index < 0) throw Error(row, $"Unknown terrain symbol '{symbol}'.");
                tiles.Add((Terrain)index);
            }
        }
        return new(width, height, tiles.AsReadOnly());
    }
}
