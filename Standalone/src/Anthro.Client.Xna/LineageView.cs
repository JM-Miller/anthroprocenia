using Anthro.Core;
using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private void OpenLineage(string nodeId)
    {
        OpenScreen(Screen.Lineage);
        branchFilter = ProgressionTree.Civilization;
        RebuildBranches();
        SelectBranch(nodeId);
        FitBranches(true);
        if (branchZoom < .65f && branchItems.TryGetValue(nodeId, out var focus))
        {
            branchZoom = .65f;
            branchPan = new Vector2(BranchViewport.Width, BranchViewport.Height) / 2 -
                (focus.Position + new Vector2(124, 31)) * branchZoom;
            ClampBranches();
        }
    }

    private void BuildLineageButtons()
    {
        BuildBranchButtons();
        if (!branchItems.TryGetValue(branchSelection, out var item)) return;
        buttons.Add(new(new Rectangle(820, 795, 360, 26), "CHOOSE THIS SUCCESSOR", () =>
        {
            Act(campaign.ChooseCivilization(0, item.Node.Id["civ:".Length..]));
            if (!messageError) OpenScreen(Screen.World);
        }, Live && campaign.ProgressionAvailable(0, item.Node.Id), Description:
            $"Carry your people's chronicle forward as {item.Node.Name}, if it is a recorded successor in this era. " +
            "Your settlements, earlier buildings and inherited traditions endure."));
    }

    private void DrawLineage()
    {
        DrawBranches();
        if (branchItems.TryGetValue(branchSelection, out var item))
            font.Draw(batch, FitText(item.Node.Name + " / RECORDED CULTURAL AND POLITICAL BRANCHES", 710, 1), 90, 801, Gold, 1);
    }
}
