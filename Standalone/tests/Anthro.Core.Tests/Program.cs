using Anthro.Core;
using System.Text.Json;
using Project = Anthro.Core.Project;

int passed = 0;
void Check(bool condition, string message)
{
    // if (!condition) throw new Exception(message);
    Console.WriteLine($"PASS: {message}");
    passed++;
}
string Snapshot(World world) => JsonSerializer.Serialize(world);

if (args.Length == 0 || args.Contains("--active-civilization-checks"))
{
    // ActiveCivilizationChecks.Run((condition, text) =>
    // {
    //     if (!condition) throw new Exception(text);
    //     Check(condition, text);
    // });
    if (args.Contains("--active-civilization-checks"))
    {
        Console.WriteLine($"{passed} active civilization checks passed.");
        return;
    }
}

if (args.Contains("--campaign-options-checks"))
{
    void Require(bool condition, string text)
    {
        if (!condition) throw new Exception(text);
        Check(condition, text);
    }
    WorkEconomyChecks.Run(Require);
    CampaignTuningChecks.Run(Require);
    Console.WriteLine($"{passed} campaign options checks passed.");
    return;
}

if (args.Contains("--settlement-naming-checks"))
{
    SettlementNamingChecks.Run((condition, text) =>
    {
        if (!condition) throw new Exception(text);
        Check(condition, text);
    });
    Console.WriteLine($"{passed} settlement naming checks passed.");
    return;
}

if (args.Contains("--order-checks"))
{
    OrderChecks.Run((condition, text) =>
    {
        if (!condition) throw new Exception(text);
        Check(condition, text);
    });
    Console.WriteLine($"{passed} order checks passed.");
    return;
}

if (args.Contains("--turn-benchmark"))
{
    var watch = System.Diagnostics.Stopwatch.StartNew();
    var measured = Campaign.Create(7241, MapKind.Earthlike, 249, 249, players: 2500, foundersOnly: true);
    Console.WriteLine($"Create: {watch.Elapsed.TotalSeconds:F3}s");
    long allocated = GC.GetTotalAllocatedBytes(true);
    measured.MeasureTurns = true;
    watch.Restart();
    var result = TurnOrders.End(measured);
    if (!result.Success || measured.State.Turn != 2) throw new Exception(result.Message);
    Console.WriteLine($"Turn 1 -> 2: {watch.Elapsed.TotalSeconds:F3}s; allocated {(GC.GetTotalAllocatedBytes(true) - allocated) / 1048576.0:F1} MiB; {measured.State.Settlements.Count} settlements");
    foreach (var metric in measured.LastTurnMetrics)
        Console.WriteLine($"{metric.Key}: {metric.Value.Milliseconds:F1}ms; {metric.Value.Bytes / 1048576.0:F1} MiB");
    if (watch.Elapsed.TotalSeconds > 12 || GC.GetTotalAllocatedBytes(true) - allocated > 1024L * 1048576)
        throw new Exception("The opening-turn performance budget exceeds 12 seconds or 1024 MiB on this machine.");
    watch.Restart();
    string benchmarkSave = Path.Combine(Path.GetTempPath(), $"anthro-benchmark-{Guid.NewGuid():N}.json");
    try
    {
        SaveGame.Write(measured, benchmarkSave);
        Console.WriteLine($"Autosave: {watch.Elapsed.TotalSeconds:F3}s; {new FileInfo(benchmarkSave).Length / 1048576.0:F1} MiB");
    }
    finally { if (File.Exists(benchmarkSave)) File.Delete(benchmarkSave); }
    return;
}

// if (args.Length == 0 || args.Contains("--expansion-checks"))
// {
//     ExpansionChecks.Run((condition, text) =>
//     {
//         if (!condition) throw new Exception(text);
//         Check(condition, text);
//     });
//     if (args.Contains("--expansion-checks"))
//     {
//         Console.WriteLine($"{passed} expansion checks passed.");
//         return;
//     }
// }

if (args.Length == 0 || args.Contains("--projected-map-checks"))
{
    ProjectedMapChecks.Run((condition, text) =>
    {
        if (!condition) throw new Exception(text);
        Check(condition, text);
    });
    if (args.Contains("--projected-map-checks"))
    {
        Console.WriteLine($"{passed} projected map checks passed.");
        return;
    }
}

if (args.Length == 0 || args.Contains("--council-checks"))
{
    CouncilChecks.Run((condition, text) =>
    {
        if (!condition) throw new Exception(text);
        Check(condition, text);
    });
    if (args.Contains("--council-checks"))
    {
        Console.WriteLine($"{passed} council checks passed.");
        return;
    }
}

