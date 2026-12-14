using Anthro.Core;
using System.Text.Json;

internal static class ExpansionChecks
{
    internal static void Run(Action<bool, string> check)
    {
        PacingAndLineages(check);
        DiplomaticOfferChecks(check);
        check(GameContent.DisplayName("Axemen (Stone Axes, Leather Armor)") == "Axemen" &&
            GameContent.DisplayName("Axemen (Stone Axes, Leather Armor") == "Axemen" &&
            GameContent.DisplayName("Royal (Heavy (Bronze)) Axemen (Shielded)") == "Royal Axemen" &&
            GameContent.DisplayName("Palisade (Timber) Fence") == "Palisade Fence" &&
            GameContent.DisplayName("Plain Axemen") == "Plain Axemen",
            "Display names remove complete, repeated, nested and unfinished parenthetical portions without joining surrounding words.");
        check(UnitRoster.Get("roster-1-0-0").Name == "Axemen" &&
            Campaign.UnitName(new Unit { TypeId = "roster-1-0-0" }) == "Axemen" &&
            ProgressionCatalog.Nodes.Single(n => n.Id == ProgressionCatalog.UnitTypePrefix + "roster-1-0-0").Name == "Axemen",
            "Roster, selected-instance and research-unlock names share the cleaned unit name.");
        string Snapshot(World w) => JsonSerializer.Serialize(w);
        var campaign = Campaign.Create(7241);
        var city = campaign.State.Settlements.First(c => c.Owner == 0);
        city.Project = Project.None;
        campaign.State.Nations[0].Gold = 10000;
        int parcel = campaign.State.Neighbors(city.Plot).First(p => campaign.State.Tiles[p].IsLand);
        var location = SubtileGeometry.PlotCenter(campaign.State, parcel);
        var site = new BuildSite(parcel, location.XFeet, location.YFeet);
        check(campaign.EnqueueProduction(0, city.Id, new(Project.Structure, "palisade", site)).Success &&
            city.Project == Project.Structure && city.ProjectSite == site &&
            campaign.EnqueueProduction(0, city.Id, new(Project.Granary)).Success &&
            campaign.EnqueueProduction(0, city.Id, new(Project.Market)).Success,
            "Production starts the first order and preserves later orders with optional parcels.");
        check(!campaign.EnqueueProduction(0, city.Id, new(Project.Granary)).Success,
            "Duplicate municipal works cannot poison the production queue.");
        check(!campaign.EnqueueProduction(0, city.Id, new(Project.Structure, "palisade")).Success,
            "A current defensive project cannot be duplicated in the waiting queue.");
        check(campaign.EditProductionQueue(0, city.Id, 1, 0).Success &&
            city.ProductionQueue[0].Project == Project.Market,
            "Production queue entries can be reordered without replacing current work.");
        check(campaign.Purchase(0, city.Id).Success && city.Project == Project.Market &&
            city.PlacedStructures.Single(s => s.Id == "palisade") is { Health: 60 } wall && wall.Site == site &&
            Campaign.TileDefense(campaign.State, parcel) == 0 && Campaign.TileDefense(campaign.State, city.Plot) == 160 &&
            Campaign.MaximumSettlementHealth(city) == 160,
            "Walls increase center health even on outlying parcels, without duplicating defense on their placement tile.");
        check(campaign.EditProductionQueue(0, city.Id, 0, null).Success && city.ProductionQueue.Count == 0,
            "Removing a queue entry preserves the project already in progress.");
        var wrong = new BuildSite(campaign.State.Settlements[1].Plot, location.XFeet, location.YFeet);
        string before = Snapshot(campaign.State);
        check(!campaign.PlaceProduction(0, city.Id, wrong).Success && Snapshot(campaign.State) == before,
            "Foreign or mismatched parcels are rejected without mutation.");
        check(Campaign.DescribeTile(campaign.State, parcel).Any(s => s.Contains("Palisade")) &&
            Campaign.DescribeTile(campaign.State, parcel).Any(s => s.Contains("+60 settlement health") && s.Contains(campaign.State.Nations[0].Name)),
            "Tile tooltips include constructed works, their owners and their contribution to settlement health.");
        check(Campaign.DescribeTile(campaign.State, city.Plot).Any(s => s.Contains("Center health")) &&
            Campaign.DescribeTile(campaign.State, city.Plot).Any(s => s.Contains("movement")),
            "Tile tooltips include center health, population and visible unit records.");
        foreach (var kind in new[] { MapFeatureKind.Continent, MapFeatureKind.Region, MapFeatureKind.Subregion,
            MapFeatureKind.Island, MapFeatureKind.Mountain, MapFeatureKind.River })
            campaign.State.Features.Add(new() { Id = kind == MapFeatureKind.Region ? "asia-south" : $"test-{kind}",
                Name = $"Named {kind}", Kind = kind, Plot = parcel, Plots = [parcel, city.Plot] });
        var tileRecords = Campaign.DescribeTile(campaign.State, city.Plot);
        check(tileRecords.Any(s => s.StartsWith("Terrain:")) && tileRecords.Any(s => s.StartsWith("Territory:")) &&
            tileRecords.Any(s => s.Contains("Subcontinent: Indian Subcontinent")) &&
            new[] { "Continent", "Region", "Subregion", "Island", "Mountain", "River" }.All(k => tileRecords.Any(s => s.Contains($"Named {k}"))),
            "Tile inspection includes terrain, territory and every matching geographic membership, not just feature anchors.");
        var clone = SaveGame.Clone(campaign.State);
        clone.Settlements[0].PlacedStructures[0].Health = 1;
        check(city.PlacedStructures[0].Health == 60, "Snapshots isolate placed construction and defense health.");
        var zeroState = SaveGame.Clone(campaign.State);
        zeroState.Nations[0].Gold = 0;
        zeroState.Settlements[0].Health = 0;
        zeroState.Settlements[0].Project = Project.None;
        zeroState.Units[0].Moves = 0;
        check(Snapshot(SaveGame.Clone(zeroState)) == Snapshot(zeroState),
            "Compact snapshots preserve zero health, zero movement, empty treasuries and no-production orders.");
        var yields = Campaign.Create(7241);
        yields.State.SystemsEnabled = true;
        yields.State.Explored = new byte[(yields.State.Tiles.Length + 7) / 8];
        var firstCity = yields.State.Settlements[0];
        int featurePlot = yields.State.Neighbors(firstCity.Plot).First(p => yields.State.Tiles[p].IsLand);
        yields.State.Features.Add(new() { Id = "test-grain", Name = "Grain", Kind = MapFeatureKind.Resource,
            Plot = featurePlot, Bonus = new(Gold: 3, Food: 2) });
        check(yields.SettlementBonus(firstCity) is { Gold: 3, Food: 2 },
            "Nearest-feature yields initially accrue to the existing settlement.");
        var closer = new Settlement { Id = yields.State.NextId++, Owner = 1, Plot = featurePlot, Name = "Closer Hold" };
        yields.State.Settlements.Add(closer);
        check(yields.SettlementBonus(closer) is { Gold: 3, Food: 2 } &&
            yields.SettlementBonus(firstCity) is { Gold: 0, Food: 0 },
            "Incremental feature reassignment transfers the bonus once and removes it from the former recipient.");

        var siege = Campaign.Create(7241);
        var victim = siege.State.Settlements.First(c => c.Owner == 1);
        var attacker = siege.State.Units.First(u => u.Owner == 0);
        siege.State.Units.RemoveAll(u => u.Owner == 1);
        attacker.Plot = siege.State.Neighbors(victim.Plot).First(p => siege.State.Tiles[p].IsLand);
        int origin = attacker.Plot;
        check(siege.Move(0, attacker.Id, victim.Plot).Success && victim.Owner == 1 &&
            victim.Health < 100 && attacker.Plot == origin && attacker.Moves == 0,
            "Moving against an undefended center damages its health instead of instantly capturing it.");
        var garrison = new Unit { Id = siege.State.NextId++, Owner = 1,
            Plot = victim.Plot, TransportId = attacker.Id };
        siege.State.Units.Add(garrison);
        victim.Health = 1;
        attacker.Moves = 2;
        siege.Move(0, attacker.Id, victim.Plot);
        check(victim.Health == 0 && victim.Owner == 1 && !Campaign.CanCaptureSettlement(siege.State, victim, 0),
            "An owner unit on the center blocks capture at zero health, including an embarked unit.");
        garrison.TransportId = null;
        garrison.Plot = siege.State.Neighbors(victim.Plot).First(p => p != origin && siege.State.Tiles[p].IsLand);
        check(Campaign.CanCaptureSettlement(siege.State, victim, 0),
            "Owner units on outlying territory do not prevent capture of a breached empty center.");
        siege.State.Units.Remove(garrison);
        attacker.Moves = 2;
        check(siege.Move(0, attacker.Id, victim.Plot).Success && victim.Owner == 0,
            "Clearing hostile garrisons allows a land combat unit to capture the breached center.");
        var neutral = Campaign.Create(7241);
        neutral.State.DefaultPeace = true;
        neutral.State.Nations.Add(new() { Id = 2, Name = "Neutral Visitors" });
        neutral.State.Relations.Add(new() { PartyA = 0, PartyB = 1, Peace = false });
        var neutralCity = neutral.State.Settlements.First(c => c.Owner == 1);
        neutralCity.Health = 0;
        neutral.State.Units.RemoveAll(u => u.Owner == 1);
        neutral.State.Units.Add(new() { Id = neutral.State.NextId++, Owner = 2, Plot = neutralCity.Plot });
        check(Campaign.CanCaptureSettlement(neutral.State, neutralCity, 0),
            "Peaceful third-party companies do not prevent capture of a breached settlement.");
        neutral.State.DefaultPeace = false;
        check(Campaign.CanCaptureSettlement(neutral.State, neutralCity, 0),
            "Third-party hostility does not change the owner-only center garrison rule.");

        var ram = Campaign.Create(7241);
        var fortified = ram.State.Settlements.First(c => c.Owner == 1);
        foreach (var wallType in ConstructionCatalog.Structures.Where(s => Campaign.IsSettlementWall(s.Id)))
            fortified.Structures.Add(wallType.Id);
        fortified.Health = Campaign.MaximumSettlementHealth(fortified);
        check(fortified.Health == 100 + ConstructionCatalog.Structures.Where(s => Campaign.IsSettlementWall(s.Id)).Sum(s => s.DefenseHealth),
            "All completed wall building types contribute cumulatively to settlement maximum health.");
        ram.State.Units.RemoveAll(u => u.Owner == 1);
        var engine = ram.State.Units.First(u => u.Owner == 0);
        var engineType = UnitRoster.Types.First(t => t.Role == UnitRole.Siege && t.CanFight);
        engine.TypeId = engineType.Id;
        engine.Plot = ram.State.Neighbors(fortified.Plot).First(p => ram.State.Tiles[p].IsLand);
        engine.Moves = 10;
        int expectedDamage = Math.Max(10, ram.EffectiveAttack(engine) + engineType.SiegeBonus) * 2;
        check(ram.Move(0, engine.Id, fortified.Plot).Success &&
            fortified.Health == Math.Max(0, Campaign.MaximumSettlementHealth(fortified) - expectedDamage),
            "Siege engines deal exactly double their normal defensive damage to settlement health.");
        var healing = Campaign.Create(7241);
        var recovering = healing.State.Settlements.First(c => c.Owner == 0);
        recovering.Health = 95;
        TurnOrders.End(healing);
        check(recovering.Health == 100, "Settlements heal automatically each round without exceeding maximum health.");
        recovering.Structures.Add("palisade");
        recovering.Health = 120;
        recovering.Unrest = 3;
        healing.State.Tiles[recovering.Plot].Pillaged = true;
        TurnOrders.End(healing);
        check(recovering.Health == 130, "Wall-boosted centers heal during unrest and do not suffer supply attrition.");

        string defensePath = Path.Combine(Path.GetTempPath(), $"anthro-defense-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Write(healing, defensePath);
            var loaded = SaveGame.Read(defensePath);
            check(loaded.State.Settlements.First(c => c.Id == recovering.Id).Health == 130,
                "Settlement health above 100 survives current saves.");
            var legacy = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(defensePath))!;
            legacy["Version"] = 3;
            legacy["State"]!["Settlements"]![0]!["Health"] = 70;
            foreach (var snapshot in legacy["History"]!.AsArray())
                snapshot!["Settlements"]![0]!["Health"] = 70;
            File.WriteAllText(defensePath, legacy.ToJsonString());
            loaded = SaveGame.Read(defensePath);
            check(loaded.State.Settlements.First(c => c.Id == recovering.Id).Health == 130 &&
                loaded.History.All(w => w.Settlements.All(c => c.Health <= Campaign.MaximumSettlementHealth(c))),
                "Legacy wall health merges into the center in state and history without invalidating old saves.");
        }
        finally
        {
            if (File.Exists(defensePath)) File.Delete(defensePath);
            if (File.Exists(defensePath + ".bak")) File.Delete(defensePath + ".bak");
        }

