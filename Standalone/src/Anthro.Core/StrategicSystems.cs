namespace Anthro.Core;

public sealed partial class Campaign
{
    public CommandResult CanProposeSubmission(int actor, int target, bool submitSelf, int goldConcession = 0)
    {
        var legal = CanProposeSubjugation(actor, target, submitSelf);
        if (!legal.Success) return legal;
        return goldConcession < 0 || State.Nations[actor].Gold < goldConcession ||
            (long)State.Nations[target].Gold + goldConcession > int.MaxValue
            ? CommandResult.Fail("The proposed gold concession cannot be paid.") : legal;
    }

    public CommandResult ProposeSubmission(int actor, int target, bool submitSelf, int goldConcession = 0)
    {
        var legal = CanProposeSubmission(actor, target, submitSelf, goldConcession);
        if (!legal.Success) return legal;
        var result = NegotiateSubjugation(actor, target, submitSelf, goldConcession);
        if (result.Success)
        {
            State.Nations[actor].Gold -= goldConcession;
            State.Nations[target].Gold += goldConcession;
        }
        return result;
    }
    public static bool HasMilitaryAccess(World world, int actor, int other) =>
        actor == other || AreAllied(world, actor, other) ||
        Relation(world, actor, other) is { Peace: true, MilitaryAccess: true };

    public CommandResult CanProposeSubjugation(int actor, int target, bool submitActor = false)
    {
        if (!State.SystemsEnabled || !CanAct(actor) || !ValidPair(State, actor, target))
            return CommandResult.Fail("No diplomatic audience is available.");
        int subject = submitActor ? actor : target, ruler = submitActor ? target : actor;
        if (State.Nations[actor].OverlordId is not null || State.Nations[target].OverlordId is not null ||
            State.Nations.Any(n => n.OverlordId == subject) ||
            !State.Settlements.Any(c => c.Owner == actor) || !State.Settlements.Any(c => c.Owner == target))
            return CommandResult.Fail("Both rulers must be independent and retain settlements; a submitting ruler cannot have subjects.");
        if (State.Relations.Any(r => r.Alliance && (r.Actor == subject || r.Other == subject) &&
                (r.Actor == subject ? r.Other : r.Actor) != ruler &&
                AreHostile(State, ruler, r.Actor == subject ? r.Other : r.Actor)))
            return CommandResult.Fail("A subject's alliance conflicts with the proposed overlord.");
        var relation = Relation(State, actor, target);
        if (relation is not null && State.Turn < relation.NextProposalTurn)
            return CommandResult.Fail($"Another audience is available on turn {relation.NextProposalTurn}.");
        if (relation is null && State.Relations.Count >= MaximumRelations)
            return CommandResult.Fail("The diplomatic ledger is full.");
        return CommandResult.Ok("Negotiate submission; the other ruler may refuse.");
    }

    public CommandResult ProposeSubjugation(int actor, int target, bool submitActor = false)
        => NegotiateSubjugation(actor, target, submitActor, 0);

    private CommandResult NegotiateSubjugation(int actor, int target, bool submitActor, int goldConcession)
    {
        var legal = CanProposeSubjugation(actor, target, submitActor);
        if (!legal.Success) return legal;
        var relation = Relation(State, actor, target);
        if (relation is null) { relation = NewRelation(actor, target); State.Relations.Add(relation); }
        relation.LastProposalTurn = State.Turn;
        relation.NextProposalTurn = (int)Math.Min(int.MaxValue, (long)State.Turn + ProposalCooldown);
        int subject = submitActor ? actor : target, ruler = submitActor ? target : actor;
        int chance = (int)Math.Clamp(50 + (Strength(ruler) - Strength(subject)) * 40 /
            Math.Max(1, Strength(ruler) + Strength(subject)) +
            Math.Min(25L, (long)goldConcession * 25 / Math.Max(20L, Strength(target))), 15, 90);
        relation.LastAccepted = SystemsHash(State.Seed, actor * 307 + target + (submitActor ? 401 : 0),
            State.Turn / ProposalCooldown) % 100 < chance;
        if (!relation.LastAccepted)
        {
            Record($"{State.Nations[target].Name} refuse submission terms.");
            return CommandResult.Fail("Submission terms were refused.");
        }
        State.Nations[subject].OverlordId = ruler;
        State.Nations[subject].LastTributeTurn = State.Turn;
        relation.Peace = relation.MilitaryAccess = true;
        relation.LastChangedTurn = State.Turn;
        ReconcileSubjectWars();
        RefreshTradeRoutes();
        Record($"{State.Nations[subject].Name} submit to {State.Nations[ruler].Name}.");
        return CommandResult.Ok("Submission accepted; peace and mutual military access take effect.");
    }

