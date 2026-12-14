using Anthro.Core;
using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private static readonly IReadOnlyDictionary<string, Color> CivilizationColors = BuildCivilizationColors();

    private static IReadOnlyDictionary<string, Color> BuildCivilizationColors()
    {
        var colors = new Dictionary<string, Color>(StringComparer.Ordinal);
        Assign(new Color(79, 28, 112), ["e0-italics", "e1-etruscans", "e1-latins", "e2-romans",
            "e4-byzantines", "e4-papacy", "e5-genoans", "e5-venitians", "e5-sicilians", "e8-san-marino"]);
        Assign(new Color(210, 114, 122), ["e0-celts", "e1-gaels", "e2-scotii", "e3-britons", "e3-picts",
            "e3-angles", "e3-saxons", "e3-jutes", "e5-english", "e5-scottish", "e7-british", "e8-united-kingdom"]);
        Assign(new Color(230, 126, 34), ["e0-germanic", "e2-suebi", "e4-franks",
            "e6-dutch", "e7-belgians", "e8-netherlanders"]);
        Assign(new Color(35, 131, 77), ["e0-olmecs", "e1-nahuas", "e3-toltecs",
            "e4-mexica", "e5-aztecs", "e7-mexicans"]);
        Assign(new Color(45, 138, 81), ["e0-xia", "e1-shang", "e2-zhou", "e3-han",
            "e4-tang", "e5-ming", "e6-qin", "e8-chinese"]);
        Color[] palette = [new(168, 61, 54), new(55, 105, 160), new(39, 137, 126), new(144, 71, 157),
            new(191, 121, 59), new(73, 126, 69), new(88, 86, 158), new(174, 76, 110),
            new(128, 104, 53), new(54, 125, 151), new(153, 77, 48), new(109, 68, 123)];
        foreach (var civilization in CivilizationCatalog.Eras.SelectMany(e => e.Civilizations)
            .OrderBy(c => c.EraId).ThenBy(c => c.Id, StringComparer.Ordinal))
        {
            if (colors.ContainsKey(civilization.Id)) continue;
            var predecessor = CivilizationLineages.Predecessors(civilization.Id)
                .OrderBy(link => link.Kind).ThenBy(link => CivilizationCatalog.Get(link.PredecessorId).EraId)
                .ThenBy(link => link.PredecessorId, StringComparer.Ordinal).FirstOrDefault();
            if (predecessor is not null)
                colors.Add(civilization.Id, colors[predecessor.PredecessorId]);
            else
            {
                uint hash = 2166136261;
                foreach (char letter in civilization.Name) hash = unchecked((hash ^ letter) * 16777619);
                colors.Add(civilization.Id, palette[hash % (uint)palette.Length]);
            }
        }
        return colors;

        void Assign(Color color, string[] ids)
        {
            foreach (string id in ids)
            {
                CivilizationCatalog.Get(id);
                colors.Add(id, color);
            }
        }
    }

    private static Color CivilizationColor(string id) => id.Length == 0 ? new Color(168, 61, 54) :
        CivilizationColors.TryGetValue(id, out var color) ? color :
            throw new ArgumentException("Unknown civilization color: " + id, nameof(id));

    private Color TerritoryColor(int owner) => CivilizationColor(View.Nations[owner].CivilizationId);
}
