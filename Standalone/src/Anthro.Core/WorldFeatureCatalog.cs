using System.Globalization;
using System.Xml.Linq;
using static Anthro.Core.XmlContent;

namespace Anthro.Core;

public sealed record GeographicArea(string Id, string Name, double West, double East, double South, double North);
public sealed record GeographicAnchor(string Id, string Name, MapFeatureKind Kind, double Longitude, double Latitude, KitBonus Bonus);
public sealed record GeographicRiver(string Id, string Name, IReadOnlyList<(double Longitude, double Latitude)> Points);
public sealed record TerrainFeatureDefinition(string Name, IReadOnlyList<Terrain> Terrains, bool Default, KitBonus Bonus);
public sealed record WorldFeatureData(IReadOnlyList<string> Continents, IReadOnlyList<GeographicArea> Regions,
    IReadOnlyList<GeographicArea> Subregions, IReadOnlyList<GeographicArea> Islands,
    IReadOnlyList<GeographicAnchor> Anchors, IReadOnlyList<GeographicRiver> Rivers,
    IReadOnlyList<TerrainFeatureDefinition> Resources, IReadOnlyList<TerrainFeatureDefinition> Disasters);

public static class WorldFeatureCatalog
{
    private static readonly Lazy<WorldFeatureData> Default = new(() => Load());
    public static WorldFeatureData Data => Default.Value;
    public static void Validate() => _ = Data;
    public static TerrainFeatureDefinition Resource(Terrain terrain) =>
        Data.Resources.FirstOrDefault(r => r.Terrains.Contains(terrain)) ?? Data.Resources.Single(r => r.Default);
    public static string Disaster(Terrain terrain) =>
        (Data.Disasters.FirstOrDefault(r => r.Terrains.Contains(terrain)) ?? Data.Disasters.Single(r => r.Default)).Name;

