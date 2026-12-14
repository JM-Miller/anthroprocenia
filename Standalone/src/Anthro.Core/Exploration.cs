namespace Anthro.Core;

public sealed partial class Campaign
{

    public static IReadOnlySet<int> VisiblePlots(World world, int actor = 0)
    {
        if (!world.SystemsEnabled)
            return Enumerable.Range(0, world.Tiles.Length).ToHashSet();
        var visible = new HashSet<int>();
        var frontier = new Queue<(int Plot, int Remaining)>();
        var remaining = new Dictionary<int, int>();
        void Origin(int plot, int radius)
        {
            if (world.ValidPlot(plot))
                frontier.Enqueue((plot, radius));
        }

        foreach (var unit in world.Units)
            if (unit.Owner == actor && unit.Health > 0 && unit.TransportId is null)
                Origin(unit.Plot, SightRadius(unit) + SupplyPresence(world, unit).Sight);
        foreach (var city in world.Settlements)
            if (city.Owner == actor)
                Origin(city.Plot, 3);
        while (frontier.TryDequeue(out var next))
        {
            if (remaining.TryGetValue(next.Plot, out int seen) && seen >= next.Remaining)
                continue;
            remaining[next.Plot] = next.Remaining;
            visible.Add(next.Plot);
            if (next.Remaining > 0)
                foreach (int neighbor in world.Neighbors(next.Plot))
                    frontier.Enqueue((neighbor, next.Remaining - 1));
        }

        return visible;
    }

    public static bool IsExplored(World world, int plot) => world.ValidPlot(plot) && (!world.SystemsEnabled || (plot / 8 < world.Explored.Length && (world.Explored[plot / 8] & (1 << (plot & 7))) != 0));

    public void RefreshExploration(int actor = 0)
    {
        WakeAlertUnits();
        if (!State.SystemsEnabled)
            return;
        if (actor != 0)
        {
            var known = State.Nations[actor].ExploredPlots.ToHashSet();
            known.UnionWith(VisiblePlots(State, actor));
            State.Nations[actor].ExploredPlots = known.Order().ToList();
            return;
        }
        if (State.Relations.Any(r => r.Trade))
            RefreshTradeRoutes();
        var visible = VisiblePlots(State);
        foreach (int plot in visible)
            State.Explored[plot / 8] |= (byte)(1 << (plot & 7));
        foreach (int owner in State.Units.Where(u => u.TransportId is null && visible.Contains(u.Plot)).Select(u => u.Owner).Concat(State.Settlements.Where(c => visible.Contains(c.Plot)).Select(c => c.Owner)).Distinct())
            if (owner != 0 && !State.MetNations.Contains(owner))
                State.MetNations.Add(owner);
    }

    public static bool HasMet(World world, int other) => ValidPair(world, 0, other) && (!world.SystemsEnabled || world.MetNations.Contains(other));

    private void ObserveContact(int owner, int plot)
    {
        WakeAlertUnits();
        if (!State.SystemsEnabled || owner == 0 || State.MetNations.Contains(owner))
            return;
        if (State.Units.Any(u => u.Owner == 0 && u.TransportId is null && State.Distance(u.Plot, plot) <= EffectiveSightRadius(u)) || State.Settlements.Any(c => c.Owner == 0 && State.Distance(c.Plot, plot) <= 3))
            State.MetNations.Add(owner);
    }
}