    public CommandResult CanReleaseSubject(int actor, int subject) =>
        State.SystemsEnabled && CanAct(actor) && ValidPair(State, actor, subject) &&
        State.Nations[subject].OverlordId == actor ? CommandResult.Ok("Release this subject without canceling treaties.") :
        CommandResult.Fail("Only the active overlord may release its subject.");

    public CommandResult ReleaseSubject(int actor, int subject)
    {
        var legal = CanReleaseSubject(actor, subject);
        if (!legal.Success) return legal;
        State.Nations[subject].OverlordId = null;
        Record($"{State.Nations[subject].Name} are released from their oath.");
        return CommandResult.Ok("The subject is independent; existing treaties are preserved.");
    }

    public CommandResult CanDemandIndependence(int actor, int goldConcession = 0)
    {
        if (!State.SystemsEnabled || !CanAct(actor) || State.Nations[actor].OverlordId is null)
            return CommandResult.Fail("Only an active subject may demand independence.");
        if (goldConcession < 0 || State.Nations[actor].Gold < goldConcession)
            return CommandResult.Fail("The gold concession is unaffordable.");
        if (State.Nations[actor].LastIndependenceProposalTurn > 0 &&
            State.Turn - State.Nations[actor].LastIndependenceProposalTurn < ProposalCooldown)
            return CommandResult.Fail("Another independence audience requires five turns.");
        return CommandResult.Ok("Demand independence; refusal may require war.");
    }

    public CommandResult DemandIndependence(int actor, int goldConcession = 0)
    {
        var legal = CanDemandIndependence(actor, goldConcession);
        if (!legal.Success) return legal;
        var nation = State.Nations[actor];
        int ruler = nation.OverlordId!.Value;
        nation.LastIndependenceProposalTurn = State.Turn;
        int chance = (int)Math.Min(90L, 25L + (long)goldConcession * 100 / Math.Max(20L, Strength(ruler)));
        if (SystemsHash(State.Seed, actor * 701 + ruler, State.Turn / ProposalCooldown) % 100 < chance)
        {
            if ((long)State.Nations[ruler].Gold + goldConcession > int.MaxValue)
                return CommandResult.Fail("The overlord cannot receive this concession; the oath remains.");
            nation.Gold -= goldConcession;
            State.Nations[ruler].Gold += goldConcession;
            nation.OverlordId = null;
            Record($"{nation.Name} secure independence for {goldConcession} gold.");
            return CommandResult.Ok("Independence granted after payment; existing treaties remain.");
        }
        var relation = Relation(State, actor, ruler);
        if (AreAllied(State, actor, ruler) || State.Relations.Any(r => r.Alliance &&
                (r.Actor == actor || r.Other == actor) && AreAllied(State, ruler, r.Actor == actor ? r.Other : r.Actor)) ||
            relation is null && State.Relations.Count >= MaximumRelations)
            return CommandResult.Fail("Independence refused; an alliance or full diplomatic ledger blocks war. The oath remains.");
        if (relation is null) { relation = NewRelation(actor, ruler); State.Relations.Add(relation); }
        nation.OverlordId = null;
        relation.Peace = relation.Alliance = relation.Trade = relation.MilitaryAccess = false;
        relation.LastChangedTurn = State.Turn;
        RefreshTradeRoutes();
        ReconcileSubjectWars();
        Record($"{nation.Name} declare an independence war.");
        return CommandResult.Ok("Independence refused; a legal independence war breaks the oath. No concession was paid.");
    }

