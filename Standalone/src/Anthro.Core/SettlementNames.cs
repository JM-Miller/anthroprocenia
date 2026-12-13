namespace Anthro.Core;

/// <summary>Attested names in authored order; archaeological labels do not imply capitals.</summary>
public static class SettlementNames
{
    public static IReadOnlyList<string> ForCivilization(string civilizationId) =>
        civilizationId is not null && GameContent.Metadata.Settlements.TryGetValue(civilizationId, out var names) ? names :
            throw new ArgumentException($"Unknown civilization id '{civilizationId ?? "<null>"}'. Use an Id from CivilizationCatalog.Eras.", nameof(civilizationId));
}
