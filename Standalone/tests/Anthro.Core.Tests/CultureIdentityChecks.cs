using Anthro.Core;
using System.Text.Json.Nodes;

internal static class CultureIdentityChecks
{
    public static void Run(Action<bool, string> check)
    {
        foreach (var era in CivilizationCatalog.Eras)
            foreach (var map in new[] { MapKind.Earthlike, MapKind.ColossalEarth, MapKind.FullScaleEarth })
            {
                var kit = era.Civilizations[era.Id * 7 % era.Civilizations.Count];
                var campaign = Campaign.Create(7241, map, 128, 128, era.Id, kit.Id, players: 2500);
                var again = Campaign.Create(7241, map, 128, 128, era.Id, kit.Id, players: 2500);
                var world = campaign.State;
                var allowed = era.Civilizations.ToDictionary(c => c.Id);
                check(world.Nations.All(n => n.HistoricalPeopleId == "" && allowed.ContainsKey(n.CivilizationId) &&
                        IsQualifiedName(n.Name, HistoricalGeography.PeopleName(allowed[n.CivilizationId].Name))) &&
                    world.Nations.Select(n => n.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 2500 &&
                    world.Nations.All(n => n.Name.Length <= 64) &&
                    world.Nations.Select(n => (n.Name, n.HomelandPlot))
                        .SequenceEqual(again.State.Nations.Select(n => (n.Name, n.HomelandPlot))),
                    $"{era.Name}/{map}: 2500 deterministic names identify only the actual current-era kit roster, never undated auxiliary peoples.");
                check(world.Nations.GroupBy(n => n.CivilizationId).All(g =>
                        g.OrderBy(n => n.Id).First().Name == HistoricalGeography.PeopleName(allowed[g.Key].Name)) &&
                    world.Nations.All(n => world.Units.Any(u =>
                        u.Owner == n.Id && u.Kind == UnitKind.Founder && u.Plot == n.HomelandPlot)) &&
                    RootDirectionsMatchLocations(world),
                    $"{era.Name}/{map}: primary kit names endure; directional branches follow the actual, persisted founding locations.");
                if (era.Id == 0 && map == MapKind.Earthlike) SuccessionNames(campaign, check);
            }

        LegacyNames(check);
    }

    private static void SuccessionNames(Campaign campaign, Action<bool, string> check)
    {
        var world = campaign.State;
        var priorKits = world.Nations.Select(n => n.CivilizationId).ToArray();
        var priorPlots = world.Nations.Select(n => n.HomelandPlot).ToArray();
        var founder = world.Units.Single(u => u.Owner == 0 && u.Kind == UnitKind.Founder);
        bool founded = campaign.Found(0, founder.Id).Success;
        string settlement = world.Settlements.Single().Name;
        world.Units.RemoveAll(u => u.Owner != 0);
        world.Year = CivilizationCatalog.Eras[0].EndYear - 1;
        world.Month = 12;
        TurnOrders.End(campaign);
        var successors = campaign.CivilizationSuccessors(0);
        bool adopted = successors.Count == 0 ? !world.AwaitingCivilization :
            campaign.ChooseCivilization(0, successors[0].Id).Success;
        check(founded && adopted && world.Nations.Select(n => n.HomelandPlot).SequenceEqual(priorPlots) &&
            world.Nations.All(n => n.HistoricalPeopleId == "" &&
                (n.CivilizationId == priorKits[n.Id] ? n.Traditions.Count == 0 :
                    n.Traditions.SequenceEqual(new[] { priorKits[n.Id] }) &&
                    CivilizationLineages.Successors(priorKits[n.Id]).Any(l => l.SuccessorId == n.CivilizationId)) &&
                (n.Id == 0 && n.Name == settlement || IsQualifiedName(n.Name, HistoricalGeography.PeopleName(CivilizationCatalog.Get(n.CivilizationId).Name)))) &&
            world.Nations.Select(n => n.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 2500 &&
            world.Settlements.Single().Name == settlement,
            "Recorded succession or retained cultures keep settlements, traditions and actual founding anchors.");

        string path = Path.GetFullPath("culture-succession-checks-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            SaveGame.Write(campaign, path);
            var loaded = SaveGame.Read(path);
            check(loaded.State.Nations.Select(n => (n.Name, n.HomelandPlot))
                    .SequenceEqual(world.Nations.Select(n => (n.Name, n.HomelandPlot))),
                "Qualified current-era identities and their founding anchors round-trip through the normal save validator.");
        }
        finally
        {
            foreach (string file in new[] { path, path + ".bak", path + ".tmp" })
                if (File.Exists(file)) File.Delete(file);
        }
    }

    private static bool IsQualifiedName(string name, string identity)
    {
        if (name == identity) return true;
        if (!name.EndsWith(" " + identity, StringComparison.Ordinal)) return false;
        string prefix = name[..^(identity.Length + 1)];
        return prefix.Split(' ').All(word => word is "Northern" or "Southern" or "Eastern" or "Western");
    }

    private static bool RootDirectionsMatchLocations(World world)
    {
        foreach (var group in world.Nations.GroupBy(n => n.CivilizationId))
        {
            string identity = HistoricalGeography.PeopleName(CivilizationCatalog.Get(group.Key).Name);
            var home = HistoricalGeography.ForCivilization(group.Key);
            double homeX = EarthProjection.Project(home.Longitude, home.Latitude).X;
            double X(Nation nation)
            {
                double x = (nation.HomelandPlot % world.Width + .5) / world.Width - homeX;
                return x - Math.Floor(x + .5);
            }
            int Y(Nation nation) => nation.HomelandPlot / world.Width;
            var west = group.Where(n => n.Name.EndsWith("Western " + identity, StringComparison.Ordinal)).ToArray();
            var east = group.Where(n => n.Name.EndsWith("Eastern " + identity, StringComparison.Ordinal)).ToArray();
            var north = group.Where(n => n.Name.EndsWith("Northern " + identity, StringComparison.Ordinal)).ToArray();
            var south = group.Where(n => n.Name.EndsWith("Southern " + identity, StringComparison.Ordinal)).ToArray();
            if (west.Length > 0 && east.Length > 0 && west.Max(X) > east.Min(X) ||
                north.Length > 0 && south.Length > 0 && north.Max(Y) > south.Min(Y))
                return false;
        }
        return true;
    }

    private static void LegacyNames(Action<bool, string> check)
    {
        string path = Path.GetFullPath("culture-identity-checks-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var xia = CivilizationCatalog.Eras[0].Civilizations.Single(c => c.Name == "Xia");
            var legacy = Campaign.Create(7241, MapKind.Earthlike, era: 0, civilizationId: xia.Id, players: 3);
            foreach (var world in legacy.History.Append(legacy.State))
            {
                world.Nations[0].HistoricalPeopleId = "people-tichitt";
                world.Nations[0].Name = "Tichitt tradition";
                world.Nations[1].HistoricalPeopleId = "people-yangshao";
                world.Nations[1].Name = "Yangshao culture";
            }
            SaveGame.Write(legacy, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            foreach (var state in json["History"]!.AsArray().Append(json["State"]))
                foreach (var nation in state!["Nations"]!.AsArray())
                    nation!.AsObject().Remove("HomelandPlot");
            File.WriteAllText(path, json.ToJsonString());

            var loaded = SaveGame.Read(path);
            check(loaded.History.Append(loaded.State).All(w =>
                    w.Nations[0].Name == "Tichitt" && w.Nations[0].HistoricalPeopleId == "people-tichitt" &&
                    w.Nations[1].Name == "Yangshao" && w.Nations[1].HistoricalPeopleId == "people-yangshao" &&
                    w.Nations.All(n => n.HomelandPlot == -1)) &&
                loaded.State.Nations.Select(n => n.CivilizationId)
                    .SequenceEqual(legacy.State.Nations.Select(n => n.CivilizationId)) &&
                !loaded.IsNewWorldCivilization(0) && !loaded.IsNewWorldCivilization(1),
                "Undated legacy Tichitt/Yangshao remain the same peoples and kits; source suffixes normalize in state and history without changing geographic scope.");
            SaveGame.Write(loaded, path);
            check(SaveGame.Read(path).State.Nations[1].Name == "Yangshao",
                "Normalized legacy auxiliary identities remain valid on a second save/load.");

            loaded.State.Nations[1].Name = "An unrelated people";
            bool rejected = false;
            try { SaveGame.Write(loaded, path); }
            catch (InvalidDataException) { rejected = true; }
            check(rejected, "Name normalization does not accept a mismatched legacy identity or silently replace unknown names.");
        }
        finally
        {
            foreach (string file in new[] { path, path + ".bak", path + ".tmp" })
                if (File.Exists(file)) File.Delete(file);
        }
    }
}
