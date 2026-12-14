using Anthro.Core;

internal static class TurnOrders
{
    internal static CommandResult End(Campaign campaign)
    {
        var world = campaign.State;
        if (world.ActivePlayer == 0 && world.Winner is null && !world.AwaitingCivilization)
        {
            foreach (var unit in world.Units.Where(u => u.Owner == 0 && u.TransportId is null &&
                u.StandingOrder == UnitStandingOrder.None &&
                u.Moves > 0 && u.PreviousMoveTurn != world.Turn).ToArray())
                Require(campaign.Wait(0, unit.Id));
            foreach (var city in world.Settlements.Where(c => c.Owner == 0 && c.Project == Project.None).ToArray())
                Require(campaign.Queue(0, city.Id, Project.Guard));
            if (campaign.HasProgression(0))
                foreach (var tree in new[] { ProgressionTree.Technology, ProgressionTree.Civic })
                {
                    var nation = world.Nations[0];
                    if ((tree == ProgressionTree.Technology ? nation.TechResearch : nation.CivicResearch).Length > 0) continue;
                    var node = ProgressionCatalog.Nodes.FirstOrDefault(n => n.Tree == tree && campaign.ProgressionAvailable(0, n.Id));
                    if (node is not null) Require(campaign.SelectResearch(0, node.Id));
                }
        }
        return campaign.EndTurn();
    }

    private static void Require(CommandResult result)
    {
        if (!result.Success) throw new InvalidOperationException(result.Message);
    }
}
