using Anthro.Core;
using System.Text.Json;
using System.Text.Json.Nodes;
using Project = Anthro.Core.Project;

public static class ExpandedUnitChecks
{
    public static void Run(Action<bool, string> check)
    {
        Campaign Fixture(bool newWorld = false, int era = 0)
        {
            string civilization = CivilizationCatalog.Eras[0].Civilizations.Single(c =>
                c.Name == (newWorld ? "Caralans" : "Sumerians")).Id;
            var campaign = Campaign.Create(7241, MapKind.Training, civilizationId: civilization, players: 3);
            foreach (var tile in campaign.State.Tiles) { tile.Terrain = Terrain.Grass; tile.Road = false; }
            campaign.Found(0, campaign.State.Units.Single(u => u.Owner == 0 && u.Kind == UnitKind.Founder).Id);
            campaign.State.Units.Clear();
            campaign.State.Era = era;
            campaign.State.Year = CivilizationCatalog.Eras[era].StartYear;
            campaign.State.Nations[0].Gold = 1000000;
            for (int e = 0; e <= era; e++)
                if (!campaign.State.Nations[0].Unlocks.Contains($"tech-{e}-0"))
                    campaign.State.Nations[0].Unlocks.Add($"tech-{e}-0");
            return campaign;
        }
        Unit Add(Campaign campaign, string typeId, int plot, int owner = 0)
        {
            var type = UnitRoster.Get(typeId);
            var unit = new Unit { Id = campaign.State.NextId++, Owner = owner, Plot = plot,
                TypeId = typeId, Kind = type.LegacyKind, Moves = type.Movement };
            campaign.State.Units.Add(unit);
            return unit;
        }
        string Snapshot(Campaign campaign) => JsonSerializer.Serialize(campaign.State);
        bool Invalid(Action action)
        {
            try { action(); return false; }
            catch (InvalidDataException) { return true; }
        }

        var oldWorld = Fixture(era: 8);
        var newWorld = Fixture(true, 8);
        bool recruits = true;
        foreach (var campaign in new[] { oldWorld, newWorld })
        {
            var city = campaign.State.Settlements.Single();
            foreach (int plot in campaign.State.Neighbors(city.Plot)) campaign.State.Tiles[plot].Terrain = Terrain.Coast;
            foreach (var type in UnitRoster.Types.Where(t => t.Region == UnitRegion.Global ||
                (t.Region == UnitRegion.NewWorld) == campaign.IsNewWorldCivilization(0)))
            {
                recruits &= campaign.AvailableUnitTypes(0, city.Id).Any(t => t.Id == type.Id);
                recruits &= campaign.QueueUnitType(0, city.Id, type.Id).Success;
                recruits &= campaign.ProjectCost(city) == campaign.UnitWorkCost(city.Owner, type.Id);
                recruits &= campaign.Purchase(0, city.Id).Success;
                var unit = campaign.State.Units.SingleOrDefault(u => u.TypeId == type.Id);
                recruits &= unit is not null && unit.Kind == type.LegacyKind && Campaign.UnitName(unit) == type.Name &&
                    Campaign.DomainAllows(campaign.State, type, unit.Plot);
                campaign.State.Units.Clear();
            }
        }
        check(recruits, "Every regional roster choice can be inspected, queued and completed with its typed identity and legal launch hex.");
        var locked = Fixture();
        int homeId = locked.State.Settlements.Single().Id;
        locked.State.Nations[0].Unlocks.Remove("tech-0-0");
        string before = Snapshot(locked);
        check(!locked.QueueUnitType(0, homeId, "roster-0-0-0").Success &&
            !locked.QueueUnitType(0, homeId, "unknown-roster").Success && Snapshot(locked) == before,
            "Missing research and unknown typed identities are rejected atomically.");
        locked.State.Nations[0].Unlocks.Add("tech-0-0");
        before = Snapshot(locked);
        check(!locked.QueueUnitType(0, homeId, "roster-0-1-0").Success &&
            !locked.QueueUnitType(0, homeId, "roster-3-0-0-nw").Success && Snapshot(locked) == before,
            "Future-era units and New World replacement units cannot be recruited by an Old World people.");
        check(!locked.QueueUnitType(0, homeId, "roster-9-0-0").Success && Snapshot(locked) == before,
            "An inland settlement without a mapped river cannot recruit ships onto dry land.");
        var regional = Fixture(true);
        int regionHome = regional.State.Settlements.Single().Id;
        check(regional.QueueUnitType(0, regionHome, "roster-3-0-0-nw").Success &&
            !regional.QueueUnitType(0, regionHome, "roster-3-0-0").Success,
            "New World replacements are recruitable while their baseline counterparts are excluded.");

        var movement = Fixture(era: 8);
        int origin = movement.State.Settlements.Single().Plot;
        int coast = movement.State.Neighbors(origin).First();
        int ocean = movement.State.Neighbors(coast).First(p => p != origin);
        movement.State.Tiles[coast].Terrain = Terrain.Coast;
        movement.State.Tiles[ocean].Terrain = Terrain.Ocean;
        var land = Add(movement, "roster-1-0-0", origin);
        before = Snapshot(movement);
        check(!movement.Move(0, land.Id, coast).Success && Snapshot(movement) == before,
            "Typed land movement rejects water without spending movement.");
        var boat = Add(movement, "roster-9-0-0", coast);
        before = Snapshot(movement);
        check(!movement.Move(0, boat.Id, ocean).Success && !movement.Move(0, boat.Id, origin).Success &&
            Snapshot(movement) == before, "Shallow boats reject deep ocean and dry land atomically.");
        movement.State.Tiles[ocean].Terrain = Terrain.Coast;
        check(movement.Move(0, boat.Id, ocean).Success && boat.Plot == ocean,
            "Coastal boats actually move along shallow water.");
        movement.State.Tiles[coast].Terrain = Terrain.Ocean;
        var oceanShip = Add(movement, "roster-10-8-0", ocean);
        check(movement.Move(0, oceanShip.Id, coast).Success, "Ocean vessels traverse deep water.");
        var plane = Add(movement, "roster-12-8-0", origin);
        check(movement.Move(0, plane.Id, coast).Success && plane.Plot == coast,
            "Aircraft traverse water without borrowing land movement rules.");
        var riverBoat = Add(movement, "roster-10-0-0", coast);
        movement.State.SystemsEnabled = true;
        movement.State.Explored = new byte[(movement.State.Tiles.Length + 7) / 8];
        movement.State.Tiles[coast].Terrain = Terrain.Coast;
        movement.State.Features.Add(new MapFeature { Id = "fixture-river", Name = "Fixture River",
            Kind = MapFeatureKind.River, Plot = origin, Plots = [origin] });
        check(movement.Move(0, riverBoat.Id, origin).Success, "Shallow craft can navigate mapped river hexes.");

        var combat = Fixture(era: 8);
        origin = combat.State.Settlements.Single().Plot;
        int near = combat.State.Neighbors(origin).First();
        int distance2 = Enumerable.Range(0, combat.State.Tiles.Length).First(p => combat.State.Distance(origin, p) == 2);
        int far = Enumerable.Range(0, combat.State.Tiles.Length).First(p => combat.State.Distance(origin, p) == 3);
        var archer = Add(combat, "roster-0-0-0", origin);
        var enemy = Add(combat, "roster-1-0-0", far, 1);
        before = Snapshot(combat);
        check(!combat.RangedAttack(0, archer.Id, enemy.Id).Success && Snapshot(combat) == before,
            "Out-of-range ranged attacks fail without mutation.");
        enemy.Plot = distance2;
        check(combat.RangedAttack(0, archer.Id, enemy.Id).Success && enemy.Health < 100 &&
            archer.Plot == origin && archer.Health == 100 && archer.Moves == 0,
            "Ranged combat damages a target at range without movement or melee retaliation.");
        var spear = Add(combat, "roster-2-2-0", near);
        var horse = Add(combat, "roster-3-2-0", distance2, 1);
        var infantry = Add(combat, "roster-1-2-0", distance2, 1);
        var siege = Add(combat, "roster-5-2-0", origin);
        check(combat.CombatDamage(spear, horse) > combat.CombatDamage(spear, infantry) &&
            combat.CombatDamage(siege, infantry, true) > combat.CombatDamage(siege, infantry, false),
            "Anti-mounted and siege target bonuses change actual damage.");
        var armored = Add(combat, "roster-4-2-0", distance2, 1);
        check(combat.CombatDamage(archer, armored) < combat.CombatDamage(archer, infantry),
            "Heavy armor and defense reduce incoming damage.");

        var transport = Fixture();
        origin = transport.State.Settlements.Single().Plot;
        coast = transport.State.Neighbors(origin).First();
        int nextCoast = transport.State.Neighbors(coast).First(p => p != origin);
        transport.State.Tiles[coast].Terrain = Terrain.Coast;
        transport.State.Tiles[nextCoast].Terrain = Terrain.Coast;
        boat = Add(transport, "roster-9-0-0", coast);
        var troop = Add(transport, "roster-1-0-0", origin);
        var secondTroop = Add(transport, "roster-2-0-0", origin);
        var goods = Add(transport, "roster-18-0-0", origin);
        check(transport.LoadUnit(0, troop.Id, boat.Id).Success && troop.TransportId == boat.Id &&
            troop.Plot == boat.Plot && troop.Moves == 0, "Troops embark and relinquish independent actions.");
        before = Snapshot(transport);
        check(!transport.Move(0, troop.Id, origin).Success && !transport.Road(0, troop.Id).Success &&
            !transport.Wait(0, troop.Id).Success && !transport.LoadUnit(0, secondTroop.Id, boat.Id).Success &&
            Snapshot(transport) == before, "Embarked units cannot act, and troop capacity is enforced atomically.");
        check(transport.LoadUnit(0, goods.Id, boat.Id).Success &&
            transport.State.Units.Count(u => u.TransportId == boat.Id) == 2,
            "A dugout independently carries one troop and one actual material shipment.");
        boat.Moves = 2;
        check(transport.Move(0, boat.Id, nextCoast).Success && troop.Plot == boat.Plot && goods.Plot == boat.Plot,
            "Embarked troops and goods follow a moving carrier.");
        int landing = transport.State.Neighbors(nextCoast).First(p => transport.State.Tiles[p].IsLand &&
            transport.State.Settlements.All(c => c.Owner == 0 || c.Plot != p));
        check(transport.UnloadUnit(0, troop.Id, landing).Success && troop.TransportId is null &&
            troop.Plot == landing && troop.Moves == 0, "Unloading places resting troops on a legal landing hex.");
        boat.Health = 1;
        var killer = Add(transport, "roster-0-0-0", landing, 1);
        transport.State.ActivePlayer = 1;
        check(transport.RangedAttack(1, killer.Id, boat.Id).Success &&
            transport.State.Units.All(u => u.Id != boat.Id && u.Id != goods.Id),
            "Destroying a loaded carrier also removes its cargo instead of leaving orphans.");

        var cargoValidation = Fixture(era: 8);
        origin = cargoValidation.State.Settlements.Single().Plot;
        var caravan = Add(cargoValidation, "roster-4-4-0-nw", origin);
        troop = Add(cargoValidation, "roster-1-0-0", origin);
        troop.TransportId = caravan.Id;
        troop.Moves = 0;
        troop.Plot = caravan.Plot;
        Campaign.ValidateSavedRoster(cargoValidation.State);
        troop.TransportId = 99999;
        check(Invalid(() => Campaign.ValidateSavedRoster(cargoValidation.State)), "Orphan cargo is rejected by roster save validation.");
        troop.TransportId = caravan.Id;
        caravan.TransportId = troop.Id;
        check(Invalid(() => Campaign.ValidateSavedRoster(cargoValidation.State)), "Cyclic/nested carriers are rejected.");
        caravan.TransportId = null;
        troop.Moves = 1;
        check(Invalid(() => Campaign.ValidateSavedRoster(cargoValidation.State)), "Embarked movement cannot be forged in a save.");
        troop.Moves = 0;
        troop.Owner = 1;
        check(Invalid(() => Campaign.ValidateSavedRoster(cargoValidation.State)), "Foreign-owner cargo cannot be forged in a save.");
        troop.Owner = 0;
        var other = Add(cargoValidation, "roster-2-0-0", origin);
        other.TransportId = caravan.Id; other.Moves = 0;
        var excess = Add(cargoValidation, "roster-15-0-0", origin);
        excess.TransportId = caravan.Id; excess.Moves = 0;
        check(Invalid(() => Campaign.ValidateSavedRoster(cargoValidation.State)), "Over-capacity transported save state is rejected.");

        var supplies = Fixture();
        origin = supplies.State.Settlements.Single().Plot;
        var citySupply = supplies.State.Settlements.Single();
        var material = Add(supplies, "roster-18-0-0", origin);
        int work = citySupply.Production;
        check(supplies.DeliverSupply(0, material.Id, citySupply.Id).Success &&
            citySupply.Production == work + UnitRoster.Get(material.TypeId).SupplyValue &&
            !supplies.State.Units.Contains(material), "Material delivery consumes a real shipment and adds usable settlement production.");
        var tools = Add(supplies, "roster-19-0-0", origin);
        supplies.State.Tiles[origin].Road = false;
        work = citySupply.Production;
        check(supplies.DeliverSupply(0, tools.Id, citySupply.Id).Success &&
            supplies.State.Tiles[origin].Road && citySupply.Production == work + UnitRoster.Get(tools.TypeId).SupplyValue &&
            !supplies.State.Units.Contains(tools), "Tool shipments are consumed to restore a road and deliver usable work.");
        var weapon = Add(supplies, "roster-17-0-0", origin);
        troop = Add(supplies, "roster-1-0-0", origin);
        enemy = Add(supplies, "roster-2-0-0", supplies.State.Neighbors(origin).First(), 1);
        int damage = supplies.CombatDamage(troop, enemy);
        check(supplies.DeliverSupply(0, weapon.Id, troop.Id).Success &&
            supplies.CombatDamage(troop, enemy) > damage && !supplies.State.Units.Contains(weapon),
            "Weapon shipment delivery grants bounded equipment attack used by combat.");
        weapon = Add(supplies, "roster-17-0-1", origin);
        troop.SupplyAttackBonus = 12;
        before = Snapshot(supplies);
        check(!supplies.DeliverSupply(0, weapon.Id, troop.Id).Success && Snapshot(supplies) == before,
            "Already fully equipped companies cannot consume additional weapon shipments beyond the attack cap.");
        var engineer = Add(supplies, "roster-13-0-0", origin);
        troop.Health = 55;
        check(supplies.Repair(0, engineer.Id, troop.Id).Success && troop.Health == 75 &&
            engineer.Moves == 0, "Builder repair spends movement and restores actual health.");
        engineer.Moves = 2;
        supplies.State.Tiles[origin].Road = false;
        check(supplies.Road(0, engineer.Id).Success && supplies.State.Tiles[origin].Road,
            "Typed builders lay and repair roads.");
        var settler = Add(supplies, "roster-6-0-0", Enumerable.Range(0, supplies.State.Tiles.Length)
            .First(p => supplies.State.Settlements.All(c => supplies.State.Distance(c.Plot, p) >= 3)));
        check(supplies.Found(0, settler.Id).Success && !supplies.State.Units.Contains(settler),
            "Roster settlers establish actual settlements through legacy-compatible Founder identity.");

        var raids = Fixture();
        origin = raids.State.Settlements.Single().Plot;
        var hostileHold = new Settlement { Id = raids.State.NextId++, Owner = 1,
            Plot = raids.State.Neighbors(origin).First(), Name = "RAID TARGET", Production = 5 };
        raids.State.Settlements.Add(hostileHold);
        raids.State.Tiles[hostileHold.Plot].Road = true;
        var raider = Add(raids, "roster-16-0-0", origin);
        int gold = raids.State.Nations[0].Gold, victimGold = raids.State.Nations[1].Gold;
        bool pillaged = raids.Pillage(0, raider.Id, hostileHold.Plot).Success;
        raider.Moves = 3;
        raids.State.Tiles[hostileHold.Plot].Road = true;
        before = Snapshot(raids);
        check(pillaged && raids.State.Nations[0].Gold == gold + 5 &&
            raids.State.Nations[1].Gold == victimGold - 5 && hostileHold.Production == 3 &&
            !raids.Pillage(0, raider.Id, hostileHold.Plot).Success && Snapshot(raids) == before,
            "Pillaging transfers bounded real loot, disrupts work and cannot repeat in one turn.");

        var sight = Fixture();
        sight.State.SystemsEnabled = true;
        sight.State.Explored = new byte[(sight.State.Tiles.Length + 7) / 8];
        origin = sight.State.Settlements.Single().Plot;
        int remote = Enumerable.Range(0, sight.State.Tiles.Length).First(p => sight.State.Distance(origin, p) >= 6);
        var scout = Add(sight, "roster-12-0-0", remote);
        int distantSight = Enumerable.Range(0, sight.State.Tiles.Length).First(p =>
            sight.State.Distance(remote, p) == 4 && sight.State.Distance(origin, p) > 3);
        sight.RefreshExploration();
        bool scouted = Campaign.VisiblePlots(sight.State).Contains(distantSight) && Campaign.IsExplored(sight.State, distantSight);
        scout.TransportId = -1;
        check(scouted && !Campaign.VisiblePlots(sight.State).Contains(distantSight),
            "Recon extends real visibility and exploration; embarked recon has no independent sight.");

        var ai = Fixture();
        int aiPlot = Enumerable.Range(0, ai.State.Tiles.Length).First(p =>
            ai.State.Distance(ai.State.Settlements.Single().Plot, p) >= 6);
        var aiCity = new Settlement { Id = ai.State.NextId++, Owner = 1, Plot = aiPlot, Name = "ROSTER AI",
            Project = Project.None, Granary = true, Market = true,
            KitBuildings = [ai.State.Nations[1].CivilizationId] };
        ai.State.Settlements.Add(aiCity);
        ai.State.Units.Add(new Unit { Id = ai.State.NextId++, Owner = 1, Plot = aiPlot,
            Kind = UnitKind.Founder, Moves = 0 });
        TurnOrders.End(ai);
        bool plannedType = aiCity.Project == Project.UnitType;
        if (plannedType) aiCity.Production = (int)Math.Ceiling(ai.ProjectCost(aiCity));
        TurnOrders.End(ai);
        var aiRecruit = ai.State.Units.FirstOrDefault(u => u.Owner == 1 && u.TypeId.Length > 0);
        check(plannedType && aiRecruit is not null,
            "Deterministic AI infrastructure planning queues and completes actual unlocked roster companies.");
        if (aiRecruit is not null)
        {
            var dummy = Add(ai, "roster-1-0-0", Enumerable.Range(0, ai.State.Tiles.Length)
                .First(p => ai.State.Distance(aiRecruit.Plot, p) == 2));
            int priorPlot = aiRecruit.Plot;
            TurnOrders.End(ai);
            check(dummy.Health < 100 || aiRecruit.Plot != priorPlot,
                "AI gives typed companies actual ranged-combat or movement orders.");
        }

        string save = Path.GetFullPath("unit-roster-check.json");
        string changed = Path.GetFullPath("unit-roster-invalid.json");
        try
        {
            var saved = Fixture();
            origin = saved.State.Settlements.Single().Plot;
            troop = Add(saved, "roster-1-0-0", origin);
            SaveGame.Write(saved, save);
            check(SaveGame.Read(save).State.Units.Single().TypeId == troop.TypeId,
                "Typed identity survives an actual validated save round trip.");
            var root = JsonNode.Parse(File.ReadAllText(save))!;
            root["State"]!["Units"]![0]!["TypeId"] = "missing-type";
            File.WriteAllText(changed, root.ToJsonString());
            check(Invalid(() => SaveGame.Read(changed)), "Unknown live typed save identities are rejected.");
            root = JsonNode.Parse(File.ReadAllText(save))!;
            var historic = root["History"]![0]!["Units"]![0]!;
            historic["TypeId"] = "missing-type";
            File.WriteAllText(changed, root.ToJsonString());
            check(Invalid(() => SaveGame.Read(changed)), "Unknown typed identities in historical snapshots are rejected.");
            saved.State.Units.Single().TransportId = 99999;
            before = File.ReadAllText(save);
            check(Invalid(() => SaveGame.Write(saved, save)) && File.ReadAllText(save) == before,
                "Invalid cargo state cannot overwrite the previous valid save.");
            saved.State.Units.Single().TransportId = null;
            saved.State.Units.Single().Plot = saved.State.Neighbors(origin).First();
            saved.State.Tiles[saved.State.Units.Single().Plot].Terrain = Terrain.Ocean;
            check(Invalid(() => SaveGame.Write(saved, save)) && File.ReadAllText(save) == before,
                "A typed land company on ocean cannot overwrite a valid save.");

            var legacy = Campaign.Create(7241);
            SaveGame.Write(legacy, save);
            root = JsonNode.Parse(File.ReadAllText(save))!;
            foreach (var state in root["History"]!.AsArray().Append(root["State"]))
            {
                foreach (var unit in state!["Units"]!.AsArray())
                    foreach (string field in new[] { "TypeId", "TransportId", "LastPillageTurn", "SupplyAttackBonus" })
                        unit!.AsObject().Remove(field);
                foreach (var city in state["Settlements"]!.AsArray()) city!.AsObject().Remove("ProjectUnitTypeId");
            }
            File.WriteAllText(changed, root.ToJsonString());
            check(SaveGame.Read(changed).State.Units.All(u => u.TypeId.Length == 0 && u.TransportId is null),
                "Legacy saves missing every new roster field remain readable without inventing typed identities.");
        }
        finally
        {
            foreach (string path in new[] { save, save + ".bak", save + ".tmp", changed })
                if (File.Exists(path)) File.Delete(path);
        }
    }
}
