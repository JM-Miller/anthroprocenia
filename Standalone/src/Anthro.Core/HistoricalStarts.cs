namespace Anthro.Core;

public sealed partial class Campaign
{
    private void ApplyCivilizationName(Nation nation, CivilizationDefinition civilization)
    {
        nation.Name = (nation.HistoricalPeopleId.Length > 0
            ? HistoricalGeography.ForPeople(nation.HistoricalPeopleId).DisplayName
            : HistoricalGeography.PeopleName(civilization.Name)).Replace("Western ", "").Replace("Eastern ", "")
            .Replace("Northern ", "").Replace("Southern ", "");
    }

    private void RefreshPeopleNames()
    {
        if (batchingTurn)
        {
            peopleNamesPending = true;
            return;
        }
        var names = NationDisplayNames(State);
        foreach (var nation in State.Nations)
            nation.Name = names[nation.Id];
    }

    public static string NationDisplayName(World world, Nation nation) =>
        NationDisplayNames(world)[nation.Id];

    public static IReadOnlyDictionary<int, string> NationDisplayNames(World world)
    {
        var capitals = world.Settlements.GroupBy(c => c.Owner).ToDictionary(g => g.Key, g => g.MinBy(c => c.Id)!);
        var result = new Dictionary<int, string>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var nation in world.Nations.OrderBy(n => world.SystemsEnabled && capitals.ContainsKey(n.Id) ? 0 : 1).ThenBy(n => n.Id))
        {
            var capital = world.SystemsEnabled ? capitals.GetValueOrDefault(nation.Id) : null;
            string people = nation.HistoricalPeopleId.Length > 0
                ? HistoricalGeography.ForPeople(nation.HistoricalPeopleId).DisplayName
                : nation.CivilizationId.Length > 0
                    ? HistoricalGeography.PeopleName(CivilizationCatalog.Get(nation.CivilizationId).Name) : nation.Name;
            int plot = capital?.Plot ?? nation.HomelandPlot;
            int row = plot >= 0 ? plot / world.Width : world.Height / 2;
            int column = plot >= 0 ? plot % world.Width : world.Width / 2;
            string[] directions = [row < world.Height / 2 ? "Northern" : "Southern",
                column < world.Width / 2 ? "Western" : "Eastern",
                row < world.Height / 2 ? "Southern" : "Northern",
                column < world.Width / 2 ? "Eastern" : "Western"];
            IEnumerable<string> Variants(string basis)
            {
                yield return basis;
                foreach (string direction in directions) yield return direction + " " + basis;
            }
            var bases = new List<string> { capital?.Name ?? people };
            if (nation.HistoricalPeopleId.Length > 0)
                bases.AddRange(HistoricalGeography.ForPeople(nation.HistoricalPeopleId).Settlements);
            if (nation.CivilizationId.Length > 0)
                bases.AddRange(SettlementNames.ForCivilization(nation.CivilizationId));
            string? name = bases.SelectMany(Variants).FirstOrDefault(s => s.Length <= 64 && used.Add(s));
            if (name is null)
                for (int ordinal = 2; ; ordinal++)
                {
                    string suffix = $" {ordinal}";
                    string candidate = bases[0][..Math.Min(bases[0].Length, 64 - suffix.Length)] + suffix;
                    if (!used.Add(candidate)) continue;
                    name = candidate;
                    break;
                }
            result.Add(nation.Id, name);
        }
        return result;
    }

    internal static bool LegacyCapitalName(World world, Nation nation)
    {
        var capital = Capital(world, nation.Id);
        return capital is not null && (nation.Name == capital.Name ||
            nation.Name == "Northern " + SettlementDemonym(capital.Name) ||
            nation.Name == "Southern " + SettlementDemonym(capital.Name));
    }

    public static string SettlementDemonym(string name) => name switch
    {
        "Rome" => "Romans", "Athens" => "Athenians", "Sparta" => "Spartans",
        "Paris" => "Parisians", "London" => "Londoners", "New York" => "New Yorkers",
        "Memphis" => "Memphites", "Uruk" => "Urukites", "Ur" => "Urians",
        "Beijing" => "Beijingers", "Cairo" => "Cairenes",
        _ when name.EndsWith("a", StringComparison.OrdinalIgnoreCase) => name[..^1] + "ans",
        _ when name.EndsWith("e", StringComparison.OrdinalIgnoreCase) => name[..^1] + "ians",
        _ => name + "ians"
    };

    public static double GeographicDistance(double longitudeA, double latitudeA, double longitudeB, double latitudeB)
    {
        double radians = Math.PI / 180;
        double sinLatitude = Math.Sin((latitudeB - latitudeA) * radians / 2);
        double sinLongitude = Math.Sin((longitudeB - longitudeA) * radians / 2);
        double arc = sinLatitude * sinLatitude + Math.Cos(latitudeA * radians) *
            Math.Cos(latitudeB * radians) * sinLongitude * sinLongitude;
        return 12742 * Math.Asin(Math.Sqrt(Math.Clamp(arc, 0, 1)));
    }

    private List<int> HistoricalStarts()
    {
        var state = State;
        var land = Enumerable.Range(0, state.Tiles.Length).Where(p => state.Tiles[p].IsLand).ToArray();
        var unavailable = new bool[state.Tiles.Length];
        var starts = new List<int>(state.Nations.Count);
        foreach (var nation in state.Nations)
        {
            var home = HistoricalGeography.ForCivilization(nation.CivilizationId);
            var people = nation.HistoricalPeopleId.Length == 0 ? null :
                HistoricalGeography.ForPeople(nation.HistoricalPeopleId);
            var target = EarthProjection.Project(people?.Longitude ?? home.Longitude, people?.Latitude ?? home.Latitude);
            int best = -1;
            double bestDistance = double.PositiveInfinity;
            foreach (int plot in land)
            {
                if (unavailable[plot]) continue;
                int row = plot / state.Width;
                double dx = Math.Abs((plot % state.Width + .5 + (row & 1) * .5) / state.Width - target.X);
                dx = Math.Min(dx, 1 - dx) * EarthProjection.AspectRatio;
                double dy = (row + .5) / state.Height - target.Y;
                double distance = dx * dx + dy * dy;
                if (distance >= bestDistance) continue;
                best = plot;
                bestDistance = distance;
            }
            if (best < 0)
                throw new ArgumentException("This chart cannot fit every people's historical start at legal founding distances. Choose a larger chart.");
            starts.Add(best);
            unavailable[best] = true;
            foreach (int neighbor in state.Neighbors(best))
            {
                unavailable[neighbor] = true;
                foreach (int outer in state.Neighbors(neighbor)) unavailable[outer] = true;
            }
        }
        return starts;
    }
}
