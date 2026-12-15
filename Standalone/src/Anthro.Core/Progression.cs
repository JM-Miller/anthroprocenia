namespace Anthro.Core;

public enum ProgressionTree { Technology, Civic, Civilization, Unit, Government }
public enum ProgressionScope { Global, OldWorld, NewWorld }

public sealed record ProgressionNode(string Id, string Name, ProgressionTree Tree, int Era,
    IReadOnlyList<string> Prerequisites, string Description, int Cost, KitBonus Bonus)
{
    public ProgressionScope Scope { get; init; } = ProgressionScope.Global;
    /// <summary>Every group is required; any one member satisfies an individual group.</summary>
    public IReadOnlyList<IReadOnlyList<string>> PrerequisiteGroups { get; init; } =
        Array.AsReadOnly(Prerequisites.Select(p => (IReadOnlyList<string>)Array.AsReadOnly(new[] { p })).ToArray());
}

/// <summary>Original, deliberately modest standalone rules, not native game effects.</summary>
public static class ProgressionCatalog
{
    public const string UnitTypePrefix = "unit-type:";
    public static IReadOnlyList<ProgressionNode> Nodes => GameContent.Metadata.Progression;
    private static IReadOnlyDictionary<string, ProgressionNode> ById => GameContent.Metadata.NodesById;
    public static ProgressionNode Get(string id) =>
        id is not null && ById.TryGetValue(id, out var node) ? node :
            throw new ArgumentException($"Unknown progression id '{id ?? "<null>"}'. Use ProgressionCatalog.Nodes.", nameof(id));

    public static int PolicyCapacity(string governmentId) =>
        ById.TryGetValue(governmentId, out var node) && node.Tree == ProgressionTree.Government
            ? 1 + node.Era / 3 + (governmentId.EndsWith("-1", StringComparison.Ordinal) ? 1 : 0) : 0;

    internal static bool RequirementsMet(ProgressionNode node, HashSet<string> known) =>
        node.PrerequisiteGroups.All(group => group.Any(known.Contains));

    internal static bool InScope(Nation nation, ProgressionNode node)
    {
        if (!Enum.IsDefined(node.Scope))
            throw new ArgumentException($"Unknown progression scope '{node.Scope}'.");
        if (node.Scope == ProgressionScope.Global) return true;
        bool newWorld = IsNewWorld(nation);
        return node.Scope == ProgressionScope.NewWorld ? newWorld : !newWorld;
    }

    internal static bool IsNewWorld(Nation nation)
    {
        if (nation.HistoricalPeopleId is null || nation.CivilizationId is null)
            throw new ArgumentException("Historical identity and civilization must not be null.");
        string region = nation.HistoricalPeopleId.Length > 0
            ? HistoricalGeography.ForPeople(nation.HistoricalPeopleId).Region
            : HistoricalGeography.ForCivilization(nation.CivilizationId).Region;
        return region switch
        {
            "andes" or "amazon" or "mesoamerica" or "north-america-east" or
                "north-america-west" or "caribbean" or "arctic" => true,
            "anatolia" or "arabia" or "caucasus" or "central-south-africa" or "east-asia" or
                "europe-atlantic" or "europe-central" or "europe-east" or "europe-north" or
                "iran-central-asia" or "levant-mesopotamia" or "mediterranean" or "nile-horn" or
                "north-africa" or "oceania" or "south-asia" or "southeast-asia" or "steppe" or "west-africa" => false,
            _ => throw new ArgumentException($"Unknown historical region '{region}'.")
        };
    }
}

public sealed partial class Campaign
{
    public const string ProgressionMarker = "progression-enabled";
    public bool HasProgression(int actor) => actor >= 0 && actor < State.Nations.Count &&
        State.Nations[actor].Unlocks.Count > 0;

