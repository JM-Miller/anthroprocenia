using Anthro.Core;
using System.Text.Json;

internal static class ActiveCivilizationChecks
{
    internal static void Run(Action<bool, string> require)
    {
        var campaign = Campaign.Create(7241);
        var oldCity = campaign.State.Settlements.Single(c => c.Owner == 0);
        var newCity = campaign.State.Settlements.Single(c => c.Owner == 1);
        var oldUnit = campaign.State.Units.First(u => u.Owner == 0);
        var newUnit = campaign.State.Units.First(u => u.Owner == 1);
        oldCity.Project = Project.None;
        campaign.State.Nations[0].Gold = 731;
        campaign.State.Nations[1].Gold = 419;
        string before = JsonSerializer.Serialize(campaign.State);
        require(!campaign.SwitchActiveCivilization(0).Success &&
            !campaign.SwitchActiveCivilization(-1).Success &&
            !campaign.SwitchActiveCivilization(2).Success &&
            JsonSerializer.Serialize(campaign.State) == before,
            "Invalid switches are rejected without mutating the campaign.");
        var units = campaign.State.Units.Select(u => (u.Id, u.Owner, u.Plot, u.Health, u.Moves, u.CivilizationId)).ToArray();
        var cities = campaign.State.Settlements.Select(c => (c.Id, c.Owner, c.Plot, c.Name, c.Population, c.Food, c.Production)).ToArray();
        string formerName = campaign.State.Nations[0].Name, targetName = campaign.State.Nations[1].Name;
        int turn = campaign.State.Turn, nextId = campaign.State.NextId, histories = campaign.History.Count;
        require(campaign.SwitchActiveCivilization(1).Success, "An existing AI civilization can become the human council.");
        require(campaign.State.Nations[0].Name == targetName && campaign.State.Nations[0].Gold == 419 &&
            campaign.State.Nations[1].Name == formerName && campaign.State.Nations[1].Gold == 731 &&
            campaign.State.Turn == turn && campaign.State.NextId == nextId && campaign.History.Count == histories,
            "Switching retains identities, treasuries, campaign time and entity counters.");
        require(units.All(prior => campaign.State.Units.Any(u => u.Id == prior.Id && u.Owner == 1 - prior.Owner &&
            u.Plot == prior.Plot && u.Health == prior.Health && u.Moves == prior.Moves && u.CivilizationId == prior.CivilizationId)) &&
            cities.All(prior => campaign.State.Settlements.Any(c => c.Id == prior.Id && c.Owner == 1 - prior.Owner &&
                c.Plot == prior.Plot && c.Name == prior.Name && c.Population == prior.Population &&
                c.Food == prior.Food && c.Production == prior.Production)),
            "No units or settlements are gifted, replaced, renamed, moved or reset.");
        require(campaign.Queue(0, newCity.Id, Project.Granary).Success &&
            !campaign.Queue(0, oldCity.Id, Project.Granary).Success &&
            campaign.Wait(0, newUnit.Id).Success && !campaign.Wait(0, oldUnit.Id).Success,
            "The new council can order its original entities, but not the previous human's entities.");
        require(TurnOrders.End(campaign).Success &&
            campaign.State.Settlements.Single(c => c.Id == oldCity.Id).Project != Project.None &&
            campaign.State.Units.Single(u => u.Id == oldUnit.Id).PreviousMoveTurn == turn &&
            campaign.State.ActivePlayer == 0 && campaign.State.Turn == turn + 1,
            "A normal human turn runs the former human council's AI planning and returns to the new human.");
        require(campaign.History.All(w => w.Nations[0].Name == targetName &&
            w.Settlements.Single(c => c.Id == newCity.Id).Owner == 0 &&
            w.Settlements.Single(c => c.Id == oldCity.Id).Owner == 1),
            "All Chronicle snapshots use the same canonical civilization slots.");
        CheckPersistentReferences(require);
        CheckPendingSuccession(require);
        var blocked = Campaign.Create(7241);
        blocked.State.Winner = 0;
        before = JsonSerializer.Serialize(blocked.State);
        require(!blocked.SwitchActiveCivilization(1).Success && JsonSerializer.Serialize(blocked.State) == before,
            "A concluded campaign cannot change human control.");
        blocked.State.Winner = null;
        blocked.State.ActivePlayer = 1;
        before = JsonSerializer.Serialize(blocked.State);
        require(!blocked.SwitchActiveCivilization(1).Success && JsonSerializer.Serialize(blocked.State) == before,
            "Switching cannot interrupt an AI actor's turn.");
        blocked.State.ActivePlayer = 0;
        blocked.State.Units.RemoveAll(u => u.Owner == 1);
        blocked.State.Settlements.RemoveAll(c => c.Owner == 1);
        before = JsonSerializer.Serialize(blocked.State);
        require(!blocked.SwitchActiveCivilization(1).Success && JsonSerializer.Serialize(blocked.State) == before,
            "Eliminated civilizations cannot be selected.");
    }

