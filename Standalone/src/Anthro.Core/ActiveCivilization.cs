namespace Anthro.Core;

public sealed record DeferredDiplomaticProposal(int Target, DiplomaticProposal Proposal);

public sealed partial class World
{
    public List<DeferredDiplomaticProposal> DeferredDiplomaticProposals { get; set; } = [];
}

public sealed partial class Campaign
{
    public CommandResult CanSwitchActiveCivilization(int target)
    {
        if (batchingTurn || State.ActivePlayer != 0 || State.Winner is not null)
            return CommandResult.Fail("Return to an active campaign before changing councils.");
        if (target <= 0 || target >= State.Nations.Count)
            return CommandResult.Fail("Choose an existing AI civilization.");
        if (!State.Units.Any(u => u.Owner == target) && !State.Settlements.Any(c => c.Owner == target))
            return CommandResult.Fail("This civilization no longer has units or settlements to command.");
        if (history.Any(w => target >= w.Nations.Count))
            return CommandResult.Fail("This civilization is not recorded throughout the campaign.");
        return CommandResult.Ok("Take command of this civilization; your previous council becomes AI.");
    }

    public CommandResult SwitchActiveCivilization(int target)
    {
        var legal = CanSwitchActiveCivilization(target);
        if (!legal.Success) return legal;
        // Actor zero is the canonical human slot. Remap snapshots as well as the present,
        // rather than gifting entities or changing any people's identity.
        var next = SaveGame.Clone(State);
        var snapshots = history.Select(SaveGame.Clone).ToList();
        RemapPlayerSlots(next, target);
        foreach (var snapshot in snapshots) RemapPlayerSlots(snapshot, target);
        State = next;
        history.Clear();
        history.AddRange(snapshots);
        peopleNamesPending = false;
        Record($"Human command passes to {State.Nations[0].Name}. {State.Nations[target].Name}'s AI council now governs its own people.");
        return CommandResult.Ok($"You now command {State.Nations[0].Name}. All peoples retain their possessions and agreements.");
    }

    private static void RemapPlayerSlots(World world, int target)
    {
        int Map(int owner) => owner == 0 ? target : owner == target ? 0 : owner;
        var formerHuman = world.Nations[0];
        formerHuman.PendingSuccession = world.AwaitingCivilization;
        formerHuman.KnownNations = world.MetNations.ToList();
        if (world.SystemsEnabled)
            formerHuman.ExploredPlots = formerHuman.ExploredPlots.Concat(
                Enumerable.Range(0, world.Tiles.Length).Where(p => IsExplored(world, p))).Distinct().Order().ToList();
        (world.Nations[0], world.Nations[target]) = (world.Nations[target], world.Nations[0]);
        foreach (var nation in world.Nations)
        {
            nation.Id = Map(nation.Id);
            if (nation.OverlordId is int ruler) nation.OverlordId = Map(ruler);
            nation.KnownNations = nation.KnownNations.Select(Map).Distinct().Order().ToList();
        }
        foreach (var unit in world.Units) unit.Owner = Map(unit.Owner);
        foreach (var city in world.Settlements) city.Owner = Map(city.Owner);
        foreach (int plot in world.TileOwners.Keys.ToArray()) world.TileOwners[plot] = Map(world.TileOwners[plot]);
        if (world.Winner is int winner) world.Winner = Map(winner);
        world.ActivePlayer = 0;
        var human = world.Nations[0];
        world.AwaitingCivilization = human.PendingSuccession;
        human.PendingSuccession = false;
        foreach (var relation in world.Relations)
        {
            int first = Map(relation.PartyA), second = Map(relation.PartyB);
            relation.PartyA = Math.Min(first, second);
            relation.PartyB = Math.Max(first, second);
        }
        foreach (var route in world.TradeRoutes)
        {
            route.Actor = Map(route.Actor);
            route.Other = Map(route.Other);
            if (route.Actor < route.Other) continue;
            (route.Actor, route.Other) = (route.Other, route.Actor);
            (route.FromCityId, route.ToCityId) = (route.ToCityId, route.FromCityId);
            route.Plots.Reverse();
        }
        // Courier offers have an implicit human recipient in the original format.
        // Keep offers addressed to the old council out of the new human's inbox.
        var couriers = world.DeferredDiplomaticProposals.Concat(
            world.DiplomaticProposals.Select(p => new DeferredDiplomaticProposal(0, p)))
            .Select(p => new DeferredDiplomaticProposal(Map(p.Target), p.Proposal with { Actor = Map(p.Proposal.Actor) })).ToList();
        world.DiplomaticProposals = couriers.Where(p => p.Target == 0).Select(p => p.Proposal).ToList();
        world.DeferredDiplomaticProposals = couriers.Where(p => p.Target != 0).ToList();
        if (world.SystemsEnabled)
        {
            world.Explored = new byte[(world.Tiles.Length + 7) / 8];
            var visible = VisiblePlots(world);
            foreach (int plot in human.ExploredPlots.Concat(visible))
                world.Explored[plot / 8] |= (byte)(1 << (plot & 7));
            world.MetNations = human.KnownNations.Concat(world.Relations
                .Where(r => r.PartyA == 0).Select(r => r.PartyB))
                .Concat(world.Units.Where(u => u.TransportId is null && visible.Contains(u.Plot)).Select(u => u.Owner))
                .Concat(world.Settlements.Where(c => visible.Contains(c.Plot)).Select(c => c.Owner))
                .Where(n => n != 0).Distinct().Order().ToList();
        }
        else world.MetNations = human.KnownNations.Where(n => n != 0).ToList();
    }

