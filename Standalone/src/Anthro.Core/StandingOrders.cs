namespace Anthro.Core;

public sealed partial class Campaign
{
    private bool AlertThreat(Unit unit)
    {
        int reach = Math.Max(2, EffectiveSightRadius(unit));
        return State.Units.Any(enemy => enemy.Owner != unit.Owner && enemy.Health > 0 &&
            enemy.TransportId is null && State.Distance(unit.Plot, enemy.Plot) <= reach &&
            AreHostile(State, unit.Owner, enemy.Owner));
    }

    public CommandResult SetStandingOrder(int actor, int unitId, UnitStandingOrder order)
    {
        var unit = State.Units.FirstOrDefault(u => u.Id == unitId && u.Owner == actor);
        if (!CanAct(actor) || unit is null || unit.TransportId is not null || !Enum.IsDefined(order))
            return CommandResult.Fail("Select one of your companies on the map.");
        if (order == UnitStandingOrder.Alert && AlertThreat(unit))
            return CommandResult.Fail("Hostile companies are already within the watch's reach.");
        unit.StandingOrder = order;
        unit.TargetPlot = -1;
        unit.MovementQueue.Clear();
        return CommandResult.Ok(order switch
        {
            UnitStandingOrder.Sleep => "The company rests each month until new orders arrive.",
            UnitStandingOrder.Alert => "The company rests on watch until hostile companies approach.",
            _ => "The company awaits new orders."
        });
    }

    private void WakeAlertUnits()
    {
        foreach (var unit in State.Units)
            if (unit.StandingOrder == UnitStandingOrder.Alert && AlertThreat(unit))
                unit.StandingOrder = UnitStandingOrder.None;
    }

    private void RestStandingUnits(int actor)
    {
        foreach (var unit in State.Units)
            if (unit.Owner == actor && unit.TransportId is null && unit.StandingOrder != UnitStandingOrder.None)
            {
                if (unit.StandingOrder == UnitStandingOrder.Alert && AlertThreat(unit))
                    unit.StandingOrder = UnitStandingOrder.None;
                else unit.Moves = 0;
            }
    }
}
