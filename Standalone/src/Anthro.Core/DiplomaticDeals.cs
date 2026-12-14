namespace Anthro.Core;

public enum DiplomaticEndeavor { SabotageWork, AssassinateLeader, PromoteDisloyalty, EncourageTrade, SupportEmigration, OpenBorders, TradeMaps }
public enum DealAsset { Gold, Knowledge, Culture, Work, Food, Unit, Tile, Settlement, Technology, Civic, GeographicDivision }
public sealed record DealItem(DealAsset Asset, int Amount = 0, int EntityId = 0, string UnlockId = "", string FeatureId = "");
public enum DealTreatyTerm { Peace, OpenBorders, Alliance, Trade, OurSubmission, TheirSubmission, JoinWar }
public sealed class TreatyDeal
{
    public List<DealItem> Offer { get; set; } = [];
    public List<DealItem> Request { get; set; } = [];
    public bool Peace { get; set; }
    public bool OpenBorders { get; set; }
    public bool Alliance { get; set; }
    public bool Trade { get; set; }
    public bool? SubmitActor { get; set; }
    public int? JoinWarTarget { get; set; }
    public bool JoinWarActor { get; set; }
}

public sealed partial class Campaign
{
    public static string EndeavorName(DiplomaticEndeavor endeavor) => endeavor switch
    {
        DiplomaticEndeavor.SabotageWork => "Sabotage Work",
        DiplomaticEndeavor.AssassinateLeader => "Assassinate Leader",
        DiplomaticEndeavor.PromoteDisloyalty => "Promote Disloyalty",
        DiplomaticEndeavor.EncourageTrade => "Encourage Trade",
        DiplomaticEndeavor.SupportEmigration => "Support Emigration",
        DiplomaticEndeavor.OpenBorders => "Open Borders",
        DiplomaticEndeavor.TradeMaps => "Trade Maps",
        _ => throw new ArgumentOutOfRangeException(nameof(endeavor))
    };

    public static (int Gold, int Culture) EndeavorCost(DiplomaticEndeavor endeavor) => endeavor switch
    {
        DiplomaticEndeavor.AssassinateLeader => (100, 40),
        DiplomaticEndeavor.SabotageWork => (40, 15),
        DiplomaticEndeavor.PromoteDisloyalty => (50, 20),
        DiplomaticEndeavor.EncourageTrade => (25, 5),
        DiplomaticEndeavor.SupportEmigration => (30, 5),
        DiplomaticEndeavor.OpenBorders => (25, 5),
        DiplomaticEndeavor.TradeMaps => (20, 5),
        _ => throw new ArgumentOutOfRangeException(nameof(endeavor))
    };

    public CommandResult CanEndeavor(int actor, int target, DiplomaticEndeavor endeavor)
    {
        if (!State.SystemsEnabled || !CanAct(actor) || !ValidPair(State, actor, target) ||
            !Enum.IsDefined(endeavor) || actor == 0 && !HasMet(State, target) ||
            !LivingNation(actor) || !LivingNation(target))
            return CommandResult.Fail("No diplomatic endeavor is available.");
        var cost = EndeavorCost(endeavor);
        var relation = Relation(State, actor, target);
        if (State.Nations[actor].Gold < cost.Gold || State.Nations[actor].Culture < cost.Culture)
            return CommandResult.Fail($"Requires {cost.Gold} gold and {cost.Culture} culture.");
        if (relation is null && State.Relations.Count >= MaximumRelations)
            return CommandResult.Fail("The diplomatic ledger is full.");
        if (State.Turn < (relation?.NextEndeavorTurn ?? 0))
            return CommandResult.Fail($"Another endeavor is available on turn {relation!.NextEndeavorTurn}.");
        bool positive = CooperativeEndeavor(endeavor);
        if (positive && AreHostile(State, actor, target))
            return CommandResult.Fail("Make peace before offering support.");
        if (endeavor is not (DiplomaticEndeavor.OpenBorders or DiplomaticEndeavor.TradeMaps) &&
            Capital(State, target) is null)
            return CommandResult.Fail("The other people have no settlement to receive this endeavor.");
        if (endeavor == DiplomaticEndeavor.SupportEmigration &&
            (Capital(State, actor) is not { Population: > 1 } ||
             Capital(State, target) is not { Population: < 10000 }))
            return CommandResult.Fail("Emigration needs a household to spare and room at the receiving capital.");
        if (endeavor == DiplomaticEndeavor.SabotageWork && ProductionUnits(Capital(State, target)!) == 0)
            return CommandResult.Fail("There is no accumulated work to sabotage.");
        if (endeavor == DiplomaticEndeavor.AssassinateLeader && State.Nations[target].LeaderVacantUntil > State.Turn)
            return CommandResult.Fail("Their council is already choosing a new leader.");
        if (endeavor == DiplomaticEndeavor.OpenBorders && relation?.MilitaryAccess == true)
            return CommandResult.Fail("Open Borders is already in force.");
        if (endeavor == DiplomaticEndeavor.TradeMaps && KnownPlots(actor).SetEquals(KnownPlots(target)))
            return CommandResult.Fail("Both councils already share the same charts.");
        return CommandResult.Ok($"Commit {cost.Gold} gold and {cost.Culture} culture; covert endeavors may fail and damage relations.");
    }

