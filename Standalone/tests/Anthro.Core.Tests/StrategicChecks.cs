using Anthro.Core;
using System.Text.Json;

public static class StrategicChecks
{
    public static void Run(Action<bool, string> check)
    {
        Campaign Fixture()
        {
            var campaign = Campaign.Create(7241);
            campaign.State.SystemsEnabled = true;
            campaign.State.Explored = new byte[(campaign.State.Tiles.Length + 7) / 8];
            foreach (var tile in campaign.State.Tiles) { tile.Terrain = Terrain.Grass; tile.Road = false; }
            campaign.State.Units.Clear();
            campaign.State.Nations[0].Unlocks.Add("tech-0-0");
            campaign.State.Nations[0].Unlocks.Add("progression-enabled");
            return campaign;
        }
        Unit Add(Campaign c, string type, int plot, int owner = 0, int health = 100)
        {
            var definition = UnitRoster.Get(type);
            var unit = new Unit { Id = c.State.NextId++, TypeId = type, Owner = owner,
                Plot = plot, Kind = definition.LegacyKind, Moves = definition.Movement, Health = health };
            c.State.Units.Add(unit); return unit;
        }
        string Snapshot(Campaign c) => JsonSerializer.Serialize(c.State);
        Campaign RoundTrip(Campaign c)
        {
            string path = Path.Combine(Environment.CurrentDirectory, "strategic-check-save.json");
            try { SaveGame.Write(c, path); return SaveGame.Read(path); }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
            }
        }
        var costs = Fixture();
        var city = costs.State.Settlements[0];
        costs.Queue(0, city.Id, Project.Granary);
        check(costs.ProjectCost(city) == .4m, "Ordinary production work is discounted a hundredfold.");
        costs.Queue(0, city.Id, Project.Founder);
        decimal firstCost = costs.ProjectCost(city);
        costs.State.Settlements.Add(new Settlement { Id = costs.State.NextId++, Owner = 0, Plot = 0 });
        check(costs.ProjectCost(city) == firstCost * 2 && firstCost == 1.12m,
            "Founders cost eightfold and escalate with owned settlements.");
        city.Production = 10; city.ProductionRemainder = 2519;
        costs.QueueUnitType(0, city.Id, "roster-1-0-0");
        check(costs.ProjectCost(city) == costs.UnitWorkCost(0, "roster-1-0-0") &&
            city.Production == 10 && city.ProductionRemainder == 2519, "Scaled typed costs preserve saved production.");

        var cargo = Fixture();
        int home = cargo.State.Settlements[0].Plot;
        int sea = cargo.State.Neighbors(home).First();
        cargo.State.Tiles[sea].Terrain = Terrain.Coast;
        var ship = Add(cargo, "roster-10-0-0", sea);
        var line = Add(cargo, "SUPPLY_LINE", home);
        var food = Add(cargo, "FOOD_SHIPMENT", home);
        var infantry = Add(cargo, "roster-1-0-0", home);
        check(cargo.LoadUnit(0, food.Id, line.Id).Success && cargo.LoadUnit(0, infantry.Id, line.Id).Success,
            "Supply Line accepts separate one-military and one-civilian holds.");
        line.Moves = 2;
        check(cargo.LoadUnit(0, line.Id, ship.Id).Success && cargo.SupplyPosition(food) == sea &&
            infantry.Plot == sea, "A packed Supply Line carries nested cargo at its outer ship position.");
        RoundTrip(cargo);
        check(cargo.IsSupplied(ship), "Packed Food protects own outer carrier.");
        var extra = Add(cargo, "FOOD_SHIPMENT", home);
        check(!cargo.LoadUnit(0, extra.Id, ship.Id).Success, "Supply Line consumes the naval civilian slot.");
        check(!cargo.Move(0, infantry.Id, home).Success, "Packed troops cannot move independently.");
        check(!cargo.UnloadUnit(0, infantry.Id, home).Success, "Off-map Supply Lines cannot deploy their nested passengers.");
        int nextSea = cargo.State.Neighbors(sea).First(p => p != home);
        cargo.State.Tiles[nextSea].Terrain = Terrain.Coast;
        check(cargo.Move(0, ship.Id, nextSea).Success && line.Plot == nextSea && food.Plot == nextSea &&
            infantry.Plot == nextSea, "Moving an outer ship updates every nested passenger.");
        var aviation = Fixture();
        aviation.State.Era = 8;
        aviation.State.Year = CivilizationCatalog.Eras[8].StartYear;
        int launch = aviation.State.Settlements[0].Plot;
        int water = aviation.State.Neighbors(launch).First();
        aviation.State.Tiles[water].Terrain = Terrain.Coast;
        var fighter = Add(aviation, "roster-12-8-0", launch);
        var submarine = Add(aviation, "roster-10-8-0", water);
        var flightDeck = Add(aviation, "roster-11-8-1", water);
        check(!Campaign.IsCivilianCargo(fighter) && !aviation.CanLoad(0, fighter.Id, submarine.Id).Success &&
            aviation.LoadUnit(0, fighter.Id, flightDeck.Id).Success,
            "Recon-role aircraft use military flight-deck slots, never ordinary naval civilian holds.");

