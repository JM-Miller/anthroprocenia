using System.Text.Json;
using Anthro.Core;
using Project = Anthro.Core.Project;

internal static class WorldSystemsChecks
{
    public static void Run(Action<bool, string> check)
    {
        var exploration = Campaign.Create(7241, MapKind.ColossalEarth, players: 3);
        var guard = exploration.State.Units.First(u => u.Owner == 0 && u.Kind == UnitKind.Guard);
        int destination = exploration.State.Neighbors(guard.Plot).First(p => exploration.CanMove(0, guard.Id, p).Success);
        Array.Clear(exploration.State.Explored);
        check(exploration.Move(0, guard.Id, destination).Success &&
            Campaign.IsExplored(exploration.State, destination),
            "Direct company movement refreshes persistent exploration without relying on a UI callback.");
        var founder = exploration.State.Units.First(u => u.Owner == 0 && u.Kind == UnitKind.Founder);
        Array.Clear(exploration.State.Explored);
        check(exploration.Found(0, founder.Id).Success && Campaign.IsExplored(exploration.State, founder.Plot) &&
            Campaign.VisiblePlots(exploration.State).Contains(founder.Plot),
            "Direct founding establishes the settlement's sight and explored footprint.");
        var city = exploration.State.Settlements.Single(c => c.Owner == 0);
        var nearby = new Settlement
        {
            Id = exploration.State.NextId++, Owner = 0, Name = "Neighboring Hearth",
            Plot = exploration.State.Neighbors(city.Plot).First(p => exploration.State.Tiles[p].IsLand)
        };
        exploration.State.Settlements.Add(nearby);
        exploration.State.Features.Clear();
        int baseline = exploration.SettlementBonus(city).Gold + exploration.SettlementBonus(nearby).Gold;
        exploration.State.Features.Add(new MapFeature
        {
            Id = "test-grain", Name = "Grain", Kind = MapFeatureKind.Resource,
            Plot = city.Plot, Bonus = new KitBonus(Gold: 2, Food: 1)
        });
        check(exploration.SettlementBonus(city).Gold + exploration.SettlementBonus(nearby).Gold == baseline + 2,
            "One resource feeds the nearest settlement once, not every nearby town.");
        exploration.State.Features.Add(new MapFeature
        {
            Id = "test-wonder", Name = "Great Valley", Kind = MapFeatureKind.NaturalWonder,
            Plot = city.Plot, Bonus = new KitBonus(Gold: 20)
        });
        check(exploration.SettlementBonus(city).Gold + exploration.SettlementBonus(nearby).Gold == baseline + 6,
            "Combined resource and wonder yields respect the six-per-settlement cap.");

        Campaign? accepted = null, refused = null;
        for (int seed = 0; seed < 32 && (accepted is null || refused is null); seed++)
        {
            var candidate = Campaign.Create(seed, MapKind.ColossalEarth, players: 3);
            if (candidate.ProposeTreaty(0, 1, DiplomaticTreaty.Peace).Success) accepted ??= candidate;
            else refused ??= candidate;
        }
        check(accepted is not null && refused is not null,
            "Deterministic diplomacy produces both genuine acceptance and rejection outcomes.");
        if (accepted is null || refused is null) return;
        string before = JsonSerializer.Serialize(refused.State);
        check(!refused.ProposeTreaty(0, 1, DiplomaticTreaty.Peace).Success &&
            JsonSerializer.Serialize(refused.State) == before,
            "A rejected audience cannot be rerolled during its cooldown or mutate the ledger again.");
        var attacker = accepted.State.Units.First(u => u.Owner == 0 && u.Kind == UnitKind.Guard);
        var defender = accepted.State.Units.First(u => u.Owner == 1 && u.Kind == UnitKind.Guard);
        int origin = attacker.Plot;
        int target = accepted.State.Neighbors(origin).First(p => accepted.State.Tiles[p].IsLand &&
            accepted.State.Units.All(u => u.Plot != p));
        defender.Plot = target;
        accepted.Move(0, attacker.Id, target);
        check(attacker.Health == 100 && defender.Health == 100 && !Campaign.AreHostile(accepted.State, 0, 1),
            "An accepted peace agreement actually prevents combat between neighboring companies.");
        attacker.Plot = origin;
        attacker.Moves = 2;
        check(accepted.ProposeTreaty(0, 1, DiplomaticTreaty.War).Success &&
            accepted.Move(0, attacker.Id, target).Success &&
            (defender.Health < 100 || accepted.State.Units.All(u => u.Id != defender.Id)),
            "Declaring war overrides audience cooldown and restores actual combat.");

        var trade = Campaign.Create(accepted.State.Seed, MapKind.ColossalEarth, players: 3);
        trade.State.Features.Clear();
        foreach (int owner in new[] { 0, 1 })
            trade.State.Settlements.Add(new Settlement
            {
                Id = trade.State.NextId++, Owner = owner, Name = "Trading Hearth " + owner,
                Plot = trade.State.Units.First(u => u.Owner == owner).Plot, Project = Project.None
            });
        check(trade.ProposeTreaty(0, 1, DiplomaticTreaty.Trade).Success,
            "An accepted trade offer establishes the actual corridor before round resolution.");
        var capital = trade.State.Settlements.First(c => c.Owner == 0);
        int expected = trade.State.Nations[0].Gold + 3 + capital.Population + trade.SettlementBonus(capital).Gold + 1;
        check(TurnOrders.End(trade).Success && trade.State.TradeRoutes.Count == 1 &&
            trade.State.Nations[0].Gold == expected && trade.State.TradeRoutes[0].LastYieldTurn == trade.State.Turn,
            "A trade corridor pays one real gold per partner exactly once in the round.");
    }
}
