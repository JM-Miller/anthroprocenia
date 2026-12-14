namespace Anthro.Core;

public sealed partial class Campaign
{
    public static bool CooperativeEndeavor(DiplomaticEndeavor endeavor) => endeavor is
        DiplomaticEndeavor.EncourageTrade or DiplomaticEndeavor.SupportEmigration or
        DiplomaticEndeavor.OpenBorders or DiplomaticEndeavor.TradeMaps;

    public static string ProposalName(DiplomaticProposal proposal) => proposal.Endeavor is { } endeavor
        ? EndeavorName(endeavor) : proposal.Treaty switch
        {
            DiplomaticTreaty.OpenBorders => "Open Borders Treaty",
            DiplomaticTreaty.Peace => "Peace Treaty",
            DiplomaticTreaty.Alliance => "Alliance Treaty",
            DiplomaticTreaty.Trade => "Trade Treaty",
            _ => throw new ArgumentException("The proposal has no cooperative terms.", nameof(proposal))
        };

    private HashSet<int> KnownPlots(int actor) => actor == 0
        ? Enumerable.Range(0, State.Tiles.Length).Where(p => IsExplored(State, p)).ToHashSet()
        : State.Nations[actor].ExploredPlots.Count == 0
            ? VisiblePlots(State, actor).ToHashSet() : State.Nations[actor].ExploredPlots.ToHashSet();

    private void ExchangeMaps(int actor, int target)
    {
        var shared = KnownPlots(actor);
        shared.UnionWith(KnownPlots(target));
        foreach (int recipient in new[] { actor, target })
            if (recipient == 0)
                foreach (int plot in shared) State.Explored[plot / 8] |= (byte)(1 << (plot & 7));
            else State.Nations[recipient].ExploredPlots = shared.Order().ToList();
    }

    public CommandResult ProposeEndeavor(int actor, int target, DiplomaticEndeavor endeavor) =>
        actor > 0 && target == 0 && CooperativeEndeavor(endeavor)
            ? OfferDiplomaticProposal(new(actor, State.Turn, Endeavor: endeavor))
            : UndertakeEndeavor(actor, target, endeavor);

    private CommandResult OfferDiplomaticProposal(DiplomaticProposal proposal)
    {
        if (!HasMet(State, proposal.Actor) || State.DiplomaticProposals.Count >= 64 ||
            State.DiplomaticProposals.Any(p => p.Actor == proposal.Actor))
            return CommandResult.Fail("This council already has a waiting offer, the courier ledger is full, or you have not met.");
        var legal = proposal.Endeavor is { } endeavor
            ? CanEndeavor(proposal.Actor, 0, endeavor)
            : CanProposeTreaty(proposal.Actor, 0, proposal.Treaty!.Value);
        if (!legal.Success) return legal;
        State.DiplomaticProposals.Add(proposal);
        Record($"{State.Nations[proposal.Actor].Name} offers {ProposalName(proposal)}. Your council's reply is awaited.");
        return CommandResult.Ok("The offer awaits your council's reply.");
    }

    public CommandResult RespondToDiplomaticProposal(int actor, bool accept)
    {
        var proposal = State.DiplomaticProposals.FirstOrDefault(p => p.Actor == actor);
        if (!CanAct(0) || proposal is null) return CommandResult.Fail("No current courier offer can be answered.");
        if (!accept)
        {
            State.DiplomaticProposals.Remove(proposal);
            var relation = Relation(State, 0, actor);
            if (relation is null && State.Relations.Count < MaximumRelations)
            {
                relation = NewRelation(0, actor);
                State.Relations.Add(relation);
            }
            if (relation is not null)
            {
                if (proposal.Endeavor is not null) relation.NextEndeavorTurn = (int)Math.Min(int.MaxValue, (long)State.Turn + 3);
                else relation.NextProposalTurn = (int)Math.Min(int.MaxValue, (long)State.Turn + ProposalCooldown);
            }
            Record($"Your council declines {State.Nations[actor].Name}'s {ProposalName(proposal)}.");
            return CommandResult.Ok("The offer is declined.");
        }
        int previousActor = State.ActivePlayer;
        CommandResult result;
        State.ActivePlayer = actor;
        try
        {
            result = proposal.Endeavor is { } endeavor
                ? UndertakeEndeavor(actor, 0, endeavor)
                : ResolveTreaty(actor, 0, proposal.Treaty!.Value, approved: true);
        }
        finally { State.ActivePlayer = previousActor; }
        if (result.Success) State.DiplomaticProposals.Remove(proposal);
        return result;
    }