        var routes = Campaign.Create(7241);
        var traveler = routes.State.Units.First(u => u.Owner == 0);
        int destination = Enumerable.Range(0, routes.State.Tiles.Length).First(p =>
            routes.State.Tiles[p].IsLand && routes.State.Distance(traveler.Plot, p) == 4 &&
            routes.MovementPath(0, traveler.Id, p).Count >= 3);
        var path = routes.MovementPath(0, traveler.Id, destination);
        check(path[0] == traveler.Plot && path[^1] == destination &&
            path.Zip(path.Skip(1)).All(p => routes.State.Neighbors(p.First).Contains(p.Second)),
            "Movement previews contain a complete adjacent route to the requested target.");
        check(routes.SetMovementTarget(0, traveler.Id, destination).Success &&
            traveler.TargetPlot == destination && traveler.Moves < 2,
            "A distant movement target advances along its route and persists across turns.");
        int coast = Enumerable.Range(0, routes.State.Tiles.Length).First(p => !routes.State.Tiles[p].IsLand);
        before = Snapshot(routes.State);
        check(!routes.SetMovementTarget(0, traveler.Id, coast).Success && Snapshot(routes.State) == before,
            "Invalid movement domains reject targets without changing orders.");

        var diplomacy = DiplomaticFixture();
        var ours = diplomacy.State.Nations[0];
        var theirs = diplomacy.State.Nations[1];
        ours.Gold = theirs.Gold = 10000;
        ours.Culture = 1000;
        var gift = new TreatyDeal { Offer = [new(DealAsset.Gold, 25)] };
        check(diplomacy.ProposeDeal(0, 1, gift).Success && ours.Gold == 9975 && theirs.Gold == 10025,
            "Accepted treaties transfer exact quantities rather than merely displaying an agreement.");
        diplomacy.State.Relations.Clear();
        var demand = new TreatyDeal { Request = [new(DealAsset.Gold, 1000)] };
        check(!diplomacy.ProposeDeal(0, 1, demand).Success && ours.Gold == 9975 && theirs.Gold == 10025,
            "AI declines unbalanced demands without transferring assets.");
        diplomacy.State.Relations.Clear();
        before = Snapshot(diplomacy.State);
        check(!diplomacy.ProposeDeal(0, 1, new() { Offer = [new(DealAsset.Gold, int.MaxValue)] }).Success &&
            Snapshot(diplomacy.State) == before, "Unaffordable treaties fail atomically.");
        check(!diplomacy.CanProposeDeal(0, 1, new() { Offer = [new(DealAsset.Gold, 5), new(DealAsset.Gold, 5)] }).Success,
            "Duplicate treaty assets cannot spend the same balance twice.");
        var offered = diplomacy.State.Units.First(u => u.Owner == 0);
        check(diplomacy.ProposeDeal(0, 1, new() { Offer = [new(DealAsset.Unit, EntityId: offered.Id)] }).Success &&
            offered.Owner == 1 && offered.Moves == 0, "Unit ownership changes only after accepted treaty terms.");
        diplomacy.State.Relations.Clear();
        var ownCity = diplomacy.State.Settlements.First(c => c.Owner == 0);
        ownCity.Project = Project.None;
        check(diplomacy.ProposeDeal(0, 1, new() { Offer = [new(DealAsset.Settlement, EntityId: ownCity.Id)] }).Success &&
            ownCity.Owner == 1 && ownCity.ProductionQueue.Count == 0,
            "Settlement concessions transfer ownership and cancel obsolete production orders.");
        var assets = DiplomaticFixture();
        var donorCity = assets.State.Settlements.First(c => c.Owner == 0);
        var recipientCity = assets.State.Settlements.First(c => c.Owner == 1);
        donorCity.Production = donorCity.Food = 20;
        assets.State.Nations[0].Science = assets.State.Nations[0].Culture = 20;
        assets.State.Nations[0].Gold = 1000;
        int acquired = assets.State.Neighbors(donorCity.Plot).First(p => assets.State.Tiles[p].IsLand &&
            Campaign.TerritoryOwner(assets.State, p) == 0 && assets.State.Settlements.All(c => c.Plot != p));
        check(assets.ProposeDeal(0, 1, new() { Offer = [new(DealAsset.Tile, EntityId: acquired)] }).Success &&
            Campaign.TerritoryOwner(assets.State, acquired) == 1 && !Campaign.CanEnterTerritory(assets.State, 0, acquired),
            "Specific tile concessions persist and enforce the new owner's closed borders.");
        assets.State.Relations.Clear();
        int work = recipientCity.Production, food = recipientCity.Food;
        check(assets.ProposeDeal(0, 1, new() { Offer = [new(DealAsset.Work, 5), new(DealAsset.Food, 3),
            new(DealAsset.Knowledge, 10), new(DealAsset.Culture, 10)] }).Success &&
            recipientCity.Production == work + 5 && recipientCity.Food == food + 3 &&
            donorCity.Production == 15 && donorCity.Food == 17 &&
            assets.State.Nations[0].Science == 10 && assets.State.Nations[0].Culture == 10,
            "Treaties transfer actual work, food, knowledge and culture from their exact source balances.");
        assets.State.Relations.Clear();
        var technology = ProgressionCatalog.Nodes.First(n => n.Tree == ProgressionTree.Technology && n.Era == 0 &&
            assets.ProgressionAvailable(0, n.Id) && assets.ProgressionAvailable(1, n.Id));
        assets.State.Nations[0].Unlocks.Add(technology.Id);
        if (assets.State.Nations[0].TechResearch == technology.Id) assets.State.Nations[0].TechResearch = "";
        check(assets.ProposeDeal(0, 1, new() { Offer = [new(DealAsset.Technology, UnlockId: technology.Id)] }).Success &&
            assets.State.Nations[0].Unlocks.Contains(technology.Id) && assets.State.Nations[1].Unlocks.Contains(technology.Id),
            "Trading a technology shares a legal unlock without deleting the donor's research.");
        assets.State.Relations.Clear();
        var civic = ProgressionCatalog.Nodes.First(n => n.Tree == ProgressionTree.Civic && n.Era == 0 &&
            assets.ProgressionAvailable(0, n.Id) && assets.ProgressionAvailable(1, n.Id));
        assets.State.Nations[0].Unlocks.Add(civic.Id);
        if (assets.State.Nations[0].CivicResearch == civic.Id) assets.State.Nations[0].CivicResearch = "";
        check(assets.ProposeDeal(0, 1, new() { Offer = [new(DealAsset.Civic, UnlockId: civic.Id)] }).Success &&
            assets.State.Nations[1].Unlocks.Contains(civic.Id),
            "Civic concessions share available civic unlocks and clear duplicate research orders.");
        var cargoDeal = DiplomaticFixture();
        var hullType = UnitRoster.Types.First(t => t.Era == 0 && t.CargoCapacity > 0 &&
            t.Domain is UnitDomain.Coast or UnitDomain.Ocean);
        int water = Enumerable.Range(0, cargoDeal.State.Tiles.Length).First(p => !cargoDeal.State.Tiles[p].IsLand &&
            cargoDeal.State.Neighbors(p).Any(n => cargoDeal.State.Tiles[n].IsLand));
        var hull = new Unit { Id = cargoDeal.State.NextId++, Owner = 0, Plot = water, TypeId = hullType.Id, Kind = hullType.LegacyKind };
        cargoDeal.State.Units.Add(hull);
        var passenger = cargoDeal.State.Units.First(u => u.Owner == 0 && u.Id != hull.Id);
        passenger.Plot = cargoDeal.State.Neighbors(water).First(p => cargoDeal.State.Tiles[p].IsLand);
        check(cargoDeal.LoadUnit(0, passenger.Id, hull.Id).Success &&
            cargoDeal.ProposeDeal(0, 1, new() { Offer = [new(DealAsset.Unit, EntityId: hull.Id)] }).Success &&
            hull.Owner == 1 && passenger.Owner == 1 && passenger.TransportId == hull.Id,
            "A negotiated carrier transfer includes its packed cargo and preserves transport ownership invariants.");

