namespace Anthro.Core;

public sealed partial class Campaign
{

    private World? yieldWorld;

    private (int Id, int Owner, int Plot)[] yieldCities = [];

    private Dictionary<int, KitBonus> featureYields = [];

    private int yieldFeatureCount = -1;

    private readonly Dictionary<MapFeature, (int City, int Distance)> featureAssignments = [];

    private KitBonus WorldSystemsBonus(Settlement city)
    {
        if (!State.SystemsEnabled)
            return new();
        bool rebuild = !ReferenceEquals(yieldWorld, State) || yieldFeatureCount != State.Features.Count || yieldCities.Length > State.Settlements.Count;
        if (!rebuild)
            for (int i = 0; i < yieldCities.Length; i++)
                if (yieldCities[i].Id != State.Settlements[i].Id || yieldCities[i].Plot != State.Settlements[i].Plot)
                {
                    rebuild = true;
                    break;
                }

        if (rebuild)
        {
            yieldWorld = State;
            yieldFeatureCount = State.Features.Count;
            yieldCities = [];
            featureYields = [];
            featureAssignments.Clear();
        }

        if (yieldCities.Length != State.Settlements.Count)
        {
            for (int i = yieldCities.Length; i < State.Settlements.Count; i++)
            {
                var added = State.Settlements[i];
                foreach (var feature in State.Features)
                {
                    if (feature.Kind is not (MapFeatureKind.Resource or MapFeatureKind.NaturalWonder))
                        continue;
                    int distance = State.Distance(added.Plot, feature.Plot);
                    var previous = featureAssignments.GetValueOrDefault(feature, (City: -1, Distance: 3));
                    if (distance > 2 || distance > previous.Distance || distance == previous.Distance && added.Id >= previous.City)
                        continue;
                    if (previous.City >= 0)
                        Adjust(previous.City, feature.Bonus, -1);
                    Adjust(added.Id, feature.Bonus, 1);
                    featureAssignments[feature] = (added.Id, distance);
                }
            }

            yieldCities = State.Settlements.Select(c => (c.Id, c.Owner, c.Plot)).ToArray();
        }

        var bonus = featureYields.GetValueOrDefault(city.Id) ?? new();
        return new(Math.Min(6, bonus.Gold), Math.Min(6, bonus.Food), Math.Min(6, bonus.Science), Math.Min(6, bonus.Production));
        void Adjust(int id, KitBonus change, int sign)
        {
            var prior = featureYields.GetValueOrDefault(id) ?? new();
            featureYields[id] = new(prior.Gold + change.Gold * sign, prior.Food + change.Food * sign, prior.Science + change.Science * sign, prior.Production + change.Production * sign);
        }
    }
}
