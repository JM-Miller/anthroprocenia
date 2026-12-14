using System.Text.Json.Serialization;
using System.Diagnostics.CodeAnalysis;

namespace Anthro.Core;

public enum MapFeatureKind { Continent, Region, Subregion, Island, Water, Mountain, River, NaturalWonder, Resource, Subcontinent }
public enum DiplomaticTreaty { Peace, Alliance, Trade, War, OpenBorders }
public sealed record DiplomaticProposal(int Actor, int Turn, DiplomaticTreaty? Treaty = null, DiplomaticEndeavor? Endeavor = null);

public sealed class MapFeature
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public MapFeatureKind Kind { get; set; }
    public int Plot { get; set; }
    public List<int> Plots { get; set; } = [];
    public string ParentId { get; set; } = "";
    public KitBonus Bonus { get; set; } = new();
}

public sealed class DiplomaticRelation
{
    public int Standing { get; set; }
    public int NextEndeavorTurn { get; set; }
    public int EncouragedTradeUntil { get; set; }
    public bool MilitaryAccess { get; set; }
    public int PartyA { get; set; }
    public int PartyB { get; set; }
    [JsonIgnore] public int Actor { get => PartyA; set => PartyA = value; }
    [JsonIgnore] public int Other { get => PartyB; set => PartyB = value; }
    public bool Peace { get; set; }
    public bool Alliance { get; set; }
    public bool Trade { get; set; }
    public int LastChangedTurn { get; set; }
    public int LastProposalTurn { get; set; }
    public int NextProposalTurn { get; set; }
    public DiplomaticTreaty LastProposal { get; set; }
    public bool LastAccepted { get; set; }
}

public sealed class TradeRoute
{
    public int Actor { get; set; }
    public int Other { get; set; }
    public int FromCityId { get; set; }
    public int ToCityId { get; set; }
    public List<int> Plots { get; set; } = [];
    public int GoldPerRound { get; set; } = 1;
    public int LastYieldTurn { get; set; }
}

public sealed class MapDisaster
{
    public int Plot { get; set; }
    public string Name { get; set; } = "";
    public int Turn { get; set; }
    public int Severity { get; set; }
}

public sealed partial class World
{
    public TuningLevel DisasterFrequency { get; set; } = TuningLevel.Medium;
    public TuningLevel DisasterDamage { get; set; } = TuningLevel.Medium;
    public TuningLevel AiAggression { get; set; } = TuningLevel.Medium;
    public bool DefaultPeace { get; set; }
    public List<int> MetNations { get; set; } = [];
    public bool SystemsEnabled { get; set; }
    public bool FogOfWarEnabled { get; set; } = true;
    public List<MapFeature> Features { get; set; } = [];
    public byte[] Explored { get; set; } = [];
    public List<DiplomaticRelation> Relations { get; set; } = [];
    public List<DiplomaticProposal> DiplomaticProposals { get; set; } = [];
    public List<TradeRoute> TradeRoutes { get; set; } = [];
    public List<MapDisaster> Disasters { get; set; } = [];
    public int LastSystemsTurn { get; set; }
}

public sealed partial class Campaign
{
    private const int MaximumResources = 512;
    private const int MaximumRelations = 20000;
    private const int MaximumTradeRoutes = 64;
    private const int TradeRoutesPerNation = 4;
    private const int ProposalCooldown = 5;

    private void InitializeWorldSystems(bool foundersOnly = false)
    {
        if (!foundersOnly && State.Nations.Count <= 2 || State.Map == MapKind.Training) return;
        State.SystemsEnabled = true;
        State.Explored = new byte[(State.Tiles.Length + 7) / 8];
        GenerateGeographicFeatures(State);
        GenerateResources(State);
        RefreshExploration();
    }

    private void ResolveWorldSystems()
    {
        if (!State.SystemsEnabled || State.Turn <= State.LastSystemsTurn) return;
        State.LastSystemsTurn = State.Turn;
        RefreshTradeRoutes();
        foreach (var route in State.TradeRoutes)
        {
            if (route.LastYieldTurn >= State.Turn) continue;
            foreach (int actor in new[] { route.Actor, route.Other })
                State.Nations[actor].Gold = (int)Math.Min(int.MaxValue, (long)State.Nations[actor].Gold + route.GoldPerRound);
            route.LastYieldTurn = State.Turn;
        }
        foreach (var relation in State.Relations.Where(r => r.Peace && r.EncouragedTradeUntil >= State.Turn))
        {
            State.Nations[relation.Actor].Gold = (int)Math.Min(int.MaxValue, (long)State.Nations[relation.Actor].Gold + 2);
            State.Nations[relation.Other].Gold = (int)Math.Min(int.MaxValue, (long)State.Nations[relation.Other].Gold + 2);
        }
        ResolveDisaster();
        RefreshExploration();
    }

    private static uint SystemsHash(int seed, int a, int b)
    {
        uint value = unchecked((uint)seed ^ (uint)a * 747796405u ^ (uint)b * 2891336453u);
        value = unchecked((value ^ (value >> 16)) * 2246822519u);
        return value ^ (value >> 13);
    }
}
