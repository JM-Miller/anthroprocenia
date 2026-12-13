using Anthro.Core;
using System.Xml.Linq;
using System.Text.Json;
using System.Security.Cryptography;

string directory = Path.GetFullPath(@"Standalone\src\Anthro.Core\Data");
Directory.CreateDirectory(directory);
XElement Record(string name, object value, params string[] exclude) =>
    new(name, value.GetType().GetProperties().Where(p => !exclude.Contains(p.Name))
        .Select(p => new XAttribute(p.Name, p.GetValue(value)!)));
void Save(string name, XElement root) => new XDocument(root).Save(Path.Combine(directory, name + ".xml"));
XElement Bonus(string name, KitBonus b) => Record(name, b);
Save("Units", new("Units", UnitRoster.Types.Select(u => Record("Unit", u, "CanFight", "IsMounted", "IsShipment", "LegacyKind"))));
Save("Civilizations", new("Civilizations", CivilizationCatalog.Eras.Select(e =>
    new XElement("Era", new XAttribute("Id",e.Id), new XAttribute("Name",e.Name),
        new XAttribute("StartYear",e.StartYear), new XAttribute("EndYear",e.EndYear),
        e.Civilizations.Select(c => new XElement("Civilization",
            Record("x",c,"Ability","Unit","Building","Tradition").Attributes(),
            Bonus("Ability",c.Ability), Bonus("Unit",c.Unit), Bonus("Building",c.Building), Bonus("Tradition",c.Tradition)))))));
Save("Lineages",new("Lineages",CivilizationLineages.Links.Select(l=>Record("Link",l))));
Save("SettlementNames",new("SettlementNames",CivilizationCatalog.Eras.SelectMany(e=>e.Civilizations)
    .Select(c=>new XElement("List",new XAttribute("CivilizationId",c.Id),
        SettlementNames.ForCivilization(c.Id).Select(n=>new XElement("Name",n))))));
Save("Geography",new("Geography",
    new XElement("Homelands",HistoricalGeography.Civilizations.Values.Select(h=>Record("Homeland",h))),
    new XElement("Peoples",HistoricalGeography.RelatedPeoples.Select(p=>new XElement("People",
        Record("x",p,"Settlements","DisplayName").Attributes(),p.Settlements.Select(s=>new XElement("Name",s)))))));
var progression = new XElement("Progression");
bool civs = false, typed = false;
foreach (var n in ProgressionCatalog.Nodes)
{
    if (n.Tree == ProgressionTree.Civilization)
    {
        if (!civs) progression.Add(new XElement("Civilizations",new XAttribute("Era",n.Era)));
        civs=true;
        continue;
    }
    civs=false;
    if (n.Id.StartsWith(ProgressionCatalog.UnitTypePrefix))
    {
        if (!typed) progression.Add(new XElement("TypedUnits"));
        typed=true;
        continue;
    }
    progression.Add(new XElement("Node",Record("x",n,"Prerequisites","PrerequisiteGroups","Bonus").Attributes(),
        new XElement("Prerequisites",n.Prerequisites.Select(p=>new XElement("Ref",new XAttribute("Id",p)))),
        new XElement("Groups",n.PrerequisiteGroups.Select(g=>new XElement("Group",g.Select(p=>new XElement("Ref",new XAttribute("Id",p)))))),
        Bonus("Bonus",n.Bonus)));
}
Save("Progression",progression);
foreach(var name in new[]{"ColossalEarth","FullScaleEarth"})
{
    string[] lines=File.ReadAllLines(Path.Combine(@"Standalone\src\Anthro.Core",name+".map"));
    var dimensions=lines[0].Split(' ');
    Save(name,new("Map",new XAttribute("Width",dimensions[0]),new XAttribute("Height",dimensions[1]),
        new XAttribute("Symbols","~.gfhpdtsmjw"),lines.Skip(1).Select(r=>new XElement("Row",r))));
}
void Hash(string label,object value)=>Console.WriteLine(label+" "+Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value))));
Hash("Units",UnitRoster.Types);
Hash("Civilizations",CivilizationCatalog.Eras);
Hash("Lineages",CivilizationLineages.Links);
Hash("SettlementNames",CivilizationCatalog.Eras.SelectMany(e=>e.Civilizations).ToDictionary(c=>c.Id,c=>SettlementNames.ForCivilization(c.Id)));
Hash("Geography",HistoricalGeography.Civilizations);
Hash("Peoples",HistoricalGeography.RelatedPeoples);
Hash("Progression",ProgressionCatalog.Nodes);