    private void ReconcileSubjectWars()
    {
        if (!State.SystemsEnabled) return;
        foreach (var subject in State.Nations.Where(n => n.OverlordId is not null))
        {
            int ruler = subject.OverlordId!.Value;
            for (int other = 0; other < State.Nations.Count; other++)
            {
                if (other == subject.Id || other == ruler || State.Nations[other].OverlordId == ruler ||
                    !AreHostile(State, ruler, other) || AreHostile(State, subject.Id, other) ||
                    AreAllied(State, subject.Id, other)) continue;
                var relation = Relation(State, subject.Id, other);
                if (relation is null && State.Relations.Count >= MaximumRelations) continue;
                if (relation is null) { relation = NewRelation(subject.Id, other); State.Relations.Add(relation); }
                relation.Peace = relation.Alliance = relation.Trade = relation.MilitaryAccess = false;
                relation.LastChangedTurn = State.Turn;
            }
        }
    }

    private void ResolveSubjugationYields()
    {
        foreach (var subject in State.Nations.Where(n => n.OverlordId is not null && n.LastTributeTurn < State.Turn))
        {
            long gold = 0, science = 0, culture = 0, food = 0, work = 0;
            foreach (var city in State.Settlements.Where(c => c.Owner == subject.Id && c.Unrest == 0))
            {
                var bonus = SettlementBonus(city);
                gold += Math.Max(0, 3 + city.Population + bonus.Gold);
                science += Math.Max(0, city.Population + (subject.Research >= 3 ? 2 : 0) + bonus.Science);
                culture += Math.Max(0, city.Population);
                food += Math.Max(0, 2 + (subject.Research >= 1 ? 1 : 0) + bonus.Food);
                work += Math.Max(0, 2 + city.Population / 2 + (subject.Research >= 2 ? 1 : 0) + bonus.Production) *
                    (ProductionPrecision / ProductionMonths);
            }
            var ruler = State.Nations[subject.OverlordId!.Value];
            long Receipt(int index, long yield, int denominator = 20)
            {
                long accumulated = yield + subject.TributeRemainders[index];
                subject.TributeRemainders[index] = (int)(accumulated % denominator);
                return accumulated / denominator;
            }
            ruler.Gold = (int)Math.Min(int.MaxValue, ruler.Gold + Receipt(0, gold));
            ruler.Science = (int)Math.Min(int.MaxValue, ruler.Science + Receipt(1, science));
            ruler.Culture = (int)Math.Min(int.MaxValue, ruler.Culture + Receipt(2, culture));
            var capital = Capital(State, ruler.Id);
            long foodReceipt = Receipt(3, food), workReceipt = Receipt(4, work, 20 * ProductionPrecision);
            if (capital is not null)
            {
                capital.Food = (int)Math.Min(int.MaxValue, capital.Food + foodReceipt);
                capital.Production = (int)Math.Min(int.MaxValue, capital.Production + workReceipt);
            }
            subject.LastTributeTurn = State.Turn;
        }
    }

    public static bool IsCivilianCargo(Unit unit) => UnitType(unit)?.Domain != UnitDomain.Air &&
        (UnitType(unit)?.Role is UnitRole.Recon or UnitRole.Settler or
        UnitRole.Signal or UnitRole.Supply or UnitRole.SupplyLine || UnitType(unit)?.IsShipment == true ||
        !((UnitType(unit)?.CanFight) ?? unit.Kind == UnitKind.Guard));

    public int SupplyPosition(Unit unit)
    {
        var seen = new HashSet<int>();
        while (unit.TransportId is int id && seen.Add(unit.Id))
        {
            var carrier = State.Units.FirstOrDefault(u => u.Id == id);
            if (carrier is null) break;
            unit = carrier;
        }
        return unit.Plot;
    }

    private bool TerritorySupplied(Unit unit)
    {
        int plot = SupplyPosition(unit);
        var city = State.Settlements.Where(c => State.Distance(c.Plot, plot) <= 2)
            .OrderBy(c => State.Distance(c.Plot, plot)).ThenBy(c => c.Id).FirstOrDefault();
        return city is not null && HasMilitaryAccess(State, unit.Owner, city.Owner) &&
            !State.Units.Any(u => u.TransportId is null && u.Plot == plot && AreHostile(State, unit.Owner, u.Owner)) &&
            (!State.Tiles[plot].Pillaged || State.Units.Any(u => u.TransportId is null && u.Owner == city.Owner &&
                u.Plot == plot && FightingUnit(u)));
    }