    public static WorldFeatureData Load(string? directory = null)
    {
        var root = XmlContent.LoadDocument("WorldFeatures.xml", directory).Root ??
            throw new InvalidDataException("WorldFeatures.xml has no root.");
        Schema(root, ["Version"], ["Continents", "Regions", "Subregions", "Islands", "Anchors", "Rivers", "Resources", "Disasters"]);
        if (root.Name != "WorldFeatures" || Required(root, "Version") != "1")
            throw Error(root, "Expected WorldFeatures Version='1'.");
        XElement Section(string name, string child)
        {
            var sections = root.Elements(name).ToArray();
            if (sections.Length != 1) throw Error(root, $"Expected exactly one {name}.");
            Schema(sections[0], [], [child]);
            return sections[0];
        }
        var ids = new HashSet<string>(StringComparer.Ordinal);
        string Id(XElement row)
        {
            string id = Required(row, "Id");
            if (!ids.Add(id)) throw Error(row, $"Duplicate world feature '{id}'.");
            return id;
        }
        var continents = Section("Continents", "Continent").Elements().Select(row =>
        {
            Schema(row, ["Name"], []);
            return Required(row, "Name");
        }).ToArray();
        if (continents.Length != 7 || continents.Distinct(StringComparer.Ordinal).Count() != 7)
            throw Error(root, "Seven distinct continent names are required by the geographic partition.");
        GeographicArea[] Areas(string section) => Section(section, "Area").Elements().Select(row =>
        {
            Schema(row, ["Id", "Name", "West", "East", "South", "North"], []);
            var area = new GeographicArea(Id(row), Required(row, "Name"), Coordinate(row, "West", -180, 180),
                Coordinate(row, "East", -180, 180), Coordinate(row, "South", -90, 90), Coordinate(row, "North", -90, 90));
            if (area.West >= area.East || area.South >= area.North) throw Error(row, "Area bounds must have positive extent.");
            return area;
        }).ToArray();
        var regions = Areas("Regions");
        var subregions = Areas("Subregions");
        var islands = Areas("Islands");
        var anchors = Section("Anchors", "Anchor").Elements().Select(row =>
        {
            Schema(row, ["Id", "Name", "Kind", "Longitude", "Latitude"], ["Bonus"]);
            var kind = XmlContent.Enum<MapFeatureKind>(row, "Kind");
            if (kind is not (MapFeatureKind.Water or MapFeatureKind.Mountain or MapFeatureKind.NaturalWonder))
                throw Error(row, "Unsupported geographic anchor kind.");
            return new GeographicAnchor(Id(row), Required(row, "Name"), kind, Coordinate(row, "Longitude", -180, 180),
                Coordinate(row, "Latitude", -90, 90), Effect(row, kind == MapFeatureKind.NaturalWonder));
        }).ToArray();
        var rivers = Section("Rivers", "River").Elements().Select(row =>
        {
            Schema(row, ["Id", "Name"], ["Point"]);
            var points = row.Elements().Select(point =>
            {
                Schema(point, ["Longitude", "Latitude"], []);
                return (Coordinate(point, "Longitude", -180, 180), Coordinate(point, "Latitude", -90, 90));
            }).ToArray();
            if (points.Length is < 2 or > 4096) throw Error(row, "A river requires 2..4096 points.");
            return new GeographicRiver(Id(row), Required(row, "Name"), Array.AsReadOnly(points));
        }).ToArray();
        TerrainFeatureDefinition[] TerrainFeatures(string section, string child, bool economic)
        {
            var container = Section(section, child);
            var result = container.Elements().Select(row =>
            {
                Schema(row, ["Name", "Default"], economic ? ["Bonus", "Terrain"] : ["Terrain"]);
                bool fallback = row.Attribute("Default") is not null && Required(row, "Default") == "true";
                if (row.Attribute("Default") is not null && !fallback) throw Error(row, "Default must be true or omitted.");
                var terrains = row.Elements("Terrain").Select(terrain =>
                {
                    Schema(terrain, ["Id"], []);
                    return XmlContent.Enum<Terrain>(terrain, "Id");
                }).ToArray();
                if (fallback != (terrains.Length == 0)) throw Error(row, "Only the default row may omit terrain.");
                return new TerrainFeatureDefinition(Required(row, "Name"), Array.AsReadOnly(terrains), fallback,
                    economic ? Effect(row, true) : new());
            }).ToArray();
            var terrainIds = result.SelectMany(r => r.Terrains).ToArray();
            if (result.Count(r => r.Default) != 1 || terrainIds.Distinct().Count() != terrainIds.Length ||
                result.Select(r => r.Name).Distinct(StringComparer.Ordinal).Count() != result.Length)
                throw Error(container, "Terrain rules require unique names/terrains and exactly one default.");
            return result;
        }
        var resources = TerrainFeatures("Resources", "Resource", true);
        var disasters = TerrainFeatures("Disasters", "Disaster", false);
        return new(Array.AsReadOnly(continents), Array.AsReadOnly(regions), Array.AsReadOnly(subregions),
            Array.AsReadOnly(islands), Array.AsReadOnly(anchors), Array.AsReadOnly(rivers),
            Array.AsReadOnly(resources), Array.AsReadOnly(disasters));
    }

    private static KitBonus Effect(XElement row, bool economic)
    {
        var elements = row.Elements("Bonus").ToArray();
        if (elements.Length != 1) throw Error(row, "Exactly one Bonus is required.");
        var bonus = Bonus(elements[0]);
        if (bonus.Gold is < 0 or > 2 || bonus.Food is < 0 or > 2 || bonus.Science is < 0 or > 2 ||
            bonus.Production is < 0 or > 2 || bonus.Attack != 0 || bonus.Healing != 0 ||
            bonus.FounderDiscount != 0 || bonus.GuardDiscount != 0 || bonus.RoadDiscount != 0 ||
            (economic ? bonus.Gold + bonus.Food + bonus.Science + bonus.Production is < 1 or > 2 : bonus != new KitBonus()))
            throw Error(row, "Unsupported geographic yield: economic features grant 1..2 total yields; others grant none.");
        return bonus;
    }

    private static double Coordinate(XElement row, string field, double min, double max) =>
        double.TryParse(Required(row, field), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) &&
        double.IsFinite(value) && value >= min && value <= max ? value :
            throw Error(row, $"{field} must be a finite coordinate in {min}..{max}.");

    private static void Schema(XElement element, string[] attributes, string[] children)
    {
        if (element.Attributes().Any(a => !attributes.Contains(a.Name.ToString(), StringComparer.Ordinal)) ||
            element.Elements().Any(e => !children.Contains(e.Name.ToString(), StringComparer.Ordinal)) ||
            element.Nodes().OfType<XText>().Any(t => !string.IsNullOrWhiteSpace(t.Value)))
            throw Error(element, $"Unexpected content in {element.Name}.");
    }
}
