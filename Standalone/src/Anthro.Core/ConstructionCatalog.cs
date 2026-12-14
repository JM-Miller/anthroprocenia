using System.Collections.ObjectModel;
using System.Xml.Linq;
using static Anthro.Core.XmlContent;

namespace Anthro.Core;

public enum StructureKind { Building, District, Quarter, Improvement }

public sealed record StructureDefinition(string Id, string Name, StructureKind Kind, int Era, int WorkCost,
    string Icon, string Description, KitBonus Bonus, IReadOnlyList<string> RequiredStructures,
    string RequiredNode, Project? LegacyProject, int DefenseHealth = 0);

public sealed record LegacyResearchDefinition(string Name, int Cost);

public sealed record ConstructionData(IReadOnlyList<StructureDefinition> Structures,
    IReadOnlyDictionary<Project, int> LegacyProjects, IReadOnlyList<LegacyResearchDefinition> LegacyResearch);

public static class ConstructionCatalog
{
    private static readonly Lazy<ConstructionData> Default = new(() => Load());
    public static IReadOnlyList<StructureDefinition> Structures => Default.Value.Structures;
    public static IReadOnlyList<LegacyResearchDefinition> LegacyResearch => Default.Value.LegacyResearch;
    public static StructureDefinition Get(string id) => Structures.FirstOrDefault(s => s.Id == id) ??
        throw new ArgumentException($"Unknown structure '{id}'.", nameof(id));
    public static bool TryGet(string? id, out StructureDefinition definition)
    {
        definition = Structures.FirstOrDefault(s => s.Id == id)!;
        return definition is not null;
    }
    public static StructureDefinition ForProject(Project project) => Structures.Single(s => s.LegacyProject == project);
    public static int BaseWorkCost(Project project) => project is Project.Granary or Project.Market
        ? ForProject(project).WorkCost : Default.Value.LegacyProjects.TryGetValue(project, out int cost) ? cost : 0;
    public static void Validate() => _ = Default.Value;

