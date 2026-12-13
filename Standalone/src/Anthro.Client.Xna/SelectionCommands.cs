using Anthro.Core;
using Microsoft.Xna.Framework;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private bool selectionPopup;
    private const int VisibleOrderRows = 6;
    private int selectionActionCount;
    private (int? Unit, int? City) orderSelection;
    private Rectangle SelectionBounds => new(12, 100, 292,
        214 + Math.Min(VisibleOrderRows, selectionActionCount) * 36);
    private Rectangle OrdersViewport => new(24, 250, 242,
        Math.Max(1, Math.Min(VisibleOrderRows, selectionActionCount)) * 36);
    private World? territoryWorld;
    private int territoryCityCount = -1;
    private int[] territoryOwners = [];
    private readonly HashSet<int> cityPlots = [];

    private Color BannerColor(int owner)
    {
        int ruler = View.Nations[owner].OverlordId ?? owner;
        return ruler == 0 ? OwnBanner :
            Layer("allianceColors") && Campaign.AreAllied(View, 0, ruler) ?
                Color.Lerp(OwnBanner, Light, .15f + ruler % 4 * .12f) :
                new Color(65 + ruler * 53 % 145, 65 + ruler * 97 % 145, 65 + ruler * 139 % 145);
    }

    private void EnsureTerritory()
    {
        if (territoryWorld == View && territoryCityCount == View.Settlements.Count) return;
        territoryOwners = Enumerable.Repeat(-1, View.Tiles.Length).ToArray();
        int[] distances = Enumerable.Repeat(int.MaxValue, View.Tiles.Length).ToArray();
        cityPlots.Clear();
        foreach (var city in View.Settlements.OrderBy(c => c.Id))
        {
            cityPlots.Add(city.Plot);
            var frontier = new Queue<(int Plot, int Distance)>();
            var seen = new HashSet<int> { city.Plot };
            frontier.Enqueue((city.Plot, 0));
            while (frontier.TryDequeue(out var entry))
            {
                if (entry.Distance < distances[entry.Plot])
                {
                    distances[entry.Plot] = entry.Distance;
                    territoryOwners[entry.Plot] = city.Owner;
                }
                if (entry.Distance == 2) continue;
                foreach (int neighbor in View.Neighbors(entry.Plot))
                    if (seen.Add(neighbor)) frontier.Enqueue((neighbor, entry.Distance + 1));
            }
        }
        territoryWorld = View;
        territoryCityCount = View.Settlements.Count;
    }

    private Vector2 UnitCenter(Unit unit)
    {
        var center = Center(unit.Plot);
        if (Radius < 7) return center;
        center += new Vector2(cityPlots.Contains(unit.Plot) ? 10 : 0, 3);
        if (unit.Kind == UnitKind.Founder) center.X -= 14;
        return center;
    }

    private void SelectAt(Vector2 point)
    {
        EnsureTerritory();
        if (subtileView)
            foreach (var hit in Enumerable.Reverse(townscapeHits))
                if (hit.Bounds.Contains(point))
                {
                    var settlement = View.Settlements.FirstOrDefault(c => c.Id == hit.CityId);
                    if (settlement is not null) { ResetScroll("orders"); Select(settlement.Plot, preferCity: true); return; }
                }
        if (TryCountryLabelAt(point, out int owner)) { OpenContact(owner); return; }
        float tolerance = Radius >= 7 ? 17 : 5;
        var company = View.Units.Where(u => UnitOnMap(u) && Layer("units") && MapSeen(u.Plot) && Visible(u.Plot) &&
                Vector2.DistanceSquared(UnitCenter(u), point) <= tolerance * tolerance)
            .OrderBy(u => Vector2.DistanceSquared(UnitCenter(u), point))
            .ThenBy(u => u.Owner == 0 ? 0 : 1).ThenByDescending(u => u.Kind).ThenBy(u => u.Id).FirstOrDefault();
        if (company is not null) { ResetScroll("orders"); Select(company.Plot, company.Id); return; }
        var city = View.Settlements.FirstOrDefault(c =>
        {
            if (!Layer("settlements") || !MapSeen(c.Plot)) return false;
            var center = Center(c.Plot);
            if (subtileView && !MapArea.Contains(center)) return false;
            float width = Radius < 7 ? 8 : Math.Max(30, font.Width(c.Name, 1));
            return new Rectangle((int)(center.X - width / 2), (int)center.Y - 12, (int)width, Radius < 7 ? 24 : 50).Contains(point);
        });
        ResetScroll("orders");
        if (city is not null) Select(city.Plot, preferCity: true);
        else Select(Hit(point));
    }

    private void FocusCompany()
    {
        subtileView = false;
        zoom = 1;
        pan = Vector2.Zero;
        var unit = View.Units.FirstOrDefault(u => u.Id == selectedUnit && UnitOnMap(u)) ??
            View.Units.Where(u => u.Owner == 0 && UnitOnMap(u)).OrderByDescending(u => u.Kind).ThenBy(u => u.Id).FirstOrDefault();
        if (unit is null) { ClampMapCamera(); return; }
        selectedUnit = unit.Id;
        zoom = Math.Clamp(17 / Radius, 1, 24);
        pan = new Vector2(MapArea.Center.X, MapArea.Center.Y) - Center(unit.Plot);
        ClampMapCamera();
    }

    private void ExecuteSelection(Func<CommandResult> action)
    {
        // optionalAudio.PlayEffect(AudioCue.Confirm);
        int? plot = campaign.State.Units.FirstOrDefault(u => u.Id == selectedUnit)?.Plot;
        Act(action());
        if (messageError) return;
        if (selectedUnit is int id && campaign.State.Units.All(u => u.Id != id))
        {
            selectedUnit = null;
            selectedCity = campaign.State.Settlements.FirstOrDefault(c => c.Owner == 0 && c.Plot == plot)?.Id;
        }
        ResetScroll("orders");
        selectionPopup = selectedUnit is not null || selectedCity is not null;
    }

    private void BuildSelectionButtons()
    {
        BuildButtons();
        if (orderSelection != (selectedUnit, selectedCity))
        {
            orderSelection = (selectedUnit, selectedCity);
            ResetScroll("orders");
        }
        var actions = new List<(string Caption, Action Activate)>();
        var descriptions = new Dictionary<Action, string>();
        var actionIcons = new Dictionary<Action, string>();
        var unit = View.Units.FirstOrDefault(u => u.Id == selectedUnit);
        var city = View.Settlements.FirstOrDefault(c => c.Id == selectedCity);
        void AddAction(string caption, Action activate, string description, string icon = "")
        {
            actions.Add((caption, activate));
            descriptions[activate] = description;
            actionIcons[activate] = icon;
        }
        void Command(string caption, Func<CommandResult> action, string description, string icon = "") =>
            AddAction(caption, () => ExecuteSelection(action), description, icon);
        bool canOrder = Live && campaign.State.Winner is null && !campaign.State.AwaitingCivilization;
        if (canOrder && unit?.Owner == 0 && UnitOnMap(unit))
        {
            if (campaign.CanFound(0, unit.Id).Success)
                Command("FOUND SETTLEMENT", () => campaign.Found(0, unit.Id),
                    "Consume this Founder to establish a hold on its present land tile. A new hold must be far enough from existing settlements and within your people's settlement limit.");
            if (campaign.CanRoad(0, unit.Id).Success)
                Command($"LAY ROAD - {campaign.RoadCost(0)} GOLD", () => campaign.Road(0, unit.Id),
                    $"Spend {campaign.RoadCost(0)} gold to lay a road on this company's current tile. Roads help companies begin later turns with more movement.");
            if (unit.Moves > 0)
                Command("REST THIS TURN", () => campaign.Wait(0, unit.Id),
                    "End this company's remaining movement for the present turn without moving it or attacking.");
            foreach (int target in View.Neighbors(unit.Plot))
            {
                int destination = target;
                if (!campaign.CanMove(0, unit.Id, target).Success) continue;
                bool hostile = View.Units.Any(u => Campaign.AreHostile(View, 0, u.Owner) && u.Plot == target) ||
                    View.Settlements.Any(c => Campaign.AreHostile(View, 0, c.Owner) && c.Plot == target);
                Command($"{(hostile ? "ATTACK" : "MARCH")} ({target % View.Width},{target / View.Width}) - {Campaign.MovementCost(View.Tiles[target])} MOVE",
                    () => campaign.Move(0, unit.Id, destination),
                    $"{(hostile ? "Attack the hostile company or hold" : "March onto the neighbouring land")} at ({target % View.Width}, {target / View.Width}). " +
                    $"Entering this terrain costs {Campaign.MovementCost(View.Tiles[target])} movement; an attack resolves combat immediately.");
            }
        }
        else if (canOrder && city?.Owner == 0 && unit is null)
        {
            foreach (var project in new[] { Project.Guard, Project.Founder, Project.CivilizationBuilding })
            {
                var chosen = project;
                if (!campaign.CanQueue(0, city.Id, chosen).Success) continue;
                string caption = chosen == Project.CivilizationBuilding ?
                    CivilizationCatalog.Get(View.Nations[0].CivilizationId).UniqueBuildingName :
                    chosen == Project.Guard && View.Nations[0].CivilizationId.Length > 0 ?
                        CivilizationCatalog.Get(View.Nations[0].CivilizationId).UniqueUnitName : chosen.ToString();
                string purpose = chosen switch
                {
                    Project.Guard => $"Recruit {caption} to defend your people and fight hostile companies.",
                    Project.Founder => "Recruit a Founder that can establish another hold when a suitable site is found.",
                    _ => $"Raise {caption}, your people's heritage building."
                };
                Command(caption, () => campaign.Queue(0, city.Id, chosen),
                    $"Set {city.Name}'s work to this project. {purpose} It completes when the hold has gathered enough work.");
            }
            foreach (var definition in campaign.AvailableStructures(0, city.Id))
            {
                string structureId = definition.Id;
                Command($"RAISE {definition.Name} - {campaign.StructureWorkCost(0, structureId)}W",
                    () => campaign.QueueStructure(0, city.Id, structureId),
                    $"{definition.Kind}: {definition.Description} {Campaign.DescribeBonus(definition.Bonus)}.", definition.Icon);
            }
            if (campaign.CanPurchase(0, city.Id).Success)
                Command(campaign.CanPurchase(0, city.Id).Message, () => campaign.Purchase(0, city.Id),
                    $"Spend the quoted gold to finish {city.Name}'s chosen work immediately. Commissioning requires enough gold and is forbidden while the hold is in unrest.");
            foreach (var equipment in campaign.AvailableRecruitment(0))
            {
                string equipmentId = equipment.Id;
                Command($"RECRUIT {equipment.Name}", () => campaign.QueueUnit(0, city.Id, equipmentId),
                    $"Set {city.Name}'s work to recruit {equipment.Name}. This recruitment choice is already unlocked; it completes when enough work has been gathered.");
            }
        }
        int rosterStart = actions.Count;
        AddRosterOrders(actions, unit, city, canOrder);
        if (canOrder && city?.Owner == 0 && unit is null)
        {
            int index = rosterStart;
            foreach (var type in campaign.AvailableUnitTypes(0, city.Id)
                .OrderByDescending(t => t.Era).ThenBy(t => t.Role).ThenBy(t => t.Id, StringComparer.Ordinal))
                descriptions[actions[index++].Activate] = DescribeRecruitment(type, city.Name);
        }
        int? selectionPlot = unit?.Plot ?? city?.Plot;
        int owner = unit?.Owner ?? city?.Owner ?? 0;
        if (city is not null && unit is null)
            AddAction("MUNICIPAL RECORD", () => Act(CommandResult.Ok(string.Join(" / ",
                ConstructionCatalog.Structures.Where(s => Campaign.HasStructure(city, s))
                    .Select(s => $"{s.Name}: {Campaign.DescribeBonus(s.Bonus)}"))
                is { Length: > 0 } record ? record : "No municipal works have been raised.")),
                "Read this hold's buildings, districts and quarters and their contributions.", "stonework");
        if (owner != 0)
            AddAction("CONVENE THEIR COUNCIL", () => OpenContact(owner),
                $"Inspect relations with {View.Nations[owner].Name} and consider an audience about peace, alliance, trade or war. Opening the council does not issue a proposal.");
        if (selectionPlot is int plot)
        {
            foreach (var other in View.Units.Where(u => u.Plot == plot && u.Id != selectedUnit))
            {
                int otherId = other.Id;
                AddAction($"SELECT {Campaign.UnitName(other)}", () =>
                {
                    selectedUnit = otherId;
                    ResetScroll("orders");
                    // optionalAudio.PlayEffect(AudioCue.Select);
                }, $"Make {Campaign.UnitName(other)} the selected company and inspect its orders. This changes selection only; it does not move the company.");
            }
            var settlement = View.Settlements.FirstOrDefault(c => c.Plot == plot);
            if (unit is not null && settlement is not null)
                AddAction("SETTLEMENT ORDERS", () =>
                {
                    selectedUnit = null;
                    selectedCity = settlement.Id;
                    ResetScroll("orders");
                    // optionalAudio.PlayEffect(AudioCue.Select);
                }, $"Select {settlement.Name} instead of the company sharing its tile, so you can inspect the hold and choose its work.");
        }
        selectionActionCount = actions.Count;
        var viewport = OrdersViewport;
        double offset = PaneScrollbar("orders", VerticalScrollTrack(viewport),
            viewport, actions.Count == 0 ? 0 : (actions.Count - 1) * 36 + 31);
        for (int i = 0; i < actions.Count; i++)
        {
            var action = actions[i];
            var bounds = new Rectangle(24, 250 + i * 36 - ScrollPixels(offset), viewport.Width, 31);
            if (InScrollViewport(bounds, viewport))
                buttons.Add(new Button(bounds, action.Caption, action.Activate,
                    Translucent: true, Clip: viewport, IconName: actionIcons.GetValueOrDefault(action.Activate, ""), Description:
                        descriptions.GetValueOrDefault(action.Activate, DescribeRosterOrder(action.Caption))));
        }
        buttons.Add(new Button(new Rectangle(208, 110, 84, 28), "CLOSE",
            () => selectionPopup = false, Translucent: true));
    }

    private void DrawSelectionPopup()
    {
        var unit = View.Units.FirstOrDefault(u => u.Id == selectedUnit);
        var city = View.Settlements.FirstOrDefault(c => c.Id == selectedCity);
        if (unit is null && city is null) { selectionPopup = false; return; }
        BuildSelectionButtons();
        GlassPanel(SelectionBounds);
        Icon(unit is null ? "council" : UnitIcon(unit),
            new Rectangle(24, 110, 26, 26), Light);
        font.Draw(batch, unit is null ? "SETTLEMENT" : "COMPANY", 58, 117, Light, 1);
        Line(new Vector2(24, 143), new Vector2(292, 143), Light * .4f);
        int owner = unit?.Owner ?? city?.Owner ?? 0;
        DrawOrderLine(unit is null ? city!.Name : Campaign.UnitName(unit), 157);
        DrawOrderLine(View.Nations[owner].Name, 180);
        DrawOrderLine(unit is not null ? $"Health {unit.Health} / 100  |  Movement {unit.Moves}" :
            $"Population {city!.Population}  |  Unrest {city.Unrest}", 203);
        DrawOrderLine(unit is not null ? UnitStatsLine(unit) : SettlementWorkLine(city!), 226);
        DrawButtons();
        DrawOrderLine($"{selectionActionCount} ORDERS" +
            (!Live ? "  |  RECORDED HISTORY" : owner != 0 ? "  |  FOREIGN COUNCIL" : ""), SelectionBounds.Bottom - 17);
        string fullName = unit is null ? city!.Name : Campaign.UnitName(unit);
        if (font.Width(fullName, 1) > 266 && new Rectangle(24, 151, 268, 26).Contains(mouse))
        {
            string[] lines = WrapText(fullName, 590, 1).ToArray();
            GlassPanel(new Rectangle(316, 150, 614, lines.Length * 24 + 24), hot: true);
            for (int row = 0; row < lines.Length; row++)
                font.Draw(batch, lines[row], 328, 162 + row * 24, Light, 1);
        }
    }

    private void DrawOrderLine(string text, int y)
    {
        font.Draw(batch, FitText(text, 266, 1), 24, y, Light, 1);
    }
}