    public CommandResult UndertakeEndeavor(int actor, int target, DiplomaticEndeavor endeavor)
    {
        var legal = CanEndeavor(actor, target, endeavor);
        if (!legal.Success) return legal;
        var cost = EndeavorCost(endeavor);
        var relation = Relation(State, actor, target);
        if (relation is null) { relation = NewRelation(actor, target); State.Relations.Add(relation); }
        State.Nations[actor].Gold -= cost.Gold;
        State.Nations[actor].Culture -= cost.Culture;
        relation.NextEndeavorTurn = (int)Math.Min(int.MaxValue, (long)State.Turn + 3);
        bool positive = CooperativeEndeavor(endeavor);
        relation.Standing = Math.Clamp(relation.Standing + (positive ? 10 : -20), -100, 100);
        bool success = positive || SystemsHash(State.Seed, actor * 307 + target, State.Turn + (int)endeavor * 37) % 100 < 65;
        if (!success)
        {
            Record($"{State.Nations[actor].Name}: {EndeavorName(endeavor)} fails; the resources are spent.");
            return CommandResult.Fail("The covert endeavor failed. Its resources were spent and relations deteriorated.");
        }
        switch (endeavor)
        {
            case DiplomaticEndeavor.SabotageWork:
                var capital = Capital(State, target)!;
                long remaining = Math.Max(0, ProductionUnits(capital) - 10L * ProductionPrecision);
                capital.Production = (int)(remaining / ProductionPrecision);
                capital.ProductionRemainder = (int)(remaining % ProductionPrecision);
                break;
            case DiplomaticEndeavor.AssassinateLeader:
                State.Nations[target].LeaderVacantUntil = (int)Math.Min(int.MaxValue, (long)State.Turn + 5);
                break;
            case DiplomaticEndeavor.PromoteDisloyalty: Capital(State, target)!.Unrest = 3; break;
            case DiplomaticEndeavor.EncourageTrade:
                relation.EncouragedTradeUntil = (int)Math.Min(int.MaxValue, (long)State.Turn + 10);
                break;
            case DiplomaticEndeavor.SupportEmigration:
                Capital(State, actor)!.Population--;
                Capital(State, target)!.Population++;
                break;
            case DiplomaticEndeavor.OpenBorders: relation.MilitaryAccess = true; break;
            case DiplomaticEndeavor.TradeMaps: ExchangeMaps(actor, target); break;
        }
        Record($"{State.Nations[actor].Name} and {State.Nations[target].Name}: {EndeavorName(endeavor)}.");
        return CommandResult.Ok($"{EndeavorName(endeavor)} succeeds.");
    }

    public CommandResult CanProposeDeal(int actor, int target, TreatyDeal? deal)
    {
        if (!State.SystemsEnabled || !CanAct(actor) || !ValidPair(State, actor, target) ||
            actor == 0 && !HasMet(State, target) || !LivingNation(actor) || !LivingNation(target) ||
            deal is null || deal.Offer is null || deal.Request is null || deal.Offer.Count + deal.Request.Count > 128)
            return CommandResult.Fail("No valid treaty audience is available.");
        var expanded = ExpandGeographicDeal(actor, target, deal, out var resolved, out var geographicTiles);
        return expanded.Success ? CanProposeResolvedDeal(actor, target, resolved, geographicTiles,
            deal.Offer.Concat(deal.Request).Any(i => i.Asset == DealAsset.GeographicDivision)) : expanded;
    }

