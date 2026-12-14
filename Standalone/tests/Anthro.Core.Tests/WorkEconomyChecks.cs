using Anthro.Core;
using System.Text.Json.Nodes;

internal static class WorkEconomyChecks
{
    public static void Run(Action<bool, string> check)
    {
        foreach (int speed in Campaign.GameSpeeds)
        {
            var campaign = Campaign.Create(7241, gameSpeed: speed);
            var city = campaign.State.Settlements[0];
            city.Project = Project.Granary;
            check(Math.Abs(campaign.ProductionWorkRequired(city) - 8m / speed) < .000001m &&
                Math.Abs(campaign.StructureWorkCost(0, "palisade") - 16m / speed) < .000001m &&
                campaign.ProjectCost(city) == campaign.ProductionWorkRequired(city),
                $"x{speed}: actual municipal work and public prices are twenty times the previous discounted costs.");
            city.Project = Project.Founder;
            decimal first = campaign.ProductionWorkRequired(city);
            campaign.State.Settlements.Add(new Settlement { Owner = 0 });
            check(Math.Abs(campaign.ProductionWorkRequired(city) - first * 2) < .000001m &&
                Math.Abs(first - 22.4m / speed) < .000001m,
                $"x{speed}: reduced Founder work retains settlement-count escalation.");
            campaign.State.Settlements.RemoveAt(campaign.State.Settlements.Count - 1);
            var type = UnitRoster.Get("roster-1-0-0");
            city.Project = Project.UnitType;
            city.ProjectUnitTypeId = type.Id;
            check(campaign.ProjectCost(city) == campaign.UnitWorkCost(0, type.Id) &&
                Math.Abs(campaign.UnitWorkCost(0, type.Id) - type.WorkCost * .8m / speed) < .000001m,
                $"x{speed}: recruitment and production use the same discounted fractional price.");
            city.Project = Project.Granary;
            city.ProjectUnitTypeId = "";
            city.Production = 0;
            city.ProductionRemainder = 0;
            int expected = (int)Math.Ceiling(campaign.ProductionWorkRequired(city) /
                (2m + (decimal)campaign.SettlementWorkRate(city) / campaign.ProductionMonths));
            check(campaign.ProductionTurnsRemaining(city) == expected &&
                campaign.PurchaseCost(city) == (int)Math.Ceiling(campaign.ProductionWorkRequired(city) * 4),
                $"x{speed}: completion forecasts and whole-coin commissions use the reduced actual work.");
        }
        var economy = Campaign.Create(7241);
        var hold = economy.State.Settlements[0];
        var nation = economy.State.Nations[0];
        var income = economy.SettlementYields(hold);
        int gold = nation.Gold, knowledge = nation.Science, culture = nation.Culture, food = hold.Food;
        check(TurnOrders.End(economy).Success && nation.Gold - gold == income.Gold &&
            nation.Science - knowledge == income.Knowledge && nation.Culture - culture == income.Culture &&
            hold.Food - food == income.Food && income.Work ==
                2m + (decimal)economy.SettlementWorkRate(hold) / economy.ProductionMonths,
            "Displayed settlement income matches the actual economy, including fractional work per turn.");
        hold.Unrest = 1;
        check(economy.SettlementYields(hold) == (0m, 0, 0, 0, 0),
            "Settlement yields report the production and income interruption during unrest.");

        string path = Path.Combine(Path.GetTempPath(), $"anthro-precision-{Guid.NewGuid():N}.json");
        try
        {
            var legacy = Campaign.Create(7241);
            legacy.State.Settlements[0].ProductionRemainder = 1260;
            legacy.State.Nations[0].ScienceRemainder = 630;
            legacy.State.Nations[0].CultureRemainder = 126;
            SaveGame.Write(legacy, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            json["Version"] = 1;
            File.WriteAllText(path, json.ToJsonString());
            var restored = SaveGame.Read(path);
            check(restored.State.Settlements[0].ProductionRemainder == 126000 &&
                restored.State.Nations[0].ScienceRemainder == 63000 &&
                restored.State.Nations[0].CultureRemainder == 12600,
                "Version-one saves migrate fractional work, knowledge and culture without changing their value.");
            SaveGame.Write(restored, path);
            var again = SaveGame.Read(path);
            check(again.State.Settlements[0].ProductionRemainder == 126000 &&
                again.State.Nations[0].ScienceRemainder == 63000,
                "Version-two saves retain the higher precision without migrating twice.");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
        }
    }
}
