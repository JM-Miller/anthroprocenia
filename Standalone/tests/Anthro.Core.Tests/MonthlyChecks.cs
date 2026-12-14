using Anthro.Core;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class MonthlyChecks
{
    public static void Run(Action<bool, string> check)
    {
        string Snapshot(World world) => JsonSerializer.Serialize(world);
        foreach (var era in CivilizationCatalog.Eras)
        {
            var monthly = Campaign.Create(7241, era: era.Id);
            monthly.State.Units.RemoveAll(u => u.Owner == 1);
            var hold = monthly.State.Settlements[0];
            monthly.Queue(0, hold.Id, Project.Granary);
            int rate = monthly.ProductionMonths;
            check(TurnOrders.End(monthly).Success && monthly.State.Year == era.StartYear && monthly.State.Month == 2 &&
                hold.Production == 0 && hold.ProductionRemainder == 3 * Campaign.ProductionPrecision / rate,
                $"{era.Name} advances exactly one month and retains balanced fractional production.");
        }

        var bce = Campaign.Create(7241, era: CivilizationCatalog.EraForYear(0));
        bce.State.Units.RemoveAll(u => u.Owner == 1);
        bce.State.Year = 0;
        bce.State.Month = 12;
        check(bce.State.Date == "December 1 BCE" && TurnOrders.End(bce).Success &&
            bce.State.Date == "January 1 CE", "Monthly dates cross BCE/CE without a displayed year zero.");
        bce.State.Year = CivilizationCatalog.Eras[bce.State.Era].EndYear - 1;
        bce.State.Month = 12;
        check(TurnOrders.End(bce).Success && bce.State.Month == 1 && bce.State.AwaitingCivilization,
            "Succession starts in January at the exact era boundary.");

        var final = Campaign.Create(7241, era: 8);
        final.State.Units.RemoveAll(u => u.Owner == 1);
        final.State.Year = 1975;
        final.State.Month = 12;
        check(TurnOrders.End(final).Success && final.State.Date == "January 1976 CE" && final.State.Era == 8,
            "The final era continues advancing monthly beyond its catalog endpoint.");

        var delegated = Campaign.Create(7241);
        delegated.State.Units.RemoveAll(u => u.Owner == 1);
        delegated.State.Settlements[0].Project = Project.None;
        check(delegated.EndTurn(autoplay: true).Success && delegated.State.Settlements[0].Project == Project.Founder &&
            delegated.State.ActivePlayer == 0 && delegated.State.Month == 2,
            "Autoplay commands human production through the existing AI and returns control after one month.");
        delegated.State.AwaitingCivilization = true;
        string before = Snapshot(delegated.State);
        check(!delegated.EndTurn(autoplay: true).Success && Snapshot(delegated.State) == before,
            "Autoplay cannot bypass a pending succession choice.");
        delegated.State.AwaitingCivilization = false;
        delegated.State.Winner = 0;
        before = Snapshot(delegated.State);
        check(!delegated.EndTurn(autoplay: true).Success && Snapshot(delegated.State) == before,
            "Autoplay cannot advance a concluded campaign.");

        var founders = Campaign.Create(7241, players: 3);
        check(founders.EndTurn(autoplay: true).Success && founders.State.Settlements.Any(c => c.Owner == 0),
            "Autoplay issues actual founding orders for the human Founder.");

        var fractional = Campaign.Create(7241);
        fractional.State.Units.RemoveAll(u => u.Owner == 1);
        var city = fractional.State.Settlements[0];
        fractional.Queue(0, city.Id, Project.Granary);
        for (int month = 0; month < 28; month++)
        {
            city.Population = 2;
            city.Food = 0;
            fractional.State.Nations[0].Research = 0;
            fractional.State.Nations[0].Science = 0;
            TurnOrders.End(fractional);
        }
        check(city.Production == 1 && city.ProductionRemainder == 0,
            "Repeated monthly production reaches an exact whole work point without rounding loss.");
        city.Production = Campaign.Cost(Project.Granary) - 1;
        city.ProductionRemainder = Campaign.ProductionPrecision - 1;
        check(TurnOrders.End(fractional).Success && city.Granary && city.Production == 0 && city.ProductionRemainder == 0,
            "Fractional work completes production and resets only when the project finishes.");

        fractional.Queue(0, city.Id, Project.Market);
        TurnOrders.End(fractional);
        string path = Path.Combine(Path.GetTempPath(), $"anthro-monthly-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Write(fractional, path);
            var restored = SaveGame.Read(path);
            TurnOrders.End(fractional);
            TurnOrders.End(restored);
            check(restored.State.Settlements[0].ProductionRemainder > 0 &&
                Snapshot(restored.State) == Snapshot(fractional.State),
                "Saved monthly dates and unfinished fractional work continue identically.");
            var saved = JsonNode.Parse(File.ReadAllText(path))!;
            foreach (string property in new[] { "Month", "ProductionRemainder" })
            {
                var invalid = saved.DeepClone();
                if (property == "Month") invalid["State"]!["Month"] = 13;
                else invalid["State"]!["Settlements"]![0]!["ProductionRemainder"] = Campaign.ProductionPrecision;
                File.WriteAllText(path, invalid.ToJsonString());
                bool rejected = false;
                try { SaveGame.Read(path); }
                catch (InvalidDataException) { rejected = true; }
                check(rejected, $"Invalid saved {property} fails explicitly.");
            }
            foreach (var world in saved["History"]!.AsArray().Append(saved["State"]))
            {
                world!.AsObject().Remove("Month");
                foreach (var settlement in world["Settlements"]!.AsArray())
                    settlement!.AsObject().Remove("ProductionRemainder");
            }
            File.WriteAllText(path, saved.ToJsonString());
            var legacy = SaveGame.Read(path);
            check(legacy.State.Month == 1 && legacy.State.Settlements.All(c => c.ProductionRemainder == 0),
                "Older saves without monthly fields resume in January with intact whole work.");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
        }
    }
}