    public static bool IsDealDivision(MapFeature feature) =>
        feature.Kind is MapFeatureKind.Subregion or MapFeatureKind.Region or MapFeatureKind.Subcontinent or MapFeatureKind.Continent;

    private int[] DealTerritoryOwners()
    {
        var owners = Enumerable.Repeat(-1, State.Tiles.Length).ToArray();
        var distances = Enumerable.Repeat(3, State.Tiles.Length).ToArray();
        foreach (var city in State.Settlements.OrderBy(c => c.Id))
        {
            var nearby = new HashSet<int> { city.Plot };
            foreach (int neighbor in State.Neighbors(city.Plot))
            {
                nearby.Add(neighbor);
                nearby.UnionWith(State.Neighbors(neighbor));
            }
            foreach (int plot in nearby)
            {
                int distance = State.Distance(city.Plot, plot);
                if (distance >= distances[plot]) continue;
                distances[plot] = distance;
                owners[plot] = city.Owner;
            }
        }
        foreach (var claim in State.TileOwners) owners[claim.Key] = claim.Value;
        return owners;
    }

    private CommandResult ExpandGeographicDeal(int actor, int target, TreatyDeal deal,
        out TreatyDeal resolved, out HashSet<int> geographicTiles)
    {
        resolved = new()
        {
            Peace = deal.Peace, OpenBorders = deal.OpenBorders, Alliance = deal.Alliance, Trade = deal.Trade,
            SubmitActor = deal.SubmitActor, JoinWarTarget = deal.JoinWarTarget, JoinWarActor = deal.JoinWarActor
        };
        var tiles = new HashSet<int>();
        geographicTiles = tiles;
        var owners = deal.Offer.Concat(deal.Request).Any(i => i?.Asset == DealAsset.GeographicDivision)
            ? DealTerritoryOwners() : null;
        CommandResult Expand(int donor, List<DealItem> source, List<DealItem> destination)
        {
            var transferredTiles = new HashSet<int>();
            var transferredCities = new HashSet<int>();
            foreach (var item in source)
            {
                if (item is null || item.FeatureId is null ||
                    item.Asset != DealAsset.GeographicDivision && item.FeatureId.Length != 0)
                    return CommandResult.Fail("A treaty asset is invalid.");
                if (item.Asset != DealAsset.GeographicDivision)
                {
                    if (item.Asset == DealAsset.Tile && !transferredTiles.Add(item.EntityId) ||
                        item.Asset == DealAsset.Settlement && !transferredCities.Add(item.EntityId))
                        return CommandResult.Fail("Territorial concessions overlap.");
                    destination.Add(item);
                    continue;
                }
                var matches = State.Features.Where(f => f.Id == item.FeatureId).ToArray();
                if (item.Amount != 0 || item.EntityId != 0 || item.UnlockId != "" || matches.Length != 1 ||
                    !IsDealDivision(matches[0]) || matches[0].Plots.Count == 0 ||
                    matches[0].Plots.Any(p => !State.ValidPlot(p)))
                    return CommandResult.Fail("Choose a geographic division with valid recorded memberships.");
                var membership = matches[0].Plots.ToHashSet();
                var cities = State.Settlements.Where(c => c.Owner == donor && membership.Contains(c.Plot)).ToArray();
                var centers = State.Settlements.Select(c => c.Plot).ToHashSet();
                var owned = membership.Where(p => !centers.Contains(p) && owners![p] == donor).ToArray();
                if (cities.Length + owned.Length == 0)
                    return CommandResult.Fail("This people owns no tiles or settlements in that division.");
                foreach (var city in cities)
                {
                    if (!transferredCities.Add(city.Id)) return CommandResult.Fail("Territorial concessions overlap.");
                    destination.Add(new(DealAsset.Settlement, EntityId: city.Id));
                }
                foreach (int plot in owned)
                {
                    if (!transferredTiles.Add(plot)) return CommandResult.Fail("Territorial concessions overlap.");
                    tiles.Add(plot);
                    destination.Add(new(DealAsset.Tile, EntityId: plot));
                }
            }
            return CommandResult.Ok("Geographic concessions resolved against current ownership.");
        }
        var offer = Expand(actor, deal.Offer, resolved.Offer);
        return offer.Success ? Expand(target, deal.Request, resolved.Request) : offer;
    }

