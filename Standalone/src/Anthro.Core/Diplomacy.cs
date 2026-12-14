namespace Anthro.Core;

public sealed partial class Campaign
{

    private static DiplomaticRelation? Relation(World world, int actor, int other)
    {
        int first = Math.Min(actor, other), second = Math.Max(actor, other);
        foreach (var relation in world.Relations)
            if (relation.Actor == first && relation.Other == second)
                return relation;
        return null;
    }

    private static bool ValidPair(World world, int actor, int other) => actor >= 0 && other >= 0 && actor < world.Nations.Count && other < world.Nations.Count && actor != other;

    public static bool AreHostile(World world, int actor, int other) => ValidPair(world, actor, other) && (Relation(world, actor, other)is { } relation ? !relation.Peace : !world.DefaultPeace);

    public static bool AreAllied(World world, int actor, int other) => world.SystemsEnabled && ValidPair(world, actor, other) && Relation(world, actor, other)?.Alliance == true;

    public static bool HasTrade(World world, int actor, int other) => world.SystemsEnabled && ValidPair(world, actor, other) && Relation(world, actor, other)?.Trade == true;

    private bool LivingNation(int actor) => State.Settlements.Any(c => c.Owner == actor) || State.Units.Any(u => u.Owner == actor && u.Kind == UnitKind.Founder && u.Health > 0);

    public CommandResult CanProposeTreaty(int actor, int target, DiplomaticTreaty treaty)
    {
        if (!State.SystemsEnabled || !CanAct(actor) || actor == 0 && !HasMet(State, target) || State.Era < 0 || State.Era >= CivilizationCatalog.Eras.Count || !ValidPair(State, actor, target) || !Enum.IsDefined(treaty) || !LivingNation(actor) || !LivingNation(target))
            return CommandResult.Fail("No diplomatic audience is available.");
        if (treaty == DiplomaticTreaty.OpenBorders && AreHostile(State, actor, target))
            return CommandResult.Fail("Make peace before negotiating Open Borders.");
        if (treaty == DiplomaticTreaty.War && !CanDeclareWar(actor, target).Success)
            return CanDeclareWar(actor, target);
        if (treaty == DiplomaticTreaty.Alliance && (State.Nations[actor].OverlordId == target || State.Nations[target].OverlordId == actor))
            return CommandResult.Fail("Release or negotiate independence before changing this oath.");
        var relation = Relation(State, actor, target);
        if (treaty == DiplomaticTreaty.War && AreHostile(State, actor, target))
            return CommandResult.Fail("Your peoples are already at war.");
        if (treaty != DiplomaticTreaty.War && relation is not null && State.Turn < relation.NextProposalTurn)
            return CommandResult.Fail($"Another audience is available on turn {relation.NextProposalTurn}.");
        if ((treaty == DiplomaticTreaty.Peace && !AreHostile(State, actor, target)) || (treaty == DiplomaticTreaty.Alliance && relation?.Alliance == true) || (treaty == DiplomaticTreaty.Trade && relation?.Trade == true) || (treaty == DiplomaticTreaty.OpenBorders && relation?.MilitaryAccess == true))
            return CommandResult.Fail("That agreement is already in force.");
        if (relation is null && State.Relations.Count >= MaximumRelations)
            return CommandResult.Fail("The diplomatic ledger is full.");
        if (treaty == DiplomaticTreaty.Trade && (Capital(State, actor)is null || Capital(State, target)is null || State.TradeRoutes.Count >= MaximumTradeRoutes || State.Relations.Count(r => r.Trade && (r.Actor == actor || r.Other == actor)) >= TradeRoutesPerNation || State.Relations.Count(r => r.Trade && (r.Actor == target || r.Other == target)) >= TradeRoutesPerNation))
            return CommandResult.Fail("Trade needs two capitals and an available route at each end.");
        return CommandResult.Ok("The treaty may be proposed.");
    }

    public CommandResult ProposeTreaty(int actor, int target, DiplomaticTreaty treaty) =>
        actor > 0 && target == 0 && treaty != DiplomaticTreaty.War
            ? OfferDiplomaticProposal(new(actor, State.Turn, Treaty: treaty))
            : ResolveTreaty(actor, target, treaty);