    public bool IsSupplied(Unit unit) => TerritorySupplied(unit) ||
        State.Units.Any(u => u.Owner == unit.Owner && u.Health > 0 &&
            UnitType(u)?.Role == UnitRole.FoodShipment &&
            State.Distance(SupplyPosition(u), SupplyPosition(unit)) <= 1);

    private IEnumerable<Unit> Packed(Unit unit) => State.Units.Where(u => u.TransportId == unit.Id && u.Health > 0);
    private bool PackedFood(Unit unit) => Packed(unit).Any(u => UnitType(u)?.Role == UnitRole.FoodShipment);
    private int PackedCombatBonus(Unit unit) => PackedFood(unit) && UnitType(unit)?.Role == UnitRole.SupplyLine &&
        unit.TransportId is null ? 2 : State.Units.Any(line => line.Owner == unit.Owner &&
            line.TransportId is null && UnitType(line)?.Role == UnitRole.SupplyLine && PackedFood(line) &&
            State.Distance(line.Plot, SupplyPosition(unit)) <= 1) ? 2 : 0;
    private static (int Movement, int Sight) SupplyPresence(World world, Unit unit)
    {
        if (unit.TransportId is not null) return (0, 0);
        var lines = world.Units.Where(line => line.Owner == unit.Owner && line.Health > 0 &&
            line.TransportId is null && UnitType(line)?.Role == UnitRole.SupplyLine &&
            world.Distance(line.Plot, unit.Plot) <= 1).Select(line => line.Id).ToHashSet();
        bool caravan = false, recon = false, settler = false;
        foreach (var cargo in world.Units.Where(c => c.Owner == unit.Owner && c.Health > 0 &&
            c.TransportId is int id && lines.Contains(id)))
        {
            caravan |= UnitType(cargo)?.Role == UnitRole.Supply;
            recon |= UnitType(cargo) is { Role: UnitRole.Recon, Domain: UnitDomain.Land };
            settler |= cargo.Kind == UnitKind.Founder &&
                (cargo.TypeId.Length == 0 || UnitType(cargo)?.Role == UnitRole.Settler);
        }
        return ((caravan ? 1 : 0) + (recon ? 1 : 0) + (settler ? 1 : 0),
            (recon ? 1 : 0) + (settler ? 1 : 0));
    }
    private int PackedMovementBonus(Unit unit) => SupplyPresence(State, unit).Movement;
    public int EffectiveSightRadius(Unit unit) => SightRadius(unit) + SupplyPresence(State, unit).Sight;

    private void ConsumeWeapons(Unit unit, int damage)
    {
        foreach (var ammo in State.Units.Where(u => u.Owner == unit.Owner && u.Health > 0 &&
            UnitType(u)?.Role == UnitRole.WeaponShipment && (u.TransportId == unit.Id ||
                u.TransportId is int id && State.Units.Any(line => line.Id == id && line.TransportId is null &&
                    UnitType(line)?.Role == UnitRole.SupplyLine && State.Distance(line.Plot, SupplyPosition(unit)) <= 1)))
            .OrderBy(u => u.Id).ToArray())
        {
            int spent = Math.Min(ammo.Health, Math.Max(0, damage));
            ammo.Health -= spent; damage -= spent;
            if (ammo.Health <= 0) RemoveCompany(ammo);
            if (damage <= 0) break;
        }
    }

    public void ApplySupplyAttrition()
    {
        if (!State.SystemsEnabled) return;
        var food = State.Units.Where(u => UnitType(u)?.Role == UnitRole.FoodShipment).OrderBy(u => u.Id).ToArray();
        foreach (var shipment in food)
        {
            if (shipment.LastAttritionTurn >= State.Turn) continue;
            shipment.LastAttritionTurn = State.Turn;
            if (TerritorySupplied(shipment)) continue;
            shipment.Health -= 5 + (int)(SystemsHash(State.Seed, shipment.Id, State.Turn) % 21u);
            if (shipment.Health <= 0) RemoveCompany(shipment);
        }
        foreach (var unit in State.Units.OrderBy(u => u.Id).ToArray())
        {
            if (!State.Units.Contains(unit) || unit.LastAttritionTurn >= State.Turn) continue;
            unit.LastAttritionTurn = State.Turn;
            if (TerritorySupplied(unit) || State.Turn == 1) continue;
            int loss = 10 + (int)(SystemsHash(State.Seed, unit.Id, State.Turn) % 16u);
            foreach (var shipment in food.Where(f => State.Units.Contains(f) && f.Owner == unit.Owner && f.Health > 0 &&
                State.Distance(SupplyPosition(f), SupplyPosition(unit)) <= 1))
            {
                int absorbed = Math.Min(loss, shipment.Health);
                shipment.Health -= absorbed; loss -= absorbed;
                if (shipment.Health <= 0) RemoveCompany(shipment);
                if (loss == 0) break;
            }
            unit.Health -= loss;
            if (unit.Health <= 0) RemoveCompany(unit);
        }
    }