    private CommandResult CanProposeResolvedDeal(int actor, int target, TreatyDeal deal, HashSet<int> geographicTiles, bool geographic)
    {
        var relation = Relation(State, actor, target);
        if (relation is null && State.Relations.Count >= MaximumRelations)
            return CommandResult.Fail("The diplomatic ledger is full.");
        if (State.Turn < (relation?.NextProposalTurn ?? 0))
            return CommandResult.Fail($"Another audience is available on turn {relation!.NextProposalTurn}.");
        if (deal.Peace && !AreHostile(State, actor, target))
            return CommandResult.Fail("Your peoples are already at peace; there is no war to end.");
        if (deal.Peace && (State.Nations[actor].OverlordId is int ourRuler && AreHostile(State, ourRuler, target) ||
            State.Nations[target].OverlordId is int theirRuler && AreHostile(State, theirRuler, actor)))
            return CommandResult.Fail("The overlord must make peace first; this oath still requires war.");
        if (deal.SubmitActor is bool submitActor)
        {
            var submission = CanProposeSubjugation(actor, target, submitActor);
            if (!submission.Success) return submission;
            int subject = submitActor ? actor : target;
            if (!RetainsDealSettlement(subject, actor, target, deal))
                return CommandResult.Fail("A submitting council must retain a settlement after the exchange.");
            int ruler = submitActor ? target : actor;
            if (!RetainsDealSettlement(ruler, actor, target, deal))
                return CommandResult.Fail("The proposed overlord must retain a settlement after the exchange.");
            if (deal.Alliance)
                return CommandResult.Fail("Submission establishes an oath, not an alliance between independent rulers.");
        }
        if (deal.JoinWarTarget is int enemy)
        {
            var war = CanJoinDealWar(actor, target, enemy, deal.JoinWarActor);
            if (!war.Success) return war;
            int needed = (relation is null ? 1 : 0) +
                (Relation(State, deal.JoinWarActor ? actor : target, enemy) is null ? 1 : 0);
            if ((long)State.Relations.Count + needed > MaximumRelations)
                return CommandResult.Fail("The diplomatic ledger has no room for both agreements.");
        }
        if (!deal.Peace && deal.SubmitActor is null && AreHostile(State, actor, target) && (deal.OpenBorders || deal.Alliance || deal.Trade))
            return CommandResult.Fail("Include peace before proposing peaceful agreements.");
        if (deal.OpenBorders && relation?.MilitaryAccess == true || deal.Alliance && relation?.Alliance == true ||
            deal.Trade && relation?.Trade == true)
            return CommandResult.Fail("That agreement is already in force.");
        if (deal.Alliance && (State.Nations[actor].OverlordId == target || State.Nations[target].OverlordId == actor))
            return CommandResult.Fail("Resolve the oath before proposing an alliance.");
        if (deal.Trade && relation?.Trade != true && (Capital(State, actor) is null || Capital(State, target) is null ||
            geographic && (!RetainsDealSettlement(actor, actor, target, deal) || !RetainsDealSettlement(target, actor, target, deal)) ||
            State.Relations.Count(r => r.Trade && (r.Actor == actor || r.Other == actor)) >= TradeRoutesPerNation ||
            State.Relations.Count(r => r.Trade && (r.Actor == target || r.Other == target)) >= TradeRoutesPerNation ||
            State.TradeRoutes.Count >= MaximumTradeRoutes))
            return CommandResult.Fail("Trade requires capitals and free trade routes.");
        if (deal.Offer.Count + deal.Request.Count == 0 && !deal.Peace && !deal.OpenBorders && !deal.Alliance && !deal.Trade &&
            deal.SubmitActor is null && deal.JoinWarTarget is null)
            return CommandResult.Fail("Add an asset or treaty term.");
        var given = ValidateDealItems(actor, target, deal.Offer, geographicTiles);
        if (!given.Success) return given;
        var received = ValidateDealItems(target, actor, deal.Request, geographicTiles);
        if (!received.Success) return received;
        if (deal.JoinWarTarget is not null)
        {
            int joiner = deal.JoinWarActor ? actor : target;
            var departing = CargoManifest(joiner == actor ? deal.Offer : deal.Request).Select(u => u.Id).ToHashSet();
            var arriving = CargoManifest(joiner == actor ? deal.Request : deal.Offer);
            if (!RetainsDealSettlement(joiner, actor, target, deal) &&
                !State.Units.Any(u => u.Owner == joiner && u.Kind == UnitKind.Founder && u.Health > 0 && !departing.Contains(u.Id)) &&
                !arriving.Any(u => u.Kind == UnitKind.Founder && u.Health > 0))
                return CommandResult.Fail("The council joining war must remain a living people after the exchange.");
        }
        foreach (var asset in new[] { DealAsset.Gold, DealAsset.Knowledge, DealAsset.Culture })
        {
            long offer = deal.Offer.Where(i => i.Asset == asset).Sum(i => (long)i.Amount);
            long request = deal.Request.Where(i => i.Asset == asset).Sum(i => (long)i.Amount);
            if (Currency(actor, asset) - offer + request > int.MaxValue ||
                Currency(target, asset) - request + offer > int.MaxValue)
                return CommandResult.Fail("A treasury would overflow.");
        }
        foreach (var item in deal.Offer.Concat(deal.Request).Where(i => i.Asset is DealAsset.Work or DealAsset.Food))
        {
            var destination = Capital(State, deal.Offer.Contains(item) ? target : actor);
            long incoming = (deal.Offer.Contains(item) ? deal.Offer : deal.Request)
                .Where(i => i.Asset == item.Asset).Sum(i => (long)i.Amount);
            if (destination is null || (item.Asset == DealAsset.Work ? destination.Production : destination.Food) + incoming > int.MaxValue)
                return CommandResult.Fail("The receiving capital cannot hold those yields.");
        }
        var units = deal.Offer.Concat(deal.Request).Where(i => i.Asset == DealAsset.Unit).Select(i => i.EntityId).ToHashSet();
        if (State.Units.Any(u => units.Contains(u.Id) && u.TransportId is not null))
            return CommandResult.Fail("Trade the carrier together with its cargo, not a packed unit separately.");
        return CommandResult.Ok("All proposed assets and treaty terms are legal.");
    }

