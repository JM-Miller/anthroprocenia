using Anthro.Core;
using System.Reflection;
using System.Text.Json;

public static class AdditionalProgressionChecks
{
    public static void Run(Action<bool, string> check)
    {
        CivilizationDefinition Kit(string name, int? era = null) => CivilizationCatalog.Eras
            .SelectMany(e => e.Civilizations).Single(c => c.Name == name && (era is null || c.EraId == era));
        Campaign Create(string name = "Sumerians", int era = 0) => Campaign.Create(7241,
            MapKind.Training, era: era, civilizationId: Kit(name, era).Id, players: 3);
        void Invoke(Campaign campaign, string method, int actor = 0) =>
            typeof(Campaign).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(campaign, new object[] { actor });
        bool Throws<T>(Action action) where T : Exception
        {
            try { action(); return false; }
            catch (T) { return true; }
        }
        string Snapshot(Campaign campaign) => JsonSerializer.Serialize(campaign.State);
        var oldWorld = Create();
        var newWorld = Create("Caralans");
        string[] names =
        [
            "Well Water;Irrigation;Architectural Ventilation;Cement Pipe Sewers;Watermills;Grindstones;Gears and Cogs;Machine Looms;Pasteurization;Ammonia Production",
            "Postholes and Wood Frames;Scaffolds;Defensive Architecture;Streetlights and Heating;Glass Blowing;Plasters and Mortars;Material Glues;Steam Power;Electricity;Radioactivity",
            "Hearths and Kilns;Charcoal Furnaces|Natural Glues;Bellows;Mixed Steel;Iron Molds|Glass Carving;Powered Bloomery;Blister Steel;Blast Furnaces;Coke Steel;Ethanol Enrichment",
            "Crop Cycling;Calendar;Apprenticeship;Construction Planning;Vaulted Ceilings;Metal Banding;Pearl Ash;Coal Engines;Screw Propellers;Air Fluidity",
            "Leather Tanning;Linens;Hide-Belt Pulleys;Corrugated Armor;Latches and Yokes;Stirrups and Couches;Black Powder;Smoothbore Weapons;Dynamite;Rocketry",
            "Rope Making;Spoked Wheels|Sled Tracks;Wood Jointing;Wood Treatments;Siege Defenses;Lapstrake Planking;Breech-loading;Full-Rigging;Railroad Locomotives;Interterritorial Highways",
            "Organized Burial;Codification;Acoustics;Philosophical Schools;Guilds and Societies;Assessment Examinations;Theological Institutions;Research Grants;Academic Committees;Scientific Peer Review",
            "Shepherding;Domestication;Saddles;Art and Literature;Dyes and Bleaches;Instructional Manuals;Inductive Experimentation;Taxonomic Classification;Postal Systems;Assembly Line Production",
            "Pathmarking;Travel Itineraries;Courier Networks;Coordinated Movements;Cartography;Sextants and Astrolabes|Tomes and Tablets;Compass;Portable Chronographs;Telegraph Machines;Radio Broadcasting",
            "Contractual Obligations;Mathematical Zero;Currency;Standards of Measurement;Ownership Associations;Power Projection;Private Banking;Wealth Insurance;Strategic Military-Economic Projection;Fiat Currencies",
            "Storehouses;Pickling and Alcohol;Feasts and Celebrations;Games and Festivals;Military Training;War Summons;Moveable Typeface;Locking and Latching Mechanisms;Steered and Powered Flight;Commercial Flight"
        ];
        var expanded = ProgressionCatalog.Nodes.Where(n => n.Id.StartsWith("art-", StringComparison.Ordinal)).ToArray();
        check(expanded.Length == 114 && expanded.Select(n => n.Id).Distinct().Count() == 114,
            "All 114 expanded arts have unique persistent identities.");
        int visited = 0;
        foreach (var campaign in new[] { oldWorld, newWorld })
        {
            var nation = campaign.State.Nations[0];
            for (int row = 0; row < names.Length; row++)
            {
                string[] steps = names[row].Split(';');
                for (int step = 0; step < steps.Length; step++)
                {
                    string[] variants = steps[step].Split('|');
                    string id = $"art-{row}-{step}" +
                        (variants.Length > 1 && campaign.IsNewWorldCivilization(0) ? "-nw" : "");
                    var node = ProgressionCatalog.Get(id);
                    nation.Unlocks = [Campaign.ProgressionMarker];
                    campaign.State.Era = Math.Min(step, 8);
                    bool locked = step == 0 || !campaign.ProgressionAvailable(0, id);
                    string? prior = null;
                    if (step > 0)
                    {
                        string[] priorNames = steps[step - 1].Split('|');
                        prior = $"art-{row}-{step - 1}" +
                            (priorNames.Length > 1 && campaign.IsNewWorldCivilization(0) ? "-nw" : "");
                        nation.Unlocks.Add(prior);
                    }
                    bool available = campaign.ProgressionAvailable(0, id);
                    campaign.State.Era = Math.Min(step, 8) - 1;
                    bool eraLocked = !campaign.ProgressionAvailable(0, id);
                    campaign.State.Era = Math.Min(step, 8);
                    bool correctName = node.Name == variants[campaign.IsNewWorldCivilization(0) && variants.Length > 1 ? 1 : 0];
                    bool replacement = variants.Length == 1 || !campaign.ProgressionInScope(0,
                        $"art-{row}-{step}" + (campaign.IsNewWorldCivilization(0) ? "" : "-nw"));
                    check(locked && available && eraLocked && correctName && replacement && node.Cost > 0,
                        $"{id}: polished label, chain/era gating and regional replacement work together.");
                    if (campaign == oldWorld || variants.Length > 1) visited++;
                }
            }
        }
        check(visited == 114, "Both regional chains collectively exercise every expanded node.");

        var cross = Create();
        cross.State.Era = 4;
        var scholar = cross.State.Nations[0];
        scholar.Unlocks.Add("art-7-2");
        scholar.TechResearch = "";
        scholar.Science = 100;
        scholar.Culture = 100;
        string before = Snapshot(cross);
        check(!cross.SelectResearch(0, "art-7-4").Success && Snapshot(cross) == before,
            "A technology cannot bypass its cross-tree civic prerequisite; rejection is atomic.");
        check(cross.SelectResearch(0, "art-7-3").Success, "Art and Literature uses civic research.");
        int science = scholar.Science, culture = scholar.Culture;
        Invoke(cross, "ResolveProgression");
        check(scholar.Science == science && scholar.Culture == culture + 3 - ProgressionCatalog.Get("art-7-3").Cost &&
            cross.ProgressionCompleted(0, "art-7-3") && cross.ProgressionAvailable(0, "art-7-4"),
            "Culture completes the cross-tree prerequisite without spending knowledge.");
        var beforePolicy = cross.NationalBonus(0);
        scholar.Unlocks.AddRange(["civic-0-1", "government-0-0"]);
        check(cross.ReformGovernment(0, "government-0-0", ["art-7-3"]).Success &&
            cross.NationalBonus(0).Gold == beforePolicy.Gold + 1,
            "A new civic has no passive yield; enacting it supplies its real policy bonus.");
        check(cross.SelectResearch(0, "art-7-4").Success, "Civic completion opens the following technology.");
        Invoke(cross, "ResolveProgression");
        check(cross.ProgressionCompleted(0, "art-7-4") && !cross.ProgressionCompleted(0, "art-7-5"),
            "Banked funds complete only the selected step, not an entire chain.");

        foreach (string preceding in new[] { "art-2-1", "art-2-1-nw" })
        {
            var either = Create();
            either.State.Era = 2;
            either.State.Nations[0].Unlocks.Add(preceding);
            check(either.ProgressionAvailable(0, "art-2-2") &&
                either.ProgressionPrerequisiteGroups(0, "art-2-2") is { Count: 1 } groups &&
                groups[0].Count == 2, $"Either regional predecessor alone opens Bellows ({preceding}).");
        }
        var fork = Create();
        fork.State.Nations[0].Unlocks.Add("tech-0-1");
        check(!fork.ProgressionAvailable(0, "tech-0-3"), "Existing four-node confluence still requires BOTH forks.");
        fork.State.Nations[0].Unlocks.Add("tech-0-2");
        check(fork.ProgressionAvailable(0, "tech-0-3"), "Existing confluence opens only after both forks.");
        var finalEra = Create("Chinese", 8);
        check(Enumerable.Range(0, 11).All(row => !finalEra.ProgressionCompleted(0, $"art-{row}-8") &&
            !finalEra.ProgressionCompleted(0, $"art-{row}-9") &&
            !finalEra.ProgressionAvailable(0, $"art-{row}-9") &&
            ProgressionCatalog.Get($"art-{row}-9").Cost > ProgressionCatalog.Get($"art-{row}-8").Cost),
            "Era-eight bootstrap does not grant either final-era step; tenth steps cost more.");
        Campaign.ValidateSavedProgression(finalEra.State);
        check(true, "Later-era bootstrap, governments, equipment and AI orders validate with the expanded catalog.");
        finalEra.State.Nations[0].Science = 1000;
        check(finalEra.SelectResearch(0, "art-0-8").Success, "Final-era ninth step remains a paid research choice.");
        Invoke(finalEra, "ResolveProgression");
        string savePath = Path.GetFullPath($".additional-progression-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Write(finalEra, savePath);
            var loaded = SaveGame.Read(savePath);
            check(loaded.ProgressionCompleted(0, "art-0-8") &&
                loaded.ProgressionAvailable(0, "art-0-9") &&
                loaded.NationalBonus(0) == finalEra.NationalBonus(0),
                "Actual save round-trip preserves new unlocks, OR-compatible inherited arts and gameplay bonuses.");
        }
        finally
        {
            if (File.Exists(savePath)) File.Delete(savePath);
            if (File.Exists(savePath + ".bak")) File.Delete(savePath + ".bak");
        }

        var economy = Create();
        var founder = economy.State.Units.Single(u => u.Owner == 0 && u.Kind == UnitKind.Founder);
        check(economy.Found(0, founder.Id).Success, "Expanded-art economy fixture has a real settlement.");
        var baseline = new CampaignProxy(economy);
        economy.State.Nations[0].TechResearch = "";
        economy.State.Nations[0].CivicResearch = "";
        economy.State.Nations[0].Science = ProgressionCatalog.Get("art-0-0").Cost;
        check(economy.SelectResearch(0, "art-0-0").Success, "Well Water is researched through the paid technology track.");
        Invoke(economy, "ResolveProgression");
        int nationalFood = economy.NationalBonus(0).Food;
        Invoke(economy, "Economy");
        int foodWith = economy.State.Settlements.Single(c => c.Owner == 0).Food;
        baseline.Restore(economy);
        economy.State.Nations[0].TechResearch = "";
        economy.State.Nations[0].CivicResearch = "";
        Invoke(economy, "Economy");
        check(nationalFood == economy.NationalBonus(0).Food + 1 &&
            foodWith == economy.State.Settlements.Single(c => c.Owner == 0).Food + 1,
            "Completing Well Water increases NationalBonus and actual settlement food, not just its card.");

        var regional = Create();
        string nw = "art-2-1-nw";
        regional.State.Nations[0].HistoricalPeopleId = HistoricalGeography.RelatedPeoples.First(p => p.Region == "andes").Id;
        check(regional.ProgressionInScope(0, nw) && regional.IsNewWorldCivilization(0),
            "A related American people overrides its Old World kit's regional scope.");
        regional.State.Nations[0].CivilizationId = Kit("Caralans").Id;
        regional.State.Nations[0].HistoricalPeopleId = HistoricalGeography.RelatedPeoples.First(p => p.Region == "east-asia").Id;
        check(!regional.ProgressionInScope(0, nw), "Related East Asian people do not inherit an American kit's NW scope.");
        regional.State.Nations[0].HistoricalPeopleId = HistoricalGeography.RelatedPeoples.First(p => p.Region == "oceania").Id;
        check(!regional.IsNewWorldCivilization(0), "Oceania is not New World.");
        regional.State.Nations[0].HistoricalPeopleId = "people-missing";
        check(Throws<ArgumentException>(() => regional.ProgressionInScope(0, nw)) &&
            Throws<ArgumentException>(() => regional.ProgressionInScope(0, "unknown-art")) &&
            Throws<ArgumentOutOfRangeException>(() => regional.IsNewWorldCivilization(-1)),
            "Unknown geographic identities, nodes and invalid actors are explicit errors.");

        var retained = Create("Caralans");
        retained.State.Nations[0].Unlocks.Add("art-2-0");
        retained.State.Nations[0].Science = 100;
        retained.State.Era = 1;
        check(retained.SelectResearch(0, nw).Success, "American people can select the regional replacement.");
        Invoke(retained, "ResolveProgression");
        retained.State.AwaitingCivilization = true;
        check(!retained.ChooseCivilization(0, Kit("Shang").Id).Success &&
            retained.ProgressionCompleted(0, nw) && retained.ProgressionInScope(0, nw) &&
            retained.ProgressionAvailable(0, "art-2-2") == false,
            "Unrelated succession is rejected without losing acquired regional arts or bypassing the following era gate.");
        retained.State.Nations[0].HistoricalPeopleId = HistoricalGeography.RelatedPeoples.First(p => p.Region == "east-asia").Id;
        retained.State.Era = 2;
        retained.State.Nations[0].TechResearch = "art-2-2";
        retained.State.Nations[0].CivicResearch = "";
        Campaign.ValidateSavedProgression(retained.State);
        check(true, "Save validation accepts retained out-of-scope unlocks and OR prerequisites after succession.");
        retained.State.Nations[0].Unlocks.Remove(nw);
        check(Throws<InvalidDataException>(() => Campaign.ValidateSavedProgression(retained.State)),
            "Save validation rejects research missing BOTH regional alternatives.");
        retained.State.Nations[0].TechResearch = nw;
        check(Throws<InvalidDataException>(() => Campaign.ValidateSavedProgression(retained.State)),
            "Save validation rejects newly researching an out-of-scope regional art.");
        var migrating = Create("Caralans");
        migrating.State.Era = 1;
        migrating.State.Nations[0].Unlocks.Add("art-2-0");
        migrating.State.Nations[0].Science = 7;
        migrating.SelectResearch(0, nw);
        migrating.State.AwaitingCivilization = true;
        check(!migrating.ChooseCivilization(0, Kit("Shang").Id).Success &&
            migrating.State.Nations[0].TechResearch == nw && migrating.State.Nations[0].Science == 7,
            "Rejected unrelated succession preserves regional research and its common bank.");
        Campaign.ValidateSavedProgression(migrating.State);

        var planner = Create("Caralans");
        planner.State.Era = 8;
        var ai = planner.State.Nations[1];
        // Saturate the original research tracks so planning must choose expanded arts.
        ai.Unlocks.AddRange(ProgressionCatalog.Nodes.Where(n => n.Id.StartsWith("tech-", StringComparison.Ordinal) ||
            n.Id.StartsWith("civic-", StringComparison.Ordinal)).Select(n => n.Id).Where(id => !ai.Unlocks.Contains(id)));
        ai.TechResearch = ai.CivicResearch = "";
        Invoke(planner, "PlanProgression", 1);
        check(ai.TechResearch.StartsWith("art-", StringComparison.Ordinal) &&
            ai.CivicResearch.StartsWith("art-", StringComparison.Ordinal) &&
            planner.ProgressionAvailable(1, ai.TechResearch) && planner.ProgressionAvailable(1, ai.CivicResearch),
            "AI selects legal expanded technology and civic projects rather than stopping at the original catalog.");
        Campaign.ValidateSavedProgression(planner.State);

        bool Link(string from, string to, CivilizationLinkKind? kind = null) => CivilizationLineages.Links.Any(l =>
            CivilizationCatalog.Get(l.PredecessorId).Name == from && CivilizationCatalog.Get(l.SuccessorId).Name == to &&
            (kind is null || l.Kind == kind));
        check(Link("Xia", "Shang", CivilizationLinkKind.RegionalOrInfluence) &&
            Link("Shang", "Zhou") && Link("Zhou", "Han") && Link("Han", "Tang") &&
            Link("Tang", "Ming") && Link("Ming", "Qin", CivilizationLinkKind.RegionalOrInfluence) &&
            CivilizationLineages.Predecessors(Kit("Qin").Id).Any(l => l.Note.Contains("Qing", StringComparison.Ordinal)),
            "Chinese historical links include explicit uncertainty and the requested Qin/Qing name caveat.");
        check(Link("Jomon", "Yayoi") && Link("Yayoi", "Kofun") && Link("Kofun", "Kamakura") &&
            Link("Kamakura", "Yedo") && Link("Yedo", "Meiji") && Link("Meiji", "Japanese"),
            "Japanese cultural succession includes the non-adjacent Kamakura-to-Yedo link.");
        check(Link("Romans", "Byzantines") && Link("Romans", "Papacy") &&
            Link("Germanic", "Suebi") && Link("Suebi", "Saxons") && Link("Suebi", "Franks") &&
            Link("Saxons", "Holy Romans") && Link("Franks", "Holy Romans") &&
            Link("Holy Romans", "Brandenburg-Prussians") && Link("Brandenburg-Prussians", "Prussians") &&
            Link("Prussians", "Germans"), "Roman branching and qualified German cultural/polity links are explicit.");
        check(Link("Colonial Americans", "American Unionists") && Link("Colonial Americans", "American Southerners") &&
            CivilizationLineages.Predecessors(Kit("United States").Id).Count >= 4 &&
            Link("Caralans", "Moche", CivilizationLinkKind.RegionalOrInfluence),
            "American lineages expose multiple influences and distinguish uncertain Andean connections.");
        check(CivilizationLineages.Links.All(l =>
            CivilizationCatalog.Get(l.PredecessorId).EraId < CivilizationCatalog.Get(l.SuccessorId).EraId) &&
            CivilizationLineages.Links.Select(l => (l.PredecessorId, l.SuccessorId)).Distinct().Count() == CivilizationLineages.Links.Count,
            "Every curated endpoint exists, links point strictly forward (therefore no cycles), and edges are unique.");
        check(CivilizationLineages.Predecessors(Kit("Khmer").Id).Count == 0 &&
            Throws<ArgumentException>(() => CivilizationLineages.Predecessors("missing-kit")),
            "Unsupported roots have no arbitrary index/geographic fallback; unknown kits are rejected.");
        var lineage = Create();
        string united = "civ:" + Kit("United States").Id;
        check(lineage.ProgressionPrerequisites(0, united).Count >= 4 &&
            lineage.ProgressionPrerequisiteGroups(0, united).Count == 0,
            "Client can render all historical predecessors without turning informational links into research requirements.");
        lineage.State.Era = 8;
        lineage.State.AwaitingCivilization = true;
        string unrelatedBefore = Snapshot(lineage);
        check(!lineage.ProgressionAvailable(0, united) && !lineage.ChooseCivilization(0, Kit("United States").Id).Success &&
            Snapshot(lineage) == unrelatedBefore,
            "An unrelated playable people cannot bypass recorded succession branches.");

        var typedNodes = ProgressionCatalog.Nodes.Where(n => n.Id.StartsWith(ProgressionCatalog.UnitTypePrefix,
            StringComparison.Ordinal)).ToArray();
        check(typedNodes.Length == UnitRoster.Types.Count &&
            ProgressionCatalog.Nodes.Count(n => n.Tree == ProgressionTree.Unit &&
                !n.Id.StartsWith(ProgressionCatalog.UnitTypePrefix, StringComparison.Ordinal)) == 18,
            "The Unit tree includes every typed roster entry while preserving all eighteen legacy equipment nodes.");
        var typedOld = Create("Chinese", 8);
        var typedNew = Create("Peruvians", 8);
        foreach (var campaign in new[] { typedOld, typedNew })
        {
            var nation = campaign.State.Nations[0];
            nation.Unlocks.Add("tech-8-0");
            foreach (var type in UnitRoster.Types)
            {
                string id = ProgressionCatalog.UnitTypePrefix + type.Id;
                var node = ProgressionCatalog.Get(id);
                var prior = UnitRoster.Types.Where(p => p.Cohort == type.Cohort && p.Era == type.Era - 1).ToArray();
                var groups = campaign.ProgressionPrerequisiteGroups(0, id);
                bool correctGroups = groups.Count == (type.Era == 0 ? 1 : 2) &&
                    groups[0].SequenceEqual(new[] { type.RequiredTechnology }) &&
                    (type.Era == 0 || groups[1].ToHashSet().SetEquals(prior.Select(p => ProgressionCatalog.UnitTypePrefix + p.Id)));
                bool region = type.Region == UnitRegion.Global ||
                    (type.Region == UnitRegion.NewWorld) == campaign.IsNewWorldCivilization(0);
                check(correctGroups && node.Name == type.Name && node.Era == type.Era &&
                    node.Cost == type.WorkCost && campaign.ProgressionInScope(0, id) == region &&
                    campaign.ProgressionCompleted(0, id) == region &&
                    (!region || groups.All(g => g.Any(p => campaign.ProgressionCompleted(0, p)))),
                    $"{id}: roster details, research lock, regional scope and prior-cohort OR branches agree.");
                nation.Unlocks.Remove(type.RequiredTechnology);
                check(!campaign.ProgressionCompleted(0, id),
                    $"{id}: removing the roster's actual technology also locks its virtual tree unlock.");
                nation.Unlocks.Add(type.RequiredTechnology);
            }
        }
        var branching = UnitRoster.Types.First(t => t.Cohort == 3 && t.Era == 3);
        var previousChoices = typedOld.ProgressionPrerequisiteGroups(0, ProgressionCatalog.UnitTypePrefix + branching.Id)[1];
        check(previousChoices.Count >= 3 && previousChoices.Count(id => typedOld.ProgressionCompleted(0, id)) == 2 &&
            typedOld.ProgressionCompleted(0, ProgressionCatalog.UnitTypePrefix + branching.Id),
            "Mounted unit branching accepts either old-world predecessor without also requiring the NW replacement.");
        check(economy.QueueUnit(0, economy.State.Settlements.Single(c => c.Owner == 0).Id,
                ProgressionCatalog.UnitTypePrefix + "roster-0-0-0").Success &&
            economy.State.Settlements.Single(c => c.Owner == 0) is
                { Project: Project.UnitType, ProjectUnitTypeId: "roster-0-0-0", ProjectEquipmentId: "" },
            "A typed tree selection queues the actual typed unit, never a Guard wearing a decorative typed name.");
        check(economy.QueueUnit(0, economy.State.Settlements.Single(c => c.Owner == 0).Id, "").Success &&
            economy.State.Settlements.Single(c => c.Owner == 0).ProjectUnitTypeId == "",
            "Switching from typed tree recruitment to a legacy Guard clears the typed queue.");
        check(typedOld.AvailableRecruitment(0).All(n => !n.Id.StartsWith(ProgressionCatalog.UnitTypePrefix,
            StringComparison.Ordinal)) && typedOld.State.Nations[0].Unlocks.All(id =>
                !id.StartsWith(ProgressionCatalog.UnitTypePrefix, StringComparison.Ordinal)),
            "Typed availability is derived, not persisted as fictitious equipment or mixed into legacy equipment menus.");
        typedOld.State.Nations[0].Unlocks.Add(ProgressionCatalog.UnitTypePrefix + UnitRoster.Types[0].Id);
        check(Throws<InvalidDataException>(() => Campaign.ValidateSavedProgression(typedOld.State)),
            "Save validation rejects fictitious persisted typed-availability unlocks.");
    }

    private sealed class CampaignProxy
    {
        private readonly World state;
        public CampaignProxy(Campaign campaign) => state = SaveGame.Clone(campaign.State);
        public void Restore(Campaign campaign) => typeof(Campaign)
            .GetProperty(nameof(Campaign.State))!.SetValue(campaign, state);
    }
}