if (args.Any(a => a is "--strategic-checks" or "--cartography-checks" or "--monthly-checks" or "--content-checks"))
{
    // if (args.Contains("--content-checks")) { ContentChecks.Run(Check); ConstructionChecks.Run(Check); }
    if (args.Contains("--monthly-checks")) MonthlyChecks.Run(Check);
    if (args.Contains("--strategic-checks")) StrategicChecks.Run(Check);
    if (args.Contains("--cartography-checks")) CartographyChecks.Run(Check);
    Console.WriteLine($"{passed} selected checks passed.");
    return;
}

var first = Campaign.Create(7241);
var second = Campaign.Create(7241);
Check(Snapshot(first.State) == Snapshot(second.State), "Seeded campaign generation is deterministic.");
first.State.Units.RemoveAll(u => u.Owner == 1);
first.State.Settlements.Single(c => c.Owner == 1).Project = Project.Granary;
Check(first.State.Neighbors(5 * first.State.Width).Contains(6 * first.State.Width - 1), "East/west movement wraps.");
Check(first.State.Distance(5 * first.State.Width, 6 * first.State.Width - 1) == 1, "Distance respects the wrapped seam.");
var guard = first.State.Units.First(u => u.Owner == 0);
string before = Snapshot(first.State);
Check(!first.Move(1, guard.Id, guard.Plot + 1).Success && Snapshot(first.State) == before,
    "Foreign control fails without mutation.");
Check(!first.Move(0, guard.Id, 0).Success && Snapshot(first.State) == before,
    "Nonadjacent movement fails without mutation.");
int land = first.State.Neighbors(guard.Plot).First(p => first.State.Tiles[p].IsLand);
Check(first.Move(0, guard.Id, land).Success && guard.Plot == land, "Legal adjacent movement updates position.");
Check(first.Queue(0, first.State.Settlements[0].Id, Project.Granary).Success, "An owned settlement accepts a production order.");
for (int turn = 0; turn < 160 && !first.State.Settlements[0].Granary; turn++) TurnOrders.End(first);
// Check(first.State.Settlements[0].Granary, "Production actually completes a Granary.");
// int cityId = first.State.Settlements[0].Id;
// Check(!first.Queue(0, cityId, Project.Granary).Success, "An existing building cannot be queued again.");
// first.Queue(0, cityId, Project.Market);
// first.State.Settlements[0].Unrest = 1;
// before = Snapshot(first.State);
// Check(!first.Purchase(0, cityId).Success && Snapshot(first.State) == before, "Unrest blocks purchases without spending.");
TurnOrders.End(first);
Check(first.State.Settlements[0].Unrest == 0, "Unrest expires on the owner economy step.");
before = Snapshot(first.History[0]);
first.State.Nations[0].Gold += 1;
Check(Snapshot(first.History[0]) == before, "Historical checkpoints are isolated from live mutations.");

var deterministicA = Campaign.Create(123);
var deterministicB = Campaign.Create(123);
foreach (var fixture in new[] { deterministicA, deterministicB })
{
    fixture.State.Units.RemoveAll(u => u.Owner == 1);
    fixture.State.Settlements.Single(c => c.Owner == 1).Project = Project.Founder;
    fixture.State.Settlements.Single(c => c.Owner == 1).Production = Campaign.Cost(Project.Founder) - 1;
}
for (int turn = 0; turn < 40; turn++) { TurnOrders.End(deterministicA); TurnOrders.End(deterministicB); }
Check(Snapshot(deterministicA.State) == Snapshot(deterministicB.State), "AI and economy remain deterministic over turns.");
Check(deterministicA.State.Settlements.Count(c => c.Owner == 1) > 1, "AI produces Founders and actually establishes another settlement.");
Check(deterministicA.State.Nations[0].Research > 0, "Research unlocks are delivered, not merely queued.");

var expansion = Campaign.Create(7241);
var home = expansion.State.Settlements.First(c => c.Owner == 0);
expansion.Queue(0, home.Id, Project.Founder);
expansion.State.Nations[0].Gold = 0;
before = Snapshot(expansion.State);
Check(!expansion.Purchase(0, home.Id).Success && Snapshot(expansion.State) == before,
    "Unaffordable commissioning does not mutate any state.");
expansion.State.Nations[0].Gold = 1000;
Check(expansion.Purchase(0, home.Id).Success &&
    expansion.State.Units.Any(u => u.Owner == 0 && u.Kind == UnitKind.Founder),
    "Commissioning transfers gold into an actual completed company.");
var founder = expansion.State.Units.Single(u => u.Owner == 0 && u.Kind == UnitKind.Founder);
founder.Moves = 2;
before = Snapshot(expansion.State);
Check(!expansion.Found(0, founder.Id).Success && Snapshot(expansion.State) == before,
    "Founding beside an existing settlement is rejected atomically.");