        var attrition = Fixture();
        attrition.State.Settlements.Clear();
        var ration = Add(attrition, "FOOD_SHIPMENT", 30);
        var army = Add(attrition, "roster-1-0-0", 30);
        attrition.ApplySupplyAttrition();
        check(ration.Health is >= 75 and <= 95 && army.Health == 100,
            "Food attrition starts on turn one while other companies have grace.");
        string before = Snapshot(attrition);
        attrition.ApplySupplyAttrition();
        check(Snapshot(attrition) == before, "Attrition receipts prevent duplicate callbacks.");
        var loaded = RoundTrip(attrition);
        loaded.ApplySupplyAttrition();
        check(Snapshot(loaded) == before, "Attrition is idempotent after save/load.");
        attrition.State.Turn = 2; ration.Health = 1;
        attrition.ApplySupplyAttrition();
        check(army.Health < 100 && !attrition.State.Units.Contains(ration), "Finite food cannot absorb unlimited losses.");
        var firstRound = Fixture(); firstRound.State.Settlements.Clear();
        var grace = Add(firstRound, "roster-1-0-0", 30);
        TurnOrders.End(firstRound);
        check(grace.Health == 100 && grace.LastAttritionTurn == 1 && firstRound.State.Turn == 2,
            "First EndTurn resolves round one attrition before incrementing the calendar turn.");
        var emptySupply = Fixture(); emptySupply.State.Settlements.Clear(); emptySupply.State.Turn = 2;
        var emptyLine = Add(emptySupply, "SUPPLY_LINE", 30);
        var emptyArmy = Add(emptySupply, "roster-1-0-0", 30);
        check(!emptySupply.IsSupplied(emptyArmy), "An empty Supply Line does not report an army supplied.");
        emptySupply.ApplySupplyAttrition();
        check(emptyLine.Health <= 90 && emptyArmy.Health <= 90, "An empty deployed Supply Line never exempts neutral attrition.");

        var foodFirst = Fixture(); foodFirst.State.Settlements.Clear(); foodFirst.State.Turn = 2;
        var earlierArmy = Add(foodFirst, "roster-1-0-0", 30);
        var dyingFood = Add(foodFirst, "FOOD_SHIPMENT", 30, health: 5);
        var noFood = Fixture(); noFood.State.Settlements.Clear(); noFood.State.Turn = 2;
        var unprotected = Add(noFood, "roster-1-0-0", 30);
        noFood.ApplySupplyAttrition(); foodFirst.ApplySupplyAttrition();
        check(earlierArmy.Health == unprotected.Health && !foodFirst.State.Units.Contains(dyingFood),
            "Food reserves its own loss first even when an army has an earlier ID.");
        before = Snapshot(foodFirst); foodFirst.ApplySupplyAttrition();
        check(Snapshot(foodFirst) == before, "Food-first reservation and army losses cannot be charged twice.");