    public static ConstructionData Load(string? directory = null)
    {
        var document = XmlContent.LoadDocument("Construction.xml", directory);
        var root = document.Root ?? throw new InvalidDataException("Construction.xml has no root.");
        Schema(root, ["Version"], ["LegacyProjects", "LegacyResearch", "Structures"]);
        if (root.Name != "Construction" || Required(root, "Version") != "1")
            throw Error(root, "Expected Construction Version='1'.");
        XElement One(string name)
        {
            var rows = root.Elements(name).ToArray();
            if (rows.Length != 1) throw Error(root, $"Expected exactly one {name} section.");
            return rows[0];
        }
        var projectsSection = One("LegacyProjects");
        Schema(projectsSection, [], ["Project"]);
        var projects = new Dictionary<Project, int>();
        foreach (var row in projectsSection.Elements())
        {
            Schema(row, ["Id", "WorkCost"], []);
            Project project = XmlContent.Enum<Project>(row, "Id");
            if (project is not (Project.Guard or Project.Founder or Project.CivilizationBuilding) ||
                !projects.TryAdd(project, Int(row, "WorkCost", 1, 100000)))
                throw Error(row, "Unknown or duplicate legacy project.");
        }
        if (projects.Count != 3) throw Error(projectsSection, "Guard, Founder and CivilizationBuilding are required.");
        var researchSection = One("LegacyResearch");
        Schema(researchSection, [], ["Research"]);
        var research = researchSection.Elements().Select(row =>
        {
            Schema(row, ["Name", "Cost"], []);
            return new LegacyResearchDefinition(GameContent.DisplayName(Required(row, "Name")), Int(row, "Cost", 1, 100000));
        }).ToArray();
        if (research.Length != 3 || research.Select(r => r.Name).Distinct(StringComparer.Ordinal).Count() != research.Length)
            throw Error(researchSection, "Exactly three distinct legacy research stages are required.");
        var section = One("Structures");
        Schema(section, [], ["Structure"]);
        var structures = new Dictionary<string, StructureDefinition>(StringComparer.Ordinal);
        var sources = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (var row in section.Elements())
        {
            Schema(row, ["Id", "Name", "Kind", "Era", "WorkCost", "Icon", "Description", "LegacyProject", "RequiredNode", "DefenseHealth"],
                ["Bonus", "Requires"]);
            string id = Required(row, "Id");
            var bonuses = row.Elements("Bonus").ToArray();
            if (bonuses.Length != 1) throw Error(row, "Each structure requires exactly one Bonus.");
            var bonus = bonuses[0];
            string[] fields = ["Gold", "Food", "Science", "Production", "Attack", "Healing",
                "FounderDiscount", "GuardDiscount", "RoadDiscount"];
            Schema(bonus, fields, []);
            foreach (string field in fields) _ = Int(bonus, field, 0, 10000);
            var effect = Bonus(bonus);
            string[] prerequisites = row.Elements("Requires").Select(requirement =>
            {
                Schema(requirement, ["Structure"], []);
                return Required(requirement, "Structure");
            }).ToArray();
            Project? legacy = row.Attribute("LegacyProject") is null ? null : XmlContent.Enum<Project>(row, "LegacyProject");
            var definition = new StructureDefinition(id, GameContent.DisplayName(Required(row, "Name")), XmlContent.Enum<StructureKind>(row, "Kind"),
                Int(row, "Era", 0, 8), Int(row, "WorkCost", 1, 100000), Required(row, "Icon"),
                Required(row, "Description"), effect, Array.AsReadOnly(prerequisites),
                row.Attribute("RequiredNode") is null ? "" : Required(row, "RequiredNode"), legacy,
                row.Attribute("DefenseHealth") is null ? 0 : Int(row, "DefenseHealth", 0, 10000));
            if (!structures.TryAdd(id, definition)) throw Error(row, $"Duplicate structure '{id}'.");
            sources.Add(id, row);
            if (prerequisites.Distinct(StringComparer.Ordinal).Count() != prerequisites.Length ||
                legacy is not null && (legacy is not (Project.Granary or Project.Market) ||
                    definition.Kind != StructureKind.Building || definition.Era != 0 ||
                    prerequisites.Length != 0 || definition.RequiredNode.Length != 0))
                throw Error(row, "Invalid prerequisites or legacy building mapping.");
        }
        if (structures.Count is < 2 or > 4096 ||
            structures.Values.Count(s => s.LegacyProject == Project.Granary) != 1 ||
            structures.Values.Count(s => s.LegacyProject == Project.Market) != 1)
            throw Error(section, "Exactly one Granary and Market mapping and at most 4096 structures are required.");
        var nodes = ProgressionCatalog.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        foreach (var structure in structures.Values)
        {
            foreach (string prerequisite in structure.RequiredStructures)
                if (!structures.TryGetValue(prerequisite, out var previous) || previous.Era > structure.Era)
                    throw Error(sources[structure.Id], $"Invalid structure prerequisite '{prerequisite}'.");
            if (structure.RequiredNode.Length > 0 && (!nodes.TryGetValue(structure.RequiredNode, out var node) ||
                node.Era > structure.Era || node.Tree is not (ProgressionTree.Technology or ProgressionTree.Civic)))
                throw Error(sources[structure.Id], $"Invalid research prerequisite '{structure.RequiredNode}'.");
        }
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        void Visit(string id)
        {
            if (visited.Contains(id)) return;
            if (!visiting.Add(id)) throw Error(sources[id], $"Cyclic structure prerequisite at '{id}'.");
            foreach (string previous in structures[id].RequiredStructures) Visit(previous);
            visiting.Remove(id);
            visited.Add(id);
        }
        foreach (string id in structures.Keys) Visit(id);
        return new(Array.AsReadOnly(structures.Values.ToArray()), new ReadOnlyDictionary<Project, int>(projects),
            Array.AsReadOnly(research));
    }

    private static void Schema(XElement element, string[] attributes, string[] children)
    {
        if (element.Attributes().Any(a => !attributes.Contains(a.Name.ToString(), StringComparer.Ordinal)) ||
            element.Elements().Any(e => !children.Contains(e.Name.ToString(), StringComparer.Ordinal)) ||
            element.Nodes().OfType<XText>().Any(t => !string.IsNullOrWhiteSpace(t.Value)))
            throw Error(element, $"Unexpected content in {element.Name}.");
    }
}