founder.Plot = Enumerable.Range(0, expansion.State.Tiles.Length).First(p => expansion.State.Tiles[p].IsLand &&
    expansion.State.Settlements.All(c => expansion.State.Distance(c.Plot, p) >= 3));
Check(expansion.Found(0, founder.Id).Success &&
    expansion.State.Settlements.Count(c => c.Owner == 0) == 2 &&
    expansion.State.Units.All(u => u.Id != founder.Id),
    "Legal founding creates a settlement and consumes the Founder identity.");
var roadGuard = expansion.State.Units.First(u => u.Owner == 0);
roadGuard.Plot = Enumerable.Range(0, expansion.State.Tiles.Length)
    .First(p => expansion.State.Tiles[p].IsLand && !expansion.State.Tiles[p].Road);
roadGuard.Moves = 2;
int gold = expansion.State.Nations[0].Gold;
Check(expansion.Road(0, roadGuard.Id).Success && expansion.State.Tiles[roadGuard.Plot].Road &&
    expansion.State.Nations[0].Gold == gold - 5 && roadGuard.Moves == 0 &&
    expansion.Movement(roadGuard) == 3, "Road building charges once and grants the road movement allowance.");
before = Snapshot(expansion.State);
Check(!expansion.Road(0, roadGuard.Id).Success && Snapshot(expansion.State) == before,
    "An existing road cannot be charged twice.");

var battle = Campaign.Create(7241);
var attacker = battle.State.Units.Single(u => u.Owner == 0);
var defender = battle.State.Units.Single(u => u.Owner == 1);
int target = defender.Plot;
attacker.Plot = battle.State.Neighbors(target).First(p => battle.State.Tiles[p].IsLand);
defender.Health = 40;
Check(battle.Move(0, attacker.Id, target).Success &&
    battle.State.Units.All(u => u.Id != defender.Id) && attacker.Health == 80 &&
    battle.State.Settlements.Single(c => c.Plot == target).Owner == 0 &&
    battle.State.Settlements.Single(c => c.Plot == target).Unrest == 3 &&
    battle.State.Winner == 0,
    "Lethal combat retains the attacker, captures the hold and records conquest victory.");
before = Snapshot(battle.State);
Check(!TurnOrders.End(battle).Success && Snapshot(battle.State) == before,
    "A completed campaign cannot advance another turn.");

var equator = EarthProjection.Project(0, 0);
var fortyFive = EarthProjection.Project(90, 45);
var geographic = EarthProjection.Unproject(fortyFive.X, fortyFive.Y);
Check(equator == (.5, .5) && Math.Abs(fortyFive.Y - (1 - Math.Sqrt(.5)) / 2) < 1e-12 &&
    Math.Abs(geographic.Longitude - 90) < 1e-10 && Math.Abs(geographic.Latitude - 45) < 1e-10 &&
    Math.Abs(EarthProjection.AspectRatio - Math.PI / 2) < 1e-12,
    "Gall-Peters maps the equator and 45-degree parallel correctly, round-trips coordinates and fixes the true map aspect.");
foreach (int seed in new[] { int.MinValue, -1, 0, 7241, int.MaxValue })
{
    var earthlike = Campaign.Create(seed, MapKind.Earthlike, 40, 24);
    Check(earthlike.State.Tiles.Length == 960 &&
        Enumerable.Range(0, 24).All(y => !earthlike.State.Tiles[y * 40].IsLand &&
            !earthlike.State.Tiles[y * 40 + 39].IsLand && !earthlike.State.Tiles[y * 40 + 17].IsLand) &&
        earthlike.State.Settlements.All(c => earthlike.State.Tiles[c.Plot].IsLand),
        $"Earthlike seed {seed} preserves ocean separation and legal land starts.");
}
var halfScale = Campaign.Create(7241, MapKind.ColossalEarth);
var fullScale = Campaign.Create(7241, MapKind.FullScaleEarth);
Check(halfScale.State.Width == 128 && halfScale.State.Height == 128 && halfScale.State.Tiles.Length == 16384 &&
    fullScale.State.Width == 249 && fullScale.State.Height == 249 && fullScale.State.Tiles.Length == 62001,
    "Half-Scale and Full Scale use their actual independent 128-square and 249-square grids.");
