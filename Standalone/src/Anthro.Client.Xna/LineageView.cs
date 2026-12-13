using Anthro.Core;
using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private string lineageFocus = "";

    private void OpenLineage(string nodeId)
    {
        lineageFocus = nodeId;
        ResetScroll("lineage-parents");
        ResetScroll("lineage-successors");
        OpenScreen(Screen.Lineage);
    }

    private ProgressionNode[] LineageParents() => campaign.ProgressionPrerequisites(0, lineageFocus)
        .Select(ProgressionCatalog.Get).OrderBy(n => n.Era).ThenBy(n => n.Name).ToArray();

    private ProgressionNode[] LineageChildren() => ProgressionCatalog.Nodes
        .Where(n => n.Tree == ProgressionTree.Civilization &&
            campaign.ProgressionPrerequisites(0, n.Id).Contains(lineageFocus))
        .OrderBy(n => n.Era).ThenBy(n => n.Name).ToArray();

    private static Rectangle LineageBounds(int index, int y, double offset) =>
        new(90 + index * 270 - ScrollPixels(offset), y, 250, 58);

    private void BuildLineageButtons()
    {
        var parents = LineageParents();
        var children = LineageChildren();
        var parentViewport = new Rectangle(90, 300, 1060, 78);
        var childViewport = new Rectangle(90, 595, 1060, 78);
        double parentOffset = PaneScrollbar("lineage-parents", new Rectangle(90, 385, 1060, 22),
            parentViewport, parents.Length == 0 ? 0 : (parents.Length - 1) * 270 + 250, horizontal: true);
        double childOffset = PaneScrollbar("lineage-successors", new Rectangle(90, 680, 1060, 22),
            childViewport, children.Length == 0 ? 0 : (children.Length - 1) * 270 + 250, horizontal: true);
        void Nodes(IEnumerable<ProgressionNode> nodes, Rectangle viewport, double offset)
        {
            int index = 0;
            foreach (var node in nodes)
            {
                string id = node.Id;
                var bounds = LineageBounds(index++, viewport.Y, offset);
                if (InScrollViewport(bounds, viewport))
                    buttons.Add(new(bounds, node.Name, () =>
                    {
                        // optionalAudio.PlayEffect(AudioCue.Select);
                        OpenLineage(id);
                    }, Clip: viewport, Description:
                        $"Make {node.Name} the focus of the lineage chart, showing its earlier roots and later successor peoples. This traces a heritage; it does not adopt the people."));
            }
        }
        Nodes(parents, parentViewport, parentOffset);
        Nodes(children, childViewport, childOffset);
        if (Live && campaign.ProgressionAvailable(0, lineageFocus))
            buttons.Add(new(new Rectangle(820, 748, 360, 54), "CHOOSE THIS SUCCESSOR",
                () =>
                {
                    // optionalAudio.PlayEffect(AudioCue.Confirm);
                    Act(campaign.ChooseCivilization(0, lineageFocus["civ:".Length..]));
                }, Description:
                    $"Carry your people's chronicle forward as {ProgressionCatalog.Get(lineageFocus).Name}. This adopts the eligible successor while retaining your holds, earlier buildings and inherited traditions."));
    }

    private void DrawLineage()
    {
        var focus = ProgressionCatalog.Get(lineageFocus);
        var parents = LineageParents();
        var children = LineageChildren();
        font.Draw(batch, "CULTURAL AND POLITICAL PREDECESSORS", 90, 249, Light, 1);
        font.Draw(batch, "SUCCESSOR PEOPLES", 90, 557, Light, 1);
        var focusBounds = new Rectangle(360, 440, 560, 76);
        GlassPanel(focusBounds);
        Icon("council", new Rectangle(374, 456, 42, 42), Light);
        font.Draw(batch, FitText(focus.Name, 480, 2), 430, 459, Light);
        font.Draw(batch, CivilizationCatalog.Eras[focus.Era].Name, 430, 492, Light, 1);
        void Links(ProgressionNode[] nodes, int y, bool earlier)
        {
            double offset = ScrollMotion(earlier ? "lineage-parents" : "lineage-successors").Position;
            var clip = new Rectangle(90, earlier ? 280 : 516, 1060, 160);
            DrawUiClipped(clip, () =>
            {
                for (int i = 0; i < nodes.Length; i++)
                {
                    var bounds = LineageBounds(i, y, offset);
                    var from = new Vector2(bounds.Center.X, earlier ? bounds.Bottom : bounds.Top);
                    var to = new Vector2(focusBounds.Center.X, earlier ? focusBounds.Top : focusBounds.Bottom);
                    Line(from, to, Teal * .8f, 2);
                    if (bounds.Right > clip.Left && bounds.Left < clip.Right)
                    {
                        font.Draw(batch, FitText(CivilizationCatalog.Eras[nodes[i].Era].Name, bounds.Width, 1),
                            bounds.X, bounds.Bottom + 10, Light, 1);
                    }
                }
            });
        }
        Links(parents, 300, true);
        Links(children, 595, false);
        if (parents.Length == 0) font.Draw(batch, "Earlier roots are not named in these chronicles.", 90, 310, Muted, 1);
        if (children.Length == 0) font.Draw(batch, "No later people is recorded along this branch.", 90, 605, Muted, 1);
        font.Draw(batch, "Many heritages can meet in the making of a people. Select a seal to trace its threads.",
            90, 723, Muted, 1);
    }
}