    private static void CheckPersistentReferences(Action<bool, string> require)
    {
        var campaign = Campaign.Create(7241);
        var world = campaign.State;
        world.SystemsEnabled = true;
        world.DefaultPeace = true;
        world.Explored = new byte[(world.Tiles.Length + 7) / 8];
        world.Nations[1].ExploredPlots = [0];
        world.Explored[^1] = 0x80;
        world.MetNations = [1];
        var from = world.Settlements.Single(c => c.Owner == 0);
        var to = world.Settlements.Single(c => c.Owner == 1);
        world.TileOwners[from.Plot] = 0;
        world.TileOwners[to.Plot] = 1;
        world.Nations[1].OverlordId = 0;
        world.Relations.Add(new() { PartyA = 0, PartyB = 1, Peace = true, Trade = true });
        campaign.RefreshExploration();
        world.DiplomaticProposals.Add(new(1, world.Turn, DiplomaticTreaty.OpenBorders));
        var originalRoute = world.TradeRoutes.Single();
        int[] originalPath = originalRoute.Plots.ToArray();
        string firstName = world.Nations[0].Name;
        require(campaign.SwitchActiveCivilization(1).Success, "A campaign with treaties, tribute and courier offers can switch.");
        world = campaign.State;
        require(world.Nations[0].OverlordId == 1 && world.Nations[1].OverlordId is null &&
            world.TileOwners[from.Plot] == 1 && world.TileOwners[to.Plot] == 0 &&
            world.Relations.Single().PartyA == 0 && world.Relations.Single().PartyB == 1 &&
            world.Relations.Single().Trade,
            "Territory claims, overlords and canonical treaty pairs follow the original peoples.");
        var route = world.TradeRoutes.Single();
        require(route.Actor == 0 && route.Other == 1 && route.FromCityId == to.Id &&
            route.ToCityId == from.Id && route.Plots.SequenceEqual(originalPath.Reverse()),
            "Trade routes retain their cities and reverse path orientation when their canonical endpoints swap.");
        require(world.DiplomaticProposals.Count == 0 &&
            world.DeferredDiplomaticProposals.Single() is { Target: 1, Proposal: { Actor: 0 } } &&
            world.Nations[1].KnownNations.SequenceEqual([0]) &&
            world.Nations[1].ExploredPlots.Contains(world.Tiles.Length - 1) &&
            Campaign.IsExplored(world, 0),
            "Original map knowledge and offers stay with the old council; new human exploration is promoted independently.");
        string path = Path.Combine(Environment.CurrentDirectory, $"active-civilization-check-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Write(campaign, path);
            var loaded = SaveGame.Read(path);
            require(loaded.State.Nations[1].Name == firstName &&
                loaded.State.Nations[0].OverlordId == 1 &&
                loaded.State.Units.Select(u => (u.Id, u.Owner, u.TransportId)).SequenceEqual(
                    world.Units.Select(u => (u.Id, u.Owner, u.TransportId))) &&
                loaded.State.Settlements.Select(c => (c.Id, c.Owner, c.Plot)).SequenceEqual(
                    world.Settlements.Select(c => (c.Id, c.Owner, c.Plot))) &&
                loaded.State.DeferredDiplomaticProposals.SequenceEqual(world.DeferredDiplomaticProposals) &&
                loaded.History.All(w => w.ActivePlayer == 0 && w.Settlements.Single(c => c.Id == to.Id).Owner == 0),
                "Strict save/load preserves remapped present/history, entity ownership and inherited offers.");
            require(loaded.SwitchActiveCivilization(1).Success &&
                loaded.State.Nations[0].Name == firstName &&
                loaded.State.DiplomaticProposals.Single().Actor == 1 &&
                loaded.State.DeferredDiplomaticProposals.Count == 0 &&
                loaded.State.TradeRoutes.Single().FromCityId == from.Id,
                "Switching back restores the original council's pending offers and trade endpoints.");
            require(TurnOrders.End(campaign).Success && campaign.State.DeferredDiplomaticProposals.Count == 0,
                "The old AI council processes its inherited courier offers on its next normal turn.");
        }
        finally
        {
            foreach (string suffix in new[] { "", ".bak", ".tmp" })
                if (File.Exists(path + suffix)) File.Delete(path + suffix);
        }
    }

    private static void CheckPendingSuccession(Action<bool, string> require)
    {
        var campaign = Campaign.Create(7241, civilizationId: "e0-italics");
        campaign.State.Era = 1;
        campaign.State.Year = CivilizationCatalog.Eras[1].StartYear;
        campaign.State.AwaitingCivilization = true;
        string formerIdentity = campaign.State.Nations[0].CivilizationId;
        string targetIdentity = campaign.State.Nations[1].CivilizationId;
        require(campaign.CivilizationSuccessors(0).Count > 0 && campaign.SwitchActiveCivilization(1).Success &&
            !campaign.State.AwaitingCivilization && campaign.State.Nations[1].PendingSuccession &&
            campaign.State.Nations[0].CivilizationId == targetIdentity &&
            campaign.State.Nations[1].CivilizationId == formerIdentity,
            "Switching does not adopt a replacement identity or lose the old council's pending succession.");
        require(TurnOrders.End(campaign).Success && !campaign.State.Nations[1].PendingSuccession &&
            campaign.State.Nations[1].CivilizationId != formerIdentity &&
            campaign.State.Nations[0].CivilizationId == targetIdentity,
            "The former human makes its pending succession under AI, without replacing the new human's identity.");
    }
}