        var finite = Fixture(); finite.State.Settlements.Clear(); finite.State.Turn = 2;
        var early = Add(finite, "roster-1-0-0", 30);
        var late = Add(finite, "roster-1-0-0", 30);
        var smallFood = Add(finite, "FOOD_SHIPMENT", 30, health: 30);
        var lossOnly = Fixture(); lossOnly.State.Settlements.Clear(); lossOnly.State.Turn = 2;
        var earlyBaseline = Add(lossOnly, "roster-1-0-0", 30);
        var lateBaseline = Add(lossOnly, "roster-1-0-0", 30);
        var foodBaseline = Add(lossOnly, "FOOD_SHIPMENT", 80, health: 30);
        lossOnly.ApplySupplyAttrition();
        int availableFood = foodBaseline.Health;
        finite.ApplySupplyAttrition();
        int earlyLoss = 100 - earlyBaseline.Health, lateLoss = 100 - lateBaseline.Health;
        check(early.Health == 100 - Math.Max(0, earlyLoss - availableFood) &&
            late.Health == 100 - Math.Max(0, lateLoss - Math.Max(0, availableFood - earlyLoss)),
            "Only Food HP remaining after its own debit absorbs army losses in ID order.");

        var combat = Fixture();
        var shooter = Add(combat, "roster-0-0-0", 30);
        var ammoLine = Add(combat, "SUPPLY_LINE", 30);
        var weapons = Add(combat, "roster-17-0-0", 30);
        var victim = Add(combat, "roster-1-0-0", 31, 1, 3);
        combat.LoadUnit(0, weapons.Id, ammoLine.Id);
        check(combat.RangedAttack(0, shooter.Id, victim.Id).Success && weapons.Health == 97,
            "Packed Weapons expend actual victim health, not lethal overkill.");
        var bonuses = Fixture();
        bonuses.State.Settlements.Clear();
        var recipient = Add(bonuses, "roster-1-0-0", 30);
        var caravanLine = Add(bonuses, "SUPPLY_LINE", 30);
        var reconLine = Add(bonuses, "SUPPLY_LINE", 30);
        var founderLine = Add(bonuses, "SUPPLY_LINE", 30);
        var caravan = Add(bonuses, "roster-8-0-0", 30);
        var recon = Add(bonuses, "roster-12-0-0", 30);
        var founder = new Unit { Id = bonuses.State.NextId++, Kind = UnitKind.Founder, Plot = 30, Moves = 2 };
        bonuses.State.Units.Add(founder);
        check(bonuses.LoadUnit(0, caravan.Id, caravanLine.Id).Success &&
            bonuses.LoadUnit(0, recon.Id, reconLine.Id).Success && bonuses.LoadUnit(0, founder.Id, founderLine.Id).Success,
            "Caravan, real Recon and legacy Founder occupy Supply Line civilian categories.");
        check(bonuses.Movement(recipient) == Campaign.UnitType(recipient)!.Movement + 3 &&
            bonuses.EffectiveSightRadius(recipient) == Campaign.SightRadius(recipient) + 2,
            "Deployed nearby packed categories grant all friendly companies +3 movement and +2 sight without Food.");
        int distantSight = Enumerable.Range(0, bonuses.State.Tiles.Length).First(p => bonuses.State.Distance(30, p) == 4);
        check(Campaign.VisiblePlots(bonuses.State).Contains(distantSight),
            "Category sight support is used by actual world visibility.");
        var duplicateLine = Add(bonuses, "SUPPLY_LINE", 30);
        var duplicateRecon = Add(bonuses, "roster-12-0-0", 30);
        bonuses.LoadUnit(0, duplicateRecon.Id, duplicateLine.Id);
        check(bonuses.Movement(recipient) == Campaign.UnitType(recipient)!.Movement + 3 &&
            bonuses.EffectiveSightRadius(recipient) == Campaign.SightRadius(recipient) + 2,
            "Overlapping duplicate categories cannot multiply movement or sight.");
        recipient.Plot = Enumerable.Range(0, bonuses.State.Tiles.Length).First(p => bonuses.State.Distance(30, p) == 2);
        check(bonuses.Movement(recipient) == Campaign.UnitType(recipient)!.Movement &&
            bonuses.EffectiveSightRadius(recipient) == Campaign.SightRadius(recipient), "Category aura stops beyond radius one.");
        recipient.Plot = 30;
        duplicateLine.Health = 0;
        int bonusSea = bonuses.State.Neighbors(30).First();
        bonuses.State.Tiles[bonusSea].Terrain = Terrain.Coast;
        var bonusShip = Add(bonuses, "roster-10-0-0", bonusSea);
        reconLine.Moves = 2;
        check(bonuses.LoadUnit(0, reconLine.Id, bonusShip.Id).Success &&
            bonuses.Movement(recipient) == Campaign.UnitType(recipient)!.Movement + 2 &&
            bonuses.EffectiveSightRadius(recipient) == Campaign.SightRadius(recipient) + 1 &&
            bonuses.EffectiveSightRadius(recon) == 0, "A packed Supply Line loses its category aura and cargo has no independent sight.");

