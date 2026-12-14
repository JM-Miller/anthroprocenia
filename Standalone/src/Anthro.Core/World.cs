namespace Anthro.Core;

public enum Terrain { Ocean, Coast, Grass, Forest, Hills, Plains, Desert, Tundra, Snow, Mountain, Jungle, Marsh }
public enum MapKind { Training, Earthlike, ColossalEarth, FullScaleEarth }
public enum UnitKind { Guard, Founder }
public enum UnitStandingOrder { None, Sleep, Alert }
public enum Project { None, Guard, Founder, Granary, Market, CivilizationBuilding, UnitType, Structure }

public sealed class Tile
{
    public bool Pillaged { get; set; }
    public Terrain Terrain { get; set; }
    public bool Road { get; set; }
    public bool IsLand => Terrain is not (Terrain.Ocean or Terrain.Coast);
}

public sealed class Nation
{
    public List<int> KnownNations { get; set; } = [];
    public bool PendingSuccession { get; set; }
    public List<int> ExploredPlots { get; set; } = [];
    public int LastDiplomaticOfferTurn { get; set; }
    public int? OverlordId { get; set; }
    public int LastTributeTurn { get; set; }
    public int LastIndependenceProposalTurn { get; set; }
    public int[] TributeRemainders { get; set; } = new int[5];
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Gold { get; set; } = 30;
    public int Science { get; set; }
    public int ScienceRemainder { get; set; }
    public int Research { get; set; }
    public string CivilizationId { get; set; } = "";
    public string HistoricalPeopleId { get; set; } = "";
    public int HomelandPlot { get; set; } = -1;
    public List<string> Traditions { get; set; } = [];
    public List<string> Unlocks { get; set; } = [];
    public string TechResearch { get; set; } = "";
    public string CivicResearch { get; set; } = "";
    public List<string> TechQueue { get; set; } = [];
    public List<string> CivicQueue { get; set; } = [];
    public string GovernmentId { get; set; } = "";
    public List<string> Policies { get; set; } = [];
    public int Culture { get; set; }
    public int CultureRemainder { get; set; }
    public int LastReformTurn { get; set; } = -1;
    public int LeaderVacantUntil { get; set; }
}

public sealed class Settlement
{
    public int Health { get; set; } = 100;
    public List<PlacedStructure> PlacedStructures { get; set; } = [];
    public BuildSite? ProjectSite { get; set; }
    public List<ProductionOrder> ProductionQueue { get; set; } = [];
    public int Id { get; set; }
    public int Owner { get; set; }
    public int Plot { get; set; }
    public string Name { get; set; } = "";
    public int Population { get; set; } = 2;
    public int Food { get; set; }
    public int Production { get; set; }
    public int ProductionRemainder { get; set; }
    public Project Project { get; set; } = Project.Guard;
    public bool Granary { get; set; }
    public bool Market { get; set; }
    public int Unrest { get; set; }
    public List<string> KitBuildings { get; set; } = [];
    public List<string> Structures { get; set; } = [];
    public string ProjectStructureId { get; set; } = "";
    public string ProjectCivilizationId { get; set; } = "";
    public string ProjectEquipmentId { get; set; } = "";
    public string ProjectUnitTypeId { get; set; } = "";
}

public sealed record BuildSite(int Plot, double XFeet, double YFeet);
public sealed record ProductionOrder(Project Project, string DefinitionId = "", BuildSite? Site = null);
public sealed class PlacedStructure
{
    public string Id { get; set; } = "";
    public BuildSite Site { get; set; } = new(0, 0, 0);
    public int Health { get; set; }
    public int MaximumHealth { get; set; }
}

public sealed class Unit
{
    public UnitStandingOrder StandingOrder { get; set; }
    public int TargetPlot { get; set; } = -1;
    public List<int> MovementQueue { get; set; } = [];
    public int LastAttritionTurn { get; set; }
    public int Id { get; set; }
    public int Owner { get; set; }
    public int Plot { get; set; }
    public UnitKind Kind { get; set; }
    public int Health { get; set; } = 100;
    public int Moves { get; set; } = 2;
    public string CivilizationId { get; set; } = "";
    public string EquipmentId { get; set; } = "";
    public string TypeId { get; set; } = "";
    public int? TransportId { get; set; }
    public int EmbarkedPlot { get; set; } = -1;
    public int EmbarkedLandPlot { get; set; } = -1;
    public int LastDisembarkedTurn { get; set; } = -1;
    public int LastPillageTurn { get; set; } = -1;
    public int SupplyAttackBonus { get; set; }
    public int PreviousPlot { get; set; } = -1;
    public int PreviousMoveTurn { get; set; } = -1;
}

public sealed partial class World
{
    private static readonly (int Q, int R)[] NeighborDirections = [(1, 0), (1, -1), (0, -1), (-1, 0), (-1, 1), (0, 1)];
    public int Width { get; set; } = 18;
    public int Height { get; set; } = 12;
    public MapKind Map { get; set; }
    public int Year { get; set; } = -4399;
    public int Month { get; set; } = 1;
    public int Era { get; set; }
    public int GameSpeed { get; set; } = 1;
    public bool AwaitingCivilization { get; set; }
    public int Seed { get; set; }
    public int Turn { get; set; } = 1;
    public int ActivePlayer { get; set; }
    public int NextId { get; set; } = 1;
    public int? Winner { get; set; }
    public Tile[] Tiles { get; set; } = [];
    public List<Nation> Nations { get; set; } = [];
    public List<Settlement> Settlements { get; set; } = [];
    public List<Unit> Units { get; set; } = [];
    public List<string> Chronicle { get; set; } = [];
    public Dictionary<int, int> TileOwners { get; set; } = [];
    public string Date => $"{System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(Month)} " +
        (Year < 1 ? $"{1 - Year} BCE" : $"{Year} CE");
    public bool ValidPlot(int plot) => plot >= 0 && plot < Width * Height;

    public IEnumerable<int> Neighbors(int plot)
    {
        int x = plot % Width, y = plot / Width, q = x - (y - (y & 1)) / 2;
        foreach (var direction in NeighborDirections)
        {
            int r = y + direction.R;
            if (r < 0 || r >= Height) continue;
            int column = q + direction.Q + (r - (r & 1)) / 2;
            yield return r * Width + (column % Width + Width) % Width;
        }
    }

    public int Distance(int a, int b)
    {
        int ax = a % Width, ay = a / Width, bx = b % Width, by = b / Width;
        int aq = ax - (ay - (ay & 1)) / 2;
        int best = int.MaxValue;
        for (int wrap = -1; wrap <= 1; wrap++)
        {
            int dq = bx + wrap * Width - (by - (by & 1)) / 2 - aq, dr = by - ay;
            best = Math.Min(best, (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2);
        }
        return best;
    }
}

public readonly record struct CommandResult(bool Success, string Message)
{
    public static CommandResult Ok(string message) => new(true, message);
    public static CommandResult Fail(string message) => new(false, message);
}