    private bool RetainsDealSettlement(int owner, int actor, int target, TreatyDeal deal)
    {
        var outgoing = owner == actor ? deal.Offer : deal.Request;
        var incoming = owner == actor ? deal.Request : deal.Offer;
        var ceded = outgoing.Where(i => i is not null && i.Asset == DealAsset.Settlement).Select(i => i.EntityId).ToHashSet();
        var acquired = incoming.Where(i => i is not null && i.Asset == DealAsset.Settlement).Select(i => i.EntityId).ToHashSet();
        return State.Settlements.Any(c => c.Owner == owner && !ceded.Contains(c.Id) ||
            c.Owner == (owner == actor ? target : actor) && acquired.Contains(c.Id));
    }

    public CommandResult CanJoinDealWar(int actor, int target, int enemy, bool joinActor)
    {
        if (!State.SystemsEnabled || !CanAct(actor) || !ValidPair(State, actor, target) ||
            !LivingNation(actor) || !LivingNation(target) || actor == 0 && !HasMet(State, target))
            return CommandResult.Fail("No diplomatic audience is available.");
        if (!ValidPair(State, actor, enemy) || !ValidPair(State, target, enemy) ||
            actor == 0 && !HasMet(State, enemy))
            return CommandResult.Fail("Choose a known third people, distinct from both signatories.");
        int joiner = joinActor ? actor : target, partner = joinActor ? target : actor;
        if (!AreHostile(State, partner, enemy))
            return CommandResult.Fail("The other signatory is not fighting this people; choose an ongoing war.");
        return CanDeclareWar(joiner, enemy);
    }

    public CommandResult CanProposeDealTerm(int actor, int target, TreatyDeal deal, DealTreatyTerm term,
        int? enemy = null, bool joinActor = false)
    {
        var candidate = new TreatyDeal
        {
            Offer = [.. deal.Offer], Request = [.. deal.Request],
            Peace = deal.Peace, OpenBorders = deal.OpenBorders, Alliance = deal.Alliance, Trade = deal.Trade,
            SubmitActor = deal.SubmitActor, JoinWarTarget = deal.JoinWarTarget, JoinWarActor = deal.JoinWarActor
        };
        switch (term)
        {
            case DealTreatyTerm.Peace: candidate.Peace = true; break;
            case DealTreatyTerm.OpenBorders: candidate.OpenBorders = true; break;
            case DealTreatyTerm.Alliance: candidate.Alliance = true; break;
            case DealTreatyTerm.Trade: candidate.Trade = true; break;
            case DealTreatyTerm.OurSubmission: candidate.SubmitActor = true; break;
            case DealTreatyTerm.TheirSubmission: candidate.SubmitActor = false; break;
            case DealTreatyTerm.JoinWar:
                if (enemy is null) return CommandResult.Fail("Choose the enemy and which signatory will join an ongoing war.");
                candidate.JoinWarTarget = enemy; candidate.JoinWarActor = joinActor; break;
            default: return CommandResult.Fail("Choose a valid treaty term.");
        }
        return CanProposeDeal(actor, target, candidate);
    }

