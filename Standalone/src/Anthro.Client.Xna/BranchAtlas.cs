using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private sealed record BranchItem(ProgressionNode Node, Vector2 Position);
    private static Rectangle BranchViewport => new(80, 284, 1120, 464);
    private readonly Dictionary<string, BranchItem> branchItems = new(StringComparer.Ordinal);
    private readonly HashSet<string> branchPath = new(StringComparer.Ordinal);
    private readonly List<(ProgressionTree Tree, float Y)> branchBands = [];
    private ProgressionTree? branchFilter = ProgressionTree.Civilization;
    private string branchSelection = "";
    private Vector2 branchPan, branchExtent, previousBranchMouse;
    private float branchZoom = .5f;
    private bool branchDragging;

    private void OpenBranches()
    {
        OpenScreen(Screen.Branches);
        if (branchItems.Count == 0) { RebuildBranches(); FitBranches(); }
    }

    private void RebuildBranches()
    {
        branchItems.Clear();
        branchBands.Clear();
        var depths = new Dictionary<string, int>(StringComparer.Ordinal);
        int Depth(ProgressionNode node)
        {
            if (depths.TryGetValue(node.Id, out int value)) return value;
            return depths[node.Id] = node.Prerequisites.Select(ProgressionCatalog.Get)
                .Where(p => p.Tree == node.Tree && p.Era == node.Era).Select(p => Depth(p) + 1).DefaultIfEmpty(0).Max();
        }
        var eraStarts = new float[CivilizationCatalog.Eras.Count];
        float totalWidth = 0;
        foreach (var era in CivilizationCatalog.Eras)
        {
            eraStarts[era.Id] = totalWidth;
            int depth = ProgressionCatalog.Nodes.Where(n => n.Era == era.Id &&
                (branchFilter is null || n.Tree == branchFilter)).Select(Depth).DefaultIfEmpty(0).Max();
            totalWidth += Math.Max(560, (depth + 1) * 400 + 160);
        }
        float y = 36;
        foreach (var tree in Enum.GetValues<ProgressionTree>().Where(t => branchFilter is null || t == branchFilter))
        {
            branchBands.Add((tree, y));
            int rows = 0;
            foreach (var era in CivilizationCatalog.Eras)
            {
                var layers = ProgressionCatalog.Nodes.Where(n => n.Tree == tree && n.Era == era.Id)
                    .GroupBy(Depth).OrderBy(g => g.Key).ToArray();
                rows = Math.Max(rows, layers.Select(g => g.Count()).DefaultIfEmpty(0).Max());
                foreach (var layer in layers)
                {
                    int row = 0;
                    foreach (var node in layer.OrderBy(n => n.Prerequisites.Where(branchItems.ContainsKey)
                        .Select(id => (double)branchItems[id].Position.Y).DefaultIfEmpty(y).Average())
                        .ThenBy(n => n.Name, StringComparer.Ordinal))
                        branchItems.Add(node.Id, new(node, new(eraStarts[era.Id] + layer.Key * 400 + 18, y + 56 + row++ * 108)));
                }
            }
            y += (rows + 2) * 108;
        }
        branchExtent = new(totalWidth, y);
        SelectBranch(branchItems.ContainsKey(branchSelection) ? branchSelection : "");
    }

    private void SelectBranch(string id)
    {
        branchSelection = id;
        branchPath.Clear();
        if (id.Length == 0) return;
        void Traverse(bool forward)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal) { id };
            var queue = new Queue<string>();
            queue.Enqueue(id);
            while (queue.TryDequeue(out string? current))
            {
                branchPath.Add(current);
                var adjacent = forward
                    ? branchItems.Values.Where(n => n.Node.Prerequisites.Contains(current)).Select(n => n.Node.Id)
                    : branchItems[current].Node.Prerequisites.Where(branchItems.ContainsKey);
                foreach (string next in adjacent)
                    if (seen.Add(next)) queue.Enqueue(next);
            }
        }
        Traverse(false);
        Traverse(true);
    }

    private void FitBranches(bool pathOnly = false)
    {
        var items = branchItems.Values.Where(n => !pathOnly || branchPath.Contains(n.Node.Id)).ToArray();
        Vector2 minimum = items.Length == 0 ? Vector2.Zero :
            new(items.Min(n => n.Position.X), items.Min(n => n.Position.Y));
        Vector2 maximum = items.Length == 0 ? branchExtent :
            new(items.Max(n => n.Position.X) + 248, items.Max(n => n.Position.Y) + 62);
        Vector2 size = maximum - minimum + new Vector2(60);
        branchZoom = Math.Clamp(Math.Min(BranchViewport.Width / size.X, BranchViewport.Height / size.Y), .025f, 2);
        branchPan = new Vector2(BranchViewport.Width, BranchViewport.Height) / 2 -
            (minimum + maximum) / 2 * branchZoom;
        ClampBranches();
    }

    private void ClampBranches()
    {
        Vector2 size = branchExtent * branchZoom;
        branchPan.X = size.X < BranchViewport.Width ? (BranchViewport.Width - size.X) / 2 :
            Math.Clamp(branchPan.X, BranchViewport.Width - size.X - 40, 40);
        branchPan.Y = size.Y < BranchViewport.Height ? (BranchViewport.Height - size.Y) / 2 :
            Math.Clamp(branchPan.Y, BranchViewport.Height - size.Y - 40, 40);
    }

    private void ZoomBranches(float factor, Vector2 anchor)
    {
        Vector2 local = anchor - new Vector2(BranchViewport.X, BranchViewport.Y);
        Vector2 world = (local - branchPan) / branchZoom;
        branchZoom = Math.Clamp(branchZoom * factor, .025f, 2);
        branchPan = local - world * branchZoom;
        ClampBranches();
    }

    private Rectangle BranchBounds(BranchItem item)
    {
        Vector2 point = new Vector2(BranchViewport.X, BranchViewport.Y) + branchPan + item.Position * branchZoom;
        return new((int)point.X, (int)point.Y, Math.Max(1, (int)(248 * branchZoom)), Math.Max(1, (int)(62 * branchZoom)));
    }

    private bool UpdateBranches(MouseState current, bool left, KeyboardState keys, double seconds)
    {
        bool inside = BranchViewport.Contains(mouse);
        int wheel = current.ScrollWheelValue - previousMouse.ScrollWheelValue;
        if (inside && wheel != 0) ZoomBranches(MathF.Pow(1.2f, wheel / 120f), mouse);
        if (inside && current.RightButton == ButtonState.Pressed && previousMouse.RightButton == ButtonState.Released)
            branchDragging = true;
        if (current.RightButton == ButtonState.Released) branchDragging = false;
        if (branchDragging) branchPan += mouse - previousBranchMouse;
        Vector2 direction = new((keys.IsKeyDown(Keys.Left) ? 1 : 0) - (keys.IsKeyDown(Keys.Right) ? 1 : 0),
            (keys.IsKeyDown(Keys.Up) ? 1 : 0) - (keys.IsKeyDown(Keys.Down) ? 1 : 0));
        branchPan += direction * (float)seconds * 420;
        ClampBranches();
        if (inside && left) SelectBranch(branchItems.Values.FirstOrDefault(n => BranchBounds(n).Contains(mouse))?.Node.Id ?? "");
        previousBranchMouse = mouse;
        return inside && (left || wheel != 0) || branchDragging;
    }

    private void BuildBranchButtons()
    {
        void Add(int x, int width, string label, Action action, string description, string icon = "writing") =>
            buttons.Add(new(new Rectangle(x, 230, width, 38), label, action, IconName: icon, Description: description));
        Add(90, 244, branchFilter?.ToString().ToUpperInvariant() ?? "ALL TREES", () =>
        {
            branchFilter = branchFilter is null ? ProgressionTree.Civilization : branchFilter switch
            {
                ProgressionTree.Civilization => ProgressionTree.Technology,
                ProgressionTree.Technology => ProgressionTree.Civic,
                ProgressionTree.Civic => ProgressionTree.Unit,
                ProgressionTree.Unit => ProgressionTree.Government, _ => null
            };
            RebuildBranches();
            FitBranches();
        }, "Cycle through all trees, civilizations, technologies, civics, units and governments.");
        Add(350, 54, "-", () => ZoomBranches(1 / 1.25f, BranchViewport.Center.ToVector2()), "Zoom out.");
        Add(416, 54, "+", () => ZoomBranches(1.25f, BranchViewport.Center.ToVector2()), "Zoom in.");
        Add(486, 170, "FIT ALL", () => FitBranches(), "Show every node across all nine eras.", "world");
        Add(674, 190, "FOCUS PATH", () => FitBranches(true), "Frame the selected node, all ancestors and all descendants.", "world");
        Add(880, 298, "ITALIC LINEAGE", () =>
        {
            branchFilter = ProgressionTree.Civilization;
            RebuildBranches();
            SelectBranch("civ:e0-italics");
            FitBranches(true);
        }, "Highlight every recorded branch from the Italics through Latins, Romans and later peoples.", "world");
    }

    private Button? BranchNodeTooltip()
    {
        if (screen is not (Screen.Branches or Screen.Lineage) || !BranchViewport.Contains(mouse)) return null;
        foreach (var item in branchItems.Values)
        {
            var bounds = BranchBounds(item);
            if (!bounds.Contains(mouse)) continue;
            string notes = item.Node.Tree == ProgressionTree.Civilization ?
                string.Join(" ", CivilizationLineages.Predecessors(item.Node.Id["civ:".Length..])
                    .Select(l => $"{CivilizationCatalog.Get(l.PredecessorId).Name}: {l.Note}")) : "";
            return new(bounds, item.Node.Name, () => { }, Description:
                $"{CivilizationCatalog.Eras[item.Node.Era].Name}. {item.Node.Description} {notes}");
        }
        return null;
    }

    private void DrawBranches()
    {
        DrawUiClipped(BranchViewport, () =>
        {
            Fill(BranchViewport, GlassBackground * .8f);
            foreach (var item in branchItems.Values)
                foreach (string prerequisite in item.Node.Prerequisites)
                    if (branchItems.TryGetValue(prerequisite, out var parent))
                    {
                        var a = BranchBounds(parent);
                        var b = BranchBounds(item);
                        bool highlight = branchPath.Contains(item.Node.Id) && branchPath.Contains(prerequisite);
                        if (Math.Max(a.Right, b.Left) < BranchViewport.Left || Math.Min(a.Right, b.Left) > BranchViewport.Right ||
                            Math.Max(a.Center.Y, b.Center.Y) < BranchViewport.Top || Math.Min(a.Center.Y, b.Center.Y) > BranchViewport.Bottom) continue;
                        RoundedBranchLink(new(a.Right, a.Center.Y), new(b.Left, b.Center.Y),
                            highlight ? Gold * .9f : Light * .25f, highlight ? 4 : 2.5f);
                    }
            foreach (var band in branchBands)
            {
                Vector2 point = new Vector2(BranchViewport.X, BranchViewport.Y) + branchPan + new Vector2(18, band.Y) * branchZoom;
                font.Draw(batch, band.Tree.ToString().ToUpperInvariant(), (int)point.X, (int)point.Y, Gold, 2,
                    scale: new Vector2(branchZoom));
            }
            foreach (var item in branchItems.Values)
            {
                var bounds = BranchBounds(item);
                if (!bounds.Intersects(BranchViewport)) continue;
                bool highlight = branchPath.Contains(item.Node.Id);
                bool studying = hasCampaign && campaign.ProgressionStatus(0, item.Node.Id) == "RESEARCHING";
                RoundedFill(bounds, studying ? new Color(28, 104, 93) * .95f :
                    highlight ? new Color(78, 68, 39) * .9f : new Color(39, 57, 72) * .85f, Math.Max(1, (int)(8 * branchZoom)));
                if (bounds.Width >= 2 && bounds.Height >= 2)
                    RoundedStroke(bounds, studying || item.Node.Id == branchSelection ? Gold : highlight ? Gold * .6f : Light * .3f,
                        Math.Max(1, (int)(8 * branchZoom)));
                if (branchZoom < .18f) continue;
                Icon(item.Node.Tree switch { ProgressionTree.Civilization => "world", ProgressionTree.Unit => "guard",
                    ProgressionTree.Government => "council", _ => "writing" }, new(bounds.X + (int)(6 * branchZoom), bounds.Y + (int)(14 * branchZoom),
                    Math.Max(1, (int)(28 * branchZoom)), Math.Max(1, (int)(28 * branchZoom))), Light);
                font.Draw(batch, FitText(item.Node.Name, 202, 1), bounds.X + (int)(40 * branchZoom),
                    bounds.Y + (int)(12 * branchZoom), Light, 1, scale: new Vector2(branchZoom));
                font.Draw(batch, CivilizationCatalog.Eras[item.Node.Era].Name, bounds.X + (int)(40 * branchZoom),
                    bounds.Y + (int)(35 * branchZoom), Muted, 1, scale: new Vector2(branchZoom * .7f));
            }
        });
        font.Draw(batch, $"ZOOM {branchZoom:P0} / WHEEL TO ZOOM / RIGHT-DRAG OR ARROWS TO PAN / CLICK A NODE", 90, 768, Light, 1);
        if (screen != Screen.Lineage && branchItems.TryGetValue(branchSelection, out var selected))
            font.Draw(batch, FitText($"{selected.Node.Name}: {selected.Node.Description}", 1090, 1), 90, 798, Gold, 1);
    }
}