    private bool AiLogisticsOrder(int actor, Unit unit)
    {
        if (Packed(unit).Any())
            foreach (var cargo in Packed(unit).OrderBy(u => u.Id).ToArray())
                foreach (int plot in State.Neighbors(unit.Plot).Order())
                    if (CanUnload(actor, cargo.Id, plot).Success && (cargo.Kind == UnitKind.Founder ||
                        State.Settlements.Any(c => AreHostile(State, actor, c.Owner) && State.Distance(c.Plot, plot) <= 3)))
                        return UnloadUnit(actor, cargo.Id, plot).Success;
        if (IsCivilianCargo(unit) || UnitType(unit)?.Domain is null or UnitDomain.Land)
            foreach (var carrier in State.Units.Where(u => u.Owner == actor && u.TransportId is null &&
                State.Distance(unit.Plot, u.Plot) <= 1).OrderBy(u => u.Id).Take(12))
                if (CanLoad(actor, unit.Id, carrier.Id).Success &&
                    (UnitType(unit)?.IsShipment == true || UnitType(unit)?.Role == UnitRole.SupplyLine ||
                     !State.Neighbors(unit.Plot).Any(p => State.Tiles[p].IsLand &&
                        State.Settlements.Any(c => AreHostile(State, actor, c.Owner) && State.Distance(p, c.Plot) <= 4))))
                    return LoadUnit(actor, unit.Id, carrier.Id).Success;
        if (UnitType(unit)?.Role is UnitRole.SupplyLine or UnitRole.Supply or UnitRole.FoodShipment)
        {
            var friend = State.Units.Where(u => u.Owner == actor && u.TransportId is null && FightingUnit(u) &&
                State.Distance(unit.Plot, u.Plot) <= 6).MinBy(u => (State.Distance(unit.Plot, u.Plot), u.Id));
            if (friend is null || State.Distance(friend.Plot, unit.Plot) <= 1) return true;
            int next = State.Neighbors(unit.Plot).Where(p => CanMove(actor, unit.Id, p).Success)
                .OrderBy(p => State.Distance(p, friend.Plot)).ThenBy(p => p).FirstOrDefault(-1);
            if (next >= 0) Move(actor, unit.Id, next);
            return true;
        }
        return false;
    }

    public static void ValidateStrategicSystems(World world)
    {
        foreach (var nation in world.Nations)
        {
            if (nation.LastTributeTurn < 0 || nation.LastTributeTurn > world.Turn ||
                nation.LastIndependenceProposalTurn < 0 || nation.LastIndependenceProposalTurn > world.Turn)
                throw new InvalidDataException("Invalid subject receipt.");
            if (nation.TributeRemainders is null || nation.TributeRemainders.Length != 5 ||
                nation.TributeRemainders.Take(4).Any(r => r is < 0 or >= 20) ||
                nation.TributeRemainders[4] is < 0 or >= 50400)
                throw new InvalidDataException("Invalid tribute precision.");
            if (nation.OverlordId is int ruler && (!world.SystemsEnabled || !ValidPair(world, nation.Id, ruler) ||
                world.Nations[ruler].OverlordId is not null || world.Nations.Any(n => n.OverlordId == nation.Id) ||
                !HasMilitaryAccess(world, nation.Id, ruler) || AreHostile(world, nation.Id, ruler)))
                throw new InvalidDataException("Invalid subjugation oath.");
        }
        if (world.Units.Any(u => u.LastAttritionTurn < 0 || u.LastAttritionTurn > world.Turn))
            throw new InvalidDataException("Invalid attrition receipt.");
    }
}
