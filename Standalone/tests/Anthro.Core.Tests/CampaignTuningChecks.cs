using System.Reflection;
using System.Text.Json;
using Anthro.Core;

public static class CampaignTuningChecks
{
    public static void Run(Action<bool, string> check)
    {
        void Invoke(Campaign campaign, string method, params object[] arguments) =>
            typeof(Campaign).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(campaign, arguments);

        Campaign Fixture(TuningLevel frequency = TuningLevel.Medium, TuningLevel damage = TuningLevel.Medium,
            TuningLevel aggression = TuningLevel.Medium, int seed = 7241)
        {
            var campaign = Campaign.Create(seed, disasterFrequency: frequency, disasterDamage: damage,
                aiAggression: aggression);
            foreach (var tile in campaign.State.Tiles) tile.Terrain = Terrain.Grass;
            campaign.State.Units.Clear();
            campaign.State.Settlements.Clear();
            campaign.State.SystemsEnabled = true;
            campaign.State.DefaultPeace = true;
            return campaign;
        }

        List<(int Turn, int Plot, int Severity)> Events(Campaign campaign)
        {
            var events = new List<(int, int, int)>();
            for (int turn = 1; turn <= 512; turn++)
            {
                campaign.State.Turn = turn;
                Invoke(campaign, "ResolveDisaster");
                events.AddRange(campaign.State.Disasters.Select(d => (d.Turn, d.Plot, d.Severity)));
                campaign.State.Disasters.Clear();
            }
            return events;
        }

        var levels = Enum.GetValues<TuningLevel>();
        var eventsByLevel = levels.Select(level => Events(Fixture(frequency: level))).ToArray();
        check(eventsByLevel.Zip(eventsByLevel.Skip(1)).All(pair =>
                pair.First.Count < pair.Second.Count && pair.First.All(pair.Second.Contains)),
            "Increasing disaster frequency produces strictly more seeded events while preserving every lower-level strike.");
        check(Events(Fixture()).SequenceEqual(eventsByLevel[1]) &&
                Events(Fixture(frequency: TuningLevel.VeryHigh)).SequenceEqual(eventsByLevel[3]),
            "Default frequency retains Medium behavior, and repeated seeds reproduce the same disaster months, plots and severities.");

        var sample = eventsByLevel[1][0];
        for (int i = 0; i < levels.Length; i++)
        {
            var campaign = Fixture(damage: levels[i]);
            var unit = new Unit { Id = campaign.State.NextId++, Owner = 0, Plot = sample.Plot, Health = 100 };
            var city = new Settlement
            {
                Id = campaign.State.NextId++, Owner = 0, Plot = sample.Plot, Food = 100, Production = 100
            };
            campaign.State.Units.Add(unit);
            campaign.State.Settlements.Add(city);
            campaign.State.Turn = sample.Turn;
            Invoke(campaign, "ResolveDisaster");
            double multiplier = new[] { .5, 1, 2, 4 }[i];
            check(campaign.State.Disasters.Single().Severity == sample.Severity &&
                    unit.Health == 100 - (int)Math.Ceiling(sample.Severity * 5 * multiplier) &&
                    city.Food == 100 - (int)Math.Ceiling(sample.Severity * multiplier) &&
                    city.Production == city.Food,
                $"{levels[i]} disaster damage changes actual health, food and construction work without rerolling the strike.");
            unit.Health = 1;
            city.Food = city.Production = 0;
            Invoke(campaign, "ResolveDisaster");
            check(unit.Health == 1 && city.Food == 0 && city.Production == 0,
                $"{levels[i]} disasters preserve the existing nonlethal and nonnegative loss limits.");
        }

        Campaign DiplomaticFixture(TuningLevel aggression, int seed, int turn, bool war = false)
        {
            var campaign = Fixture(aggression: aggression, seed: seed);
            campaign.State.Turn = turn;
            campaign.State.ActivePlayer = 1;
            campaign.State.MetNations.Add(1);
            campaign.State.Settlements.Add(new Settlement { Id = 10, Owner = 0, Plot = 330 });
            campaign.State.Settlements.Add(new Settlement { Id = 11, Owner = 1, Plot = 331 });
            if (war)
                campaign.State.Relations.Add(new DiplomaticRelation
                {
                    Actor = 0, Other = 1, Peace = false, LastChangedTurn = 1
                });
            return campaign;
        }

        int[] submissions = new int[4], wars = new int[4], peaceOffers = new int[4], randomPeaceOffers = new int[4];
        for (int seed = 0; seed < 64; seed++)
            for (int i = 0; i < levels.Length; i++)
            {
                var peaceful = DiplomaticFixture(levels[i], seed, 6);
                Invoke(peaceful, "PlanAiDiplomacy", 1);
                if (peaceful.State.Nations[0].OverlordId == 1) submissions[i]++;
                if (Campaign.AreHostile(peaceful.State, 0, 1)) wars[i]++;
                var hostile = DiplomaticFixture(levels[i], seed, 11, war: true);
                Invoke(hostile, "PlanAiDiplomacy", 1);
                if (hostile.State.DiplomaticProposals.Any(p => p.Actor == 1 && p.Treaty == DiplomaticTreaty.Peace)) peaceOffers[i]++;
                var randomHostile = DiplomaticFixture(levels[i], seed, 11, war: true);
                randomHostile.State.Nations[1].Gold = randomHostile.State.Nations[1].Culture = 1000;
                Invoke(randomHostile, "PlanRandomDiplomacy", 1);
                if (randomHostile.State.DiplomaticProposals.Count > 0) randomPeaceOffers[i]++;
            }
        check(submissions[0] == 0 && submissions[1] > 0 && submissions[2] > 0 && submissions[3] > 0,
            "Low aggression skips a normal subjugation audience, while Medium and higher levels pursue real submission.");
        check(wars[0] == 0 && wars[1] == 0 && wars[2] > 0 && wars[3] > wars[2],
            "Normal AI preserves peaceful diplomacy; High and VeryHigh initiate progressively more deterministic wars.");
        check(peaceOffers[0] > 0 && peaceOffers[1] > 0 && peaceOffers[2] > 0 && peaceOffers[3] == 0,
            "VeryHigh AI sustains wars longer before offering peace, rather than changing only a setup label.");
        check(randomPeaceOffers[0] > 0 && randomPeaceOffers[1] > 0 && randomPeaceOffers[2] > 0 && randomPeaceOffers[3] == 0,
            "Random diplomatic offers obey aggression's peace delay, including alliances and trade that would end war.");

        foreach (int invalid in new[] { -1, 4 })
            for (int option = 0; option < 3; option++)
            {
                bool rejected = false;
                try
                {
                    Campaign.Create(7241,
                        disasterFrequency: option == 0 ? (TuningLevel)invalid : TuningLevel.Medium,
                        disasterDamage: option == 1 ? (TuningLevel)invalid : TuningLevel.Medium,
                        aiAggression: option == 2 ? (TuningLevel)invalid : TuningLevel.Medium);
                }
                catch (ArgumentOutOfRangeException) { rejected = true; }
                check(rejected, $"Opening option {option} rejects undefined tuning value {invalid}.");
            }

        var legacy = JsonSerializer.Deserialize<World>("{}")!;
        check(legacy.DisasterFrequency == TuningLevel.Medium && legacy.DisasterDamage == TuningLevel.Medium &&
                legacy.AiAggression == TuningLevel.Medium,
            "World payloads predating tuning retain normal disaster and AI behavior when the fields are absent.");
        var tuned = Fixture(TuningLevel.Low, TuningLevel.VeryHigh, TuningLevel.High).State;
        var restored = JsonSerializer.Deserialize<World>(JsonSerializer.Serialize(tuned))!;
        check(restored.DisasterFrequency == TuningLevel.Low && restored.DisasterDamage == TuningLevel.VeryHigh &&
                restored.AiAggression == TuningLevel.High,
            "World serialization keeps the three tuning choices independently.");
    }
}
