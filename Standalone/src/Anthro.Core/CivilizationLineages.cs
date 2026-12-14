namespace Anthro.Core;

public enum CivilizationLinkKind { CulturalOrPolityContinuity, RegionalOrInfluence }

/// <summary>Historical cultural/political relationships, used as playable succession branches rather than biological ancestry.</summary>
public sealed record CivilizationLineage(string PredecessorId, string SuccessorId,
    CivilizationLinkKind Kind, string Note);

public static class CivilizationLineages
{
    public static IReadOnlyList<CivilizationLineage> Links => GameContent.Metadata.Lineages;

    public static IReadOnlyList<CivilizationLineage> Predecessors(string civilizationId)
    {
        CivilizationCatalog.Get(civilizationId);
        return GameContent.Metadata.Incoming.TryGetValue(civilizationId, out var links) ? links : Array.Empty<CivilizationLineage>();
    }

    public static IReadOnlyList<CivilizationLineage> Successors(string civilizationId)
    {
        CivilizationCatalog.Get(civilizationId);
        return GameContent.Metadata.Outgoing.TryGetValue(civilizationId, out var links) ? links : Array.Empty<CivilizationLineage>();
    }
}