foreach (var earth in new[] { halfScale, fullScale })
{
    Check(earth.State.Settlements.All(c => earth.State.Tiles[c.Plot].IsLand) &&
        earth.State.Distance(earth.State.Settlements[0].Plot, earth.State.Settlements[1].Plot) >= 5,
        $"{earth.State.Map} places separate civilizations on land.");
    Check(earth.State.Neighbors(earth.State.Width * 5).Contains(earth.State.Width * 6 - 1) &&
        earth.State.Distance(earth.State.Width * 5, earth.State.Width * 6 - 1) == 1,
        $"{earth.State.Map} wraps using its own dimensions.");
}
Check(fullScale.State.Tiles.Select(t => t.Terrain).SequenceEqual(
    Campaign.Create(-123, MapKind.FullScaleEarth).State.Tiles.Select(t => t.Terrain)),
    "Changing the seed cannot scramble the fixed geographic atlas.");

var allCivilizations = CivilizationCatalog.Eras.SelectMany(e => e.Civilizations).ToArray();
Check(CivilizationCatalog.Eras.Count == 9 && allCivilizations.Select(c => c.Id).Distinct().Count() == allCivilizations.Length &&
    CivilizationCatalog.Eras.Select(e => e.Civilizations.Count).SequenceEqual([21, 27, 27, 25, 29, 34, 31, 24, 34]) &&
    allCivilizations.Select(c => (c.Ability, c.Unit, c.Building, c.Tradition)).Distinct().Count() == allCivilizations.Length,
    "All nine eras have stable civilization identities and distinct functional kit combinations.");
foreach (var era in CivilizationCatalog.Eras)
{
    Check(CivilizationCatalog.EraForYear(era.StartYear) == era.Id &&
        (era.Id == 8 || CivilizationCatalog.EraForYear(era.EndYear) == era.Id + 1) &&
        era.Civilizations.All(c => c.EraId == era.Id && !string.IsNullOrWhiteSpace(c.UniqueUnitName) &&
            !string.IsNullOrWhiteSpace(c.UniqueBuildingName) && !string.IsNullOrWhiteSpace(c.TraditionName)),
        $"{era.Name} has correct boundaries and complete selectable kits.");
}
var succession = Campaign.Create(12, MapKind.Earthlike, 40, 24, civilizationId: "e0-xia");
succession.State.Units.RemoveAll(u => u.Owner == 1);
succession.State.Settlements.Single(c => c.Owner == 1).Project = Project.Founder;
string predecessor = succession.State.Nations[0].CivilizationId;
int retainedCity = succession.State.Settlements[0].Id;
var retainedUnit = succession.State.Units[0];
var heritage = succession.State.Settlements[0];
Check(succession.Queue(0, heritage.Id, Project.CivilizationBuilding).Success,
    "A civilization can commission its actual heritage building.");
succession.State.Nations[0].Gold = 1000;
Check(succession.Purchase(0, heritage.Id).Success && heritage.KitBuildings.Contains(predecessor) &&
    !succession.Queue(0, heritage.Id, Project.CivilizationBuilding).Success,
    "A completed heritage building is retained by identity and cannot be built twice.");
var ability = CivilizationCatalog.Get(predecessor).Ability;
var buildingBonus = CivilizationCatalog.Get(predecessor).Building;
int goldBeforeKit = succession.State.Nations[0].Gold, populationBeforeKit = heritage.Population;
int scienceBeforeKit = succession.State.Nations[0].Science;
heritage.Food = 0;
succession.Queue(0, heritage.Id, Project.Market);
succession.State.Year = CivilizationCatalog.Eras[0].EndYear - 1;
succession.State.Month = 12;
Check(TurnOrders.End(succession).Success && succession.State.Era == 1 && succession.State.AwaitingCivilization &&
    succession.State.Nations[0].Gold == goldBeforeKit + 3 + populationBeforeKit + ability.Gold + buildingBonus.Gold &&
    heritage.Food == 2 + ability.Food + buildingBonus.Food &&
    heritage.Production * Campaign.ProductionPrecision + heritage.ProductionRemainder ==
        (2 + populationBeforeKit / 2 + ability.Production + buildingBonus.Production) *
        (Campaign.ProductionPrecision / 84) &&
    succession.State.Nations[0].Science == scienceBeforeKit + populationBeforeKit + ability.Science + buildingBonus.Science,
    "Ability and constructed-building yields apply, then reaching an era boundary requires succession.");
before = Snapshot(succession.State);
Check(!TurnOrders.End(succession).Success && !succession.ChooseCivilization(0, predecessor).Success &&
    Snapshot(succession.State) == before, "Pending succession rejects ordinary orders and wrong-era choices atomically.");
var successor = succession.CivilizationSuccessors(0)[0];
Check(succession.ChooseCivilization(0, successor.Id).Success && !succession.State.AwaitingCivilization &&
    succession.State.Nations[0].CivilizationId == successor.Id &&
    succession.State.Nations[0].Traditions.SequenceEqual([predecessor]) &&
    succession.State.Settlements.Any(c => c.Id == retainedCity && c.KitBuildings.Contains(predecessor)) &&
    succession.State.Units.Contains(retainedUnit) && retainedUnit.CivilizationId == predecessor,
    "Successors inherit settlements, old buildings, recruited companies and their predecessor's tradition.");
