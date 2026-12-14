using Anthro.Core;
using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private string ResearchTurnText(string id) => campaign.ResearchTurnsRemaining(0, id) is int turns ?
        $"{turns} TURNS" : "NO YIELD";

    private string ResearchCostTooltip(ProgressionNode node)
    {
        if (node.Tree is not (ProgressionTree.Technology or ProgressionTree.Civic)) return "";
        bool civic = node.Tree == ProgressionTree.Civic;
        var nation = campaign.State.Nations[0];
        return $"Requires {campaign.ResearchCostRequired(node.Id):0.###} {(civic ? "culture" : "knowledge")}; " +
            $"{Campaign.ResearchReserves(nation, civic):0.###} held, {campaign.ResearchYieldPerTurn(0, civic)} per turn. " +
            "Estimated turns use current yields and reserves; changing households, unrest, tribute or trade can change the forecast.";
    }

}
