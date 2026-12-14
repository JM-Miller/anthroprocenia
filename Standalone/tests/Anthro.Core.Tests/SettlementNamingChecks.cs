using Anthro.Core;
using System.Text;

internal static class SettlementNamingChecks
{
    public static void Run(Action<bool, string> check)
    {
        var kits = CivilizationCatalog.Eras.SelectMany(e => e.Civilizations).ToArray();
        check(kits.Length == 252 && kits.All(c =>
        {
            var names = SettlementNames.ForCivilization(c.Id);
            return names.Count == 64 && names.All(n => n.Length is > 0 and <= 64 && n == n.Trim()) &&
                names.Select(Key).Distinct(StringComparer.Ordinal).Count() == 64;
        }), "All 252 unchanged civilization kits have exactly 64 bounded, globally comparable names.");

        check(kits.All(c => new[] { 7241, -1943 }.All(seed =>
                SettlementNames.Next(Fixture(seed, c.Id), 0) == SettlementNames.ForCivilization(c.Id)[0])),
            "A unique civilization kit always receives its curated first seat when that seat is available.");

        check(kits.All(c =>
        {
            var capitals = Enumerable.Range(0, 12)
                .Select(seed => SettlementNames.Next(Fixture(seed, c.Id, c.Id), 0)).ToArray();
            return capitals.Distinct().Count() > 1 && capitals.Any(n => n != SettlementNames.ForCivilization(c.Id)[0]);
        }), "Duplicate-kit capitals are seed-randomized even before the second nation has founded.");

        var unique = Fixture(7241, "e0-caralans", "e0-olmecs");
        var caralanNames = SettlementNames.ForCivilization("e0-caralans");
        Add(unique, 1, "c-a-r-á-l");
        string replacement = SettlementNames.Next(unique, 0);
        check(replacement != caralanNames[0] && caralanNames.Contains(replacement),
            "An occupied historical capital falls back to an unused pool name, ignoring case, accents and punctuation.");

        var blocked = Fixture(7241, "e0-caralans", "e0-olmecs");
        foreach (string name in caralanNames.Where(n => n != "Áspero"))
            Add(blocked, 1, Equivalent(name));
        check(SettlementNames.Next(blocked, 0) == "Áspero",
            "Selection checks every map-wide name and finds the sole unused candidate instead of inventing an early fallback.");
        Add(blocked, 1, "aS-PE.RO");
        string offshoot = SettlementNames.Next(blocked, 0);
        check(!caralanNames.Contains(offshoot) && !blocked.Settlements.Any(c => Key(c.Name) == Key(offshoot)) &&
                offshoot.Length <= 64,
            "Only exhaustion of all 64 normalized names permits a unique fictional offshoot.");

        var duplicate = Fixture(7241, "e2-romans", "e2-romans");
        string firstCapital = Draw(duplicate, 0);
        string secondCapital = Draw(duplicate, 1);
        check(Key(firstCapital) != Key(secondCapital) &&
                SettlementNames.ForCivilization("e2-romans").Contains(firstCapital) &&
                SettlementNames.ForCivilization("e2-romans").Contains(secondCapital),
            "Duplicate-kit nations receive distinct capitals from the full ordinary pool.");

        string[] Sequence(int seed)
        {
            var world = Fixture(seed, "e2-romans", "e2-romans");
            return Enumerable.Range(0, 100).Select(i => Draw(world, i % 2)).ToArray();
        }
        var sequence = Sequence(7241);
        var romanPool = SettlementNames.ForCivilization("e2-romans");
        check(sequence.SequenceEqual(Sequence(7241)) && !sequence.SequenceEqual(Sequence(7242)) &&
                sequence.Select(Key).Distinct().Count() == sequence.Length &&
                sequence.Take(64).All(romanPool.Contains) && sequence.Skip(64).All(n => !romanPool.Contains(n)),
            "Seeded sampling is repeatable, changes with the campaign seed, and never repeats through exhaustion.");

        var ordinary = Fixture(7241, "e2-romans");
        Draw(ordinary, 0);
        string[] ordinaryNames = Enumerable.Range(0, 20).Select(_ => Draw(ordinary, 0)).ToArray();
        check(!ordinaryNames.SequenceEqual(romanPool.Skip(1).Take(20)) &&
                ordinaryNames.All(romanPool.Contains),
            "Ordinary settlements are randomly ordered rather than following the historical list.");

        var global = Fixture(1937, kits.Select(c => c.Id).ToArray());
        for (int round = 0; round < 4; round++)
            for (int owner = 0; owner < kits.Length; owner++) Draw(global, owner);
        check(global.Settlements.Select(c => Key(c.Name)).Distinct().Count() == global.Settlements.Count,
            "Shared historical and fictional names remain unique across all 252 kits on the same map.");

        var suffixes = Fixture(7241, "e0-caralans", "e0-olmecs");
        foreach (string name in caralanNames) Add(suffixes, 1, name);
        foreach (string prefix in new[] { "New", "Upper", "Lower", "River", "Hill", "Valley", "Lake", "Forest" })
            foreach (string name in caralanNames) Add(suffixes, 1, prefix + " " + name);
        string lastResort = Draw(suffixes, 0);
        string another = SettlementNames.Next(suffixes, 0);
        check(lastResort.EndsWith(" 2", StringComparison.Ordinal) && another.EndsWith(" 3", StringComparison.Ordinal) &&
                Key(lastResort) != Key(another) && lastResort.Length <= 64 && another.Length <= 64,
            "Even exhausted offshoot variants advance to unused bounded ordinal names.");

        LegacyNames(check);
    }

    private static World Fixture(int seed, params string[] civilizationIds) => new()
    {
        Seed = seed,
        Nations = civilizationIds.Select((id, owner) => new Nation { Id = owner, CivilizationId = id }).ToList()
    };

    private static void Add(World world, int owner, string name) =>
        world.Settlements.Add(new Settlement { Id = world.NextId++, Owner = owner, Name = name });

    private static string Draw(World world, int owner)
    {
        string name = SettlementNames.Next(world, owner);
        Add(world, owner, name);
        return name;
    }

    private static string Key(string name) => string.Concat(name.Normalize(NormalizationForm.FormD)
        .Where(char.IsLetterOrDigit)).ToUpperInvariant();

    private static string Equivalent(string name) => string.Join("-", Key(name).ToLowerInvariant().ToCharArray());

    private static void LegacyNames(Action<bool, string> check)
    {
        string path = Path.GetFullPath("settlement-naming-checks-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var campaign = Campaign.Create(7241, civilizationId: "e0-caralans");
            foreach (var world in campaign.History.Append(campaign.State))
            {
                world.Settlements[0].Name = "Legacy Áspero";
                world.Settlements[1].Name = "Legacy AS-PERO";
            }
            var prior = campaign.History.Append(campaign.State).Select(w => w.Settlements.Select(c => c.Name).ToArray()).ToArray();
            string next = SettlementNames.Next(campaign.State, 0);
            SaveGame.Write(campaign, path);
            var loaded = SaveGame.Read(path);
            check(loaded.History.Append(loaded.State).Select((w, i) =>
                    w.Settlements.Select(c => c.Name).SequenceEqual(prior[i])).All(same => same) &&
                    SettlementNames.Next(loaded.State, 0) == next,
                "Legacy names, including accent/punctuation variants, and seeded future choices survive save/load unchanged.");
        }
        finally
        {
            foreach (string file in new[] { path, path + ".bak", path + ".tmp" })
                if (File.Exists(file)) File.Delete(file);
        }
    }
}