    public CommandResult CanAcceptDiplomaticProposal(int actor)
    {
        var proposal = State.DiplomaticProposals.FirstOrDefault(p => p.Actor == actor);
        if (!CanAct(0) || proposal is null) return CommandResult.Fail("No current courier offer can be answered.");
        int previousActor = State.ActivePlayer;
        State.ActivePlayer = actor;
        try
        {
            return proposal.Endeavor is { } endeavor ? CanEndeavor(actor, 0, endeavor) :
                CanProposeTreaty(actor, 0, proposal.Treaty!.Value);
        }
        finally { State.ActivePlayer = previousActor; }
    }

    private void PlanRandomDiplomacy(int actor)
    {
        if (!State.SystemsEnabled || !CanAct(actor) || !LivingNation(actor) ||
            State.Nations[actor].LastDiplomaticOfferTurn == State.Turn) return;
        State.Nations[actor].LastDiplomaticOfferTurn = State.Turn;
        uint roll = SystemsHash(State.Seed, actor * 449 + 71, State.Turn);
        if (roll % 100 >= 12) return;
        var origins = State.Settlements.Where(c => c.Owner == actor).Select(c => c.Plot)
            .Concat(State.Units.Where(u => u.Owner == actor && u.TransportId is null).Select(u => u.Plot)).ToArray();
        var targets = State.Settlements.Where(c => c.Owner != actor && origins.Any(p => State.Distance(p, c.Plot) <= 12))
            .Select(c => c.Owner).Concat(State.Units.Where(u => u.Owner != actor && u.Kind == UnitKind.Founder &&
                origins.Any(p => State.Distance(p, u.Plot) <= 6)).Select(u => u.Owner))
            .Distinct().Where(n => n != 0 || HasMet(State, actor))
            .OrderBy(n => SystemsHash(State.Seed, actor * 307 + n, State.Turn)).Take(8);
        var offers = new List<(int Target, DiplomaticTreaty? Treaty, DiplomaticEndeavor? Endeavor)>();
        foreach (int target in targets)
        {
            if (target == 0 && (State.DiplomaticProposals.Count >= 64 || State.DiplomaticProposals.Any(p => p.Actor == actor))) continue;
            foreach (var treaty in new[] { DiplomaticTreaty.Peace, DiplomaticTreaty.Alliance, DiplomaticTreaty.Trade, DiplomaticTreaty.OpenBorders })
                if ((!AreHostile(State, actor, target) || AiReadyForPeace(actor, target)) &&
                    CanProposeTreaty(actor, target, treaty).Success) offers.Add((target, treaty, null));
            foreach (var endeavor in Enum.GetValues<DiplomaticEndeavor>().Where(CooperativeEndeavor))
                if (CanEndeavor(actor, target, endeavor).Success) offers.Add((target, null, endeavor));
        }
        if (offers.Count == 0) return;
        var offer = offers[(int)(roll / 100 % (uint)offers.Count)];
        var result = offer.Treaty is { } chosen ? ProposeTreaty(actor, offer.Target, chosen) :
            ProposeEndeavor(actor, offer.Target, offer.Endeavor!.Value);
        if (!result.Success) Record($"The audience between {State.Nations[actor].Name} and {State.Nations[offer.Target].Name} ends: {result.Message}");
    }

    internal static void ValidateDiplomaticProposals(World world)
    {
        if (world.DiplomaticProposals is null || world.DiplomaticProposals.Count > 64 ||
            world.DiplomaticProposals.Select(p => p?.Actor).Distinct().Count() != world.DiplomaticProposals.Count ||
            world.DiplomaticProposals.Any(p => p is null || !world.SystemsEnabled || p.Actor <= 0 || p.Actor >= world.Nations.Count ||
                p.Turn < 1 || p.Turn > world.Turn || (p.Treaty is null) == (p.Endeavor is null) ||
                p.Treaty is { } treaty && (!Enum.IsDefined(treaty) || treaty == DiplomaticTreaty.War) ||
                p.Endeavor is { } endeavor && !CooperativeEndeavor(endeavor)))
            throw new InvalidDataException("Invalid diplomatic courier offers.");
        foreach (var nation in world.Nations)
            if (nation.ExploredPlots is null || nation.ExploredPlots.Count > world.Tiles.Length ||
                nation.ExploredPlots.Any(p => !world.ValidPlot(p)) ||
                nation.ExploredPlots.Distinct().Count() != nation.ExploredPlots.Count ||
                nation.LastDiplomaticOfferTurn < 0 || nation.LastDiplomaticOfferTurn > world.Turn)
                throw new InvalidDataException("Invalid diplomatic map knowledge or proposal turn.");
        ValidateSwitchingState(world);
    }
}
