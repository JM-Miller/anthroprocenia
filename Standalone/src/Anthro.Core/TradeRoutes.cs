namespace Anthro.Core;

public sealed partial class Campaign
{

    private void RefreshTradeRoutes()
    {
        var routes = new List<TradeRoute>();
        var counts = new int[State.Nations.Count];
        foreach (var relation in State.Relations.Where(r => r.Peace && r.Trade).OrderBy(r => r.Actor).ThenBy(r => r.Other))
        {
            if (routes.Count >= MaximumTradeRoutes)
                break;
            if (counts[relation.Actor] >= TradeRoutesPerNation || counts[relation.Other] >= TradeRoutesPerNation)
                continue;
            var from = Capital(State, relation.Actor);
            var to = Capital(State, relation.Other);
            if (from is null || to is null)
                continue;
            var prior = State.TradeRoutes.FirstOrDefault(r => r.Actor == relation.Actor && r.Other == relation.Other);
            routes.Add(new TradeRoute { Actor = relation.Actor, Other = relation.Other, FromCityId = from.Id, ToCityId = to.Id, Plots = prior is not null && prior.FromCityId == from.Id && prior.ToCityId == to.Id ? prior.Plots : ApproximatePath(State, [from.Plot, to.Plot]), LastYieldTurn = prior?.LastYieldTurn ?? State.Turn });
            counts[relation.Actor]++;
            counts[relation.Other]++;
        }

        State.TradeRoutes = routes;
    }
}
