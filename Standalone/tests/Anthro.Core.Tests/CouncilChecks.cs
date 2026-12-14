using Anthro.Core;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class CouncilChecks
{
    public static void Run(Action<bool, string> check)
    {
        Campaign Fixture(int seed = 7241)
        {
            var c = Campaign.Create(seed);
            c.State.SystemsEnabled = true;
            c.State.DefaultPeace = true;
            c.State.Explored = new byte[(c.State.Tiles.Length + 7) / 8];
            foreach (var tile in c.State.Tiles) tile.Terrain = Terrain.Grass;
            c.State.Settlements[1].Plot = 5 * c.State.Width + 6;
            c.State.Units.RemoveAll(u => u.Owner == 1);
            return c;
        }
        string Snapshot(Campaign c) => JsonSerializer.Serialize(c.State);
        Campaign DealFixture()
        {
            var game = Campaign.Create(7241, players: 3);
            game.State.SystemsEnabled = true;
            game.State.DefaultPeace = true;
            game.State.Explored = new byte[(game.State.Tiles.Length + 7) / 8];
            game.State.MetNations.AddRange([1, 2]);
            game.State.Nations[0].Gold = 10000;
            foreach (var nation in game.State.Nations)
                game.State.Settlements.Add(new Settlement
                    { Id = game.State.NextId++, Owner = nation.Id, Plot = nation.HomelandPlot, Name = $"Council Hearth {nation.Id}" });
            return game;
        }
        void War(Campaign game, int a, int b) => game.State.Relations.Add(new DiplomaticRelation
            { Actor = Math.Min(a, b), Other = Math.Max(a, b), Peace = false });
        var peacefulDeal = DealFixture();
        var legacyDeal = JsonSerializer.Deserialize<TreatyDeal>("{}")!;
        check(legacyDeal.SubmitActor is null && legacyDeal.JoinWarTarget is null && !legacyDeal.JoinWarActor,
            "Older treaty payloads omit new optional oath and war terms safely.");
        var invalidPeace = new TreatyDeal { Peace = true, Offer = [new(DealAsset.Gold, 100)] };
        string dealBefore = Snapshot(peacefulDeal);
        check(!peacefulDeal.CanProposeDeal(0, 1, invalidPeace).Success &&
            !peacefulDeal.ProposeDeal(0, 1, invalidPeace).Success && Snapshot(peacefulDeal) == dealBefore,
            "Peace at peace is disabled and rejected atomically, even with a concession.");
        check(!peacefulDeal.ProposeTreaty(0, 1, DiplomaticTreaty.Peace).Success &&
            Snapshot(peacefulDeal) == dealBefore,
            "The direct peace command cannot bypass the ongoing-war requirement.");
        var negotiatedPeace = DealFixture();
        War(negotiatedPeace, 0, 1);
        int otherGold = negotiatedPeace.State.Nations[1].Gold;
        var peaceOffer = new TreatyDeal { Peace = true, OpenBorders = true, Offer = [new(DealAsset.Gold, 1000)] };
        check(negotiatedPeace.ProposeDeal(0, 1, peaceOffer).Success &&
            !Campaign.AreHostile(negotiatedPeace.State, 0, 1) &&
            Campaign.HasMilitaryAccess(negotiatedPeace.State, 0, 1) &&
            negotiatedPeace.State.Nations[0].Gold == 9000 &&
            negotiatedPeace.State.Nations[1].Gold == otherGold + 1000,
            "Negotiated peace ends an actual war and applies its passage and concessions together.");
        var stalePeace = DealFixture();
        War(stalePeace, 0, 1);
        check(stalePeace.CanProposeDeal(0, 1, peaceOffer).Success, "War makes peace terms initially legal.");
        stalePeace.State.Relations.Single().Peace = true;
        dealBefore = Snapshot(stalePeace);
        check(!stalePeace.ProposeDeal(0, 1, peaceOffer).Success && Snapshot(stalePeace) == dealBefore,
            "Application revalidates stale peace terms before any treasury transfer or cooldown change.");

        var submission = DealFixture();
        var demandSubmission = new TreatyDeal { SubmitActor = false };
        check(submission.CanProposeDeal(0, 1, demandSubmission).Success &&
            submission.DealBalance(0, 1, demandSubmission) < 0 &&
            !submission.ProposeDeal(0, 1, demandSubmission).Success &&
            submission.State.Nations[1].OverlordId is null,
            "Legal submission is a costly obligation, never a free forced oath.");
        submission = DealFixture();
        demandSubmission.Offer.Add(new(DealAsset.Gold, 5000));
        check(submission.ProposeDeal(0, 1, demandSubmission).Success &&
            submission.State.Nations[1].OverlordId == 0 &&
            Campaign.HasMilitaryAccess(submission.State, 0, 1) &&
            !Campaign.AreHostile(submission.State, 0, 1),
            "Sufficient negotiated concessions establish their submission, peace and mutual passage.");
        var ourSubmission = DealFixture();
        check(ourSubmission.ProposeDeal(0, 1, new TreatyDeal { SubmitActor = true }).Success &&
            ourSubmission.State.Nations[0].OverlordId == 1,
            "Our voluntary submission makes the other signatory overlord without transferring ownership.");
        var hierarchy = DealFixture();
        hierarchy.State.Nations[2].OverlordId = 1;
        dealBefore = Snapshot(hierarchy);
        check(!hierarchy.ProposeDeal(0, 1, demandSubmission).Success && Snapshot(hierarchy) == dealBefore,
            "A ruler with subjects cannot submit and create a nested hierarchy.");
        hierarchy = DealFixture();
        hierarchy.State.Nations[0].OverlordId = 1;
        dealBefore = Snapshot(hierarchy);
        check(!hierarchy.ProposeDeal(0, 1, demandSubmission).Success && Snapshot(hierarchy) == dealBefore,
            "Submission cannot reverse an existing oath into a cycle.");
        var landlessOath = DealFixture();
        var homeId = landlessOath.State.Settlements.Single(s => s.Owner == 0).Id;
        dealBefore = Snapshot(landlessOath);
        check(!landlessOath.ProposeDeal(0, 1, new TreatyDeal
            { SubmitActor = true, Offer = [new(DealAsset.Settlement, EntityId: homeId)] }).Success &&
            Snapshot(landlessOath) == dealBefore,
            "Submission cannot evade the retained-settlement rule through simultaneous concessions.");

        var joins = DealFixture();
        var joinOffer = new TreatyDeal
            { JoinWarTarget = 2, JoinWarActor = false, Offer = [new(DealAsset.Gold, 5000)] };
        dealBefore = Snapshot(joins);
        check(!joins.ProposeDeal(0, 1, joinOffer).Success && Snapshot(joins) == dealBefore,
            "Joining a nonexistent third-party war is rejected before transfers.");
        War(joins, 0, 2);
        check(!joins.CanJoinDealWar(0, 1, 1, false).Success &&
            !joins.CanJoinDealWar(0, 1, 2, true).Success,
            "A war covenant requires a distinct third party and a signatory not already fighting.");
        check(joins.DealBalance(0, 1, new TreatyDeal { JoinWarTarget = 2 }) <
            joins.DealBalance(0, 1, new TreatyDeal { Offer = [new(DealAsset.Gold, 1)] }),
            "The other council values its requested entry into war as a military burden.");
        check(joins.ProposeDeal(0, 1, joinOffer).Success &&
            Campaign.AreHostile(joins.State, 0, 2) && Campaign.AreHostile(joins.State, 1, 2) &&
            !Campaign.AreHostile(joins.State, 0, 1) && joins.State.Nations[0].Gold == 5000,
            "Their accepted entry declares war only against the named enemy and pays the concession.");
        var ourJoin = DealFixture();
        War(ourJoin, 1, 2);
        check(ourJoin.ProposeDeal(0, 1, new TreatyDeal { JoinWarTarget = 2, JoinWarActor = true }).Success &&
            Campaign.AreHostile(ourJoin.State, 0, 2),
            "The war covenant also supports offering our entry into their ongoing war.");
        var illegalJoin = DealFixture();
        War(illegalJoin, 0, 2);
        illegalJoin.State.Relations.Add(new DiplomaticRelation { Actor = 1, Other = 2, Peace = true, Alliance = true });
        dealBefore = Snapshot(illegalJoin);
        check(!illegalJoin.ProposeDeal(0, 1, joinOffer).Success && Snapshot(illegalJoin) == dealBefore,
            "An alliance with the named enemy disables a war covenant atomically.");
        illegalJoin.State.Relations.RemoveAt(1);
        illegalJoin.State.Nations[1].OverlordId = 2;
        dealBefore = Snapshot(illegalJoin);
        check(!illegalJoin.ProposeDeal(0, 1, joinOffer).Success && Snapshot(illegalJoin) == dealBefore,
            "A subject cannot promise to join a war against its overlord.");
        var staleWar = DealFixture();
        War(staleWar, 0, 2);
        check(staleWar.CanProposeDeal(0, 1, joinOffer).Success,
            "An ongoing war makes a third-party covenant initially legal.");
        staleWar.State.Relations.Single().Peace = true;
        dealBefore = Snapshot(staleWar);
        check(!staleWar.ProposeDeal(0, 1, joinOffer).Success && Snapshot(staleWar) == dealBefore,
            "A war ending before ratification invalidates the whole covenant before transfers.");
        var subjectPeace = DealFixture();
        subjectPeace.State.Nations[0].OverlordId = 2;
        War(subjectPeace, 0, 1);
        War(subjectPeace, 1, 2);
        dealBefore = Snapshot(subjectPeace);
        check(!subjectPeace.ProposeDeal(0, 1, peaceOffer).Success && Snapshot(subjectPeace) == dealBefore,
            "A subject cannot negotiate peace that its ongoing overlord war would immediately undo.");

        Campaign GeographicFixture(int donor)
        {
            var game = DealFixture();
            var city = game.State.Settlements.Single(s => s.Owner == donor);
            int claim = game.State.Neighbors(city.Plot).First(p => game.State.Settlements.All(s => s.Plot != p));
            game.State.TileOwners[claim] = donor;
            int ocean = Enumerable.Range(0, game.State.Tiles.Length)
                .First(p => Campaign.TerritoryOwner(game.State, p) < 0 && game.State.Units.All(u => u.Plot != p));
            game.State.Tiles[ocean].Terrain = Terrain.Ocean;
            int foreignCenter = game.State.Settlements.Single(s => s.Owner == 2).Plot;
            game.State.Features.Clear();
            string parent = "";
            foreach (var kind in new[] { MapFeatureKind.Continent, MapFeatureKind.Subcontinent, MapFeatureKind.Region, MapFeatureKind.Subregion })
            {
                game.State.Features.Add(new MapFeature { Id = $"cession-{kind}", ParentId = parent,
                    Name = $"Cession {kind}", Kind = kind, Plot = city.Plot, Plots = [city.Plot, claim, ocean, foreignCenter] });
                parent = $"cession-{kind}";
            }
            var remainder = Enumerable.Range(0, game.State.Tiles.Length)
                .Except(game.State.Features[0].Plots).ToList();
            parent = "";
            foreach (var kind in new[] { MapFeatureKind.Continent, MapFeatureKind.Subcontinent, MapFeatureKind.Region, MapFeatureKind.Subregion })
            {
                game.State.Features.Add(new MapFeature { Id = $"remainder-{kind}", ParentId = parent,
                    Name = $"Remainder {kind}", Kind = kind, Plot = remainder[0], Plots = [.. remainder] });
                parent = $"remainder-{kind}";
            }
            return game;
        }
        foreach (var kind in new[] { MapFeatureKind.Subregion, MapFeatureKind.Region, MapFeatureKind.Subcontinent, MapFeatureKind.Continent })
        {
            var geography = GeographicFixture(1);
            var feature = geography.State.Features.Single(f => f.Id == $"cession-{kind}");
            var city = geography.State.Settlements.Single(s => s.Owner == 1);
            string unitsBefore = JsonSerializer.Serialize(geography.State.Units);
            int[] ownersBefore = Enumerable.Range(0, geography.State.Tiles.Length)
                .Select(p => Campaign.TerritoryOwner(geography.State, p)).ToArray();
            var cession = new TreatyDeal { Request = [new(DealAsset.GeographicDivision, FeatureId: feature.Id)] };
            check(geography.CanProposeDeal(0, 1, cession).Success &&
                geography.DealBalance(0, 1, cession) < 0 &&
                !geography.ProposeDeal(0, 1, cession).Success &&
                city.Owner == 1 && JsonSerializer.Serialize(geography.State.Units) == unitsBefore &&
                ownersBefore.SequenceEqual(Enumerable.Range(0, ownersBefore.Length).Select(p => Campaign.TerritoryOwner(geography.State, p))),
                $"A legal {kind} demand can be refused without transferring land, centers or units.");
            geography.State.Turn += 5;
            cession.Offer.Add(new(DealAsset.Gold, 10000));
            check(geography.ProposeDeal(0, 1, cession).Success && city.Owner == 0 &&
                JsonSerializer.Serialize(geography.State.Units) == unitsBefore &&
                Enumerable.Range(0, ownersBefore.Length).All(p => Campaign.TerritoryOwner(geography.State, p) ==
                    (feature.Plots.Contains(p) && ownersBefore[p] == 1 ? 0 : ownersBefore[p])),
                $"Accepted {kind} cession transfers every owned member, preserving outside land, foreign centers, unowned ocean and units.");
        }
        var geographicOffer = GeographicFixture(0);
        var offeredRegion = geographicOffer.State.Features.Single(f => f.Id == "cession-Region");
        check(geographicOffer.ProposeDeal(0, 1, new() { Offer = [new(DealAsset.GeographicDivision, FeatureId: offeredRegion.Id)] }).Success &&
            geographicOffer.State.Settlements.Single(s => s.Plot == offeredRegion.Plot).Owner == 1,
            "Geographic concessions support offering our holdings as well as requesting theirs.");
        var largeCession = GeographicFixture(0);
        var largeRegion = largeCession.State.Features.Single(f => f.Id == "remainder-Region");
        var manyClaims = largeRegion.Plots.Where(p => largeCession.State.Settlements.All(s => s.Plot != p)).Take(140).ToArray();
        foreach (int plot in manyClaims) largeCession.State.TileOwners[plot] = 0;
        check(largeCession.ProposeDeal(0, 1, new() { Offer = [new(DealAsset.GeographicDivision, FeatureId: largeRegion.Id)] }).Success &&
            manyClaims.All(p => Campaign.TerritoryOwner(largeCession.State, p) == 1),
            "One geographic term cedes more than 128 owned members without truncating to the draft-item limit.");
        var reciprocalCession = GeographicFixture(0);
        int otherCenter = reciprocalCession.State.Settlements.Single(s => s.Owner == 1).Plot;
        reciprocalCession.State.Features.Single(f => f.Id == "cession-Region").Plots.Add(otherCenter);
        var signatories = reciprocalCession.State.Settlements.Where(s => s.Owner is 0 or 1).Select(s => (s.Id, s.Owner)).ToArray();
        check(reciprocalCession.ProposeDeal(0, 1, new()
        {
            Offer = [new(DealAsset.GeographicDivision, FeatureId: "cession-Region"), new(DealAsset.Gold, 10000)],
            Request = [new(DealAsset.GeographicDivision, FeatureId: "cession-Region")]
        }).Success && signatories.All(s => reciprocalCession.State.Settlements.Single(c => c.Id == s.Id).Owner == 1 - s.Owner),
            "Both sides of a geographic exchange resolve their holdings before either center changes ownership.");
        string geographicSave = Path.Combine(Directory.GetCurrentDirectory(), $"anthro-cession-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Write(geographicOffer, geographicSave);
            var restored = SaveGame.Read(geographicSave);
            check(geographicOffer.State.TileOwners.OrderBy(p => p.Key).SequenceEqual(restored.State.TileOwners.OrderBy(p => p.Key)) &&
                geographicOffer.State.Settlements.Select(s => (s.Id, s.Owner)).SequenceEqual(restored.State.Settlements.Select(s => (s.Id, s.Owner))),
                "Geographic cessions persist through the existing save ownership schema without deal-state migration.");
        }
        finally
        {
            if (File.Exists(geographicSave)) File.Delete(geographicSave);
            if (File.Exists(geographicSave + ".bak")) File.Delete(geographicSave + ".bak");
        }
        var geographicInvalid = GeographicFixture(0);
        var divisionItem = new DealItem(DealAsset.GeographicDivision, FeatureId: "cession-Region");
        dealBefore = Snapshot(geographicInvalid);
        foreach (var invalid in new[]
        {
            new TreatyDeal { Offer = [divisionItem, new(DealAsset.GeographicDivision, FeatureId: "cession-Subregion")] },
            new TreatyDeal { Offer = [divisionItem, new(DealAsset.Settlement, EntityId: geographicInvalid.State.Settlements.Single(s => s.Owner == 0).Id)] },
            new TreatyDeal { Offer = [new(DealAsset.GeographicDivision, FeatureId: "missing")] },
            new TreatyDeal { Offer = [new(DealAsset.GeographicDivision, Amount: 1, FeatureId: "cession-Region")] },
            new TreatyDeal { SubmitActor = true, Offer = [divisionItem] }
        })
            check(!geographicInvalid.ProposeDeal(0, 1, invalid).Success && Snapshot(geographicInvalid) == dealBefore,
                "Overlapping, missing and landless-submission geographic terms reject the entire deal before mutations.");
        var staleGeography = GeographicFixture(1);
        var staleDivision = staleGeography.State.Features.Single(f => f.Id == "cession-Region");
        var staleCession = new TreatyDeal { Offer = [new(DealAsset.Gold, 10000)],
            Request = [new(DealAsset.GeographicDivision, FeatureId: staleDivision.Id)] };
        check(staleGeography.CanProposeDeal(0, 1, staleCession).Success, "A geographic cession is initially legal.");
        staleGeography.State.Settlements.Single(s => s.Owner == 1).Owner = 2;
        foreach (int plot in staleDivision.Plots.Where(p => staleGeography.State.TileOwners.ContainsKey(p)))
            staleGeography.State.TileOwners[plot] = 2;
        dealBefore = Snapshot(staleGeography);
        check(!staleGeography.ProposeDeal(0, 1, staleCession).Success && Snapshot(staleGeography) == dealBefore,
            "Geographic ownership is revalidated at ratification; an empty stale cession spends nothing.");
        var geographicPayload = JsonSerializer.Deserialize<TreatyDeal>(JsonSerializer.Serialize(staleCession))!;
        check(geographicPayload.Request.Single().FeatureId == staleDivision.Id &&
            JsonSerializer.Deserialize<DealItem>("{\"Asset\":7,\"EntityId\":42}") is { Asset: DealAsset.Settlement, FeatureId: "" },
            "Geographic feature identifiers round-trip while old numeric treaty assets retain their meaning and empty feature defaults.");

        var c = Fixture();
        check(!Campaign.AreHostile(c.State, 0, 1) && c.State.Relations.Count == 0,
            "Default peace requires no quadratic pairwise treaty allocation.");
        var guard = c.State.Units.Single();
        guard.Plot = 5 * c.State.Width + 4;
        int border = 5 * c.State.Width + 5;
        string before = Snapshot(c);
        check(!c.Move(0, guard.Id, border).Success && Snapshot(c) == before,
            "Closed peaceful borders reject entry atomically.");
        check(!c.ProposeTreaty(0, 1, DiplomaticTreaty.OpenBorders).Success && Snapshot(c) == before,
            "An unmet people cannot receive a diplomatic proposal.");
        guard.Plot = 5 * c.State.Width + 3;
        c.RefreshExploration();
        check(!Campaign.HasMet(c.State, 1), "An unseen distant hold is not a diplomatic contact.");
        guard.Plot = border;
        c.RefreshExploration();
        check(Campaign.HasMet(c.State, 1), "Seeing a foreign hold establishes contact.");
        guard.Plot = 0;
        c.RefreshExploration();
        check(Campaign.HasMet(c.State, 1), "Contact persists after the foreign hold leaves sight.");
        var passing = Fixture();
        passing.State.Units.Single().Plot = 100;
        var visitor = new Unit { Id = passing.State.NextId++, Owner = 1, Plot = 101 };
        passing.State.Units.Add(visitor);
        passing.State.ActivePlayer = 1;
        check(passing.Move(1, visitor.Id, 102).Success && Campaign.HasMet(passing.State, 1),
            "Foreign companies passing through your sight establish contact during their own turn.");

        Campaign? accepted = null;
        bool refused = false;
        for (int seed = 0; seed < 32; seed++)
        {
            var attempt = Fixture(seed);
            attempt.State.MetNations.Add(1);
            if (attempt.ProposeTreaty(0, 1, DiplomaticTreaty.OpenBorders).Success) accepted ??= attempt;
            else refused = true;
        }
        check(accepted is not null && refused, "Open Borders has real deterministic acceptance and refusal.");
        var treaty = accepted ?? throw new Exception("No accepted border fixture.");
        var traveler = treaty.State.Units.Single();
        traveler.Plot = 5 * treaty.State.Width + 4;
        check(treaty.Move(0, traveler.Id, border).Success && traveler.Health == 100,
            "Accepted Open Borders allows peaceful passage without combat.");
        check(treaty.ProposeTreaty(0, 1, DiplomaticTreaty.War).Success &&
            !Campaign.HasMilitaryAccess(treaty.State, 0, 1) &&
            Campaign.CanEnterTerritory(treaty.State, 0, border),
            "War revokes Open Borders but permits invasion.");

        var landing = Fixture();
        landing.State.Units.Clear();
        int sea = 6 * landing.State.Width + 5;
        landing.State.Tiles[sea].Terrain = Terrain.Coast;
        var shipType = UnitRoster.Get("roster-10-0-0");
        var ship = new Unit { Id = landing.State.NextId++, Owner = 0, Plot = sea,
            TypeId = shipType.Id, Kind = shipType.LegacyKind, Moves = shipType.Movement };
        var founder = new Unit { Id = landing.State.NextId++, Owner = 0, Plot = border, Kind = UnitKind.Founder };
        landing.State.Units.AddRange([ship, founder]);
        check(landing.LoadUnit(0, founder.Id, ship.Id).Success, "A naval hull boards a nearby Founder.");
        before = Snapshot(landing);
        check(!landing.UnloadUnit(0, founder.Id, border).Success && Snapshot(landing) == before,
            "Unboarding cannot bypass closed peaceful borders.");
        landing.State.Relations.Add(new DiplomaticRelation { Actor = 0, Other = 1, Peace = true, MilitaryAccess = true });
        check(landing.UnloadUnit(0, founder.Id, border).Success && founder.TransportId is null,
            "Open Borders permits legal unboarding.");
        check(Campaign.EstimatedPopulation(landing.State, 0) == 4000,
            "Population includes owned settlements and every unit, not foreign peoples.");
        var home = landing.State.Settlements.Single(s => s.Owner == 0);
        home.Food = 5;
        founder.Health = 50;
        check(Campaign.EstimatedPopulation(landing.State, 0) == 4000,
            "Food-driven growth and unit health both affect the population estimate.");
        founder.Health = 100;
        home.Food = 0;
        string path = Path.Combine(Directory.GetCurrentDirectory(), $"anthro-council-{Guid.NewGuid():N}.json");
        landing.RefreshExploration();
        try
        {
            ship.Moves = 2;
            founder.Moves = 2;
            check(landing.LoadUnit(0, founder.Id, ship.Id).Success, "Population cargo can board again through lawful borders.");
            SaveGame.Write(landing, path);
            var loaded = SaveGame.Read(path);
            check(loaded.State.DefaultPeace && Campaign.HasMet(loaded.State, 1) &&
                Campaign.HasMilitaryAccess(loaded.State, 0, 1),
                "Peace, discovered peoples and Open Borders persist through save/load.");
            check(loaded.State.Units.Single(u => u.Id == founder.Id).EmbarkedPlot == sea,
                "Naval voyage origins persist through save/load.");
            check(loaded.State.Units.Single(u => u.Id == founder.Id).EmbarkedLandPlot == border,
                "Saved voyages retain the passenger's actual departure land tile.");
            var envelope = JsonNode.Parse(File.ReadAllText(path))!;
            foreach (var world in new[] { envelope["State"]! }.Concat(envelope["History"]!.AsArray().Select(n => n!)))
            {
                world.AsObject().Remove("MetNations");
                world.AsObject().Remove("DefaultPeace");
                foreach (var unit in world["Units"]!.AsArray())
                    unit!.AsObject().Remove("EmbarkedLandPlot");
            }
            File.WriteAllText(path, envelope.ToJsonString());
            var legacy = SaveGame.Read(path);
            check(!legacy.State.DefaultPeace && Campaign.HasMet(legacy.State, 1),
                "Legacy saves preserve their default while reconstructing contacts from existing treaties.");
            check(legacy.State.Units.Single(u => u.Id == founder.Id).EmbarkedLandPlot == -1,
                "Older voyage saves remain valid without an explicit departure land tile.");
            foreach (var world in new[] { envelope["State"]! }.Concat(envelope["History"]!.AsArray().Select(n => n!)))
                foreach (var settlement in world["Settlements"]!.AsArray())
                    settlement!["Name"] = "Same Name";
            File.WriteAllText(path, envelope.ToJsonString());
            var renamed = SaveGame.Read(path);
            check(renamed.State.Settlements.Select(s => s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() ==
                renamed.State.Settlements.Count, "Loading repairs duplicate legacy settlement names globally.");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
        }

        var ai = Campaign.Create(31, players: 3);
        foreach (var tile in ai.State.Tiles) tile.Terrain = Terrain.Grass;
        ai.State.Nations[1].Gold = 10000;
        ai.State.Settlements.Clear();
        ai.State.Settlements.Add(new Settlement { Id = ai.State.NextId++, Owner = 1, Plot = 6 * ai.State.Width + 15, Name = "Ai Hearth" });
        for (int turn = 0; turn < 18; turn++) TurnOrders.End(ai);
        check(ai.State.Settlements.Count(s => s.Owner == 1) == 3,
            "AI commissions Founders and establishes its legal settlement capacity promptly.");
        Campaign ExpansionFixture()
        {
            var expansion = Campaign.Create(31);
            expansion.State.DefaultPeace = true;
            foreach (var tile in expansion.State.Tiles) tile.Terrain = Terrain.Grass;
            expansion.State.Nations[1].Gold = 10000;
            expansion.State.Settlements[1].Production = 1;
            return expansion;
        }
        var priority = ExpansionFixture();
        TurnOrders.End(priority);
        check(priority.State.Units.Count(u => u.Owner == 1 && u.Kind == UnitKind.Founder) == 1,
            "AI redirects unfinished military work and commissions a Founder immediately when expansion is possible.");
        var pipeline = ExpansionFixture();
        pipeline.State.Units.Add(new Unit { Id = pipeline.State.NextId++, Owner = 1,
            Plot = pipeline.State.Settlements[1].Plot + 8, Kind = UnitKind.Founder, Moves = 0 });
        TurnOrders.End(pipeline);
        check(pipeline.State.Units.Count(u => u.Owner == 1 && u.Kind == UnitKind.Founder) == 2,
            "An existing traveling Founder does not block recruitment for the remaining legal settlement slot.");

        var wander = Campaign.Create(31);
        var again = Campaign.Create(31);
        var visited = new HashSet<int>();
        foreach (var game in new[] { wander, again })
        {
            game.State.DefaultPeace = true;
            foreach (var tile in game.State.Tiles) tile.Terrain = Terrain.Grass;
            game.State.Settlements.Clear();
            game.State.Units.RemoveAll(u => u.Owner == 0);
        }
        for (int turn = 0; turn < 12; turn++)
        {
            TurnOrders.End(wander);
            TurnOrders.End(again);
            visited.Add(wander.State.Units.Single().Plot);
        }
        check(visited.Count >= 4 && Snapshot(wander) == Snapshot(again),
            "Peaceful AI explores varied directions reproducibly for the same seed.");

        var navy = Campaign.Create(31);
        foreach (var tile in navy.State.Tiles) tile.Terrain = Terrain.Grass;
        navy.State.Units.RemoveAll(u => u.Owner == 1);
        var harbor = navy.State.Settlements[1];
        harbor.Project = Project.None;
        foreach (int plot in navy.State.Neighbors(harbor.Plot)) navy.State.Tiles[plot].Terrain = Terrain.Coast;
        for (int i = 0; i < 2; i++) navy.State.Settlements.Add(new Settlement
            { Id = navy.State.NextId++, Owner = 1, Plot = 100 + i * 10, Name = $"Naval Hold {i}", Project = Project.Granary });
        navy.State.Nations[1].Unlocks.Add(shipType.RequiredTechnology);
        navy.State.Nations[1].CivilizationId = "e0-xia";
        navy.State.Nations[1].Gold = 10000;
        TurnOrders.End(navy);
        check(harbor.Project == Project.UnitType && UnitRoster.Get(harbor.ProjectUnitTypeId).Domain is UnitDomain.Coast or UnitDomain.Ocean,
            "Coastal AI recruits naval hulls even without a naval threat.");
        TurnOrders.End(navy);
        check(navy.State.Units.Any(u => u.Owner == 1 && Campaign.UnitType(u)?.Domain is UnitDomain.Coast or UnitDomain.Ocean),
            "AI naval recruitment creates an actual hull.");
        int voyages = 0;
        for (int seed = 0; seed < 10; seed++)
        {
            var voyage = Campaign.Create(seed);
            voyage.State.SystemsEnabled = true;
            voyage.State.Explored = new byte[(voyage.State.Tiles.Length + 7) / 8];
            voyage.State.DefaultPeace = true;
            foreach (var tile in voyage.State.Tiles) tile.Terrain = Terrain.Coast;
            var port = voyage.State.Settlements.Single(s => s.Owner == 1);
            port.Plot = 6 * voyage.State.Width + 4;
            port.Project = Project.Granary;
            voyage.State.Tiles[port.Plot].Terrain = Terrain.Grass;
            voyage.State.Tiles[6 * voyage.State.Width + 8].Terrain = Terrain.Grass;
            voyage.State.Settlements[0].Plot = 2 * voyage.State.Width + 2;
            voyage.State.Tiles[voyage.State.Settlements[0].Plot].Terrain = Terrain.Grass;
            var passenger = voyage.State.Units.Single(u => u.Owner == 1);
            passenger.Plot = port.Plot;
            var hull = new Unit { Id = voyage.State.NextId++, Owner = 1, Plot = port.Plot + 1,
                TypeId = shipType.Id, Kind = shipType.LegacyKind, Moves = shipType.Movement };
            voyage.State.Units.Add(hull);
            bool boarded = false;
            bool landed = false;
            for (int turn = 0; turn < 8; turn++)
            {
                TurnOrders.End(voyage);
                boarded |= passenger.TransportId == hull.Id;
                landed |= passenger.LastDisembarkedTurn > 0 && passenger.TransportId is null &&
                    passenger.Plot == 6 * voyage.State.Width + 8 && passenger.Health > 0;
            }
            if (boarded && landed) voyages++;
        }
        check(voyages >= 8, $"Military AI boards, travels at least two sea hexes and lands in at least 8/10 fixtures ({voyages}/10).");

        int overseas = 0, colonies = 0;
        bool returnedHome = false;
        for (int seed = 0; seed < 10; seed++)
            foreach (var kind in new[] { UnitKind.Guard, UnitKind.Founder })
            {
                var voyage = Campaign.Create(seed);
                voyage.State.SystemsEnabled = true;
                voyage.State.Explored = new byte[(voyage.State.Tiles.Length + 7) / 8];
                voyage.State.DefaultPeace = true;
                foreach (var tile in voyage.State.Tiles) tile.Terrain = Terrain.Coast;
                int width = voyage.State.Width;
                var homeLand = new HashSet<int> { 6 * width + 3, 6 * width + 4 };
                for (int x = 4; x <= 9; x++) homeLand.Add(5 * width + x);
                foreach (int plot in homeLand) voyage.State.Tiles[plot].Terrain = Terrain.Grass;
                int destination = 6 * width + 11;
                voyage.State.Tiles[destination].Terrain = Terrain.Grass;
                var port = voyage.State.Settlements.Single(s => s.Owner == 1);
                port.Plot = 6 * width + 4;
                port.Project = Project.Granary;
                voyage.State.Settlements[0].Plot = 2 * width + 2;
                voyage.State.Tiles[voyage.State.Settlements[0].Plot].Terrain = Terrain.Grass;
                voyage.State.Units.RemoveAll(u => u.Owner == 0);
                var passenger = voyage.State.Units.Single();
                passenger.Plot = seed == 0 && kind == UnitKind.Guard ? port.Plot - 1 : port.Plot;
                passenger.Kind = kind;
                var hull = new Unit { Id = voyage.State.NextId++, Owner = 1, Plot = port.Plot + 1,
                    TypeId = shipType.Id, Kind = shipType.LegacyKind, Moves = shipType.Movement };
                voyage.State.Units.Add(hull);
                bool boarded = false, landed = false;
                for (int turn = 0; turn < 8; turn++)
                {
                    TurnOrders.End(voyage);
                    boarded |= passenger.TransportId == hull.Id;
                    landed |= passenger.LastDisembarkedTurn > 0 && passenger.Plot == destination;
                    returnedHome |= !landed && passenger.LastDisembarkedTurn > 0 && homeLand.Contains(passenger.Plot);
                }
                if (kind == UnitKind.Guard && boarded && landed) overseas++;
                if (kind == UnitKind.Founder && boarded && landed &&
                    voyage.State.Settlements.Any(s => s.Owner == 1 && s.Plot == destination)) colonies++;
            }
        check(overseas >= 9 && !returnedHome,
            $"Naval AI bypasses distant shores of its original landmass and lands troops overseas ({overseas}/10).");
        check(colonies >= 9,
            $"Founder transports establish settlements on another landmass ({colonies}/10).");

        int peaceful = 0, neutralWars = 0;
        for (int seed = 0; seed < 24; seed++)
        {
            var peace = Fixture(seed);
            peace.State.MetNations.Add(1);
            peace.State.Relations.Add(new DiplomaticRelation { Actor = 0, Other = 1, Peace = false,
                LastChangedTurn = 1, LastProposal = DiplomaticTreaty.War, LastProposalTurn = 1, NextProposalTurn = 6 });
            for (int turn = 0; turn < 12; turn++) TurnOrders.End(peace);
            if (peace.State.DiplomaticProposals.Any(p => p.Actor == 1 && p.Treaty == DiplomaticTreaty.Peace)) peaceful++;

            var neutral = Campaign.Create(seed, players: 3);
            neutral.State.SystemsEnabled = true;
            neutral.State.Explored = new byte[(neutral.State.Tiles.Length + 7) / 8];
            foreach (var tile in neutral.State.Tiles) tile.Terrain = Terrain.Grass;
            neutral.State.Units.Clear();
            neutral.State.Settlements.Clear();
            for (int owner = 0; owner < 3; owner++)
                neutral.State.Settlements.Add(new Settlement { Id = neutral.State.NextId++, Owner = owner,
                    Plot = 5 * neutral.State.Width + 2 + owner * 5, Name = $"Neutral Hold {owner}" });
            neutral.State.Relations.Add(new DiplomaticRelation { Actor = 0, Other = 2, Peace = false,
                LastChangedTurn = 1, LastProposal = DiplomaticTreaty.War, LastProposalTurn = 1, NextProposalTurn = 6 });
            TurnOrders.End(neutral);
            if (neutral.State.Relations.Any(r => !r.Peace && (r.Actor == 1 || r.Other == 1))) neutralWars++;
        }
        check(peaceful >= 12, $"AI offers the player negotiated peace after the initial war interval ({peaceful}/24).");
        check(neutralWars == 0, "Peaceful AI avoids submission oaths that would draw it into another ruler's wars.");

        int submissions = 0;
        bool proposed = false;
        for (int seed = 0; seed < 24; seed++)
        {
            var audience = Fixture(seed);
            for (int turn = 0; turn < 10; turn++) TurnOrders.End(audience);
            proposed |= audience.State.Relations.Any(r => r.LastProposalTurn > 0);
            if (audience.State.Nations.Any(n => n.OverlordId is not null)) submissions++;
        }
        check(proposed && submissions >= 6,
            "Nearby AI rulers repeatedly negotiate and accept actual subjugation oaths.");

        var early = Campaign.Create(31, MapKind.ColossalEarth, civilizationId: "e0-xia", players: 64);
        check(early.State.Date.EndsWith("4400 BCE", StringComparison.Ordinal) &&
            early.State.Nations.Any(n => n.Name == "Yangshao") &&
            early.State.Nations.Any(n => n.Name == "Hongshan"),
            "4400 BCE campaigns cross-reference the roster with curated prehistoric peoples.");
        foreach (var kit in CivilizationCatalog.Eras.SelectMany(e => e.Civilizations))
        {
            _ = HistoricalIdentities.ForCivilization(kit.Id);
            var names = SettlementNames.ForCivilization(kit.Id);
            if (names.Count != names.Distinct(StringComparer.OrdinalIgnoreCase).Count())
                throw new Exception($"Duplicate settlement names for {kit.Id}.");
        }
        check(CivilizationCatalog.Eras.SelectMany(e => e.Civilizations).All(kit =>
                SettlementNames.ForCivilization(kit.Id).Count >= 36 &&
                SettlementNames.ForCivilization(kit.Id).All(n => n.Length <= 64)) &&
            HistoricalGeography.PeopleName("The Yangshao Site") == "Yangshao",
            "Every civilization in every era has 36 unique bounded settlement names.");
        var start = Campaign.Create(31, MapKind.Earthlike, era: 2, civilizationId: "e2-romans", players: 2, foundersOnly: true);
        check(start.State.SystemsEnabled && start.State.DefaultPeace && start.State.Settlements.Count == 0 &&
            start.State.Units.Count(u => u.Kind == UnitKind.Founder) == 2,
            "Two-player advanced starts begin peacefully with Founders and all world systems.");
        foreach (var tile in start.State.Tiles) tile.Terrain = Terrain.Grass;
        start.State.Nations[1].CivilizationId = "e2-romans";
        start.State.Nations[1].HistoricalPeopleId = "";
        foreach (var unit in start.State.Units) unit.Plot = unit.Owner == 0 ? 500 : 1000;
        check(start.Found(0, start.State.Units.Single(u => u.Owner == 0 && u.Kind == UnitKind.Founder).Id).Success,
            "The new two-player start can found its first settlement.");
        start.State.ActivePlayer = 1;
        check(start.Found(1, start.State.Units.Single(u => u.Owner == 1 && u.Kind == UnitKind.Founder).Id).Success &&
            start.State.Settlements.Select(s => s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 2,
            "Repeated civilization kits still found globally unique names.");
        foreach (string name in SettlementNames.ForCivilization("e2-romans"))
            if (start.State.Settlements.All(s => !string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
                start.State.Settlements.Add(new Settlement { Id = start.State.NextId++, Owner = 1, Plot = 2000, Name = name });
        string extra = SettlementNames.Next(start.State, 1);
        check(extra.Length <= 64 && start.State.Settlements.All(s => !string.Equals(s.Name, extra, StringComparison.OrdinalIgnoreCase)),
            "Exhausted lists retain global uniqueness with bounded ordinal names.");
        var naming = Fixture();
        naming.State.Nations[0].CivilizationId = "e2-romans";
        naming.State.Settlements[0].Name = "Rome";
        naming.State.Settlements[1].Name = "Rome";
        var countryNames = Campaign.NationDisplayNames(naming.State);
        check(countryNames[0] == "Rome" && countryNames[1] != "Rome" && countryNames[1].EndsWith(" Rome", StringComparison.Ordinal),
            "Capital names use a directional qualifier only when needed for uniqueness.");
        naming.State.Nations[0].OverlordId = 1;
        check(Campaign.NationDisplayName(naming.State, naming.State.Nations[0]) == "Rome",
            "Subjects also retain their unique capital-based country names.");
        var maximum = Campaign.Create(7241, MapKind.Earthlike, 249, 249, players: 2500, foundersOnly: true);
        check(maximum.State.Nations.Count == 2500 && maximum.State.Units.Count(u => u.Kind == UnitKind.Founder) == 2500,
            "The player slider's 2500-player maximum creates a real Large campaign.");
        check(maximum.State.Nations.Select(n => n.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 2500 &&
            maximum.State.Nations.All(n => n.Name.Length <= 64),
            "All 2500 landless civilization names are distinct and bounded before founding.");
        var namedSave = Campaign.Create(61, MapKind.Earthlike, 64, 40, players: 3, foundersOnly: true);
        check(namedSave.Found(0, namedSave.State.Units.Single(u => u.Owner == 0 && u.Kind == UnitKind.Founder).Id).Success &&
            namedSave.State.Nations[0].Name == namedSave.State.Settlements.Single().Name,
            "Founding updates the civilization name to its actual capital.");
        string namedPath = Path.Combine(Directory.GetCurrentDirectory(), $"anthro-names-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Write(namedSave, namedPath);
            var restored = SaveGame.Read(namedPath);
            check(restored.State.Nations.Select(n => n.Name).SequenceEqual(namedSave.State.Nations.Select(n => n.Name)),
                "Unique capital and landless names survive save/load normalization.");
        }
        finally
        {
            if (File.Exists(namedPath)) File.Delete(namedPath);
            if (File.Exists(namedPath + ".bak")) File.Delete(namedPath + ".bak");
        }
    }
}