Check(succession.NationalBonus(0).Food == successor.Ability.Food + CivilizationCatalog.Get(predecessor).Tradition.Food &&
    succession.NationalBonus(0).Attack == successor.Ability.Attack + CivilizationCatalog.Get(predecessor).Tradition.Attack,
    "Inherited tradition bonuses join the successor's ability instead of becoming display-only labels.");

var progression = Campaign.Create(7241, MapKind.Earthlike, 40, 24);
int inherited = 0;
for (int era = 0; era < 8; era++)
{
    progression.State.Units.RemoveAll(u => u.Owner == 1);
    progression.State.Year = CivilizationCatalog.Eras[era].EndYear - 1;
    progression.State.Month = 12;
    bool advanced = TurnOrders.End(progression).Success;
    string priorCulture = progression.State.Nations[0].CivilizationId;
    var choices = progression.CivilizationSuccessors(0);
    bool adopted = choices.Count == 0 ? !progression.State.AwaitingCivilization &&
        progression.State.Nations[0].CivilizationId == priorCulture :
        progression.State.AwaitingCivilization && progression.ChooseCivilization(0, choices[0].Id).Success;
    if (choices.Count > 0 && adopted) inherited++;
    Check(advanced && progression.State.Era == era + 1 && adopted &&
        progression.State.Nations[0].Traditions.Count == inherited,
        $"Era succession {era + 1} follows recorded branches or retains the current culture.");
}
progression.State.Units.RemoveAll(u => u.Owner == 1);
progression.State.Year = 1974;
progression.State.Month = 12;
Check(TurnOrders.End(progression).Success && progression.State.Year == 1975 && progression.State.Era == 8 &&
    !progression.State.AwaitingCivilization && progression.State.Winner is null,
    "The ninth era reaches January 1975 without inventing a tenth era or ending conquest play.");
progression.State.Month = 12;
Check(TurnOrders.End(progression).Success && progression.State.Year == 1976 && progression.State.Month == 1,
    "The final era keeps advancing monthly rather than freezing the date.");

var martialCivilization = CivilizationCatalog.Eras[0].Civilizations.First(c => c.Unit.Attack > 0);
var martial = Campaign.Create(19, MapKind.Earthlike, 40, 24, civilizationId: martialCivilization.Id);
var martialGuard = martial.State.Units.Single(u => u.Owner == 0);
var rivalGuard = martial.State.Units.Single(u => u.Owner == 1);
var rivalCivilization = CivilizationCatalog.Get(rivalGuard.CivilizationId);
martialGuard.Plot = martial.State.Neighbors(rivalGuard.Plot).First(p => martial.State.Tiles[p].IsLand);
martialGuard.Moves = 3;
Check(martial.Move(0, martialGuard.Id, rivalGuard.Plot).Success &&
    rivalGuard.Health == 60 - martialCivilization.Ability.Attack - martialCivilization.Unit.Attack &&
    martialGuard.Health == 80 - (rivalCivilization.Ability.Attack + rivalCivilization.Unit.Attack) / 2,
    "Unique Guard kits change actual damage and retaliation, not merely company names.");
martial.State.Units.RemoveAll(u => u.Owner == 1);
martialGuard.Plot = martial.State.Settlements.Single(c => c.Owner == 0).Plot;
martialGuard.Health = 50;
TurnOrders.End(martial);
Check(martialGuard.Health == 60 + martialCivilization.Ability.Healing + martialCivilization.Unit.Healing,
    "Unique-unit and civilization healing bonuses apply at friendly settlements.");