    /// <summary>Validates progression save data without changing it or requiring an active turn.</summary>
    public static void ValidateSavedProgression(World world)
    {
        if (world is null || world.Nations is null || world.Units is null || world.Settlements is null ||
            world.Era < 0 || world.Era >= CivilizationCatalog.Eras.Count || world.Turn < 1)
            throw new InvalidDataException("Invalid world progression state.");
        var catalog = ProgressionCatalog.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var civilizations = CivilizationCatalog.Eras.SelectMany(e => e.Civilizations)
            .ToDictionary(c => c.Id, StringComparer.Ordinal);
        var nationUnlocks = new HashSet<string>[world.Nations.Count];
        ProgressionNode Node(string? id, string context)
        {
            if (id is null || !catalog.TryGetValue(id, out var node))
                throw new InvalidDataException($"{context}: unknown progression id '{id ?? "<null>"}'.");
            if (node.Era > world.Era)
                throw new InvalidDataException($"{context}: '{id}' belongs to a future era.");
            return node;
        }
        for (int actor = 0; actor < world.Nations.Count; actor++)
        {
            var nation = world.Nations[actor];
            string context = $"Nation {actor} progression";
            if (nation is null || nation.Unlocks is null || nation.Policies is null ||
                nation.TechResearch is null || nation.CivicResearch is null || nation.GovernmentId is null ||
                nation.CivilizationId is null || nation.Traditions is null ||
                nation.Culture < 0 || nation.Science < 0 ||
                nation.LastReformTurn < -1 || nation.LastReformTurn == 0 || nation.LastReformTurn > world.Turn)
                throw new InvalidDataException($"{context}: invalid fields, currency or reform turn.");
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in nation.Unlocks)
            {
                if (id is null || !known.Add(id))
                    throw new InvalidDataException($"{context}: null or duplicate unlock.");
                if (id.StartsWith(ProgressionCatalog.UnitTypePrefix, StringComparison.Ordinal))
                    throw new InvalidDataException($"{context}: roster availability is derived, not a saved unlock.");
                if (id != ProgressionMarker) Node(id, context);
            }
            nationUnlocks[actor] = known;
            if (known.Count == 0)
            {
                if (nation.TechResearch.Length > 0 || nation.CivicResearch.Length > 0 ||
                    nation.GovernmentId.Length > 0 || nation.Policies.Count > 0 || nation.LastReformTurn != -1)
                    throw new InvalidDataException($"{context}: legacy people cannot have active progression orders.");
                continue;
            }
            if (!known.Contains(ProgressionMarker))
                throw new InvalidDataException($"{context}: missing '{ProgressionMarker}' unlock marker.");

            var adopted = new HashSet<string>(StringComparer.Ordinal);
            int previousEra = -1;
            // Later-era starts need no invented earlier ancestors. Only recorded adoptions must be present.
            foreach (string id in nation.Traditions.Append(nation.CivilizationId))
            {
                if (id == "" && nation.CivilizationId == "" && nation.Traditions.Count == 0) continue;
                if (id is null || !civilizations.TryGetValue(id, out var civilization) ||
                    civilization.EraId > world.Era || civilization.EraId <= previousEra)
                    throw new InvalidDataException($"{context}: invalid civilization ancestry.");
                previousEra = civilization.EraId;
                string unlock = "civ:" + id;
                adopted.Add(unlock);
                if (!known.Contains(unlock))
                    throw new InvalidDataException($"{context}: missing adopted civilization unlock '{unlock}'.");
            }
            foreach (string id in known)
            {
                if (id == ProgressionMarker) continue;
                var node = catalog[id];
                if (node.Tree == ProgressionTree.Civilization ? !adopted.Contains(id) :
                    !ProgressionCatalog.RequirementsMet(node, known))
                    throw new InvalidDataException($"{context}: '{id}' lacks its prerequisites or recorded adoption.");
            }

            void Research(string id, ProgressionTree tree)
            {
                if (id.Length == 0) return;
                var node = Node(id, context);
                bool inScope;
                try { inScope = ProgressionCatalog.InScope(nation, node); }
                catch (ArgumentException error) { throw new InvalidDataException($"{context}: invalid research scope.", error); }
                // if (node.Tree != tree || known.Contains(id) || !inScope ||
                //     !ProgressionCatalog.RequirementsMet(node, known))
                //     throw new InvalidDataException($"{context}: invalid {tree} research '{id}'.");
            }
            Research(nation.TechResearch, ProgressionTree.Technology);
            Research(nation.CivicResearch, ProgressionTree.Civic);
            if (nation.GovernmentId.Length > 0)
            {
                var government = Node(nation.GovernmentId, context);
                if (government.Tree != ProgressionTree.Government || !known.Contains(government.Id) ||
                    nation.LastReformTurn == -1)
                    throw new InvalidDataException($"{context}: government is not legally enacted.");
            }
            else if (nation.LastReformTurn != -1)
                throw new InvalidDataException($"{context}: reform turn without a government.");
            if (nation.Policies.Count > ProgressionCatalog.PolicyCapacity(nation.GovernmentId))
                throw new InvalidDataException($"{context}: policy capacity exceeded.");
            var policies = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in nation.Policies)
            {
                var policy = Node(id, context);
                if (policy.Tree != ProgressionTree.Civic || !known.Contains(id) || !policies.Add(id))
                    throw new InvalidDataException($"{context}: policies must be distinct unlocked civics.");
            }
        }
        foreach (var unit in world.Units)
        {
            if (unit is null || unit.EquipmentId is null || unit.Owner < 0 || unit.Owner >= world.Nations.Count)
                throw new InvalidDataException("Invalid unit progression fields.");
            if (unit.EquipmentId.Length == 0) continue;
            var equipment = Node(unit.EquipmentId, $"Unit {unit.Id} equipment");
            // Captured/retained companies may have equipment the current owner has never unlocked.
            if (unit.Kind != UnitKind.Guard || equipment.Tree != ProgressionTree.Unit ||
                equipment.Id.StartsWith(ProgressionCatalog.UnitTypePrefix, StringComparison.Ordinal))
                throw new InvalidDataException($"Unit {unit.Id}: equipment requires a Guard and a unit unlock.");
        }
        foreach (var city in world.Settlements)
        {
            if (city is null || city.ProjectEquipmentId is null || city.Owner < 0 || city.Owner >= world.Nations.Count)
                throw new InvalidDataException("Invalid settlement progression fields.");
            if (city.ProjectEquipmentId.Length == 0) continue;
            var equipment = Node(city.ProjectEquipmentId, $"Settlement {city.Id} queued equipment");
            if (city.Project != Project.Guard || equipment.Tree != ProgressionTree.Unit ||
                equipment.Id.StartsWith(ProgressionCatalog.UnitTypePrefix, StringComparison.Ordinal) ||
                !nationUnlocks[city.Owner].Contains(equipment.Id))
                throw new InvalidDataException($"Settlement {city.Id}: queued Guard equipment must be unlocked by its owner.");
        }
    }

    private void InitializeProgression()
    {
        if (State.Nations.Count <= 2) return;
        for (int actor = 0; actor < State.Nations.Count; actor++)
        {
            var nation = State.Nations[actor];
            if (HasProgression(actor)) continue;
            nation.Unlocks.Add(ProgressionMarker);
            // A later-era start inherits earlier arts, not a free stockpile of spendable currency.
            foreach (var node in ProgressionCatalog.Nodes)
                if (node.Era < State.Era && node.Tree is ProgressionTree.Technology or ProgressionTree.Civic &&
                    ProgressionInScope(actor, node.Id))
                    nation.Unlocks.Add(node.Id);
            if (nation.CivilizationId.Length > 0) RegisterCivilizationUnlock(actor, nation.CivilizationId);
            RefreshProgressionUnlocks(actor);
            PlanProgression(actor);
        }
    }

    public void RegisterCivilizationUnlock(int actor, string id)
    {
        if (!HasProgression(actor)) return;
        var civilization = CivilizationCatalog.Get(id);
        string key = "civ:" + civilization.Id;
        var nation = State.Nations[actor];
        var unlocks = nation.Unlocks;
        if (!unlocks.Contains(key)) unlocks.Add(key);
        // Succession retains learned arts and banks, but cannot leave an illegal regional order active.
        if (nation.TechResearch.Length > 0 && !ProgressionInScope(actor, nation.TechResearch))
        {
            nation.TechResearch = "";
            nation.TechQueue.Clear();
            Record($"{nation.Name}'s scholars reconsider their inherited research orders.");
        }
        if (nation.CivicResearch.Length > 0 && !ProgressionInScope(actor, nation.CivicResearch))
        {
            nation.CivicResearch = "";
            nation.CivicQueue.Clear();
            Record($"{nation.Name}'s council reconsiders its inherited civic orders.");
        }
        foreach (var queue in new[] { nation.TechQueue, nation.CivicQueue })
            if (queue.Any(id => !ProgressionInScope(actor, id)))
            {
                queue.Clear();
                Record($"{nation.Name} withdraws queued arts outside its new inheritance.");
            }
    }

    public bool ProgressionCompleted(int actor, string id) =>
        HasProgression(actor) && (id.StartsWith(ProgressionCatalog.UnitTypePrefix, StringComparison.Ordinal)
            ? UnitTypeUnlocked(actor, id[ProgressionCatalog.UnitTypePrefix.Length..])
            : State.Nations[actor].Unlocks.Contains(id));

    /// <summary>Geographic eligibility, independent of era, completion, prerequisites or turn.</summary>
    public bool ProgressionInScope(int actor, string nodeId)
    {
        var node = ProgressionCatalog.Get(nodeId);
        if (actor < 0 || actor >= State.Nations.Count) throw new ArgumentOutOfRangeException(nameof(actor));
        return ProgressionCatalog.InScope(State.Nations[actor], node);
    }

    public bool IsNewWorldCivilization(int actor)
    {
        if (actor < 0 || actor >= State.Nations.Count) throw new ArgumentOutOfRangeException(nameof(actor));
        return ProgressionCatalog.IsNewWorld(State.Nations[actor]);
    }

    public IReadOnlyList<string> ProgressionPrerequisites(int actor, string id)
    {
        var node = ProgressionCatalog.Get(id);
        return node.Prerequisites;
    }

    /// <summary>AND across groups, OR within a group. Civilization succession uses recorded outgoing lineage links.</summary>
    public IReadOnlyList<IReadOnlyList<string>> ProgressionPrerequisiteGroups(int actor, string id)
    {
        var node = ProgressionCatalog.Get(id);
        return node.PrerequisiteGroups;
    }

    public bool ProgressionAvailable(int actor, string id)
    {
        var node = ProgressionCatalog.Get(id);
        if (!ProgressionInScope(actor, id) || !HasProgression(actor) || ProgressionCompleted(actor, id)) return false;
        if (node.Tree == ProgressionTree.Civilization)
            return actor == 0 && State.AwaitingCivilization && node.Era == State.Era &&
                CivilizationSuccessors(actor).Any(c => "civ:" + c.Id == id);
        return node.Era <= State.Era &&
            ProgressionCatalog.RequirementsMet(node, State.Nations[actor].Unlocks.ToHashSet(StringComparer.Ordinal));
    }

    public string ProgressionStatus(int actor, string id)
    {
        var node = ProgressionCatalog.Get(id);
        if (!HasProgression(actor)) return "LEGACY CAMPAIGN";
        if (ProgressionCompleted(actor, id)) return "COMPLETED";
        if (!ProgressionInScope(actor, id)) return "OUT OF SCOPE";
        var nation = State.Nations[actor];
        if (nation.TechResearch == id || nation.CivicResearch == id) return "RESEARCHING";
        if (nation.TechQueue.Contains(id) || nation.CivicQueue.Contains(id)) return "QUEUED";
        if (ProgressionAvailable(actor, id)) return "AVAILABLE";
        return node.Era > State.Era ? "FUTURE ERA" : "LOCKED";
    }

    public CommandResult SelectResearch(int actor, string id)
    {
        var node = ProgressionCatalog.Get(id);
        if (!CanAct(actor) || !ProgressionAvailable(actor, id) ||
            node.Tree is not (ProgressionTree.Technology or ProgressionTree.Civic))
            return CommandResult.Fail("Select an available art for your active people.");
        var nation = State.Nations[actor];
        if (node.Tree == ProgressionTree.Technology) nation.TechResearch = id;
        else nation.CivicResearch = id;
        ResearchQueue(nation, node.Tree).Clear();
        return CommandResult.Ok($"Scholars pursue {node.Name}. Its cost is paid at the next yield resolution.");
    }

    private void RefreshProgressionUnlocks(int actor)
    {
        var nation = State.Nations[actor];
        var known = nation.Unlocks.ToHashSet(StringComparer.Ordinal);
        foreach (var node in ProgressionCatalog.Nodes)
            if (node.Tree is ProgressionTree.Unit or ProgressionTree.Government &&
                !node.Id.StartsWith(ProgressionCatalog.UnitTypePrefix, StringComparison.Ordinal) &&
                node.Era <= State.Era && !known.Contains(node.Id) &&
                ProgressionCatalog.RequirementsMet(node, known))
            {
                nation.Unlocks.Add(node.Id);
                known.Add(node.Id);
            }
    }

    private void ResolveProgression(int actor)
    {
        if (!HasProgression(actor)) return;
        var nation = State.Nations[actor];
        nation.Culture += 2 + State.Era / 3;
        void Resolve(string id, bool technology)
        {
            if (id.Length == 0 || !ProgressionAvailable(actor, id)) return;
            var node = ProgressionCatalog.Get(id);
            if (ResearchFundsUnits(nation, !technology) < ScaledCostUnits(node.Cost)) return;
            SpendResearch(nation, !technology, node.Cost);
            if (technology) nation.TechResearch = "";
            else nation.CivicResearch = "";
            nation.Unlocks.Add(id);
            if (actor == 0) Record($"{nation.Name} learns {node.Name}.");
        }
        Resolve(nation.TechResearch, true);
        Resolve(nation.CivicResearch, false);
        RefreshProgressionUnlocks(actor);
        StartNextResearch(actor, ProgressionTree.Technology);
        StartNextResearch(actor, ProgressionTree.Civic);
    }

    private void PlanProgression(int actor)
    {
        if (!HasProgression(actor)) return;
        RefreshProgressionUnlocks(actor);
        var nation = State.Nations[actor];
        StartNextResearch(actor, ProgressionTree.Technology);
        StartNextResearch(actor, ProgressionTree.Civic);
        var known = nation.Unlocks.ToHashSet(StringComparer.Ordinal);
        string Next(ProgressionTree tree) => ProgressionCatalog.Nodes.FirstOrDefault(n =>
            n.Tree == tree && n.Era <= State.Era && !known.Contains(n.Id) &&
            ProgressionCatalog.RequirementsMet(n, known) && ProgressionInScope(actor, n.Id))?.Id ?? "";
        if (nation.TechResearch.Length == 0 || !ProgressionAvailable(actor, nation.TechResearch))
            nation.TechResearch = Next(ProgressionTree.Technology);
        if (nation.CivicResearch.Length == 0 || !ProgressionAvailable(actor, nation.CivicResearch))
            nation.CivicResearch = Next(ProgressionTree.Civic);
        // The human chooses their own reforms; AI adopts its newest legal form and policies.
        if (actor == 0) return;
        string government = ProgressionCatalog.Nodes.LastOrDefault(n =>
            n.Tree == ProgressionTree.Government && known.Contains(n.Id))?.Id ?? "";
        if (government.Length == 0) return;
        string[] policies = ProgressionCatalog.Nodes.Where(n => n.Tree == ProgressionTree.Civic &&
            known.Contains(n.Id)).Reverse().Take(ProgressionCatalog.PolicyCapacity(government)).Select(n => n.Id).ToArray();
        if (government != nation.GovernmentId || !nation.Policies.SequenceEqual(policies))
            ReformGovernment(actor, government, policies);
    }

    public CommandResult ReformGovernment(int actor, string governmentId, IEnumerable<string> policies)
    {
        if (!CanAct(actor) || !HasProgression(actor))
            return CommandResult.Fail("Your active people cannot reform now.");
        var government = ProgressionCatalog.Get(governmentId);
        var nation = State.Nations[actor];
        string[] selection = policies.ToArray();
        if (government.Tree != ProgressionTree.Government || !nation.Unlocks.Contains(governmentId))
            return CommandResult.Fail("This government has not been unlocked.");
        if (selection.Length > ProgressionCatalog.PolicyCapacity(governmentId) ||
            selection.Distinct(StringComparer.Ordinal).Count() != selection.Length ||
            selection.Any(id => !nation.Unlocks.Contains(id) ||
                ProgressionCatalog.Get(id).Tree != ProgressionTree.Civic))
            return CommandResult.Fail("Choose distinct unlocked civic policies within this government's capacity.");
        if (nation.LastReformTurn == State.Turn)
            return CommandResult.Fail("Only one reform is allowed per turn.");
        if (governmentId == nation.GovernmentId && nation.Policies.SequenceEqual(selection))
            return CommandResult.Fail("This constitution is already in force.");
        nation.GovernmentId = governmentId;
        nation.Policies = selection.ToList();
        nation.LastReformTurn = State.Turn;
        return CommandResult.Ok("Government and policies enacted together.");
    }

    public IReadOnlyList<ProgressionNode> AvailableRecruitment(int actor) =>
        !HasProgression(actor) ? Array.Empty<ProgressionNode>() : ProgressionCatalog.Nodes
            .Where(n => n.Tree == ProgressionTree.Unit &&
                !n.Id.StartsWith(ProgressionCatalog.UnitTypePrefix, StringComparison.Ordinal) &&
                ProgressionCompleted(actor, n.Id)).ToArray();

    public CommandResult QueueUnit(int actor, int cityId, string equipmentId)
    {
        if (equipmentId.StartsWith(ProgressionCatalog.UnitTypePrefix, StringComparison.Ordinal))
            return QueueUnitType(actor, cityId, equipmentId[ProgressionCatalog.UnitTypePrefix.Length..]);
        var city = State.Settlements.FirstOrDefault(c => c.Owner == actor && c.Id == cityId);
        if (!CanAct(actor) || city is null) return CommandResult.Fail("Select your active settlement.");
        if (equipmentId.Length > 0)
        {
            var equipment = ProgressionCatalog.Get(equipmentId);
            if (equipment.Tree != ProgressionTree.Unit || !ProgressionCompleted(actor, equipmentId))
                return CommandResult.Fail("This equipment is not unlocked.");
        }
        city.Project = Project.Guard;
        city.ProjectUnitTypeId = "";
        city.ProjectCivilizationId = "";
        city.ProjectEquipmentId = equipmentId;
        return CommandResult.Ok(equipmentId.Length == 0 ? "A normal Guard is queued." :
            $"{ProgressionCatalog.Get(equipmentId).Name} Guard queued.");
    }

    private int EquipmentAttack(Unit unit) => unit.Kind == UnitKind.Guard &&
        unit.EquipmentId.Length > 0 && ProgressionCatalog.Get(unit.EquipmentId) is { Tree: ProgressionTree.Unit } equipment
            ? equipment.Bonus.Attack : 0;
    private int ProgressionUnitCost(Settlement city) => city.Project == Project.Guard &&
        city.ProjectEquipmentId.Length > 0 && ProgressionCatalog.Get(city.ProjectEquipmentId) is { Tree: ProgressionTree.Unit } equipment
            ? equipment.Cost : 0;

    private KitBonus ProgressionBonus(int actor)
    {
        if (!HasProgression(actor)) return new();
        var nation = State.Nations[actor];
        KitBonus arts = new();
        foreach (string id in nation.Unlocks)
            if (id.StartsWith("tech-", StringComparison.Ordinal))
                arts = Add(arts, ProgressionCatalog.Get(id).Bonus);
        KitBonus result = new(Math.Min(3, arts.Gold), Math.Min(3, arts.Food), Math.Min(3, arts.Science),
            Math.Min(3, arts.Production), FounderDiscount: Math.Min(3, arts.FounderDiscount),
            RoadDiscount: Math.Min(3, arts.RoadDiscount));
        // Keep the original fork bonuses capped without making later expanded arts decorative.
        foreach (string id in nation.Unlocks)
            if (id.StartsWith("art-", StringComparison.Ordinal) &&
                ProgressionCatalog.Get(id) is { Tree: ProgressionTree.Technology } art)
                result = Add(result, art.Bonus);
        if (nation.GovernmentId.Length > 0 && nation.Unlocks.Contains(nation.GovernmentId))
            result = Add(result, ProgressionCatalog.Get(nation.GovernmentId).Bonus);
        foreach (string policy in nation.Policies.Take(ProgressionCatalog.PolicyCapacity(nation.GovernmentId)).Distinct())
            if (nation.Unlocks.Contains(policy) && ProgressionCatalog.Get(policy).Tree == ProgressionTree.Civic)
                result = Add(result, ProgressionCatalog.Get(policy).Bonus);
        return result;
    }
}