        var endeavors = DiplomaticFixture();
        endeavors.State.Nations[0].Gold = 1000;
        endeavors.State.Nations[0].Culture = 1000;
        int population = endeavors.State.Settlements.Sum(c => c.Population);
        check(endeavors.UndertakeEndeavor(0, 1, DiplomaticEndeavor.SupportEmigration).Success &&
            endeavors.State.Settlements.Sum(c => c.Population) == population &&
            endeavors.State.Settlements.First(c => c.Owner == 0).Population == 1,
            "Supported emigration transfers a household without creating or destroying population.");
        before = Snapshot(endeavors.State);
        check(!endeavors.UndertakeEndeavor(0, 1, DiplomaticEndeavor.EncourageTrade).Success &&
            Snapshot(endeavors.State) == before, "Endeavor cooldowns reject repeated spending without mutation.");
        endeavors.State.Relations.Clear();
        check(endeavors.UndertakeEndeavor(0, 1, DiplomaticEndeavor.EncourageTrade).Success &&
            endeavors.State.Relations[0].EncouragedTradeUntil == endeavors.State.Turn + 10,
            "Encouraged trade persists its duration and cooperative standing.");
        foreach (var endeavor in new[] { DiplomaticEndeavor.SabotageWork, DiplomaticEndeavor.AssassinateLeader, DiplomaticEndeavor.PromoteDisloyalty })
        {
            endeavors.State.Relations.Clear();
            var target = endeavors.State.Settlements.First(c => c.Owner == 1);
            target.Production = 20;
            int gold = endeavors.State.Nations[0].Gold;
            var result = endeavors.UndertakeEndeavor(0, 1, endeavor);
            bool effect = endeavor switch
            {
                DiplomaticEndeavor.SabotageWork => target.Production == 10,
                DiplomaticEndeavor.AssassinateLeader => endeavors.State.Nations[1].LeaderVacantUntil == endeavors.State.Turn + 5,
                _ => target.Unrest == 3
            };
            check(endeavors.State.Nations[0].Gold == gold - Campaign.EndeavorCost(endeavor).Gold &&
                endeavors.State.Relations[0].Standing < 0 && (result.Success ? effect : result.Message.Contains("failed")),
                $"{endeavor} applies its actual effect or explicitly reports failure after spending.");
        }

