namespace Anthro.Core;

public enum TurnOrderKind { Unit, Settlement, Technology, Civic }
public readonly record struct TurnOrderBlocker(TurnOrderKind Kind, int EntityId = -1);

public sealed partial class Campaign
{
    public CommandResult CanEndTurn(int actor = 0)
    {
        if (!CanAct(actor)) return CommandResult.Fail(State.AwaitingCivilization ?
            "Choose your successor people before concluding the month." : "This campaign has concluded.");
        var blocker = FirstPendingOrder(actor);
        if (blocker is not { } pending)
            return CommandResult.Ok("All companies, settlements and research councils have their orders.");
        if (pending.Kind == TurnOrderKind.Unit)
        {
            var unit = State.Units.First(u => u.Id == pending.EntityId);
            return CommandResult.Fail($"{UnitName(unit)} at hex {unit.Plot} awaits orders: move, attack or rest.");
        }
        return pending.Kind switch
        {
            TurnOrderKind.Settlement => CommandResult.Fail($"{State.Settlements.First(c => c.Id == pending.EntityId).Name} needs a construction or recruitment order."),
            TurnOrderKind.Technology => CommandResult.Fail("Choose a technology for your scholars to study."),
            TurnOrderKind.Civic => CommandResult.Fail("Choose a civic for your council to study."),
            _ => throw new InvalidOperationException("Unknown turn-order blocker.")
        };
    }

    public TurnOrderBlocker? FirstPendingOrder(int actor = 0)
    {
        if (actor < 0 || actor >= State.Nations.Count) throw new ArgumentOutOfRangeException(nameof(actor));
        var idle = State.Units.FirstOrDefault(u => u.Owner == actor && u.TransportId is null &&
            (u.StandingOrder == UnitStandingOrder.None || u.StandingOrder == UnitStandingOrder.Alert && AlertThreat(u)) &&
            u.Moves > 0 && u.PreviousMoveTurn != State.Turn);
        if (idle is not null)
            return new(TurnOrderKind.Unit, idle.Id);
        var city = State.Settlements.FirstOrDefault(c => c.Owner == actor && c.Project == Project.None);
        if (city is not null) return new(TurnOrderKind.Settlement, city.Id);
        if (HasProgression(actor))
        {
            var nation = State.Nations[actor];
            foreach (var tree in new[] { ProgressionTree.Technology, ProgressionTree.Civic })
                if (ActiveResearch(nation, tree).Length == 0 && HasAvailableResearch(actor, tree))
                    return new(tree == ProgressionTree.Technology ? TurnOrderKind.Technology : TurnOrderKind.Civic);
        }
        return null;
    }

    private bool HasAvailableResearch(int actor, ProgressionTree tree) => ProgressionCatalog.Nodes.Any(n =>
        n.Tree == tree && n.Era <= State.Era && ProgressionAvailable(actor, n.Id));

    private void CompleteAiOrders(int actor)
    {
        if (State.Winner is not null) return;
        foreach (var unit in State.Units.Where(u => u.Owner == actor && u.TransportId is null &&
            u.Moves > 0 && u.PreviousMoveTurn != State.Turn).ToArray())
        {
            var result = Wait(actor, unit.Id);
            if (!result.Success) throw new InvalidOperationException(result.Message);
        }
        foreach (var city in State.Settlements.Where(c => c.Owner == actor && c.Project == Project.None).ToArray())
        {
            var result = Queue(actor, city.Id, Project.Guard);
            if (!result.Success) throw new InvalidOperationException(result.Message);
        }
        PlanProgression(actor);
        var ready = CanEndTurn(actor);
        if (!ready.Success) throw new InvalidOperationException(ready.Message);
    }
}
