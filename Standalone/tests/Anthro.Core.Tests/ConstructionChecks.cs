using Anthro.Core;
using System.Text.Json;
using System.Xml.Linq;

internal static class ConstructionChecks
{
    internal static void Run(Action<bool, string> check)
    {
        var campaign = Campaign.Create(7241);
        var city = campaign.State.Settlements.First(c => c.Owner == 0);
        string before = JsonSerializer.Serialize(campaign.State);
        check(!campaign.QueueStructure(0, city.Id, "commons-district").Success &&
            !campaign.QueueStructure(0, city.Id, "civic-quarter").Success &&
            JsonSerializer.Serialize(campaign.State) == before,
            "Unbuilt prerequisites block district and quarter orders without mutation.");
        campaign.State.Nations[0].Gold = 10000;
        foreach (string id in new[] { "granary", "market" })
        {
            check(campaign.QueueStructure(0, city.Id, id).Success && campaign.Purchase(0, city.Id).Success,
                $"XML-defined {id} commissions through the existing legacy building state.");
        }
        check(city.Granary && city.Market && city.Structures.Count == 0 &&
            campaign.ProjectCost(new Settlement { Owner = 0, Project = Project.Granary }) == .4m &&
            campaign.SettlementBonus(city) is { Food: 2, Gold: 3 },
            "Existing XML buildings preserve work costs and yield bonuses without double counting.");
        check(campaign.QueueStructure(0, city.Id, "commons-district").Success &&
            city.Project == Project.Structure && Campaign.ProjectName(city) == "Commons District" &&
            campaign.ProjectCost(city) == .96m,
            "A legal XML district uses actual scaled municipal production and its defined name.");
        int gold = campaign.State.Nations[0].Gold;
        check(campaign.Purchase(0, city.Id).Success &&
            campaign.State.Nations[0].Gold == gold - 4 &&
            city.Structures.SequenceEqual(["commons-district"]) && city.ProjectStructureId.Length == 0,
            "Commissioning a district spends the actual price, persists the structure and clears the order.");
        check(!campaign.QueueStructure(0, city.Id, "commons-district").Success,
            "A completed district cannot be queued twice.");
        check(campaign.QueueStructure(0, city.Id, "exchange-district").Success &&
            campaign.Purchase(0, city.Id).Success && campaign.QueueStructure(0, city.Id, "civic-quarter").Success &&
            campaign.Purchase(0, city.Id).Success &&
            campaign.SettlementBonus(city) is { Food: 4, Gold: 5, Science: 1, Production: 2 },
            "Both districts unlock a real quarter and all XML effects contribute once to the hold's economy.");
        var center = SubtileGeometry.PlotCenter(campaign.State, city.Plot);
        check(SubtileGeometry.TownscapeParts(campaign.State, center.XFeet, center.YFeet, 2000, 2000, 0)
            .Count(p => p.CityId == city.Id && p.Kind == "municipal") == 3,
            "Built XML municipal works have selectable townscape representations.");
        string directory = Path.Combine(Path.GetTempPath(), "anthro-construction-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string save = Path.Combine(directory, "campaign.json");
        string content = Path.Combine(directory, "Construction.xml");
        try
        {
            SaveGame.Write(campaign, save);
            var loaded = SaveGame.Read(save);
            check(loaded.State.Settlements.First(c => c.Id == city.Id).Structures.SequenceEqual(city.Structures),
                "Districts and quarters round-trip through validated saves.");
            var original = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Data", "Construction.xml"));
            XElement Structure(XDocument document, string id) => document.Root!.Element("Structures")!
                .Elements("Structure").Single(s => (string?)s.Attribute("Id") == id);
            var edited = new XDocument(original);
            Structure(edited, "granary").SetAttributeValue("WorkCost", 77);
            Structure(edited, "granary").Element("Bonus")!.SetAttributeValue("Food", 9);
            edited.Save(content);
            var imported = ConstructionCatalog.Load(directory).Structures.Single(s => s.Id == "granary");
            check(imported.WorkCost == 77 && imported.Bonus.Food == 9,
                "Edited XML, not hardcoded defaults, controls imported work costs and effects.");
            void Reject(Action<XDocument> mutate, string message)
            {
                var invalid = new XDocument(original);
                mutate(invalid);
                invalid.Save(content);
                try { ConstructionCatalog.Load(directory); check(false, message); }
                catch (InvalidDataException error) { check(error.Message.Contains("Construction.xml", StringComparison.Ordinal), message); }
            }
            Reject(d => Structure(d, "market").SetAttributeValue("Id", "granary"),
                "Duplicate XML structure IDs are rejected with file diagnostics.");
            Reject(d => Structure(d, "commons-district").Element("Requires")!.SetAttributeValue("Structure", "missing"),
                "Missing XML structure prerequisites are rejected.");
            Reject(d => Structure(d, "commons-district").Element("Requires")!.SetAttributeValue("Structure", "civic-quarter"),
                "Cyclic XML district/quarter prerequisites are rejected.");
            Reject(d => Structure(d, "commons-district").SetAttributeValue("Kind", "Quater"),
                "Unknown XML construction kinds are rejected.");
            Reject(d => Structure(d, "commons-district").SetAttributeValue("RequiredNode", "missing-tech"),
                "Missing XML research references are rejected.");
            Reject(d => Structure(d, "granary").SetAttributeValue("WorkCost", 0),
                "Invalid XML work costs are rejected.");
            Reject(d => Structure(d, "granary").SetAttributeValue("WorkCosts", 50),
                "Misspelled XML attributes fail rather than silently leaving defaults.");
            city.Structures.Add("missing-district");
            try { SaveGame.Write(campaign, save); check(false, "Unknown built structure IDs are rejected in saves."); }
            catch (InvalidDataException) { check(true, "Unknown built structure IDs are rejected in saves."); }
            city.Structures.Remove("missing-district");
        }
        finally
        {
            foreach (string path in new[] { save, save + ".bak", content })
                if (File.Exists(path)) File.Delete(path);
            Directory.Delete(directory);
        }
    }
}
