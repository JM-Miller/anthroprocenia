namespace Anthro.Core;

public static class HistoricalIdentities
{
    // These are era-qualified regional associations, not exclusive ethnic pedigrees.
    private static readonly IReadOnlyDictionary<string, string[]> CrossReferences = new Dictionary<string, string[]>
    {
        ["e0-xia"] = ["people-yangshao", "people-hongshan", "people-hemudu"],
        ["e0-harrapans"] = ["people-mehrgarh"],
        ["e0-aegyptians"] = ["people-badarian"],
        ["e2-romans"] = ["people-samnites", "people-umbrians"],
        ["e2-belgae"] = ["people-nervii"],
        ["e2-suebi"] = ["people-marcomanni", "people-quadi"],
        ["e5-inca"] = ["people-chimu", "people-chachapoya", "people-chincha", "people-lupaqa",
            "people-canari", "people-canas"],
    };

    public static IReadOnlyList<HistoricalPeople> ForCivilization(string civilizationId)
    {
        _ = CivilizationCatalog.Get(civilizationId);
        return CrossReferences.TryGetValue(civilizationId, out var ids)
            ? ids.Select(HistoricalGeography.ForPeople).ToArray() : [];
    }
}