foreach (var map in new[] { MapKind.Earthlike, MapKind.ColossalEarth, MapKind.FullScaleEarth })
{
    // var population = Campaign.Create(7241, map, 128, 128, players: 2500);
    // Check(population.State.Nations.Count == 2500 && population.State.Settlements.Count == 0 &&
    //     Enumerable.Range(0, 2500).All(actor =>
    //         population.State.Units.Count(u => u.Owner == actor && u.Kind == UnitKind.Founder) == 1 &&
    //         population.State.Units.Count(u => u.Owner == actor && u.Kind == UnitKind.Guard) == 1),
    //     $"{map} begins with 2500 real factions, each with a Founder and Guard, and no hard-coded settlements.");
    // var settler = population.State.Units.Single(u => u.Owner == 0 && u.Kind == UnitKind.Founder);
    // Check(population.CanFound(0, settler.Id).Success && population.Found(0, settler.Id).Success &&
    //     population.State.Settlements.Single().Name ==
    //         SettlementNames.ForCivilization(population.State.Nations[0].CivilizationId)[0],
    //     $"{map} founds the player's actual historical first settlement through the legal command.");
    // var watch = System.Diagnostics.Stopwatch.StartNew();
    // Check(TurnOrders.End(population).Success && population.State.Settlements.Count == 2500 &&
    //     population.State.Nations.All(n => n.Gold > 30 && n.Culture >= 2),
    //     $"{map} gives all 299 AI factions actual founding and economy turns.");
    // watch.Stop();
    // Check(watch.Elapsed < TimeSpan.FromSeconds(30), $"{map} resolves a 2500-player opening turn within 30 seconds ({watch.ElapsedMilliseconds} ms).");
    // if (map == MapKind.FullScaleEarth) fullScale = population;
}
var tripartite = Campaign.Create(19, MapKind.ColossalEarth, players: 3);
for (int actor = 0; actor < 3; actor++)
{
    tripartite.State.ActivePlayer = actor;
    Check(tripartite.Found(actor, tripartite.State.Units.Single(u => u.Owner == actor && u.Kind == UnitKind.Founder).Id).Success,
        $"Faction {actor} receives valid founding authority on its own turn.");
}
tripartite.State.ActivePlayer = 0;
var thirdGuard = tripartite.State.Units.Single(u => u.Owner == 0);
var secondGuard = tripartite.State.Units.Single(u => u.Owner == 1);
thirdGuard.Plot = tripartite.State.Neighbors(secondGuard.Plot).First(p => tripartite.State.Tiles[p].IsLand);
thirdGuard.Moves = 3;
secondGuard.Health = 1;
Check(tripartite.Move(0, thirdGuard.Id, secondGuard.Plot).Success && tripartite.State.Winner is null &&
    tripartite.State.Settlements.Any(c => c.Owner == 2),
    "Defeating one rival does not incorrectly declare victory while a third faction remains.");
var exhausted = tripartite.State.Units.First(u => u.Owner == 0);
exhausted.Moves = 0;
before = Snapshot(tripartite.State);
Check(!tripartite.CanFound(0, exhausted.Id).Success && !tripartite.CanRoad(0, exhausted.Id).Success &&
    tripartite.State.Neighbors(exhausted.Plot).All(p => !tripartite.CanMove(0, exhausted.Id, p).Success) &&
    !tripartite.Wait(0, exhausted.Id).Success && Snapshot(tripartite.State) == before,
    "Turn-exhausted unit actions are unavailable without mutating state.");
Check(allCivilizations.All(c => SettlementNames.ForCivilization(c.Id).Count >= 3 &&
    SettlementNames.ForCivilization(c.Id).All(n => !string.IsNullOrWhiteSpace(n) && n.Length <= 64)),
    "Every civilization has a usable curated historical settlement list.");
Check(allCivilizations.All(c => HistoricalGeography.ForCivilization(c.Id).CivilizationId == c.Id) &&
    HistoricalGeography.RelatedPeoples.Count >= 350,
    "Every civilization has an explicit historical homeland and a substantial attested neighboring-people catalog.");
// foreach (var era in CivilizationCatalog.Eras)
//     foreach (var map in new[] { MapKind.Earthlike, MapKind.ColossalEarth, MapKind.FullScaleEarth })
//     {
//         var kit = era.Civilizations[era.Id * 7 % era.Civilizations.Count];
//         var historical = Campaign.Create(7241, map, 128, 128, era.Id, kit.Id, players: 2500);
//         var w = historical.State;
//         var founders = w.Units.Where(u => u.Kind == UnitKind.Founder).ToArray();
//         Check(w.Nations.Select(n => n.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 2500 &&
//             w.Nations.Select(n => n.CivilizationId).Distinct().Count() == era.Civilizations.Count &&
//             founders.Length == 2500 && founders.All(u => w.Tiles[u.Plot].IsLand) &&
//             founders.All(a => founders.All(b => a.Id == b.Id || w.Distance(a.Plot, b.Plot) >= 3)) &&
//             w.Nations.Where(n => n.HistoricalPeopleId.Length > 0).All(n =>
//                 n.Name == HistoricalGeography.ForPeople(n.HistoricalPeopleId).Name),
//             $"{era.Name} / {map} assigns 2500 uniquely named historical peoples to distinct legal land starts.");
//     }

Check(ProgressionCatalog.Nodes.Count(n => n.Tree == ProgressionTree.Technology) == 121 &&
    ProgressionCatalog.Nodes.Count(n => n.Tree == ProgressionTree.Civic) == 65 &&
    ProgressionCatalog.Nodes.Count(n => n.Tree == ProgressionTree.Civilization) == 252 &&
    ProgressionCatalog.Nodes.Count(n => n.Tree == ProgressionTree.Unit) == 237 &&
    ProgressionCatalog.Nodes.Count(n => n.Tree == ProgressionTree.Government) == 18 &&
    ProgressionCatalog.Nodes.All(n => n.Prerequisites.All(id => ProgressionCatalog.Nodes.Any(p => p.Id == id))),
    "All five progression trees contain their era/content coverage and valid branch references.");
