namespace Anthro.Core;

public sealed partial class Campaign
{
    public World State { get; private set; }
    private readonly List<World> history;
    private bool batchingTurn, peopleNamesPending;
    public IReadOnlyList<World> History => history;

    internal Campaign(World state, List<World> snapshots)
    {
        State = state;
        history = snapshots;
    }
    private bool CanAct(int actor) => State.Winner is null && !State.AwaitingCivilization &&
        State.ActivePlayer == actor && actor >= 0 && actor < State.Nations.Count;
    private void Record(string message)
    {
        State.Chronicle.Add($"T{State.Turn}  {message}");
        if (State.Chronicle.Count > 80) State.Chronicle.RemoveAt(0);
    }

    public CommandResult EndTurn(bool autoplay = false)
    {
        if (!CanAct(0)) return CommandResult.Fail("This campaign has concluded.");
        if (!autoplay)
        {
            var ready = CanEndTurn();
            if (!ready.Success) return ready;
        }
        LastTurnMetrics.Clear();
        batchingTurn = true;
        try
        {
            ResolvePlayerTurns(autoplay);
            CompleteGlobalRound();
        }
        finally
        {
            batchingTurn = false;
            if (peopleNamesPending) { peopleNamesPending = false; RefreshPeopleNames(); }
        }
        Checkpoint();
        return CommandResult.Ok(State.Winner is null
            ? State.DiplomaticProposals.Count == 0 ? "A new month dawns.!!" : $"A new month dawns. {State.DiplomaticProposals.Count} courier offers await your council."
            : $"{State.Nations[State.Winner.Value].Name} prevails.");
    }

    private void ResolvePlayerTurns(bool autoplay)
    {
        ReconcileSubjectWars();
        RestStandingUnits(0);
        foreach (var ordered in State.Units.Where(u => u.Owner == 0 && u.TargetPlot >= 0).ToArray())
        {
            var result = FollowMovementTarget(ordered);
            if (!result.Success) Record(result.Message);
        }
        ResolveSubjugationYields();
        if (autoplay) { AiTurn(0); CompleteAiOrders(0); }
        var economyMetric = TurnMetricStart();
        Economy(0);
        if (autoplay) CompleteAiOrders(0);
        TurnMetric("Economy", economyMetric);
        for (int actor = 1; actor < State.Nations.Count && State.Winner is null; actor++)
        {
            State.ActivePlayer = actor;
            RestStandingUnits(actor);
            AiTurn(actor);
            CompleteAiOrders(actor);
            economyMetric = TurnMetricStart();
            Economy(actor);
            CompleteAiOrders(actor);
            TurnMetric("Economy", economyMetric);
        }
        State.ActivePlayer = 0;
    }

    private void CompleteGlobalRound()
    {
        ApplySupplyAttrition();
        foreach (var unit in State.Units.ToArray()) Capture(unit);
        State.Turn++;
        foreach (var city in State.Settlements)
            city.Health = Math.Min(MaximumSettlementHealth(city), city.Health + 10);
        foreach (var unit in State.Units)
        {
            unit.Moves = Movement(unit);
            if (State.Settlements.Any(c => c.Owner == unit.Owner && c.Plot == unit.Plot))
                unit.Health = Math.Min(100, unit.Health + 10 + HealingBonus(unit));
        }
        AdvanceCalendar();
        ResolveWorldSystems();
        WakeAlertUnits();
        if (CanAct(0))
            foreach (var ordered in State.Units.Where(u => u.Owner == 0 && u.TransportId is null && u.TargetPlot >= 0).ToArray())
            {
                var result = FollowMovementTarget(ordered);
                if (!result.Success) Record(result.Message);
            }
    }

    private void Checkpoint()
    {
        history.Add(SaveGame.Clone(State));
        if (history.Count > 40) history.RemoveAt(0);
    }
}
