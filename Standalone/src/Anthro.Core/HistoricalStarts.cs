namespace Anthro.Core;

public sealed partial class Campaign
{
    private void ApplyCivilizationName(Nation nation, CivilizationDefinition civilization)
    {
        nation.Name = nation.HistoricalPeopleId.Length > 0
            ? HistoricalGeography.ForPeople(nation.HistoricalPeopleId).DisplayName
            : HistoricalGeography.PeopleName(civilization.Name);
    }

    private void RefreshPeopleNames()
    {
        foreach (var group in State.Nations.Where(n => n.CivilizationId.Length > 0 && n.HistoricalPeopleId.Length == 0)
                     .GroupBy(n => n.CivilizationId))
        {
            var nations = group.OrderBy(n => n.Id).ToArray();
            string name = HistoricalGeography.PeopleName(CivilizationCatalog.Get(group.Key).Name);
            nations[0].Name = name;
            if (nations.Length == 1) continue;
            var home = HistoricalGeography.ForCivilization(group.Key);
            double homeX = EarthProjection.Project(home.Longitude, home.Latitude).X;
            var locations = nations.Select(n =>
            {
                int plot = n.HomelandPlot;
                if (plot < 0)
                    plot = State.Settlements.Where(c => c.Owner == n.Id).Select(c => c.Plot)
                        .Concat(State.Units.Where(u => u.Owner == n.Id).Select(u => u.Plot))
                        .DefaultIfEmpty(-1).First();
                // Legacy saves lack an origin plot. A landless legacy people's attested
                // homeland is the only supported geographic anchor, not an invented identity.
                double x = plot < 0 ? homeX : (plot % State.Width + .5) / State.Width;
                double y = plot < 0 ? EarthProjection.Project(home.Longitude, home.Latitude).Y :
                    (plot / State.Width + .5) / State.Height;
                x -= homeX;
                x -= Math.Floor(x + .5);
                return (Nation: n, X: x, Y: y);
            }).ToArray();
            NameBranches(locations, "", name, nations[0].Id);
        }
    }

    private static void NameBranches((Nation Nation, double X, double Y)[] locations,
        string qualifier, string name, int primary)
    {
        if (locations.Length == 1)
        {
            if (locations[0].Nation.Id != primary)
                locations[0].Nation.Name = qualifier + name;
            return;
        }
        double width = locations.Max(p => p.X) - locations.Min(p => p.X);
        double height = locations.Max(p => p.Y) - locations.Min(p => p.Y);
        bool eastWest = width * EarthProjection.AspectRatio > height;
        var ordered = eastWest
            ? locations.OrderBy(p => p.X).ThenBy(p => p.Y).ThenBy(p => p.Nation.Id).ToArray()
            : locations.OrderBy(p => p.Y).ThenBy(p => p.X).ThenBy(p => p.Nation.Id).ToArray();
        int middle = ordered.Length / 2;
        NameBranches(ordered[..middle], (eastWest ? "Western " : "Northern ") + qualifier, name, primary);
        NameBranches(ordered[middle..], (eastWest ? "Eastern " : "Southern ") + qualifier, name, primary);
    }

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