    private int Currency(int actor, DealAsset asset) => asset switch
    {
        DealAsset.Gold => State.Nations[actor].Gold,
        DealAsset.Knowledge => State.Nations[actor].Science,
        DealAsset.Culture => State.Nations[actor].Culture,
        _ => throw new ArgumentOutOfRangeException(nameof(asset))
    };

    private CommandResult ValidateDealItems(int donor, int recipient, List<DealItem> items, HashSet<int> geographicTiles)
    {
        var identities = new HashSet<(DealAsset, int, string)>();
        var known = State.Nations[recipient].Unlocks.ToHashSet(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (item is null || item.UnlockId is null || !Enum.IsDefined(item.Asset) ||
                !identities.Add((item.Asset, item.EntityId, item.UnlockId)))
                return CommandResult.Fail("A treaty asset is invalid or duplicated.");
            bool valid = item.Asset switch
            {
                DealAsset.Gold or DealAsset.Knowledge or DealAsset.Culture => item.Amount > 0 && item.EntityId == 0 &&
                    item.UnlockId.Length == 0 && item.Amount <= Currency(donor, item.Asset),
                DealAsset.Work or DealAsset.Food => item.Amount > 0 && item.EntityId == 0 && item.UnlockId.Length == 0 &&
                    Capital(State, donor) is { } capital && Capital(State, recipient) is not null &&
                    item.Amount <= (item.Asset == DealAsset.Work ? capital.Production : capital.Food),
                DealAsset.Unit => item.Amount == 0 && item.UnlockId.Length == 0 &&
                    State.Units.Any(u => u.Id == item.EntityId && u.Owner == donor && u.TransportId is null),
                DealAsset.Settlement => item.Amount == 0 && item.UnlockId.Length == 0 &&
                    State.Settlements.Any(c => c.Id == item.EntityId && c.Owner == donor),
                DealAsset.Tile => item.Amount == 0 && item.UnlockId.Length == 0 && State.ValidPlot(item.EntityId) &&
                    (geographicTiles.Contains(item.EntityId) || TerritoryOwner(State, item.EntityId) == donor &&
                    State.Settlements.All(c => c.Plot != item.EntityId && c.ProjectSite?.Plot != item.EntityId &&
                        c.PlacedStructures.All(s => s.Site.Plot != item.EntityId) &&
                        c.ProductionQueue.All(o => o.Site?.Plot != item.EntityId))),
                DealAsset.Technology or DealAsset.Civic => item.Amount == 0 && item.EntityId == 0 &&
                    State.Nations[donor].Unlocks.Contains(item.UnlockId) && !known.Contains(item.UnlockId) &&
                    ProgressionCatalog.Nodes.Any(n => n.Id == item.UnlockId && n.Era <= State.Era &&
                        n.Tree == (item.Asset == DealAsset.Technology ? ProgressionTree.Technology : ProgressionTree.Civic) &&
                        ProgressionCatalog.InScope(State.Nations[recipient], n)),
                _ => false
            };
            if (!valid) return CommandResult.Fail($"The {item.Asset} asset cannot be transferred.");
        }
        known.UnionWith(items.Where(i => i.Asset is DealAsset.Technology or DealAsset.Civic).Select(i => i.UnlockId));
        foreach (var item in items.Where(i => i.Asset is DealAsset.Technology or DealAsset.Civic))
            if (!ProgressionCatalog.RequirementsMet(ProgressionCatalog.Get(item.UnlockId), known))
                return CommandResult.Fail("Include the prerequisites of the requested unlocks.");
        return CommandResult.Ok("The offered assets are legal.");
    }

    private long DealValue(int owner, IEnumerable<DealItem> items) => items.Sum(i => i.Asset switch
    {
        DealAsset.Gold => (long)i.Amount,
        DealAsset.Knowledge or DealAsset.Culture or DealAsset.Food => i.Amount * 2L,
        DealAsset.Work => i.Amount * 4L,
        DealAsset.Unit => State.Units.First(u => u.Id == i.EntityId).Health * 2L,
        DealAsset.Settlement => State.Settlements.First(c => c.Id == i.EntityId).Population * 150L + 200,
        DealAsset.Tile => 30L,
        DealAsset.Technology or DealAsset.Civic => Math.Max(20L, ProgressionCatalog.Get(i.UnlockId).Cost * 2L),
        _ => 0L
    });