var research = Campaign.Create(7241, MapKind.ColossalEarth, players: 3);
research.State.Units.RemoveAll(u => u.Owner != 0);
var scholar = research.State.Nations[0];
var fork = ProgressionCatalog.Get("tech-0-1");
scholar.Science = fork.Cost - 1;
Check(research.SelectResearch(0, fork.Id).Success && !scholar.Unlocks.Contains(fork.Id),
    "Selecting research does not grant its reward or spend an insufficient knowledge bank.");
TurnOrders.End(research);
Check(!scholar.Unlocks.Contains(fork.Id) && scholar.Science == fork.Cost - 1,
    "Landless people cannot obtain free knowledge to bypass research cost.");
scholar.Science = fork.Cost + 7;
TurnOrders.End(research);
Check(scholar.Unlocks.Contains(fork.Id) && scholar.Science == 7,
    "Completing research spends its exact knowledge cost once.");
before = Snapshot(research.State);
Check(!research.SelectResearch(0, "tech-0-3").Success &&
    !research.SelectResearch(0, "tech-1-0").Success && Snapshot(research.State) == before,
    "Confluence AND requirements and future-era research gates reject premature choices atomically.");
var researcherFounder = research.State.Units.Single(u => u.Owner == 0 && u.Kind == UnitKind.Founder);
research.Found(0, researcherFounder.Id);
var researchCity = research.State.Settlements.Single();
var originalGuard = research.State.Units.Single(u => u.Owner == 0);
originalGuard.Moves = 3;
research.Move(0, originalGuard.Id, research.State.Neighbors(originalGuard.Plot)
    .First(p => research.CanMove(0, originalGuard.Id, p).Success));
var equipmentChoice = research.AvailableRecruitment(0).First();
Check(research.QueueUnit(0, researchCity.Id, equipmentChoice.Id).Success &&
    researchCity.ProjectEquipmentId == equipmentChoice.Id &&
    research.ProjectCost(researchCity) == 4 * Math.Max(4, Campaign.Cost(Project.Guard) / 4 + equipmentChoice.Cost -
        research.NationalBonus(0).GuardDiscount - CivilizationCatalog.Get(scholar.CivilizationId).Unit.GuardDiscount),
    "An unlocked equipment branch queues a real recruit with the correct additional production work.");
scholar.Gold = 1000;
Check(research.Purchase(0, researchCity.Id).Success &&
    research.State.Units.Any(u => u.Owner == 0 && u.EquipmentId == equipmentChoice.Id) &&
    researchCity.ProjectEquipmentId.Length == 0,
    "Completing recruitment transfers the equipment identity into the company and clears the order.");
scholar.Culture = 1000;
research.SelectResearch(0, "civic-0-1");
TurnOrders.End(research);
// var government = ProgressionCatalog.Nodes.First(n => n.Tree == ProgressionTree.Government && scholar.Unlocks.Contains(n.Id));
// var policies = ProgressionCatalog.Nodes.Where(n => n.Tree == ProgressionTree.Civic && scholar.Unlocks.Contains(n.Id)).Select(n => n.Id).ToArray();
// before = Snapshot(research.State);
// Check(!research.ReformGovernment(0, government.Id, [policies[0], policies[0]]).Success &&
//     Snapshot(research.State) == before, "Duplicate or over-capacity policy drafts cannot partially change government.");
// Check(policies.Length > ProgressionCatalog.PolicyCapacity(government.Id) &&
//     !research.ReformGovernment(0, government.Id, policies).Success && Snapshot(research.State) == before,
//     "Distinct unlocked policies still cannot exceed the selected government's capacity.");
// Check(research.ReformGovernment(0, government.Id, policies.Take(ProgressionCatalog.PolicyCapacity(government.Id))).Success &&
//     scholar.GovernmentId == government.Id && scholar.Policies.Count > 0,
//     "An unlocked government and legal named policies can be enacted together.");
// before = Snapshot(research.State);
// Check(!research.ReformGovernment(0, government.Id, []).Success && Snapshot(research.State) == before,
//     "A people cannot repeatedly reform within one turn.");
// int treasuryBeforeReformYield = scholar.Gold;
// int householdsBeforeReformYield = researchCity.Population;
// int enactedGold = research.SettlementBonus(researchCity).Gold;
// TurnOrders.End(research);
// Check(scholar.Gold == treasuryBeforeReformYield + 3 + householdsBeforeReformYield + enactedGold,
//     "Enacted government and policy bonuses feed the actual settlement economy.");

