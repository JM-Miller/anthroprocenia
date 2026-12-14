namespace Anthro.Core;

public sealed partial class Campaign
{
    private static List<string> ResearchQueue(Nation nation, ProgressionTree tree) =>
        tree == ProgressionTree.Technology ? nation.TechQueue : nation.CivicQueue;

    private static string ActiveResearch(Nation nation, ProgressionTree tree) =>
        tree == ProgressionTree.Technology ? nation.TechResearch : nation.CivicResearch;

    private CommandResult DraftResearchQueue(int actor, string id, out List<string> draft)
    {
        draft = [];
        var node = ProgressionCatalog.Nodes.FirstOrDefault(n => n.Id == id);
        if (!CanAct(actor) || !HasProgression(actor) || node is null ||
            node.Tree is not (ProgressionTree.Technology or ProgressionTree.Civic))
            return CommandResult.Fail("Select a technology or civic for your active people.");
        var nation = State.Nations[actor];
        draft.AddRange(ResearchQueue(nation, node.Tree));
        string active = ActiveResearch(nation, node.Tree);
        if (nation.Unlocks.Contains(id) || active == id || draft.Contains(id))
            return CommandResult.Fail("This art is already learned, being studied or queued.");
        var known = nation.Unlocks.Append(active).Concat(draft).ToHashSet(StringComparer.Ordinal);
        bool Plan(ProgressionNode target, HashSet<string> learned, List<string> orders, HashSet<string> visiting)
        {
            if (learned.Contains(target.Id)) return true;
            if (target.Tree != node.Tree || target.Era > State.Era ||
                !ProgressionCatalog.InScope(nation, target) || !visiting.Add(target.Id)) return false;
            foreach (var group in target.PrerequisiteGroups)
            {
                if (group.Any(learned.Contains)) continue;
                bool found = false;
                foreach (string prerequisite in group)
                {
                    var trialKnown = new HashSet<string>(learned, StringComparer.Ordinal);
                    var trialOrders = new List<string>(orders);
                    if (!Plan(ProgressionCatalog.Get(prerequisite), trialKnown, trialOrders,
                        new HashSet<string>(visiting, StringComparer.Ordinal))) continue;
                    learned.UnionWith(trialKnown);
                    orders.Clear();
                    orders.AddRange(trialOrders);
                    found = true;
                    break;
                }
                if (!found) return false;
            }
            learned.Add(target.Id);
            orders.Add(target.Id);
            visiting.Remove(target.Id);
            return true;
        }
        if (!Plan(node, known, draft, new HashSet<string>(StringComparer.Ordinal)))
            return CommandResult.Fail("This art requires an eligible prerequisite in its own research tree and era.");
        if (draft.Count > 32) return CommandResult.Fail("Each research queue holds at most 32 arts.");
        return CommandResult.Ok($"Queue {node.Name} and its unlearned prerequisites.");
    }

    public CommandResult CanQueueResearch(int actor, string id) => DraftResearchQueue(actor, id, out _);

    public CommandResult QueueResearch(int actor, string id)
    {
        var result = DraftResearchQueue(actor, id, out var draft);
        if (!result.Success) return result;
        var node = ProgressionCatalog.Get(id);
        var nation = State.Nations[actor];
        var queue = ResearchQueue(nation, node.Tree);
        queue.Clear();
        queue.AddRange(draft);
        StartNextResearch(actor, node.Tree);
        return result;
    }

    public CommandResult EditResearchQueue(int actor, ProgressionTree tree, int index, int? destination)
    {
        if (!CanAct(actor) || !HasProgression(actor) ||
            tree is not (ProgressionTree.Technology or ProgressionTree.Civic))
            return CommandResult.Fail("Select your active research council.");
        var nation = State.Nations[actor];
        var queue = ResearchQueue(nation, tree);
        if (index < 0 || index >= queue.Count ||
            destination is int next && (next < 0 || next >= queue.Count))
            return CommandResult.Fail("Choose an existing research queue entry.");
        var draft = new List<string>(queue);
        string id = draft[index];
        draft.RemoveAt(index);
        if (destination is int position) draft.Insert(position, id);
        if (!ValidResearchQueue(State, nation, tree, draft))
            return CommandResult.Fail("A later queued art still requires this prerequisite before it can be studied.");
        queue.Clear();
        queue.AddRange(draft);
        return CommandResult.Ok(destination is null ? "The queued research is removed." : "The research queue is reordered.");
    }

    private void StartNextResearch(int actor, ProgressionTree tree)
    {
        var nation = State.Nations[actor];
        if (ActiveResearch(nation, tree).Length > 0) return;
        var queue = ResearchQueue(nation, tree);
        if (queue.Count == 0) return;
        string id = queue[0];
        if (!ProgressionAvailable(actor, id))
        {
            Record($"{nation.Name}'s research queue waits for {ProgressionCatalog.Get(id).Name}'s prerequisites.");
            return;
        }
        queue.RemoveAt(0);
        if (tree == ProgressionTree.Technology) nation.TechResearch = id;
        else nation.CivicResearch = id;
    }

    private static bool ValidResearchQueue(World world, Nation nation, ProgressionTree tree, IReadOnlyList<string> queue)
    {
        if (queue.Count > 32) return false;
        var known = nation.Unlocks.Append(ActiveResearch(nation, tree)).ToHashSet(StringComparer.Ordinal);
        foreach (string id in queue)
        {
            var node = ProgressionCatalog.Nodes.FirstOrDefault(n => n.Id == id);
            if (node is null || node.Tree != tree || node.Era > world.Era ||
                !ProgressionCatalog.InScope(nation, node) || !ProgressionCatalog.RequirementsMet(node, known) ||
                !known.Add(id)) return false;
        }
        return true;
    }

    internal static void ValidateResearchQueues(World world)
    {
        foreach (var nation in world.Nations)
            if (nation.TechQueue is null || nation.CivicQueue is null ||
                nation.Unlocks.Count == 0 && (nation.TechQueue.Count > 0 || nation.CivicQueue.Count > 0) ||
                !ValidResearchQueue(world, nation, ProgressionTree.Technology, nation.TechQueue) ||
                !ValidResearchQueue(world, nation, ProgressionTree.Civic, nation.CivicQueue))
                throw new InvalidDataException("Invalid research queue or prerequisite order.");
    }
}