    private void ResolveInheritedCouncilOrders(int actor)
    {
        var nation = State.Nations[actor];
        if (nation.PendingSuccession)
        {
            var choices = CivilizationSuccessors(actor);
            if (choices.Count > 0)
                AdoptCivilization(actor, choices[(int)(((uint)State.Seed + (uint)State.Era + (uint)actor) % (uint)choices.Count)]);
            nation.PendingSuccession = false;
            RefreshPeopleNames();
        }
        foreach (var courier in State.DeferredDiplomaticProposals.Where(p => p.Target == actor).ToArray())
        {
            int sender = courier.Proposal.Actor;
            var proposal = courier.Proposal;
            bool accept;
            int previous = State.ActivePlayer;
            State.ActivePlayer = sender;
            try
            {
                var legal = proposal.Endeavor is { } endeavor ? CanEndeavor(sender, actor, endeavor) :
                    CanProposeTreaty(sender, actor, proposal.Treaty!.Value);
                accept = legal.Success && (proposal.Treaty != DiplomaticTreaty.Peace || AiReadyForPeace(actor, sender));
                if (accept)
                {
                    var result = proposal.Endeavor is { } chosen ? UndertakeEndeavor(sender, actor, chosen) :
                        ResolveTreaty(sender, actor, proposal.Treaty!.Value, approved: true);
                    accept = result.Success;
                }
            }
            finally { State.ActivePlayer = previous; }
            State.DeferredDiplomaticProposals.Remove(courier);
            Record($"{nation.Name}'s AI council {(accept ? "accepts" : "declines")} {State.Nations[sender].Name}'s {ProposalName(proposal)}.");
        }
    }

    internal static void ValidateSwitchingState(World world)
    {
        if (world.DeferredDiplomaticProposals is null || world.DeferredDiplomaticProposals.Count > 160000 ||
            world.DeferredDiplomaticProposals.Any(p => p is null || p.Target <= 0 || p.Target >= world.Nations.Count ||
                p.Proposal is null || !ValidPair(world, p.Target, p.Proposal.Actor) || !world.SystemsEnabled ||
                p.Proposal.Turn < 1 || p.Proposal.Turn > world.Turn ||
                (p.Proposal.Treaty is null) == (p.Proposal.Endeavor is null) ||
                p.Proposal.Treaty is { } treaty && (!Enum.IsDefined(treaty) || treaty == DiplomaticTreaty.War) ||
                p.Proposal.Endeavor is { } endeavor && !CooperativeEndeavor(endeavor)) ||
            world.DeferredDiplomaticProposals.Select(p => (p.Target, p.Proposal.Actor)).Distinct().Count() != world.DeferredDiplomaticProposals.Count ||
            world.Nations.Any(n => n.KnownNations is null || n.KnownNations.Count >= world.Nations.Count ||
                n.KnownNations.Any(id => id < 0 || id >= world.Nations.Count || id == n.Id) ||
                n.KnownNations.Distinct().Count() != n.KnownNations.Count ||
                n.PendingSuccession && (n.Id == 0 || world.Era == 0 || n.CivilizationId.Length > 0 &&
                    CivilizationCatalog.Get(n.CivilizationId).EraId >= world.Era)))
            throw new InvalidDataException("Invalid inherited council state.");
    }
}
