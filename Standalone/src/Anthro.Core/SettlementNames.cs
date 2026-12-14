using System.Globalization;
using System.Text;

namespace Anthro.Core;

/// <summary>Historical names followed by fictional regional offshoots; site labels do not imply capitals.</summary>
public static class SettlementNames
{
    public static string Next(World world, int owner)
    {
        var nation = world.Nations[owner];
        IReadOnlyList<string> names = nation.CivilizationId.Length == 0
            ? ["FIRST HEARTH", "RIVER HEARTH", "HILL HEARTH"] : ForCivilization(nation.CivilizationId);
        if (nation.HistoricalPeopleId.Length > 0)
            names = HistoricalGeography.ForPeople(nation.HistoricalPeopleId).Settlements.Concat(names).ToArray();
        var used = world.Settlements.Select(c => NameKey(c.Name)).ToHashSet(StringComparer.Ordinal);
        bool capital = !world.Settlements.Any(c => c.Owner == owner);
        bool uniqueKit = world.Nations.Count(n => n.CivilizationId == nation.CivilizationId) == 1;
        if (capital && uniqueKit && !used.Contains(NameKey(names[0]))) return names[0];

        // A stable seeded permutation samples without replacement, including duplicate-kit capitals.
        var shuffled = names.OrderBy(n => Rank(world.Seed, owner, nation.CivilizationId, n))
            .ThenBy(n => n, StringComparer.Ordinal).ToArray();
        string? available = shuffled.FirstOrDefault(n => !used.Contains(NameKey(n)));
        if (available is not null) return available;

        // These are in-world offshoots, only considered after the entire supplied pool is occupied.
        foreach (string prefix in new[] { "New", "Upper", "Lower", "River", "Hill", "Valley", "Lake", "Forest" })
            foreach (string basis in shuffled)
            {
                string variant = prefix + " " + basis[..Math.Min(basis.Length, 63 - prefix.Length)];
                if (!used.Contains(NameKey(variant))) return variant;
            }
        for (int ordinal = 2; ; ordinal++)
        {
            string suffix = $" {ordinal}";
            string basis = shuffled[0];
            string name = basis[..Math.Min(basis.Length, 64 - suffix.Length)] + suffix;
            if (!used.Contains(NameKey(name))) return name;
        }
    }

    internal static string NameKey(string name)
    {
        var key = new StringBuilder(name.Length);
        foreach (char c in name.Normalize(NormalizationForm.FormD))
            if (char.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c))
                key.Append(char.ToUpperInvariant(c));
        return key.ToString();
    }

    private static uint Rank(int seed, int owner, string civilizationId, string name)
    {
        unchecked
        {
            uint hash = 2166136261u;
            foreach (char c in civilizationId) hash = (hash ^ c) * 16777619u;
            hash = (hash ^ (uint)seed) * 16777619u;
            hash = (hash ^ (uint)owner) * 16777619u;
            foreach (char c in name) hash = (hash ^ c) * 16777619u;
            hash ^= hash >> 16;
            hash *= 0x7feb352du;
            hash ^= hash >> 15;
            hash *= 0x846ca68bu;
            return hash ^ (hash >> 16);
        }
    }

    internal static void Normalize(World world)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int renamed = 0;
        foreach (var city in world.Settlements.OrderBy(c => c.Id))
            if (!used.Add(city.Name))
            {
                city.Name = Next(world, city.Owner);
                used.Add(city.Name);
                renamed++;
            }
        if (renamed == 0) return;
        world.Chronicle.Add($"T{world.Turn}  {renamed} holds adopt distinct settlement names.");
        if (world.Chronicle.Count > 80) world.Chronicle.RemoveRange(0, world.Chronicle.Count - 80);
    }

    public static IReadOnlyList<string> ForCivilization(string civilizationId) =>
        civilizationId is not null && GameContent.Metadata.Settlements.TryGetValue(civilizationId, out var names) ? names :
            throw new ArgumentException($"Unknown civilization id '{civilizationId ?? "<null>"}'. Use an Id from CivilizationCatalog.Eras.", nameof(civilizationId));
}