    public long DealBalance(int actor, int target, TreatyDeal deal)
    {
        if (deal.Offer.Concat(deal.Request).Any(i => i.Asset == DealAsset.GeographicDivision))
        {
            var expanded = ExpandGeographicDeal(actor, target, deal, out var resolved, out _);
            if (!expanded.Success) return long.MinValue;
            deal = resolved;
        }
        long pressure = deal.Peace && AreHostile(State, actor, target)
            ? Math.Clamp((Strength(actor) - Strength(target)) * 100 / Math.Max(1, Strength(target)), -100, 100) : 0;
        return DealValue(actor, deal.Offer) - DealValue(target, deal.Request) + pressure +
            (Relation(State, actor, target)?.Standing ?? 0) -
            (deal.Alliance && Relation(State, actor, target)?.Alliance != true ? 25 : 0) -
            (deal.OpenBorders && Relation(State, actor, target)?.MilitaryAccess != true ? 10 : 0) +
            (deal.SubmitActor is bool submit ? (submit ? 1 : -1) * (200 + Strength(submit ? actor : target) * 2) : 0) +
            (deal.JoinWarTarget is int enemy ? (deal.JoinWarActor ? 1 : -1) * (50 + Strength(enemy)) : 0);
    }

    public CommandResult ProposeDeal(int actor, int target, TreatyDeal deal)
    {
        var legal = CanProposeDeal(actor, target, deal);
        if (!legal.Success) return legal;
        bool geographic = deal.Offer.Concat(deal.Request).Any(i => i.Asset == DealAsset.GeographicDivision);
        ExpandGeographicDeal(actor, target, deal, out var resolved, out _);
        deal = resolved;
        var relation = Relation(State, actor, target);
        if (relation is null) { relation = NewRelation(actor, target); State.Relations.Add(relation); }
        relation.LastProposalTurn = State.Turn;
        relation.NextProposalTurn = (int)Math.Min(int.MaxValue, (long)State.Turn + ProposalCooldown);
        relation.LastAccepted = DealBalance(actor, target, deal) >= 0;
        if (!relation.LastAccepted)
        {
            Record($"{State.Nations[target].Name} decline the proposed treaty terms.");
            return CommandResult.Fail("The terms were declined; no assets changed hands.");
        }
        // Resolve both sides against the pre-transfer owners before applying any ownership changes.
        var fromCity = Capital(State, actor);
        var toCity = Capital(State, target);
        var offerUnits = CargoManifest(deal.Offer);
        var requestedUnits = CargoManifest(deal.Request);
        // Changing a center's owner must not silently cede its land outside the selected division.
        var territorialOwners = geographic ? DealTerritoryOwners() : null;
        if (territorialOwners is not null)
        {
            foreach (var item in deal.Offer.Where(i => i.Asset == DealAsset.Tile)) territorialOwners[item.EntityId] = target;
            foreach (var item in deal.Request.Where(i => i.Asset == DealAsset.Tile)) territorialOwners[item.EntityId] = actor;
        }
        foreach (var asset in new[] { DealAsset.Gold, DealAsset.Knowledge, DealAsset.Culture })
        {
            long offered = deal.Offer.Where(i => i.Asset == asset).Sum(i => (long)i.Amount);
            long requested = deal.Request.Where(i => i.Asset == asset).Sum(i => (long)i.Amount);
            int ours = checked((int)(Currency(actor, asset) - offered + requested));
            int theirs = checked((int)(Currency(target, asset) - requested + offered));
            if (asset == DealAsset.Gold) { State.Nations[actor].Gold = ours; State.Nations[target].Gold = theirs; }
            else if (asset == DealAsset.Knowledge) { State.Nations[actor].Science = ours; State.Nations[target].Science = theirs; }
            else { State.Nations[actor].Culture = ours; State.Nations[target].Culture = theirs; }
        }
        TransferDeal(actor, target, deal.Offer, fromCity, toCity, offerUnits);
        TransferDeal(target, actor, deal.Request, toCity, fromCity, requestedUnits);
        if (territorialOwners is not null)
        {
            var centers = State.Settlements.Select(c => c.Plot).ToHashSet();
            var currentOwners = DealTerritoryOwners();
            for (int plot = 0; plot < territorialOwners.Length; plot++)
                if (!centers.Contains(plot) && territorialOwners[plot] >= 0 &&
                    currentOwners[plot] != territorialOwners[plot])
                    State.TileOwners[plot] = territorialOwners[plot];
        }
        ReconcileConstructionSites();
        if (deal.Peace || deal.OpenBorders || deal.Alliance || deal.Trade) relation.Peace = true;
        if (deal.OpenBorders) relation.MilitaryAccess = true;
        if (deal.Alliance) relation.Alliance = true;
        if (deal.Trade) relation.Trade = true;
        if (deal.SubmitActor is bool submit)
        {
            int subject = submit ? actor : target;
            State.Nations[subject].OverlordId = submit ? target : actor;
            State.Nations[subject].LastTributeTurn = State.Turn;
            relation.Peace = relation.MilitaryAccess = true;
        }
        if (deal.JoinWarTarget is int enemy)
        {
            int joiner = deal.JoinWarActor ? actor : target;
            var war = Relation(State, joiner, enemy);
            if (war is null) { war = NewRelation(joiner, enemy); State.Relations.Add(war); }
            war.Peace = war.Alliance = war.Trade = war.MilitaryAccess = false;
            war.LastChangedTurn = State.Turn;
        }
        relation.LastChangedTurn = State.Turn;
        RefreshPeopleNames();
        ReconcileSubjectWars();
        RefreshTradeRoutes();
        RefreshExploration();
        Record($"{State.Nations[actor].Name} and {State.Nations[target].Name} conclude a negotiated treaty.");
        return CommandResult.Ok("The treaty is accepted; all agreed assets are transferred.");
    }