    private CommandResult ResolveTreaty(int actor, int target, DiplomaticTreaty treaty, bool approved = false)
    {
        var legal = CanProposeTreaty(actor, target, treaty);
        if (!legal.Success) return legal;
        var relation = Relation(State, actor, target);
        relation ??= NewRelation(actor, target);
        if (!State.Relations.Contains(relation))
            State.Relations.Add(relation);
        relation.LastProposal = treaty;
        relation.LastProposalTurn = State.Turn;
        relation.NextProposalTurn = (int)Math.Min(int.MaxValue, (long)State.Turn + ProposalCooldown);
        long ours = Strength(actor), theirs = Strength(target);
        int chance = (int)Math.Clamp((treaty == DiplomaticTreaty.Peace ? 70L : 50L) +
            (ours - theirs) * 30 / Math.Max(1L, ours + theirs), 20L, 80L);
        bool accepted = approved || treaty == DiplomaticTreaty.War || SystemsHash(State.Seed, actor * 307 + target, State.Turn / ProposalCooldown) % 100 < chance;
        relation.LastAccepted = accepted;
        if (!accepted)
        {
            Record($"{State.Nations[target].Name} decline the {treaty.ToString().ToLowerInvariant()} proposal.");
            return CommandResult.Fail($"The proposal was declined. Another audience is available on turn {relation.NextProposalTurn}.");
        }

        relation.LastChangedTurn = State.Turn;
        if (treaty == DiplomaticTreaty.War)
        {
            relation.Peace = relation.Alliance = relation.Trade = relation.MilitaryAccess = false;
        }
        else
        {
            relation.Peace = true;
            if (treaty == DiplomaticTreaty.Peace)
                relation.Alliance = false;
            if (treaty == DiplomaticTreaty.Alliance)
                relation.Alliance = true;
            if (treaty == DiplomaticTreaty.Trade)
                relation.Trade = true;
            if (treaty == DiplomaticTreaty.OpenBorders)
                relation.MilitaryAccess = true;
        }

        ReconcileSubjectWars();
        RefreshTradeRoutes();
        Record($"{State.Nations[actor].Name} and {State.Nations[target].Name}: {treaty.ToString().ToUpperInvariant()}.");
        return CommandResult.Ok(treaty == DiplomaticTreaty.War ? "War is declared." : "The agreement is accepted.");
    }

    private DiplomaticRelation NewRelation(int actor, int target) => new()
    {
        Actor = Math.Min(actor, target),
        Other = Math.Max(actor, target),
        Peace = State.DefaultPeace
    };

    private CommandResult CanDeclareWar(int actor, int target)
    {
        if (!ValidPair(State, actor, target) || !LivingNation(actor) || !LivingNation(target))
            return CommandResult.Fail("War requires two living, distinct peoples.");
        if (AreHostile(State, actor, target))
            return CommandResult.Fail("These peoples are already at war.");
        if (State.Nations[actor].OverlordId == target || State.Nations[target].OverlordId == actor ||
            State.Nations[actor].OverlordId is int ruler &&
                (State.Nations[target].OverlordId == ruler || !AreHostile(State, ruler, target)))
            return CommandResult.Fail("An oath forbids this war; the overlord must first enter the conflict.");
        if (AreAllied(State, actor, target))
            return CommandResult.Fail("An alliance with the intended enemy forbids joining this war.");
        if (Relation(State, actor, target) is null && State.Relations.Count >= MaximumRelations)
            return CommandResult.Fail("The diplomatic ledger is full.");
        return CommandResult.Ok("This people may enter the war.");
    }

    private long Strength(int actor) => State.Units.Where(u => u.Owner == actor && u.Health > 0).Sum(u => u.Kind == UnitKind.Guard ? (long)Math.Clamp(u.Health, 0, 100) : 25L) + State.Settlements.Where(c => c.Owner == actor).Sum(c => 50L + Math.Clamp((long)c.Population, 0, 10000) * 10);

    private static Settlement? Capital(World world, int actor) => world.Settlements.Where(c => c.Owner == actor).MinBy(c => c.Id);

    public static bool IsCapital(World world, Settlement city) => Capital(world, city.Owner)?.Id == city.Id;
}
