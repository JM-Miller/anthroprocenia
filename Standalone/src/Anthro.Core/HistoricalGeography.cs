namespace Anthro.Core;

public sealed record HistoricalHomeland(string CivilizationId, double Longitude, double Latitude, string Region);

public sealed record HistoricalPeople(string Id, string Name, double Longitude, double Latitude,
    string Region, IReadOnlyList<string> Settlements)
{
    public string DisplayName => HistoricalGeography.PeopleName(Name);
}

/// <summary>Approximate historical centers, not borders or date-specific sovereignty.</summary>
public static class HistoricalGeography
{
    public static IReadOnlyDictionary<string, HistoricalHomeland> Civilizations => GameContent.Metadata.Homelands;
    public static IReadOnlyList<HistoricalPeople> RelatedPeoples => GameContent.Metadata.Peoples;

    public static HistoricalHomeland ForCivilization(string civilizationId) =>
        civilizationId is not null && Civilizations.TryGetValue(civilizationId, out var home) ? home :
            throw new ArgumentException($"Unknown civilization id '{civilizationId ?? "<null>"}'.", nameof(civilizationId));

    public static HistoricalPeople ForPeople(string peopleId) =>
        peopleId is not null && GameContent.Metadata.PeopleById.TryGetValue(peopleId, out var people) ? people :
            throw new ArgumentException($"Unknown historical people id '{peopleId ?? "<null>"}'.", nameof(peopleId));

    public static string PeopleName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        foreach (string suffix in new[] { " culture", " tradition", " complex", " horizon" })
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) return name[..^suffix.Length];
        return name;
    }
}