    private List<Unit> CargoManifest(IEnumerable<DealItem> items)
    {
        var ids = items.Where(i => i.Asset == DealAsset.Unit).Select(i => i.EntityId).ToHashSet();
        bool changed;
        do
        {
            changed = false;
            foreach (var unit in State.Units)
                if (unit.TransportId is int carrier && ids.Contains(carrier)) changed |= ids.Add(unit.Id);
        } while (changed);
        return State.Units.Where(u => ids.Contains(u.Id)).ToList();
    }

    private void TransferDeal(int donor, int recipient, IEnumerable<DealItem> items,
        Settlement? fromCity, Settlement? toCity, List<Unit> units)
    {
        foreach (var unit in units) { unit.Owner = recipient; unit.Moves = 0; unit.TargetPlot = -1; }
        foreach (var item in items)
            switch (item.Asset)
            {
                case DealAsset.Gold:
                case DealAsset.Knowledge:
                case DealAsset.Culture:
                    break;
                case DealAsset.Food: fromCity!.Food -= item.Amount; toCity!.Food += item.Amount; break;
                case DealAsset.Work: fromCity!.Production -= item.Amount; toCity!.Production += item.Amount; break;
                case DealAsset.Settlement:
                    var city = State.Settlements.First(c => c.Id == item.EntityId);
                    city.Owner = recipient;
                    city.Project = Project.None;
                    city.ProjectStructureId = city.ProjectCivilizationId = city.ProjectEquipmentId = city.ProjectUnitTypeId = "";
                    city.ProjectSite = null;
                    city.ProductionQueue.Clear();
                    city.Unrest = 0;
                    break;
                case DealAsset.Tile: State.TileOwners[item.EntityId] = recipient; break;
                case DealAsset.Technology:
                case DealAsset.Civic:
                    var nation = State.Nations[recipient];
                    if (!nation.Unlocks.Contains(ProgressionMarker)) nation.Unlocks.Add(ProgressionMarker);
                    nation.Unlocks.Add(item.UnlockId);
                    if (nation.TechResearch == item.UnlockId) nation.TechResearch = "";
                    if (nation.CivicResearch == item.UnlockId) nation.CivicResearch = "";
                    break;
            }
    }

    internal static void ValidateDiplomaticDeals(World world)
    {
        ValidateDiplomaticProposals(world);
        if (world.Nations.Any(n => n.LeaderVacantUntil < 0) ||
            world.Relations.Any(r => r.Standing is < -100 or > 100 || r.NextEndeavorTurn < 0 || r.EncouragedTradeUntil < 0))
            throw new InvalidDataException("Invalid diplomatic endeavor state.");
    }
}