        bool acceptance = false, refusal = false;
        for (int seed = 0; seed < 32; seed++)
        {
            var diplomacy = Fixture(); diplomacy.State.Seed = seed;
            foreach (var snapshot in diplomacy.History) snapshot.Seed = seed;
            var result = diplomacy.ProposeSubmission(0, 1, false, 5);
            if (!result.Success) { refusal = true; check(diplomacy.State.Nations[0].Gold == 30,
                "Refused oath terms do not charge concessions."); }
            else
            {
                acceptance = true;
                check(diplomacy.State.Nations[1].OverlordId == 0 && !Campaign.AreHostile(diplomacy.State, 0, 1) &&
                    Campaign.HasMilitaryAccess(diplomacy.State, 0, 1) && diplomacy.State.Nations[0].Gold == 25,
                    "Accepted submission persists an oath, peace, access and paid concessions.");
                check(!diplomacy.CanProposeSubjugation(0, 1).Success, "Existing oaths cannot be nested.");
                RoundTrip(diplomacy);
                diplomacy.State.Settlements.Single(c => c.Owner == 1).Population = 20;
                diplomacy.State.Settlements.Single(c => c.Owner == 0).Project = Project.None;
                TurnOrders.End(diplomacy);
                TurnOrders.End(diplomacy);
                check(diplomacy.State.Nations[1].LastTributeTurn == 2 &&
                    diplomacy.State.Nations[1].TributeRemainders.Any(r => r > 0),
                    "Tribute saves once-per-round receipts and carries fractional yields.");
                check(diplomacy.ReleaseSubject(0, 1).Success && Campaign.HasMilitaryAccess(diplomacy.State, 0, 1),
                    "Release preserves existing treaties.");
            }
            if (acceptance && refusal) break;
        }
        check(acceptance && refusal, "Seeded negotiations produce real acceptances and refusals.");
        bool paidRelease = false, warRelease = false, blockedRelease = false;
        for (int seed = 0; seed < 32 && !(paidRelease && warRelease && blockedRelease); seed++)
        {
            var subject = Fixture(); subject.State.Seed = seed;
            subject.State.Nations[0].OverlordId = 1;
            subject.State.Relations.Add(new DiplomaticRelation { PartyA = 0, PartyB = 1, Peace = true, MilitaryAccess = true });
            var result = subject.DemandIndependence(0, 5);
            if (result.Success && Campaign.AreHostile(subject.State, 0, 1))
            {
                warRelease = true;
                check(subject.State.Nations[0].OverlordId is null && subject.State.Nations[0].Gold == 30,
                    "Refused independence opens war without charging concessions.");
                var blocked = Fixture(); blocked.State.Seed = seed;
                blocked.State.Nations[0].OverlordId = 1;
                blocked.State.Relations.Add(new DiplomaticRelation { PartyA = 0, PartyB = 1,
                    Peace = true, Alliance = true, MilitaryAccess = true });
                check(!blocked.DemandIndependence(0, 5).Success && blocked.State.Nations[0].OverlordId == 1 &&
                    blocked.State.Nations[0].Gold == 30, "Alliance-blocked independence reports failure and preserves oath.");
                blockedRelease = true;
            }
            else if (result.Success)
            {
                paidRelease = true;
                check(subject.State.Nations[0].OverlordId is null && subject.State.Nations[0].Gold == 25,
                    "Accepted independence releases only after paying concessions.");
            }
        }
        check(paidRelease && warRelease && blockedRelease, "Independence covers acceptance, refusal and blocked war.");
    }
}