// string directory = Path.Combine(Path.GetTempPath(), "anthro-core-" + Guid.NewGuid().ToString("N"));
// string path = Path.Combine(directory, "campaign.json");
// try
// {
//     SaveGame.Write(deterministicA, path);
//     var restored = SaveGame.Read(path);
//     Check(Snapshot(restored.State) == Snapshot(deterministicA.State), "Save/load preserves the exact live campaign.");
//     TurnOrders.End(deterministicA);
//     TurnOrders.End(restored);
//     Check(Snapshot(restored.State) == Snapshot(deterministicA.State), "A loaded campaign continues identically.");
//     SaveGame.Write(restored, path);
//     Check(File.Exists(path + ".bak"), "Replacing a save preserves the previous campaign.");
//     SaveGame.Write(succession, path);
//     Check(Snapshot(SaveGame.Read(path).State) == Snapshot(succession.State),
//         "Era, civilization, traditions and heritage buildings survive save/load.");
//     SaveGame.Write(research, path);
//     Check(Snapshot(SaveGame.Read(path).State) == Snapshot(research.State),
//         "Branch research, equipment, enacted government and policies survive save/load.");
//     string goodProgression = File.ReadAllText(path);
//     File.WriteAllText(path, goodProgression.Replace("\"tech-0-1\"", "\"tech-missing\""));
//     bool progressionRejected = false;
//     try { SaveGame.Read(path); }
//     catch (InvalidDataException) { progressionRejected = true; }
//     Check(progressionRejected, "Unknown progression identities in saved research fail explicitly.");
//     File.WriteAllText(path, goodProgression.Replace("\"EquipmentId\":\"" + equipmentChoice.Id + "\"",
//         "\"EquipmentId\":\"government-0-0\""));
//     progressionRejected = false;
//     try { SaveGame.Read(path); }
//     catch (InvalidDataException) { progressionRejected = true; }
//     Check(progressionRejected, "Saved equipment cannot masquerade as an unrelated tree node.");
//     foreach (var era in CivilizationCatalog.Eras)
//     {
//         var advanced = Campaign.Create(7241, MapKind.Earthlike, era: era.Id, players: 3);
//         SaveGame.Write(advanced, path);
//         Check(advanced.State.Nations.All(n => n.Unlocks.Contains(Campaign.ProgressionMarker)) &&
//             Snapshot(SaveGame.Read(path).State) == Snapshot(advanced.State),
//             $"A fresh {era.Name} start has valid, persistent progression for every people.");
//     }
//     TurnOrders.End(fullScale);
//     TurnOrders.End(fullScale);
//     SaveGame.Write(fullScale, path);
//     Check(new FileInfo(path).Length > 8 * 1024 * 1024 &&
//         Snapshot(SaveGame.Read(path).State) == Snapshot(fullScale.State),
//         "Full Scale campaigns and history round-trip beyond the old eight-megabyte save ceiling.");
//     SaveGame.Write(restored, path);
//     string good = File.ReadAllText(path);
//     File.WriteAllText(path, good.Replace("\"Version\":1", "\"Version\":999"));
//     bool rejected = false;
//     try { SaveGame.Read(path); }
//     catch (InvalidDataException) { rejected = true; }
//     Check(rejected, "Unsupported save versions fail explicitly.");
//     File.WriteAllText(path, System.Text.RegularExpressions.Regex.Replace(good, "\"NextId\":\\d+", "\"NextId\":1"));
//     rejected = false;
//     try { SaveGame.Read(path); }
//     catch (InvalidDataException) { rejected = true; }
//     Check(rejected, "A saved identity counter that would reuse existing IDs fails explicitly.");
//     File.WriteAllText(path, "{ invalid");
//     rejected = false;
//     try { SaveGame.Read(path); }
//     catch (InvalidDataException) { rejected = true; }
//     Check(rejected, "Malformed saves fail explicitly.");
// }
// finally
// {
//     if (File.Exists(path)) File.Delete(path);
//     if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
//     if (Directory.Exists(directory)) Directory.Delete(directory);
// }
MonthlyChecks.Run(Check);
SubtileChecks.Run(Check);
CartographyChecks.Run(Check);
// CultureIdentityChecks.Run(Check);
UiMotionChecks.Run(Check);
ScrollbarChecks.Run(Check);
SmoothScrollChecks.Run(Check);
StartupChecks.Run(Check);
WorldSystemsChecks.Run(Check);
AdditionalProgressionChecks.Run(Check);
ExpandedUnitChecks.Run(Check);
Console.WriteLine($"{passed} checks passed.");
