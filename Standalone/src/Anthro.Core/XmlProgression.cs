using System.Xml.Linq;
using static Anthro.Core.XmlContent;

namespace Anthro.Core;

public static partial class GameContent
{
    private static IReadOnlyList<ProgressionNode> ReadProgression(string? directory,
        IReadOnlyList<EraDefinition> eras, IReadOnlyList<UnitDefinition> units, IReadOnlyList<CivilizationLineage> lineages)
    {
        var root = Root("Progression.xml", "Progression", directory);
        Schema(root, "", "Node", "Civilizations", "TypedUnits");
        var result = new List<ProgressionNode>();
        var sources = new Dictionary<string, XElement>(StringComparer.Ordinal);
        var derivedEras = new HashSet<int>();
        bool typed = false;
        void Add(ProgressionNode node, XElement source)
        {
            if (!sources.TryAdd(node.Id, source)) throw Error(source, $"Duplicate progression ID '{node.Id}'.");
            result.Add(node);
        }
        foreach (var row in root.Elements())
        {
            if (row.Name == "Civilizations")
            {
                Schema(row, "Era");
                int era = Int(row, "Era", 0, eras.Count - 1);
                if (!derivedEras.Add(era)) throw Error(row, $"Duplicate civilization derivation for era {era}.");
                foreach (var civ in eras[era].Civilizations)
                {
                    var previous = Array.AsReadOnly(lineages.Where(l => l.SuccessorId == civ.Id)
                        .Select(l => "civ:" + l.PredecessorId).ToArray());
                    Add(new("civ:" + civ.Id, civ.Name, ProgressionTree.Civilization, era, previous,
                        "Recorded cultural/political branches determine the successors available in each era. " +
                        civ.AbilityName, 0, civ.Ability) { PrerequisiteGroups = Array.Empty<IReadOnlyList<string>>() }, row);
                }
            }
            else if (row.Name == "TypedUnits")
            {
                Schema(row, "");
                if (typed) throw Error(row, "Duplicate typed-unit derivation.");
                typed = true;
                foreach (var type in units)
                {
                    var previous = units.Where(p => p.Cohort == type.Cohort && p.Era == type.Era - 1)
                        .Select(p => ProgressionCatalog.UnitTypePrefix + p.Id).ToArray();
                    var groups = new List<IReadOnlyList<string>> { Array.AsReadOnly(new[] { type.RequiredTechnology }) };
                    if (previous.Length > 0) groups.Add(Array.AsReadOnly(previous));
                    Add(new(ProgressionCatalog.UnitTypePrefix + type.Id, type.Name, ProgressionTree.Unit, type.Era,
                        Array.AsReadOnly(groups.SelectMany(g => g).ToArray()),
                        $"{type.Domain} {type.Role}: {type.Attack} attack, {type.Defense} defense, " +
                        $"{type.Movement} movement, {type.Range} range. Recruitment uses scaled campaign work costs; " +
                        "availability follows the roster's technology and homeland rules, not a separate research purchase.",
                        type.WorkCost, new(Attack: type.Attack))
                    {
                        Scope = type.Region switch
                        {
                            UnitRegion.Global => ProgressionScope.Global,
                            UnitRegion.OldWorld => ProgressionScope.OldWorld,
                            _ => ProgressionScope.NewWorld
                        },
                        PrerequisiteGroups = groups.AsReadOnly()
                    }, row);
                }
            }
            else
            {
                Schema(row, "Id Name Tree Era Description Cost Scope", "Prerequisites", "Groups", "Bonus");
                string id = Required(row, "Id");
                var tree = Enum<ProgressionTree>(row, "Tree");
                if (tree == ProgressionTree.Civilization || id.StartsWith("civ:", StringComparison.Ordinal) ||
                    id.StartsWith(ProgressionCatalog.UnitTypePrefix, StringComparison.Ordinal))
                    throw Error(row, "Civilization and typed-unit nodes must be derived from their source catalogs.");
                var prerequisites = ReadRefs(Child(row, "Prerequisites"));
                var groupSection = Child(row, "Groups");
                Schema(groupSection, "", "Group");
                var groups = groupSection.Elements().Select(group =>
                {
                    var refs = ReadRefs(group);
                    if (refs.Count == 0) throw Error(group, "Prerequisite groups cannot be empty.");
                    return refs;
                }).ToArray();
                if (!prerequisites.SequenceEqual(groups.SelectMany(g => g), StringComparer.Ordinal))
                    throw Error(row, "Prerequisites must equal the ordered flattened Groups references.");
                Add(new(id, DisplayName(Required(row, "Name")), tree, Int(row, "Era", 0, eras.Count - 1),
                    prerequisites, Required(row, "Description"), Int(row, "Cost", tree == ProgressionTree.Government ? 0 : 1),
                    ReadBonus(Child(row, "Bonus")))
                {
                    Scope = Enum<ProgressionScope>(row, "Scope"), PrerequisiteGroups = Array.AsReadOnly(groups)
                }, row);
            }
        }
        if (derivedEras.Count != eras.Count || !typed)
            throw Error(root, "Every era's civilization derivation and one TypedUnits derivation are required.");
        var nodes = result.ToDictionary(n => n.Id, StringComparer.Ordinal);
        foreach (var node in result)
            foreach (string reference in node.Prerequisites)
                if (!nodes.ContainsKey(reference)) throw Error(sources[node.Id], $"Unknown progression reference '{reference}' in '{node.Id}'.");
        foreach (var unit in units)
            if (!nodes.TryGetValue(unit.RequiredTechnology, out var technology) || technology.Tree != ProgressionTree.Technology)
                throw Error(sources[ProgressionCatalog.UnitTypePrefix + unit.Id],
                    $"Unit '{unit.Id}' requires unknown/non-technology '{unit.RequiredTechnology}'.");
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        void Visit(string id)
        {
            if (visited.Contains(id)) return;
            if (!visiting.Add(id)) throw Error(sources[id], $"Progression prerequisite cycle at '{id}'.");
            foreach (string dependency in nodes[id].Prerequisites) Visit(dependency);
            visiting.Remove(id); visited.Add(id);
        }
        foreach (var node in result) Visit(node.Id);
        return result.AsReadOnly();
    }

    private static IReadOnlyList<string> ReadRefs(XElement section)
    {
        Schema(section, "", "Ref");
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in section.Elements())
        {
            Schema(row, "Id");
            string id = Required(row, "Id");
            if (!seen.Add(id)) throw Error(row, $"Duplicate prerequisite reference '{id}'.");
            result.Add(id);
        }
        return result.AsReadOnly();
    }
}
