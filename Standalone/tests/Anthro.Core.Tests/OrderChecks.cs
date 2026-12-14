using Anthro.Core;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class OrderChecks
{
    public static void Run(Action<bool, string> check)
    {
        StandingOrders(check);
        var legacy = Campaign.Create(7241);
        string before = JsonSerializer.Serialize(legacy.State);
        check(!legacy.EndTurn().Success && JsonSerializer.Serialize(legacy.State) == before,
            "An unordered company blocks turn completion without changing the world.");
        var guard = legacy.State.Units.First(u => u.Owner == 0);
        check(legacy.Wait(0, guard.Id).Success && legacy.CanEndTurn().Success,
            "Resting satisfies a company's orders without requiring movement.");
        var city = legacy.State.Settlements.First(c => c.Owner == 0);
        city.Project = Project.None;
        check(!legacy.CanEndTurn().Success && legacy.CanEndTurn().Message.Contains(city.Name),
            "An idle settlement blocks the turn with its own name in the explanation.");
        legacy.Queue(0, city.Id, Project.Granary);
        check(legacy.EndTurn().Success, "A settlement's construction and its company's rest allow the month to advance.");

        var moved = Campaign.Create(7241);
        guard = moved.State.Units.First(u => u.Owner == 0);
        int next = moved.State.Neighbors(guard.Plot).First(p => moved.State.Tiles[p].IsLand &&
            !moved.State.Units.Any(u => u.Plot == p));
        moved.State.Tiles[next].Terrain = Terrain.Grass;
        check(moved.Move(0, guard.Id, next).Success && guard.Moves > 0 && moved.CanEndTurn().Success,
            "One legal move satisfies orders even when movement points remain.");

        var research = Campaign.Create(7241, civilizationId: CivilizationCatalog.Eras[0].Civilizations[0].Id, players: 3);
        var founder = research.State.Units.First(u => u.Owner == 0 && u.Kind == UnitKind.Founder);
        research.Found(0, founder.Id);
        foreach (var unit in research.State.Units.Where(u => u.Owner == 0)) research.Wait(0, unit.Id);
        var nation = research.State.Nations[0];
        string original = nation.TechResearch;
        nation.TechResearch = "";
        check(!research.CanEndTurn().Success && research.CanEndTurn().Message.Contains("technology"),
            "An available technology must be actively researched before ending a turn.");
        nation.TechResearch = original;
        original = nation.CivicResearch;
        nation.CivicResearch = "";
        check(!research.CanEndTurn().Success && research.CanEndTurn().Message.Contains("civic"),
            "An available civic must also be actively researched.");
        nation.CivicResearch = original;
        check(research.QueueResearch(0, "tech-0-3").Success && nation.TechQueue.SequenceEqual(new[] { "tech-0-1", "tech-0-2", "tech-0-3" }) &&
            research.QueueResearch(0, "civic-0-3").Success && nation.CivicQueue.SequenceEqual(new[] { "civic-0-1", "civic-0-2", "civic-0-3" }),
            "Research queues include all unlearned AND prerequisites behind the current research.");
        before = JsonSerializer.Serialize(research.State);
        check(!research.QueueResearch(0, "tech-0-3").Success &&
            !research.EditResearchQueue(0, ProgressionTree.Technology, 0, null).Success &&
            !research.EditResearchQueue(0, ProgressionTree.Technology, 0, 2).Success &&
            JsonSerializer.Serialize(research.State) == before,
            "Duplicate research and removal or reordering of a required predecessor are rejected atomically.");
        check(!research.QueueResearch(0, "tech-1-0").Success &&
            !research.QueueResearch(0, "unknown-art").Success,
            "Unknown and future-era research cannot enter a queue.");
        nation.Science = 1000;
        nation.Culture = 1000;
        check(research.ResearchQueueTurnsRemaining(0, ProgressionTree.Technology, 1) == 3 &&
            research.EndTurn().Success && nation.TechResearch == "tech-0-1" && nation.CivicResearch == "civic-0-1" &&
            nation.TechQueue.SequenceEqual(new[] { "tech-0-2", "tech-0-3" }),
            "Queues promote the next art after completion and forecast at least one resolution per art.");
        check(research.State.Settlements.Where(c => c.Owner != 0).All(c => c.Project != Project.None) &&
            research.State.Nations.Skip(1).All(n => n.TechResearch.Length > 0 && n.CivicResearch.Length > 0),
            "AI councils retain construction and both eligible research orders after resolving their economies.");
        city = research.State.Settlements.First(c => c.Owner == 0);
        check(TurnOrders.End(research).Success && research.ProgressionCompleted(0, "civic-0-1"),
            "A founding civic must actually be studied before its first municipal designs unlock.");
        city.Granary = true;
        city.Market = true;
        check(research.CanQueueStructure(0, city.Id, "commons-district").Success &&
            !research.CanQueueStructure(0, city.Id, "exchange-district").Success,
            "A completed corresponding civic unlocks its district; another district remains locked.");

        foreach (int era in Enumerable.Range(0, 9))
        {
            var start = Campaign.Create(7241, era: era, civilizationId: CivilizationCatalog.Eras[era].Civilizations[0].Id, players: 3);
            check(!start.ProgressionCompleted(0, $"tech-{era}-0") && !start.ProgressionCompleted(0, $"civic-{era}-0") &&
                start.UnitTypeUnlocked(0, "roster-15-0-0") && start.UnitTypeUnlocked(0, "FOOD_SHIPMENT") &&
                UnitRoster.Types.Where(t => t.Era == era && t.Role == UnitRole.Settler && t.Region == UnitRegion.Global)
                    .All(t => start.UnitTypeUnlocked(0, t.Id)),
                $"Era {era}: current founding arts need research while Brawlers, Settlers and Food Shipments remain available.");
        }
        foreach (var node in ProgressionCatalog.Nodes.Where(n => n.Tree is ProgressionTree.Technology or ProgressionTree.Civic &&
            n.Era == 0 && research.ProgressionInScope(0, n.Id)))
            if (!nation.Unlocks.Contains(node.Id)) nation.Unlocks.Add(node.Id);
        nation.TechResearch = nation.CivicResearch = "";
        nation.TechQueue.Clear();
        nation.CivicQueue.Clear();
        foreach (var unit in research.State.Units.Where(u => u.Owner == 0 && u.Moves > 0)) research.Wait(0, unit.Id);
        if (city.Project == Project.None) research.Queue(0, city.Id, Project.Guard);
        check(research.CanEndTurn().Success, "Exhausted research trees are exempt instead of permanently deadlocking the campaign.");

        var route = Campaign.Create(7241);
        foreach (var tile in route.State.Tiles) { tile.Terrain = Terrain.Grass; tile.Road = false; }
        guard = route.State.Units.First(u => u.Owner == 0);
        int startPlot = guard.Plot, first = startPlot + 5, last = startPlot + 8;
        guard.Moves = 0;
        check(route.SetMovementTarget(0, guard.Id, first).Success &&
            route.SetMovementTarget(0, guard.Id, last, append: true).Success &&
            guard.MovementQueue.SequenceEqual(new[] { last }) && route.MovementRoute(0, guard.Id).Count == 9,
            "Movement waypoints append a continuous legal route without replacing its first destination.");
        var arrivals = route.MovementArrivalTurns(0, guard.Id, route.MovementRoute(0, guard.Id));
        check(arrivals.Select(a => a.Turn).SequenceEqual(new[] { 2, 2, 3, 3, 4, 4, 5, 5 }),
            "Arrival estimates use remaining movement and label only changing turn boundaries.");
        route.State.Tiles[startPlot].Road = true;
        check(route.MovementArrivalTurns(0, guard.Id, route.MovementRoute(0, guard.Id)).Take(3).All(a => a.Turn == 2),
            "A road at the next turn's starting tile increases the forecast movement budget.");
        route.State.Tiles[startPlot].Road = false;
        for (int i = 0; i < 3; i++) TurnOrders.End(route);
        check(guard.Plot == startPlot + 6 && guard.TargetPlot == last && guard.MovementQueue.Count == 0 &&
            guard.PreviousMoveTurn == route.State.Turn,
            "Persistent routes advance at the next turn's start and continue through queued waypoints.");

        string path = Path.Combine(Path.GetTempPath(), $"anthro-orders-{Guid.NewGuid():N}.json");
        try
        {
            route.SetMovementTarget(0, guard.Id, startPlot + 10, append: true);
            SaveGame.Write(route, path);
            var restored = SaveGame.Read(path);
            check(restored.State.Units.First(u => u.Id == guard.Id).TargetPlot == last &&
                restored.State.Units.First(u => u.Id == guard.Id).MovementQueue.SequenceEqual(new[] { startPlot + 10 }),
                "Movement orders and their current destination survive save/load.");
            var queued = Campaign.Create(7241, civilizationId: CivilizationCatalog.Eras[0].Civilizations[0].Id, players: 3);
            queued.QueueResearch(0, "tech-0-3");
            SaveGame.Write(queued, path);
            restored = SaveGame.Read(path);
            check(restored.State.Nations[0].TechQueue.SequenceEqual(queued.State.Nations[0].TechQueue),
                "Research queues survive save/load with prerequisite ordering intact.");
            var old = Campaign.Create(7241);
            var oldCity = old.State.Settlements.First(c => c.Owner == 0);
            oldCity.Granary = true;
            oldCity.Production = 2;
            SaveGame.Write(old, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            json["Version"] = 2;
            var savedCity = json["State"]!["Settlements"]![0]!;
            savedCity["Project"] = "Structure";
            savedCity["ProjectStructureId"] = "commons-district";
            File.WriteAllText(path, json.ToJsonString());
            restored = SaveGame.Read(path);
            check(restored.State.Settlements[0].Project == Project.None &&
                restored.State.Settlements[0].Production == 2 &&
                restored.State.Chronicle.Any(line => line.Contains("newly required arts")),
                "Legacy newly locked construction is explicitly withdrawn while its gathered work is preserved.");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
        }
    }

        private static void StandingOrders(Action<bool, string> check)
        {
            var game = Campaign.Create(7241);
            game.State.DefaultPeace = true;
            foreach (var tile in game.State.Tiles) tile.Terrain = Terrain.Grass;
            var unit = game.State.Units.First(u => u.Owner == 0);
            int original = unit.Plot, moves = unit.Moves;
            check(game.SetStandingOrder(0, unit.Id, UnitStandingOrder.Sleep).Success &&
                game.CanEndTurn().Success && unit.Moves == moves,
                "Sleep supplies persistent turn orders without spending movement before a new action is assigned.");
            for (int turn = 0; turn < 3; turn++)
                check(game.EndTurn().Success && unit.StandingOrder == UnitStandingOrder.Sleep &&
                    unit.Plot == original && unit.PreviousMoveTurn == -1,
                    "Sleeping companies automatically rest across successive turns without being moved by the AI.");
            string before = JsonSerializer.Serialize(game.State);
            check(!game.Move(0, unit.Id, -1).Success && JsonSerializer.Serialize(game.State) == before,
                "An invalid action does not wake a sleeping company or mutate its movement.");
            int target = game.State.Neighbors(original).First(p => game.CanMove(0, unit.Id, p).Success);
            int available = unit.Moves;
            check(game.Move(0, unit.Id, target).Success && unit.StandingOrder == UnitStandingOrder.None &&
                unit.Moves < available,
                "A sleeping company wakes and immediately executes a legal action without replenishing spent movement.");
            game.SetStandingOrder(0, unit.Id, UnitStandingOrder.Sleep);
            game.Wait(0, unit.Id);
            check(unit.StandingOrder == UnitStandingOrder.None && unit.Moves == 0,
                "An explicit rest order also replaces the persistent sleep order.");

            var watch = Campaign.Create(7241);
            foreach (var tile in watch.State.Tiles) tile.Terrain = Terrain.Grass;
            watch.State.Units.RemoveAll(u => u.Owner != 0);
            unit = watch.State.Units.First(u => u.Owner == 0);
            int distant = Enumerable.Range(0, watch.State.Tiles.Length).First(p => watch.State.Distance(unit.Plot, p) == 3);
            var enemy = new Unit { Id = watch.State.NextId++, Owner = 1, Plot = distant };
            watch.State.Units.Add(enemy);
            check(watch.SetStandingOrder(0, unit.Id, UnitStandingOrder.Alert).Success && watch.CanEndTurn().Success,
                "Alert supplies resting orders while hostile companies remain beyond sight and two-tile reach.");
            watch.RefreshExploration();
            check(unit.StandingOrder == UnitStandingOrder.Alert, "A distant hostile company does not disturb the watch.");
            enemy.Plot = watch.State.Neighbors(unit.Plot).First();
            watch.RefreshExploration();
            check(unit.StandingOrder == UnitStandingOrder.None && !watch.CanEndTurn().Success && unit.Moves > 0,
                "Approaching hostiles wake an alert company and require fresh orders without losing available movement.");
            before = JsonSerializer.Serialize(watch.State);
            check(!watch.SetStandingOrder(0, unit.Id, UnitStandingOrder.Alert).Success &&
                JsonSerializer.Serialize(watch.State) == before, "Alert explicitly rejects an already threatened position.");

            string path = Path.Combine(Path.GetTempPath(), $"anthro-standing-{Guid.NewGuid():N}.json");
            try
            {
                game.SetStandingOrder(0, game.State.Units.First(u => u.Owner == 0).Id, UnitStandingOrder.Sleep);
                SaveGame.Write(game, path);
                var loaded = SaveGame.Read(path);
                check(loaded.State.Units.First(u => u.Owner == 0).StandingOrder == UnitStandingOrder.Sleep &&
                    loaded.CanEndTurn().Success, "Persistent standing orders survive validated saves without becoming turn blockers.");
            }
            finally
            {
                foreach (string file in new[] { path, path + ".bak", path + ".tmp" })
                    if (File.Exists(file)) File.Delete(file);
            }
    }
}