        static void PacingAndLineages(Action<bool, string> check)
        {
            foreach (int speed in Campaign.GameSpeeds)
            {
                var campaign = Campaign.Create(7241, gameSpeed: speed);
                var city = campaign.State.Settlements[0];
                city.Project = Project.Granary;
                city.Production = 0;
                city.ProductionRemainder = 0;
                decimal workRate = 2m + (decimal)campaign.SettlementWorkRate(city) / campaign.ProductionMonths;
                int expected = (int)Math.Ceiling((8m / speed) / workRate);
                check(campaign.ProductionTurnsRemaining(city) == expected &&
                    Math.Abs(campaign.ProductionWorkRequired(city) - 8m / speed) < .000001m &&
                    Math.Abs(campaign.StructureWorkCost(0, "palisade") - 16m / speed) < .000001m &&
                    campaign.SettlementYields(city).Work == workRate,
                    $"x{speed} scales construction costs without losing fractional work and estimates exact current-rate turns.");
                city.ProductionQueue.Add(new(Project.Market));
                check(campaign.ProductionQueueTurnsRemaining(city, 0) ==
                    (int)Math.Ceiling((17.6m / speed) / workRate),
                    $"x{speed} queue estimates carry excess work across earlier orders instead of rounding each separately.");
                city.Unrest = 2;
                string unchanged = JsonSerializer.Serialize(campaign.State);
                var proposed = new ProductionOrder(Project.Granary);
                check(campaign.ProductionOrderTurns(city, proposed) == expected + 2 &&
                    Math.Abs(campaign.ProductionOrderWork(city, proposed) - 8m / speed) < .000001m &&
                    JsonSerializer.Serialize(campaign.State) == unchanged,
                    $"x{speed} unqueued construction choices forecast full work and unrest without replacing production or changing the queue.");
                city.Unrest = 0;
                int month = campaign.State.Month, year = campaign.State.Year;
                check(TurnOrders.End(campaign).Success && campaign.State.Year == year + (month - 1 + speed) / 12 &&
                    campaign.State.Month == (month - 1 + speed) % 12 + 1,
                    $"x{speed} advances exactly {speed} months per turn.");
                check(SaveGame.Clone(campaign.State).GameSpeed == speed,
                    $"x{speed} survives compact snapshots.");
            }
            var accrual = Campaign.Create(7241);
            accrual.State.DefaultPeace = true;
            var hold = accrual.State.Settlements.First(c => c.Owner == 0);
            hold.Project = Project.None;
            hold.Food = 0;
            accrual.EnqueueProduction(0, hold.Id, new(Project.Granary));
            accrual.EnqueueProduction(0, hold.Id, new(Project.Market));
            decimal accrualRate = accrual.SettlementYields(hold).Work;
            for (int turn = 1; turn <= 3; turn++)
            {
                TurnOrders.End(accrual);
                check(hold.Project == Project.Granary &&
                    Math.Abs(Campaign.ProductionWorkAccrued(hold) - accrualRate * turn) < .000001m,
                    $"Fractional construction work accrues and remains visible after turn {turn}.");
            }
            decimal gathered = Campaign.ProductionWorkAccrued(hold);
            decimal price = accrual.ProductionWorkRequired(hold);
            decimal finalIncome = 0;
            for (int turn = 0; turn < 30 && !hold.Granary; turn++)
            {
                hold.Food = 0;
                gathered = Campaign.ProductionWorkAccrued(hold);
                finalIncome = accrual.SettlementYields(hold).Work;
                TurnOrders.End(accrual);
            }
            check(hold.Granary && hold.Project == Project.Market &&
                Math.Abs(Campaign.ProductionWorkAccrued(hold) -
                    (gathered + finalIncome - price)) < .000001m,
                "Completing construction deducts only its exact cost and transfers excess fractional work to the next item.");
            var surplus = Campaign.Create(7241);
            var stocked = surplus.State.Settlements.First(c => c.Owner == 0);
            stocked.Project = Project.None;
            surplus.EnqueueProduction(0, stocked.Id, new(Project.Granary));
            surplus.EnqueueProduction(0, stocked.Id, new(Project.Market));
            surplus.EnqueueProduction(0, stocked.Id, new(Project.Structure, "palisade"));
            stocked.Production = 40;
            decimal income = surplus.SettlementYields(stocked).Work;
            check(surplus.ProductionQueueTurnsRemaining(stocked, 1) == 1,
                "Already funded queued construction is forecast to finish at the next production resolution.");
            TurnOrders.End(surplus);
            check(stocked.Granary && stocked.Market && Campaign.HasStructure(stocked, ConstructionCatalog.Get("palisade")) &&
                stocked.Project == Project.None && stocked.ProductionQueue.Count == 0 &&
                Math.Abs(Campaign.ProductionWorkAccrued(stocked) - (40 + income - 8m - 9.6m - 16m)) < .000001m,
                "A funded queue completes multiple legal items in one resolution and banks all remaining work.");
            decimal bank = Campaign.ProductionWorkAccrued(stocked);
            surplus.EnqueueProduction(0, stocked.Id, new(Project.Guard));
            TurnOrders.End(surplus);
            check(stocked.Project == Project.Guard && Campaign.ProductionWorkAccrued(stocked) > bank,
                "Blocked recruitment retains its accumulated work and continues accruing instead of losing progress.");
            var commission = Campaign.Create(7241);
            var paid = commission.State.Settlements.First(c => c.Owner == 0);
            paid.Project = Project.Granary;
            paid.Production = 20;
            commission.EnqueueProduction(0, paid.Id, new(Project.Market));
            check(commission.Purchase(0, paid.Id).Success && paid.Project == Project.Market &&
                Campaign.ProductionWorkAccrued(paid) == 12m,
                "Commissioning a funded item preserves its surplus for the next project.");
            var fraction = Campaign.Create(7241, gameSpeed: 60);
            var work = fraction.State.Settlements[0];
            work.Project = Project.Granary;
            work.ProductionRemainder = 33600 - 90;
            check(fraction.ProductionTurnsRemaining(work) == 1 && TurnOrders.End(fraction).Success && work.Granary,
                "Fractional high-speed production finishes on the forecast turn, not at the rounded-up display cost.");
            var research = Campaign.Create(7241, MapKind.Earthlike, 40, 24, players: 3, gameSpeed: 4);
            research.EndTurn(autoplay: true);
            var node = ProgressionCatalog.Nodes.First(n => n.Tree == ProgressionTree.Technology &&
                research.ProgressionAvailable(0, n.Id));
            var nation = research.State.Nations[0];
            nation.Science = 0;
            int rate = research.ResearchYieldPerTurn(0, false);
            check(rate > 0 && Math.Abs(research.ResearchCostRequired(node.Id) - node.Cost / 4m) < .001m &&
                research.ResearchTurnsRemaining(0, node.Id) == (int)Math.Ceiling(research.ResearchCostRequired(node.Id) / rate),
                "Research forecasts use scaled costs, present knowledge and actual settlement yields.");
            nation.Science = (int)Math.Ceiling(research.ResearchCostRequired(node.Id));
            decimal reserves = Campaign.ResearchReserves(nation, false);
            decimal required = research.ResearchCostRequired(node.Id);
            check(research.SelectResearch(0, node.Id).Success && research.ResearchTurnsRemaining(0, node.Id) == 1 &&
                TurnOrders.End(research).Success && research.ProgressionCompleted(0, node.Id),
                "Already funded research resolves on the next turn, matching its forecast.");
            check(Math.Abs(Campaign.ResearchReserves(nation, false) - (reserves + rate - required)) < .001m,
                "Research spends its fractional cost and retains exact change rather than rounding away knowledge.");
            research.State.Settlements.RemoveAll(c => c.Owner == 0);
            node = ProgressionCatalog.Nodes.First(n => n.Tree == ProgressionTree.Technology && !research.ProgressionCompleted(0, n.Id));
            nation.Science = 0;
            nation.ScienceRemainder = 0;
            check(research.ResearchTurnsRemaining(0, node.Id) is null,
                "Research without current knowledge income reports no yield instead of a fabricated turn count.");
            var civic = ProgressionCatalog.Nodes.First(n => n.Tree == ProgressionTree.Civic && research.ProgressionAvailable(0, n.Id));
            nation.Culture = 0;
            check(research.ResearchYieldPerTurn(0, true) == 2 &&
                research.ResearchTurnsRemaining(0, civic.Id) == (int)Math.Ceiling(research.ResearchCostRequired(civic.Id) / 2),
                "Civic forecasts include the council's culture even without settlements.");
            var fractionalResearch = Campaign.Create(7241, MapKind.Earthlike, 40, 24, players: 3, gameSpeed: 60);
            fractionalResearch.EndTurn(autoplay: true);
            var wallet = fractionalResearch.State.Nations[0];
            wallet.Science = wallet.Culture = 5;
            var art = ProgressionCatalog.Nodes.First(n => n.Tree == ProgressionTree.Technology && n.Cost % 60 != 0 &&
                fractionalResearch.ProgressionAvailable(0, n.Id));
            var custom = ProgressionCatalog.Nodes.First(n => n.Tree == ProgressionTree.Civic && n.Cost % 60 != 0 &&
                fractionalResearch.ProgressionAvailable(0, n.Id));
            decimal knowledge = Campaign.ResearchReserves(wallet, false) + fractionalResearch.ResearchYieldPerTurn(0, false) -
                fractionalResearch.ResearchCostRequired(art.Id);
            decimal culture = Campaign.ResearchReserves(wallet, true) + fractionalResearch.ResearchYieldPerTurn(0, true) -
                fractionalResearch.ResearchCostRequired(custom.Id);
            var selectArt = fractionalResearch.SelectResearch(0, art.Id);
            var selectCustom = fractionalResearch.SelectResearch(0, custom.Id);
            var researchTurn = TurnOrders.End(fractionalResearch);
            check(selectArt.Success && selectCustom.Success &&
                researchTurn.Success && wallet.ScienceRemainder > 0 && wallet.CultureRemainder > 0 &&
                Math.Abs(Campaign.ResearchReserves(wallet, false) - knowledge) < .001m &&
                Math.Abs(Campaign.ResearchReserves(wallet, true) - culture) < .001m,
                $"x60 research preserves fractional costs/reserves: knowledge {Campaign.ResearchReserves(wallet, false)}/{knowledge}, " +
                $"culture {Campaign.ResearchReserves(wallet, true)}/{culture}; {selectArt.Message}; {selectCustom.Message}; {researchTurn.Message}.");
            var walletCopy = SaveGame.Clone(fractionalResearch.State).Nations[0];
            check(walletCopy.ScienceRemainder == wallet.ScienceRemainder && walletCopy.CultureRemainder == wallet.CultureRemainder,
                "Compact snapshots preserve fractional knowledge and culture.");

            string romans = "e2-romans";
            var lineage = Campaign.Create(7241, MapKind.Earthlike, 40, 24, era: 2, civilizationId: romans, players: 12);
            lineage.State.Year = CivilizationCatalog.Eras[2].EndYear - 1;
            lineage.State.Month = 12;
            check(TurnOrders.End(lineage).Success && lineage.State.Era == 3 && !lineage.State.AwaitingCivilization &&
                lineage.State.Nations[0].CivilizationId == romans,
                "Romans retain their people through an era without recorded successors.");
            var prior = lineage.State.Nations.Select(n => n.CivilizationId).ToArray();
            lineage.State.Year = CivilizationCatalog.Eras[3].EndYear - 1;
            lineage.State.Month = 12;
            check(TurnOrders.End(lineage).Success && lineage.State.AwaitingCivilization &&
                new[] { "e4-franks", "e4-byzantines", "e4-papacy" }.All(id => lineage.CivilizationSuccessors(0).Any(c => c.Id == id)),
                "The next eligible Roman branches include Franks, Byzantines and Papacy across the skipped era.");
            string unrelated = CivilizationCatalog.Eras[4].Civilizations.First(c => !lineage.CivilizationSuccessors(0).Any(s => s.Id == c.Id)).Id;
            string before = JsonSerializer.Serialize(lineage.State);
            check(!lineage.ChooseCivilization(0, unrelated).Success && JsonSerializer.Serialize(lineage.State) == before,
                "Unrelated player succession is rejected atomically.");
            check(lineage.State.Nations.Skip(1).All(n => n.CivilizationId == prior[n.Id] ||
                CivilizationLineages.Successors(prior[n.Id]).Any(l => l.SuccessorId == n.CivilizationId)),
                "AI adopts only recorded branches or retains its existing people.");
            string path = Path.Combine(Path.GetTempPath(), $"anthro-pacing-{Guid.NewGuid():N}.json");
            try
            {
                SaveGame.Write(lineage, path);
                var loaded = SaveGame.Read(path);
                check(loaded.State.AwaitingCivilization && loaded.CivilizationSuccessors(0).Select(c => c.Id)
                    .SequenceEqual(lineage.CivilizationSuccessors(0).Select(c => c.Id)),
                    "Pending lineage choices and retained AI cultures survive normal save/load validation.");
                check(loaded.ChooseCivilization(0, "e4-byzantines").Success &&
                    loaded.State.Nations[0].Traditions.Contains(romans),
                    "A legal successor retains the earlier Roman tradition.");
                SaveGame.Write(fraction, path);
                check(SaveGame.Read(path).State.GameSpeed == 60, "Selected pace persists through disk saves and their histories.");
                var oldSpeed = JsonSerializer.SerializeToNode(JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(path)))!;
                oldSpeed["State"]!.AsObject().Remove("GameSpeed");
                foreach (var snapshot in oldSpeed["History"]!.AsArray()) snapshot!.AsObject().Remove("GameSpeed");
                File.WriteAllText(path, oldSpeed.ToJsonString());
                check(SaveGame.Read(path).State.GameSpeed == 1, "Older disk saves without pace resume at x1.");
                var stale = Campaign.Create(7241, MapKind.Earthlike, 40, 24, era: 2, civilizationId: romans);
                stale.State.Era = 3;
                stale.State.Year = CivilizationCatalog.Eras[3].StartYear;
                stale.State.AwaitingCivilization = true;
                SaveGame.Write(stale, path);
                var repaired = SaveGame.Read(path);
                check(!repaired.State.AwaitingCivilization && repaired.State.Nations[0].CivilizationId == romans,
                    "Older pending choices with no legal successor normalize to retained culture instead of soft-locking.");
            }
            finally
            {
                foreach (string file in new[] { path, path + ".bak", path + ".tmp" })
                    if (File.Exists(file)) File.Delete(file);
            }
            bool invalid = false;
            try { Campaign.Create(7241, gameSpeed: 5); }
            catch (ArgumentOutOfRangeException) { invalid = true; }
            check(invalid, "Unsupported game speeds fail explicitly.");
        }
        string save = Path.Combine(Path.GetTempPath(), $"anthro-expansion-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Write(campaign, save);
            var loaded = SaveGame.Read(save);
            check(loaded.State.Settlements.First(c => c.Id == city.Id).PlacedStructures[0].Site == site,
                "New placement, defense and queue fields round-trip through validated saves.");
            SaveGame.Write(assets, save);
            var assetSave = SaveGame.Read(save);
            check(Campaign.TerritoryOwner(assetSave.State, acquired) == 1 &&
                assetSave.State.Nations[1].Unlocks.Contains(technology.Id),
                "Accepted territorial and research concessions round-trip through validated saves.");
            var old = JsonSerializer.SerializeToNode(campaign.State)!;
            foreach (var c in old["Settlements"]!.AsArray())
            {
                c!.AsObject().Remove("Health"); c.AsObject().Remove("ProductionQueue");
                c.AsObject().Remove("ProjectSite"); c.AsObject().Remove("PlacedStructures");
            }
            var legacy = old.Deserialize<World>()!;
            check(legacy.Settlements.All(c => c.Health == 100 && c.ProductionQueue.Count == 0),
                "Older saves receive healthy centers and empty queues without overwriting existing fields.");
        }
        finally
        {
            if (File.Exists(save)) File.Delete(save);
            if (File.Exists(save + ".bak")) File.Delete(save + ".bak");
        }
    }

    private static void DiplomaticOfferChecks(Action<bool, string> check)
    {
        Campaign Fixture()
        {
            var campaign = DiplomaticFixture();
            campaign.State.DefaultPeace = true;
            foreach (var nation in campaign.State.Nations) nation.Gold = nation.Culture = 1000;
            return campaign;
        }
        string Snapshot(Campaign c) => JsonSerializer.Serialize(c.State);
        var landless = Fixture();
        int homeland = landless.State.Settlements.First(c => c.Owner == 1).Plot;
        landless.State.Settlements.RemoveAll(c => c.Owner == 1);
        landless.State.Units.Add(new() { Id = landless.State.NextId++, Owner = 1, Kind = UnitKind.Founder, Plot = homeland });
        check(landless.CanEndeavor(0, 1, DiplomaticEndeavor.OpenBorders).Success &&
            !landless.CanEndeavor(0, 1, DiplomaticEndeavor.EncourageTrade).Success,
            "Founder-only peoples can exchange passage without relaxing existing trade-support capital requirements.");
        var borders = Fixture();
        check(borders.UndertakeEndeavor(0, 1, DiplomaticEndeavor.OpenBorders).Success &&
            borders.State.Relations.Single().MilitaryAccess &&
            borders.State.Nations[0].Gold == 975 && borders.State.Nations[0].Culture == 995,
            "Open Borders endeavors grant mutual passage and spend the exact proposer resources.");
        borders.State.Turn += 3;
        check(!borders.CanEndeavor(0, 1, DiplomaticEndeavor.OpenBorders).Success,
            "Existing Open Borders cannot be purchased again.");
        borders.State.Relations.Single().MilitaryAccess = false;
        borders.State.Relations.Single().Peace = false;
        string before = Snapshot(borders);
        check(!borders.UndertakeEndeavor(0, 1, DiplomaticEndeavor.OpenBorders).Success && Snapshot(borders) == before,
            "Wartime Open Borders endeavors fail without mutation.");

        var maps = Fixture();
        var visible = Campaign.VisiblePlots(maps.State).ToHashSet();
        int distant = Enumerable.Range(0, maps.State.Tiles.Length).First(p => !visible.Contains(p) && !Campaign.IsExplored(maps.State, p));
        maps.State.Nations[1].ExploredPlots = [distant];
        var union = Enumerable.Range(0, maps.State.Tiles.Length).Where(p => Campaign.IsExplored(maps.State, p)).Append(distant).ToHashSet();
        check(maps.UndertakeEndeavor(0, 1, DiplomaticEndeavor.TradeMaps).Success &&
            Enumerable.Range(0, maps.State.Tiles.Length).Where(p => Campaign.IsExplored(maps.State, p)).ToHashSet().SetEquals(union) &&
            maps.State.Nations[1].ExploredPlots.ToHashSet().SetEquals(union) &&
            Campaign.VisiblePlots(maps.State).SetEquals(visible) && maps.State.Nations[0].Gold == 980,
            "Trade Maps exchanges precisely the known terrain without expanding live unit visibility.");
        maps.State.Turn += 3;
        check(!maps.CanEndeavor(0, 1, DiplomaticEndeavor.TradeMaps).Success,
            "Matching charts disable redundant map exchanges.");

        var sabotage = Fixture();
        var work = sabotage.State.Settlements.First(c => c.Owner == 1);
        work.Production = 0;
        work.ProductionRemainder = 126000;
        check(sabotage.CanEndeavor(0, 1, DiplomaticEndeavor.SabotageWork).Success,
            "Sabotage recognizes fractional accumulated production.");
        var sabotageResult = sabotage.UndertakeEndeavor(0, 1, DiplomaticEndeavor.SabotageWork);
        check(sabotageResult.Success ? Campaign.ProductionWorkAccrued(work) == 0 :
            sabotageResult.Message.Contains("failed") && Campaign.ProductionWorkAccrued(work) == .5m,
            "Successful sabotage removes fractional work too; covert failure preserves it.");

        var offers = Fixture();
        offers.State.ActivePlayer = 1;
        check(offers.ProposeEndeavor(1, 0, DiplomaticEndeavor.OpenBorders).Success &&
            offers.State.DiplomaticProposals.Count == 1 && offers.State.Relations.Count == 0 &&
            offers.State.Nations[1].Gold == 1000,
            "AI cooperative offers await player consent without spending resources or granting passage.");
        check(!offers.ProposeTreaty(1, 0, DiplomaticTreaty.Alliance).Success &&
            offers.State.DiplomaticProposals.Count == 1, "A proposer cannot duplicate its waiting offer.");
        offers.State.ActivePlayer = 0;
        check(offers.CanAcceptDiplomaticProposal(1).Success && offers.RespondToDiplomaticProposal(1, true).Success &&
            offers.State.ActivePlayer == 0 && offers.State.DiplomaticProposals.Count == 0 &&
            offers.State.Relations.Single().MilitaryAccess && offers.State.Nations[1].Gold == 975 &&
            offers.State.Nations[0].Gold == 1000,
            "Player acceptance revalidates and enacts an offer, charging only its proposer and restoring the active council.");

        var stale = Fixture();
        stale.State.ActivePlayer = 1;
        stale.ProposeEndeavor(1, 0, DiplomaticEndeavor.OpenBorders);
        stale.State.ActivePlayer = 0;
        stale.State.Nations[1].Gold = 0;
        before = Snapshot(stale);
        check(!stale.CanAcceptDiplomaticProposal(1).Success &&
            !stale.RespondToDiplomaticProposal(1, true).Success && Snapshot(stale) == before,
            "Unaffordable stale offers remain pending and fail atomically with an explanation.");
        check(stale.RespondToDiplomaticProposal(1, false).Success && stale.State.DiplomaticProposals.Count == 0 &&
            stale.State.Relations.Single().NextEndeavorTurn == stale.State.Turn + 3,
            "Declining an offer creates a cooldown even before the councils have a diplomatic relation.");
        var treaty = Fixture();
        treaty.State.ActivePlayer = 1;
        check(treaty.ProposeTreaty(1, 0, DiplomaticTreaty.Alliance).Success && !Campaign.AreAllied(treaty.State, 0, 1),
            "AI treaty proposals do not bind the player before acceptance.");
        treaty.State.ActivePlayer = 0;
        check(treaty.RespondToDiplomaticProposal(1, true).Success && Campaign.AreAllied(treaty.State, 0, 1),
            "Accepted AI treaties honor the player's consent rather than rolling another refusal.");

        var random = Fixture();
        random.State.Units.Add(new() { Id = random.State.NextId++, Owner = 1, Kind = UnitKind.Guard,
            Plot = random.State.Settlements.First(c => c.Owner == 0).Plot });
        random.State.Units.Add(new() { Id = random.State.NextId++, Owner = 1, Kind = UnitKind.Guard,
            Plot = random.State.Settlements.First(c => c.Owner == 2).Plot });
        var plan = typeof(Campaign).GetMethod("PlanRandomDiplomacy",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        int playerOffers = 0, otherOffers = 0;
        bool duplicate = false;
        for (int turn = 1; turn <= 250; turn++)
        {
            random.State.Turn = turn;
            random.State.ActivePlayer = 1;
            random.State.Relations.Clear();
            random.State.DiplomaticProposals.Clear();
            random.State.Nations[1].Gold = random.State.Nations[1].Culture = 1000;
            plan.Invoke(random, [1]);
            playerOffers += random.State.DiplomaticProposals.Count;
            otherOffers += random.State.Relations.Count(r => r.Actor == 1 && r.Other == 2);
            before = Snapshot(random);
            plan.Invoke(random, [1]);
            duplicate |= Snapshot(random) != before;
        }
        check(playerOffers > 0 && otherOffers > 0 && playerOffers + otherOffers < 250 && !duplicate,
            "Seeded per-turn diplomacy produces legal player and AI-to-AI offers randomly, at most once per actor's turn.");

        string path = Path.Combine(Path.GetTempPath(), $"anthro-couriers-{Guid.NewGuid():N}.json");
        try
        {
            var saved = Fixture();
            saved.State.Nations[1].ExploredPlots = [distant];
            saved.State.ActivePlayer = 1;
            saved.ProposeEndeavor(1, 0, DiplomaticEndeavor.OpenBorders);
            saved.State.ActivePlayer = 0;
            SaveGame.Write(saved, path);
            var loaded = SaveGame.Read(path);
            check(loaded.State.DiplomaticProposals.Count == 1 &&
                loaded.State.Nations[1].ExploredPlots.SequenceEqual([distant]) &&
                loaded.RespondToDiplomaticProposal(1, true).Success,
                "Pending offers and sparse map knowledge survive validated disk saves and can still be accepted.");
            saved.State.DiplomaticProposals[0] = new(1, 1, DiplomaticTreaty.War, DiplomaticEndeavor.OpenBorders);
            bool rejected = false;
            try { SaveGame.Write(saved, path); SaveGame.Read(path); }
            catch (InvalidDataException) { rejected = true; }
            check(rejected, "Malformed courier records with incompatible terms are rejected by save validation.");
        }
        finally
        {
            foreach (string file in new[] { path, path + ".bak", path + ".tmp" })
                if (File.Exists(file)) File.Delete(file);
        }
    }

    internal static Campaign DiplomaticFixture()
    {
        var campaign = Campaign.Create(7241, MapKind.Earthlike, 40, 24, players: 3, foundersOnly: true);
        foreach (int actor in Enumerable.Range(0, 3))
        {
            campaign.State.ActivePlayer = actor;
            var founder = campaign.State.Units.First(u => u.Owner == actor && u.Kind == UnitKind.Founder);
            if (!campaign.Found(actor, founder.Id).Success) throw new Exception("Diplomatic fixture founding failed.");
        }
        campaign.State.ActivePlayer = 0;
        campaign.State.MetNations.Add(1);
        return campaign;
    }
}
