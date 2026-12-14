using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private ProgressionTree progressionTree;
    private int progressionEra;
    private string progressionSelection = "", draftGovernment = "";
    private float researchZoom = 1;
    private Vector2 researchPan, researchDragMouse;
    private bool researchDragging;
    private readonly HashSet<string> draftPolicies = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Rectangle> researchLayouts = new(StringComparer.Ordinal);

    private void OpenProgression(bool policies)
    {
        if (!hasCampaign || campaign.State.Nations.Count == 0) return;
        if (!Live) { Act(CommandResult.Fail("Return to the present before convening your council.")); return; }
        OpenScreen(policies ? Screen.Policies : Screen.Trees);
        frontendReturn = Screen.World;
        progressionEra = campaign.State.Era;
        researchZoom = 1;
        researchPan = Vector2.Zero;
        ResetScroll("research-branches");
        ResetScroll("government-forms");
        ResetScroll("government-policies");
        progressionSelection = "";
        ResetScroll("research-description");
        var nation = campaign.State.Nations[0];
        draftGovernment = nation.GovernmentId;
        draftPolicies.Clear();
        draftPolicies.UnionWith(nation.Policies);
        seedFocus = false;
        if (campaign.State.AwaitingCivilization) progressionTree = ProgressionTree.Civilization;
        if (!policies) FocusResearchBranch();
    }

    private ProgressionNode[] VisibleProgressionNodes() => ProgressionCatalog.Nodes
        .Where(n => n.Tree == progressionTree && n.Era == progressionEra && campaign.ProgressionInScope(0, n.Id)).ToArray();
    private ProgressionNode[] UnlockedConstitutions(ProgressionTree tree) => ProgressionCatalog.Nodes
        .Where(n => n.Tree == tree && campaign.ProgressionCompleted(0, n.Id)).ToArray();

    private static Rectangle ResearchViewport => new(90, 333, 1034, 246);
    private static Rectangle ResearchDetailViewport => new(90, 642, 654, 78);
    private void LayoutResearchNodes()
    {
        researchLayouts.Clear();
        var nodes = VisibleProgressionNodes().ToDictionary(n => n.Id, StringComparer.Ordinal);
        var depths = new Dictionary<string, int>(StringComparer.Ordinal);
        int Depth(ProgressionNode node)
        {
            if (depths.TryGetValue(node.Id, out int value)) return value;
            return depths[node.Id] = node.Prerequisites.Where(nodes.ContainsKey)
                .Select(id => Depth(nodes[id]) + 1).DefaultIfEmpty(0).Max();
        }
        var layers = nodes.Values.GroupBy(Depth).OrderBy(g => g.Key).ToArray();
        int rows = layers.Select(g => g.Count()).DefaultIfEmpty(1).Max();
        foreach (var layer in layers)
        {
            int row = 0;
            foreach (var node in layer.OrderBy(n => n.Prerequisites.Where(researchLayouts.ContainsKey)
                .Select(id => (double)researchLayouts[id].Center.Y).DefaultIfEmpty(ResearchViewport.Center.Y).Average())
                .ThenBy(n => n.Name, StringComparer.Ordinal))
                researchLayouts.Add(node.Id, new(90 + layer.Key * 480,
                    333 + (rows - layer.Count()) * 55 + row++ * 110, 280, 58));
        }
    }

    private void FitResearch()
    {
        LayoutResearchNodes();
        if (researchLayouts.Count == 0) return;
        int width = researchLayouts.Values.Max(r => r.Right) - ResearchViewport.Left + 40;
        int height = researchLayouts.Values.Max(r => r.Bottom) - ResearchViewport.Top + 40;
        researchZoom = Math.Clamp(Math.Min((float)ResearchViewport.Width / width,
            (float)ResearchViewport.Height / height), .08f, 2);
        researchPan = new((ResearchViewport.Width - width * researchZoom) / 2,
            (ResearchViewport.Height - height * researchZoom) / 2);
    }

    private void FocusResearchBranch()
    {
        LayoutResearchNodes();
        var nodes = VisibleProgressionNodes();
        var nation = campaign.State.Nations[0];
        string active = progressionTree == ProgressionTree.Technology ? nation.TechResearch : nation.CivicResearch;
        if (active.Length == 0) active = progressionSelection;
        if (progressionTree is not (ProgressionTree.Technology or ProgressionTree.Civic) ||
            !researchLayouts.ContainsKey(active)) { FitResearch(); return; }
        var path = new HashSet<string>(StringComparer.Ordinal) { active };
        var pending = new Queue<string>();
        pending.Enqueue(active);
        while (pending.TryDequeue(out string? id))
            foreach (string next in nodes.Where(n => n.Id == id).SelectMany(n => n.Prerequisites)
                .Concat(nodes.Where(n => n.Prerequisites.Contains(id)).Select(n => n.Id)))
                if (researchLayouts.ContainsKey(next) && path.Add(next)) pending.Enqueue(next);
        var bounds = path.Select(id => researchLayouts[id]).ToArray();
        int left = bounds.Min(r => r.Left), top = bounds.Min(r => r.Top);
        int right = bounds.Max(r => r.Right), bottom = bounds.Max(r => r.Bottom);
        researchZoom = Math.Clamp(Math.Min((float)ResearchViewport.Width / (right - left + 40),
            (float)ResearchViewport.Height / (bottom - top + 40)), .08f, 1);
        researchPan = new(ResearchViewport.Width / 2f - ((left + right) / 2f - ResearchViewport.Left) * researchZoom,
            ResearchViewport.Height / 2f - ((top + bottom) / 2f - ResearchViewport.Top) * researchZoom);
    }

    private Rectangle ProgressionNodeBounds(int index, ProgressionTree tree)
    {
        var layout = researchLayouts[VisibleProgressionNodes()[index].Id];
        Vector2 origin = ResearchViewport.Location.ToVector2();
        Vector2 point = origin + (layout.Location.ToVector2() - origin) * researchZoom + researchPan;
        return new((int)point.X, (int)point.Y, (int)(layout.Width * researchZoom), (int)(layout.Height * researchZoom));
    }

    private void ZoomResearch(float factor, Vector2 anchor)
    {
        Vector2 local = anchor - ResearchViewport.Location.ToVector2();
        Vector2 point = (local - researchPan) / researchZoom;
        researchZoom = Math.Clamp(researchZoom * factor, .08f, 2);
        researchPan = local - point * researchZoom;
    }

    private bool UpdateResearchTree(MouseState current, bool left, Microsoft.Xna.Framework.Input.KeyboardState keys, double seconds)
    {
        bool inside = ResearchViewport.Contains(mouse);
        int wheel = current.ScrollWheelValue - previousMouse.ScrollWheelValue;
        if (inside && wheel != 0) ZoomResearch(MathF.Pow(1.2f, wheel / 120f), mouse);
        if (inside && current.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed &&
            previousMouse.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Released) researchDragging = true;
        if (current.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Released) researchDragging = false;
        if (researchDragging) researchPan += mouse - researchDragMouse;
        researchDragMouse = mouse;
        return inside && wheel != 0 || researchDragging || UpdateScrollbars(current, left);
    }

    private void BuildProgressionButtons(bool policies)
    {
        void Add(Rectangle bounds, string label, Action action, bool enabled = true, string description = "") =>
            buttons.Add(new Button(bounds, label, action, enabled, Description: description));
        if (!policies)
        {
            Add(new(770, 605, 48, 30), "-", () => ZoomResearch(.8f, ResearchViewport.Center.ToVector2()), description: "Zoom out. Wheel zooms; right-drag pans the tree.");
            Add(new(830, 605, 48, 30), "+", () => ZoomResearch(1.25f, ResearchViewport.Center.ToVector2()), description: "Zoom in. Wheel zooms; right-drag pans the tree.");
            Add(new(890, 605, 230, 30), "FIT TREE", FitResearch);
        }
        Add(new(90, 744, 278, 40), "ALL ERAS / TREES", OpenBranches,
            description: "Explore all civilization lineages, technologies, civics, units and governments together across every era. Zoom and pan without changing your research.");
        if (!hasCampaign || campaign.State.Nations.Count == 0) return;
        if (policies)
        {
            Add(new(90, 230, 380, 40), "VIEW BRANCHING TREES", () => OpenProgression(false));
            var governments = UnlockedConstitutions(ProgressionTree.Government);
            var civics = UnlockedConstitutions(ProgressionTree.Civic);
            var governmentViewport = new Rectangle(90, 340, 424, 268);
            var policyViewport = new Rectangle(640, 340, 494, 268);
            double governmentOffset = PaneScrollbar("government-forms", VerticalScrollTrack(governmentViewport),
                governmentViewport, governments.Length == 0 ? 0 : (governments.Length - 1) * 46 + 38);
            double policyOffset = PaneScrollbar("government-policies", VerticalScrollTrack(policyViewport),
                policyViewport, civics.Length == 0 ? 0 : (civics.Length - 1) * 46 + 38);
            int row = 0;
            foreach (var node in governments)
            {
                var choice = node;
                var bounds = new Rectangle(90, 340 + row++ * 46 - ScrollPixels(governmentOffset), governmentViewport.Width, 38);
                if (!InScrollViewport(bounds, governmentViewport)) continue;
                buttons.Add(new(bounds,
                    (draftGovernment == node.Id ? "> " : "") + node.Name, () =>
                    {
                        if (draftGovernment == choice.Id) return;
                        draftGovernment = choice.Id;
                        // optionalAudio.PlayEffect(AudioCue.Select);
                        // Keep the draft intact: an over-capacity draft must be explicitly corrected.
                    }, Clip: governmentViewport, Description:
                        $"Draft {node.Name} as your form of government with {ProgressionCatalog.PolicyCapacity(node.Id)} policy slots. " +
                        $"{Campaign.DescribeBonus(node.Bonus)}. The government does not change until you ratify the complete draft."));
            }
            row = 0;
            foreach (var node in civics)
            {
                var choice = node;
                var bounds = new Rectangle(640, 340 + row++ * 46 - ScrollPixels(policyOffset), policyViewport.Width, 38);
                if (!InScrollViewport(bounds, policyViewport)) continue;
                buttons.Add(new(bounds,
                    (draftPolicies.Contains(node.Id) ? "[X] " : "[ ] ") + node.Name, () =>
                    {
                        if (!draftPolicies.Remove(choice.Id)) draftPolicies.Add(choice.Id);
                        // optionalAudio.PlayEffect(AudioCue.Select);
                    }, Clip: policyViewport, Description:
                        $"{(draftPolicies.Contains(node.Id) ? "Remove" : "Add")} {node.Name} in the policy draft. " +
                        $"{Campaign.DescribeBonus(node.Bonus)}. This civic is already researched; its effects change only when the whole draft is ratified."));
            }
            Add(new(90, 687, 360, 40), "APPLY GOVERNMENT + POLICIES", () =>
            {
                // optionalAudio.PlayEffect(AudioCue.Confirm);
                Act(campaign.ReformGovernment(0, draftGovernment,
                    ProgressionCatalog.Nodes.Where(n => draftPolicies.Contains(n.Id)).Select(n => n.Id)));
            },
                draftGovernment.Length > 0 &&
                draftPolicies.Count <= ProgressionCatalog.PolicyCapacity(draftGovernment) &&
                campaign.State.Nations[0].LastReformTurn != campaign.State.Turn);
            Add(new(470, 687, 260, 40), "RESET DRAFT", () =>
            {
                OpenProgression(true);
                // optionalAudio.PlayEffect(AudioCue.Select);
            });
            return;
        }

        foreach (var tree in Enum.GetValues<ProgressionTree>())
        {
            var choice = tree;
            Add(new(80 + (int)tree * 222, 225, 214, 42), tree.ToString().ToUpperInvariant(),
                () =>
                {
                    progressionTree = choice;
                    FocusResearchBranch();
                    ResetScroll("research-branches");
                    progressionSelection = "";
                    // optionalAudio.PlayEffect(AudioCue.Select);
                }, description: DescribeTree(tree));
        }
        StepScrollbar("research-era", new Rectangle(90, 284, 1060, 22), progressionEra, 8,
            value =>
            {
                progressionEra = value;
                FocusResearchBranch();
                ResetScroll("research-branches");
                progressionSelection = "";
            });
        var all = VisibleProgressionNodes();
        LayoutResearchNodes();
        BuildResearchQueueButtons();
        int index = 0;
        foreach (var node in all)
        {
            var choice = node;
            var bounds = ProgressionNodeBounds(index++, progressionTree);
            if (!InScrollViewport(bounds, ResearchViewport)) continue;
            string status = campaign.ProgressionStatus(0, node.Id);
            buttons.Add(new(bounds, node.Name +
                (node.Tree is ProgressionTree.Technology or ProgressionTree.Civic && status is "RESEARCHING" or "AVAILABLE" ?
                    $" [~{ResearchTurnText(node.Id)}]" : status == "COMPLETED" ? " [DONE]" : status == "RESEARCHING" ? " [STUDY]" :
                    status == "AVAILABLE" ? " [OPEN]" : status == "QUEUED" ? " [QUEUED]" : " [LOCK]"),
                () =>
                {
                    progressionSelection = choice.Id;
                    ResetScroll("research-description");
                    // optionalAudio.PlayEffect(AudioCue.Select);
                    if (choice.Tree == ProgressionTree.Civilization) OpenLineage(choice.Id);
                }, Clip: ResearchViewport, Description: node.Tree == ProgressionTree.Civilization ?
                    $"Trace {node.Name}'s predecessors and successors in the lineage view. Opening its record does not adopt this people. {node.Description}" :
                    $"Inspect {node.Name}'s requirements and effects. Current standing: {DescribeProgressionStanding(status)}. " +
                    $"Inspecting this node does not start research or recruitment. {ResearchCostTooltip(node)} {node.Description}",
                Active: status == "RESEARCHING"));
        }
        if (progressionSelection.Length == 0) return;
        var selected = ProgressionCatalog.Get(progressionSelection);
        var detailLines = ProgressionDetailLines();
        PaneScrollbar("research-description", VerticalScrollTrack(ResearchDetailViewport),
            ResearchDetailViewport, detailLines.Length * 22 + 8);
        bool available = campaign.ProgressionAvailable(0, selected.Id);
        switch (selected.Tree)
        {
            case ProgressionTree.Technology:
            case ProgressionTree.Civic:
                var queueable = campaign.CanQueueResearch(0, selected.Id);
                Add(new(820, 744, 340, 40), "QUEUE THIS RESEARCH",
                    () =>
                    {
                        // optionalAudio.PlayEffect(AudioCue.Confirm);
                        Act(campaign.QueueResearch(0, selected.Id));
                    }, queueable.Success, description: queueable.Message + " " + ResearchCostTooltip(selected));
                Add(new(380, 744, 340, 40), "STUDY NOW / REPLACE QUEUE",
                    () => Act(campaign.SelectResearch(0, selected.Id)), available,
                    description: "Replace this council's research orders with this available art.");
                break;
            case ProgressionTree.Civilization:
                Add(new(820, 687, 340, 40), "CHOOSE THIS SUCCESSOR", () =>
                {
                    // optionalAudio.PlayEffect(AudioCue.Confirm);
                    Act(campaign.ChooseCivilization(0, selected.Id["civ:".Length..]));
                }, available, description:
                    $"Adopt {selected.Name} as your successor people if the current era and predecessors allow it. Settlements, earlier buildings and inherited traditions endure.");
                break;
            case ProgressionTree.Unit:
                var city = campaign.State.Settlements.FirstOrDefault(c => c.Owner == 0 && c.Id == selectedCity);
                Add(new(820, 687, 340, 40), "QUEUE AT SELECTED HOLD",
                    () =>
                    {
                        // optionalAudio.PlayEffect(AudioCue.Confirm);
                        Act(campaign.QueueUnit(0, selectedCity ?? -1, selected.Id));
                    },
                    city is not null && campaign.ProgressionCompleted(0, selected.Id), description:
                        $"Set {(city is null ? "a selected friendly hold" : city.Name)} to recruit {selected.Name}. The design must be researched; the hold then completes it through its work.");
                break;
            case ProgressionTree.Government:
                Add(new(820, 687, 340, 40), "GOVERNMENT / POLICIES", () => OpenProgression(true));
                break;
        }
    }

    private void DrawProgression(bool policies)
    {
        if (!hasCampaign || campaign.State.Nations.Count == 0) return;
        var nation = campaign.State.Nations[0];
        if (policies)
        {
            font.Draw(batch, $"KNOWLEDGE {nation.Science}  CULTURE {nation.Culture}", 640, 242, Gold, 1);
            font.Draw(batch, "FORMS OF GOVERNMENT", 90, 302, Muted, 1);
            font.Draw(batch, "COUNCIL POLICIES", 640, 302, Muted, 1);
            string current = nation.GovernmentId.Length == 0 ? "NONE" :
                ProgressionCatalog.Get(nation.GovernmentId).Name;
            font.Draw(batch, $"IN FORCE: {current}  /  {nation.Policies.Count}/{ProgressionCatalog.PolicyCapacity(nation.GovernmentId)}",
                90, 636, Gold, 1);
            int capacity = ProgressionCatalog.PolicyCapacity(draftGovernment);
            font.Draw(batch, $"DRAFT: {draftPolicies.Count} / {capacity} SLOTS  |  ONE REFORM PER TURN", 90, 658,
                draftPolicies.Count > capacity ? Red : Teal, 1);
            if (draftGovernment.Length > 0)
                font.Draw(batch, Campaign.DescribeBonus(ProgressionCatalog.Get(draftGovernment).Bonus),
                    640, 636, Parchment, 1);
            var preview = new KitBonus();
            foreach (string id in draftPolicies)
            {
                var b = ProgressionCatalog.Get(id).Bonus;
                preview = new(preview.Gold + b.Gold, preview.Food + b.Food, preview.Science + b.Science,
                    preview.Production + b.Production, FounderDiscount: preview.FounderDiscount + b.FounderDiscount,
                    RoadDiscount: preview.RoadDiscount + b.RoadDiscount);
            }
            font.Wrapped(batch, "POLICIES: " + Campaign.DescribeBonus(preview), 640, 659, 43, Parchment, 1);
            if (UnlockedConstitutions(ProgressionTree.Government).Length == 0)
                font.Wrapped(batch, "Research either civic fork to unlock your first government. " +
                    "Only researched civics can be equipped as policies.", 90, 360, 36, Muted, 4);
            return;
        }

        font.Draw(batch, CivilizationCatalog.Eras[progressionEra].Name.ToUpperInvariant(), 750, 313, Gold, 1);
        var nodes = VisibleProgressionNodes();
        if (progressionTree == ProgressionTree.Civilization && nodes.Length > 0)
            font.Draw(batch, "Select a people to trace its historical predecessors.", 90, 318, Teal, 1);
        DrawUiClipped(ResearchViewport, () =>
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                var to = ProgressionNodeBounds(i, progressionTree);
                foreach (string prerequisite in campaign.ProgressionPrerequisites(0, nodes[i].Id))
                {
                    int parent = Array.FindIndex(nodes, n => n.Id == prerequisite);
                    if (parent < 0) continue;
                    var from = ProgressionNodeBounds(parent, progressionTree);
                    RoundedBranchLink(new Vector2(from.Right, from.Center.Y), new Vector2(to.Left, to.Center.Y),
                        campaign.ProgressionCompleted(0, prerequisite) ? Teal : Muted, 3);
                }
            }
        });
        font.Draw(batch, $"KNOWLEDGE {nation.Science}  CULTURE {nation.Culture} (+{2 + campaign.State.Era / 3}/TURN)",
            90, 591, Gold, 1);
        DrawResearchQueue();
        if (progressionSelection.Length == 0)
        {
            font.Wrapped(batch, campaign.HasProgression(0) ?
                "Choose a node to inspect its requirements and issue an order. Fork confluences require both branches; " +
                "regional alternatives require one eligible predecessor. Research is paid at turn resolution." :
                "The branches of knowledge await a new chronicle.",
                90, 650, 90, Parchment, 3);
            return;
        }
        var details = ProgressionDetailLines();
        int offset = ScrollPixels(ScrollMotion("research-description").Position);
        DrawUiClipped(ResearchDetailViewport, () =>
        {
            for (int row = 0; row < details.Length; row++)
            {
                int y = ResearchDetailViewport.Y + 4 + row * 22 - offset;
                if (y + 22 > ResearchDetailViewport.Top && y < ResearchDetailViewport.Bottom)
                    font.Draw(batch, details[row], 90, y, Light, 1, modern: true);
            }
        });
    }

    private string[] ProgressionDetailLines()
    {
        var selected = ProgressionCatalog.Get(progressionSelection);
        string requirements = string.Join(" AND ", campaign.ProgressionPrerequisiteGroups(0, selected.Id)
            .Select(group =>
            {
                string names = string.Join(" OR ", group.Select(id => ProgressionCatalog.Get(id).Name));
                return group.Count() > 1 ? "(" + names + ")" : names;
            }));
        string effects = selected.Tree switch
        {
            ProgressionTree.Unit when selected.Id.StartsWith("unit-type:", StringComparison.Ordinal) => selected.Description,
            ProgressionTree.Unit => $"Guard: +{selected.Bonus.Attack} attack; +{selected.Cost} work. Select a hold on the map first.",
            ProgressionTree.Government => $"{ProgressionCatalog.PolicyCapacity(selected.Id)} policy slots. " +
                Campaign.DescribeBonus(selected.Bonus),
            ProgressionTree.Civilization => "Succession never requires research. " + Campaign.DescribeBonus(selected.Bonus),
            _ => $"Estimated {ResearchTurnText(selected.Id)} at current yields. " +
                Campaign.DescribeBonus(selected.Bonus)
        };
        var paragraphs = new List<string> { $"{selected.Name} / {campaign.ProgressionStatus(0, selected.Id)}", effects };
        if (selected.Description != effects) paragraphs.Add(selected.Description);
        if (requirements.Length > 0) paragraphs.Add("REQUIRES: " + requirements);
        var unlocks = UnitRoster.Types.Where(u => u.RequiredTechnology == selected.Id).Select(u => DisplayWorkName(u.Name))
            .Concat(ConstructionCatalog.Structures.Where(s => s.RequiredNode == selected.Id).Select(s => s.Name))
            .Concat(ProgressionCatalog.Nodes.Where(n => n.Tree is ProgressionTree.Unit or ProgressionTree.Government &&
                n.Prerequisites.Contains(selected.Id) && !n.Id.StartsWith(ProgressionCatalog.UnitTypePrefix, StringComparison.Ordinal))
                .Select(n => n.Name)).ToArray();
        if (unlocks.Length > 0) paragraphs.Add("UNLOCKS: " + string.Join(", ", unlocks));
        return paragraphs.SelectMany(text => WrapText(text, ResearchDetailViewport.Width, 1, modern: true)).ToArray();
    }

    private static Rectangle ResearchQueueViewport => new(770, 670, 364, 64);

    private void BuildResearchQueueButtons()
    {
        if (progressionTree is not (ProgressionTree.Technology or ProgressionTree.Civic)) return;
        var nation = campaign.State.Nations[0];
        var queue = progressionTree == ProgressionTree.Technology ? nation.TechQueue : nation.CivicQueue;
        var viewport = ResearchQueueViewport;
        string active = progressionTree == ProgressionTree.Technology ? nation.TechResearch : nation.CivicResearch;
        string icon = progressionTree == ProgressionTree.Technology ? "writing" : "council";
        if (active.Length > 0)
            buttons.Add(new(new Rectangle(viewport.X, 634, viewport.Width, 30),
                $"STUDYING: {ProgressionCatalog.Get(active).Name} ~{ResearchTurnText(active)}",
                () => { progressionSelection = active; ResetScroll("research-description"); }, IconName: icon, Active: true,
                Description: ResearchCostTooltip(ProgressionCatalog.Get(active))));
        int offset = ScrollPixels(PaneScrollbar("research-orders", VerticalScrollTrack(viewport), viewport, queue.Count * 32));
        for (int i = 0; i < queue.Count; i++)
        {
            int index = i;
            var bounds = new Rectangle(viewport.X, viewport.Y + i * 32 - offset, viewport.Width - 30, 30);
            if (!InScrollViewport(bounds, viewport)) continue;
            buttons.Add(new(bounds, $"{i + 1}. {ProgressionCatalog.Get(queue[i]).Name} ~{campaign.ResearchQueueTurnsRemaining(0, progressionTree, i)?.ToString() ?? "?"}T",
                () => { progressionSelection = queue[index]; ResetScroll("research-description"); }, Clip: viewport, IconName: icon,
                Translucent: true, Active: progressionSelection == queue[i],
                Description: "Inspect this queued art. Research proceeds in prerequisite order."));
            buttons.Add(new(new Rectangle(bounds.Right + 2, bounds.Y, 26, 30), "REMOVE QUEUED RESEARCH",
                () => Act(campaign.EditResearchQueue(0, progressionTree, index, null)), Clip: viewport,
                Description: "Remove this art unless a later queued art still depends on it.", Mark: ButtonMark.Cross));
        }
    }

    private void DrawResearchQueue()
    {
        if (progressionTree is not (ProgressionTree.Technology or ProgressionTree.Civic)) return;
        var viewport = ResearchQueueViewport;
        Line(new(viewport.X - 6, 648), new(viewport.X - 6, viewport.Bottom - 10), Gold * .35f, 2);
        Line(new(viewport.X - 6, 648), new(viewport.X, 648), Gold * .35f, 2);
        Line(new(viewport.X - 6, viewport.Y + 15), new(viewport.X, viewport.Y + 15), Gold * .35f, 2);
    }
}
