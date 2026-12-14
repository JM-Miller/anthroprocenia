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
    private bool SettlementSelection => selectedUnit is null && selectedCity is not null;
    private Rectangle settlementPanel = new(12, 100, 420, 696);
    private bool movingSettlementPanel, resizingSettlementPanel;
    private Vector2 settlementDragStart;
    private Rectangle settlementDragBounds;
    private int OrderWidth => SettlementSelection ? settlementPanel.Width : 360;
    private const int SettlementQueueWidth = 340;
    private Rectangle SettlementQueueBounds => new(SelectionBounds.Right + 12, SelectionBounds.Top, SettlementQueueWidth,
        Math.Min(SelectionBounds.Height, 100 + Math.Max(1, View.Settlements.FirstOrDefault(c => c.Id == selectedCity)?.ProductionQueue.Count ?? 0) * 36));
    private Rectangle SettlementQueueViewport => new(SettlementQueueBounds.X, SettlementQueueBounds.Y + 92,
        SettlementQueueBounds.Width - 14, SettlementQueueBounds.Height - 100);
    private bool SelectionContains(Vector2 point) => SelectionBounds.Contains(point) ||
        SettlementSelection && SettlementQueueBounds.Contains(point);
    private Rectangle SelectionBounds => SettlementSelection ? settlementPanel :
        new(12, 100, OrderWidth, 304 + Math.Min(VisibleOrderRows, selectionActionCount) * 36);
    private Rectangle OrdersViewport => SettlementSelection ?
        new(settlementPanel.X + 12, settlementPanel.Y + 220, settlementPanel.Width - 44, settlementPanel.Height - 372) :
        new(24, 340, OrderWidth - 50, Math.Max(1, Math.Min(VisibleOrderRows, selectionActionCount)) * 36);
    private Rectangle DetailsViewport => SettlementSelection ?
        new(settlementPanel.X + 12, settlementPanel.Bottom - 136, settlementPanel.Width - 44, 72) : new(24, 226, OrderWidth - 50, 98);
    private World? territoryWorld;
    private int territorySignature;
    private int[] territoryOwners = [];
    private readonly HashSet<int> cityPlots = [];
    private readonly HashSet<string> collapsedOrderGroups = [];
    private int? placementCity, placementQueueIndex;
    private int? selectedProductionOrder;
    private readonly HashSet<int> constructionPlots = [];

    private bool UpdateSettlementPanel(bool pressed, bool held)
    {
        if (!SettlementSelection) return false;
        if (!held)
        {
            bool consumed = movingSettlementPanel || resizingSettlementPanel;
            movingSettlementPanel = resizingSettlementPanel = false;
            return consumed;
        }
        if (pressed)
        {
            resizingSettlementPanel = new Rectangle(settlementPanel.Right - 22, settlementPanel.Bottom - 22, 22, 22).Contains(mouse);
            movingSettlementPanel = !resizingSettlementPanel &&
                new Rectangle(settlementPanel.X + 8, settlementPanel.Y + 8, settlementPanel.Width - 120, 32).Contains(mouse);
            if (movingSettlementPanel || resizingSettlementPanel)
            {
                settlementDragStart = mouse;
                settlementDragBounds = settlementPanel;
            }
        }
        if (!movingSettlementPanel && !resizingSettlementPanel) return false;
        var delta = mouse - settlementDragStart;
        if (movingSettlementPanel)
            settlementPanel = new(Math.Clamp(settlementDragBounds.X + (int)delta.X, 12, 1256 - SettlementQueueWidth - settlementPanel.Width),
                Math.Clamp(settlementDragBounds.Y + (int)delta.Y, 100, 796 - settlementPanel.Height),
                settlementPanel.Width, settlementPanel.Height);
        else
            settlementPanel = new(settlementPanel.X, settlementPanel.Y,
                Math.Clamp(settlementDragBounds.Width + (int)delta.X, 340, 1256 - SettlementQueueWidth - settlementPanel.X),
                Math.Clamp(settlementDragBounds.Height + (int)delta.Y, 540, 796 - settlementPanel.Y));
        return true;
    }

    private Color BannerColor(int owner)
    {
        int ruler = View.Nations[owner].OverlordId ?? owner;
        return ruler == 0 ? OwnBanner :
            Layer("allianceColors") && Campaign.AreAllied(View, 0, ruler) ?
                Color.Lerp(OwnBanner, Light, .15f + ruler % 4 * .12f) :
                TerritoryColor(ruler);
    }

    private void EnsureTerritory()
    {
        var signature = new HashCode();
        foreach (var city in View.Settlements)
        {
            signature.Add(city.Id);
            signature.Add(city.Plot);
            signature.Add(city.Owner);
        }
        foreach (var claim in View.TileOwners)
        {
            signature.Add(claim.Key);
            signature.Add(claim.Value);
        }
        int current = signature.ToHashCode();
        if (territoryWorld == View && territorySignature == current) return;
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
        foreach (var claim in View.TileOwners) territoryOwners[claim.Key] = claim.Value;
        territoryWorld = View;
        territorySignature = current;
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
        FocusPlot(unit.Plot);
    }

    private void FocusCapital()
    {
        var capital = View.Settlements.Where(c => c.Owner == 0).MinBy(c => c.Id);
        if (capital is null) return;
        selectedUnit = null;
        selectedCity = capital.Id;
        FocusPlot(capital.Plot);
    }

    private void FocusPlot(int plot)
    {
        subtileView = false;
        zoom = 1;
        pan = Vector2.Zero;
        zoom = Math.Clamp(17 / Radius, 1, 24);
        pan = new Vector2(MapArea.Center.X, MapArea.Center.Y) - Center(plot);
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
            ResetScroll("selection-details");
            selectedProductionOrder = null;
        }
        var actions = new List<(string Caption, Action Activate)>();
        var descriptions = new Dictionary<Action, string>();
        var actionIcons = new Dictionary<Action, string>();
        var actionGroups = new Dictionary<Action, string>();
        var sections = new Dictionary<Action, bool>();
        var unit = View.Units.FirstOrDefault(u => u.Id == selectedUnit);
        var city = View.Settlements.FirstOrDefault(c => c.Id == selectedCity);
        if (selectedProductionOrder is int pendingIndex && (city is null || pendingIndex >= city.ProductionQueue.Count))
            selectedProductionOrder = null;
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
                    "Consume this Settler to establish a hold on its present land tile. A new hold must be far enough from existing settlements and within your people's settlement limit.");
            if (campaign.CanRoad(0, unit.Id).Success)
                Command($"LAY ROAD - {campaign.RoadCost(0)} GOLD", () => campaign.Road(0, unit.Id),
                    $"Spend {campaign.RoadCost(0)} gold to lay a road on this company's current tile. Roads help companies begin later turns with more movement.");
            if (unit.Moves > 0)
            {
                Command("WAIT", () => campaign.Wait(0, unit.Id),
                    "End this company's remaining movement for the present turn without moving it or attacking.");
                AddAction("MOVE", () => BeginMoveOrder(unit.Id),
                    "Preview a march, then choose its destination with either mouse button. Shift appends a waypoint; Escape cancels.", "world");
            }
            Command("SLEEP", () => campaign.SetStandingOrder(0, unit.Id, UnitStandingOrder.Sleep),
                "Rest each month until another order is assigned. New orders retain any movement not already spent.", "guard");
            Command("ALERT", () => campaign.SetStandingOrder(0, unit.Id, UnitStandingOrder.Alert),
                "Rest on watch until a hostile company enters sight or approaches within two tiles.", "guard");
        }
        else if (canOrder && city?.Owner == 0 && unit is null)
        {
            foreach (var project in new[] { Project.Guard, Project.Founder, Project.CivilizationBuilding })
            {
                var chosen = project;
                if (!campaign.CanQueue(0, city.Id, chosen).Success) continue;
                string caption = chosen == Project.CivilizationBuilding ?
                    CivilizationCatalog.Get(View.Nations[0].CivilizationId).UniqueBuildingName :
                    chosen == Project.Guard ? "Brawler" : chosen == Project.Founder ? "Settler" : chosen.ToString();
                string purpose = chosen switch
                {
                    Project.Guard => $"Recruit {caption} to defend your people and fight hostile companies.",
                    Project.Founder => "Recruit a Settler that can establish another hold when a suitable site is found.",
                    _ => $"Raise {caption}, your people's heritage building."
                };
                var order = new ProductionOrder(chosen,
                    chosen == Project.CivilizationBuilding ? View.Nations[0].CivilizationId : "");
                Command(WorkChoice(city, caption, order), () => campaign.EnqueueProduction(0, city.Id, order),
                    $"{purpose} {WorkChoiceDescription(city, order)}",
                    chosen == Project.Founder ? "founder" : chosen == Project.Guard ? "guard" : "stonework");
                actionGroups[actions[^1].Activate] = chosen switch
                {
                    Project.Founder => "SETTLERS",
                    Project.Guard => "LAND RECRUITMENT",
                    _ => "HERITAGE WORKS"
                };
            }
            foreach (var definition in campaign.AvailableStructures(0, city.Id))
            {
                string structureId = definition.Id;
                var order = new ProductionOrder(Project.Structure, structureId);
                Command(WorkChoice(city, definition.Name, order),
                    () => campaign.EnqueueProduction(0, city.Id, order),
                    $"{definition.Kind}: {definition.Description} {Campaign.DescribeBonus(definition.Bonus)}. " +
                    WorkChoiceDescription(city, order), definition.Icon);
                actionGroups[actions[^1].Activate] = definition.Kind.ToString().ToUpperInvariant() + " WORKS";
            }
            foreach (var equipment in campaign.AvailableRecruitment(0))
            {
                string equipmentId = equipment.Id;
                var order = new ProductionOrder(Project.Guard, equipmentId);
                Command(WorkChoice(city, equipment.Name, order), () => campaign.EnqueueProduction(0, city.Id, order),
                    $"Recruit {DisplayWorkName(equipment.Name)}. {WorkChoiceDescription(city, order)}", "guard");
                actionGroups[actions[^1].Activate] = "LAND RECRUITMENT";
            }
        }
        int rosterStart = actions.Count;
        AddRosterOrders(actions, unit, city, canOrder);
        if (canOrder && city?.Owner == 0 && unit is null)
        {
            int index = rosterStart;
            foreach (var type in campaign.AvailableProductionUnitTypes(0, city.Id)
                .OrderByDescending(t => t.Era).ThenBy(t => t.Role).ThenBy(t => t.Id, StringComparer.Ordinal))
            {
                var activate = actions[index++].Activate;
                descriptions[activate] = DescribeRecruitment(type, city.Name) + " " +
                    WorkChoiceDescription(city, new(Project.UnitType, type.Id));
                actionGroups[activate] = type.Domain switch
                {
                    UnitDomain.Coast or UnitDomain.Ocean => "NAVAL RECRUITMENT",
                    UnitDomain.Air => "AIR RECRUITMENT",
                    _ when type.LegacyKind == UnitKind.Founder => "SETTLERS",
                    _ when !type.CanFight => "CIVILIAN RECRUITMENT",
                    _ => "LAND RECRUITMENT"
                };
                actionIcons[activate] = UnitIcon(type);
            }
        }
        int? selectionPlot = unit?.Plot ?? city?.Plot;
        Settlement? settlementSwitch = null;
        int owner = unit?.Owner ?? city?.Owner ?? 0;
        if (owner != 0)
            AddAction("DIPLOMACY", () => OpenContact(owner),
                $"Inspect relations with {View.Nations[owner].Name} and consider an audience about peace, alliance, trade or war. Opening the council does not issue a proposal.");
        if (selectionPlot is int plot)
        {
            var settlement = View.Settlements.FirstOrDefault(c => c.Plot == plot);
            if (unit is not null && settlement is not null)
                settlementSwitch = settlement;
        }
        string Group(string caption) => unit is null ? caption switch
        {
            "Founder" => "FOUNDERS",
            _ when caption.StartsWith("SELECT", StringComparison.Ordinal) => "UNITS",
            _ when caption.StartsWith("RECRUIT", StringComparison.Ordinal) => "LAND RECRUITMENT",
            _ when caption.StartsWith("Commission", StringComparison.Ordinal) => "TREASURY",
            "SETTLEMENT DETAILS" or "DIPLOMACY" => "SETTLEMENT DETAILS",
            _ => "HERITAGE AND DEFENSE"
        } : caption switch
        {
            _ when caption.StartsWith("MOVE", StringComparison.Ordinal) || caption is "WAIT" or "SLEEP" or "ALERT" => "MOVEMENT",
            _ when caption.StartsWith("ATTACK", StringComparison.Ordinal) || caption.StartsWith("FIRE", StringComparison.Ordinal) ||
                caption.StartsWith("PILLAGE", StringComparison.Ordinal) || caption.StartsWith("BOMBARD", StringComparison.Ordinal) => "COMBAT",
            _ when caption.StartsWith("BOARD", StringComparison.Ordinal) || caption.StartsWith("LAND ", StringComparison.Ordinal) => "TRANSPORT",
            _ when caption.StartsWith("FOUND ", StringComparison.Ordinal) || caption.StartsWith("LAY ROAD", StringComparison.Ordinal) => "FOUNDING AND CONSTRUCTION",
            _ when caption.StartsWith("REPAIR", StringComparison.Ordinal) || caption.StartsWith("SUPPLY", StringComparison.Ordinal) ||
                caption.StartsWith("EQUIP", StringComparison.Ordinal) => "SUPPLY AND REPAIR",
            _ => "DETAILS AND SELECTION"
        };
        var grouped = new List<(string Caption, Action Activate)>();
        foreach (var group in actions.GroupBy(a => actionGroups.GetValueOrDefault(a.Activate, Group(a.Caption))))
        {
            string key = (unit is null ? "settlement:" : "unit:") + group.Key;
            bool collapsed = collapsedOrderGroups.Contains(key);
            Action toggle = () =>
            {
                if (!collapsedOrderGroups.Add(key)) collapsedOrderGroups.Remove(key);
                ResetScroll("orders");
            };
            grouped.Add(($"{group.Key} ({group.Count()})", toggle));
            sections[toggle] = !collapsed;
            descriptions[toggle] = $"{(collapsed ? "Expand" : "Collapse")} the {group.Key.ToLowerInvariant()} category.";
            actionIcons[toggle] = "writing";
            if (!collapsed) grouped.AddRange(group);
        }
        selectionActionCount = grouped.Count;
        if (settlementSwitch is not null)
            buttons.Add(new(new Rectangle(SelectionBounds.Right - 76, SelectionBounds.Top + 8, 28, 28), "SETTLEMENT COMMANDS", () =>
            {
                selectedUnit = null;
                selectedCity = settlementSwitch.Id;
                ResetScroll("orders");
            }, Translucent: true, IconName: "stonework",
                Description: $"Select {settlementSwitch.Name} to manage production and settlement commands.", IconOnly: true));
        if (unit is not null && View.Units.Any(u => u.Plot == unit.Plot && u.Id != unit.Id && UnitOnMap(u)))
            buttons.Add(new(new Rectangle(214, SelectionBounds.Bottom - 58, 78, 34), "NEXT UNIT", () =>
            {
                var companies = View.Units.Where(u => u.Plot == unit.Plot && UnitOnMap(u)).OrderBy(u => u.Id).ToArray();
                selectedUnit = companies[(Array.FindIndex(companies, u => u.Id == unit.Id) + 1) % companies.Length].Id;
                ResetScroll("orders");
            }, Translucent: true, Description: "Select the next company on this tile without moving it."));
        var viewport = OrdersViewport;
        PaneScrollbar("selection-details", VerticalScrollTrack(DetailsViewport), DetailsViewport,
            SelectionDetails(unit, city).Length * 20 + 12);
        double offset = PaneScrollbar("orders", VerticalScrollTrack(viewport),
            viewport, grouped.Count == 0 ? 0 : (grouped.Count - 1) * 36 + 31);
        for (int i = 0; i < grouped.Count; i++)
        {
            var action = grouped[i];
            var bounds = new Rectangle(viewport.X, viewport.Y + i * 36 - ScrollPixels(offset), viewport.Width, 31);
            if (InScrollViewport(bounds, viewport))
            {
                buttons.Add(new Button(bounds, action.Caption, action.Activate,
                    Enabled: true,
                    Translucent: true, Clip: viewport, IconName: actionIcons.GetValueOrDefault(action.Activate, ""), Description:
                        descriptions.GetValueOrDefault(action.Activate, DescribeRosterOrder(action.Caption)),
                    Section: sections.ContainsKey(action.Activate), Expanded: sections.GetValueOrDefault(action.Activate),
                    Active: false));
            }
        }
        if (SettlementSelection && city is not null)
        {
            BuildSettlementQueueButtons(city, canOrder);
            var legal = campaign.CanPurchase(0, city.Id);
            int half = (SelectionBounds.Width - 30) / 2;
            buttons.Add(new(new Rectangle(SelectionBounds.X + 12, SelectionBounds.Bottom - 54, half, 32), "PURCHASE",
                () => ExecuteSelection(() => campaign.Purchase(0, city.Id)), canOrder && city.Owner == 0 && legal.Success,
                IconName: "gold", Description: legal.Success
                    ? $"{legal.Message} Complete the current production immediately." : legal.Message));
            var company = View.Units.FirstOrDefault(u => u.Plot == city.Plot && UnitOnMap(u));
            if (company is not null)
                buttons.Add(new(new Rectangle(SelectionBounds.Right - 76, SelectionBounds.Top + 8, 28, 28), "UNIT COMMANDS", () =>
                {
                    selectedUnit = company.Id;
                    ResetScroll("orders");
                }, Translucent: true, IconName: UnitIcon(company),
                    Description: "Open unit commands for the company in this settlement.", IconOnly: true));
            var placeProject = selectedProductionOrder is int selected && selected < city.ProductionQueue.Count ?
                city.ProductionQueue[selected].Project : city.Project;
            if (canOrder && city.Owner == 0 && placeProject is Project.Structure or Project.Granary or Project.Market or Project.CivilizationBuilding)
                buttons.Add(new(new Rectangle(SelectionBounds.X + 18 + half, SelectionBounds.Bottom - 54, half, 32), "PLACE CONSTRUCTION", () => BeginConstructionPlacement(city.Id, selectedProductionOrder),
                IconName: "stonework", Description: "Choose an owned tile and then a one-mile parcel. Cancel with Escape; choosing the center restores default placement."));
            buttons.Add(new(new Rectangle(SelectionBounds.Right - 112, SelectionBounds.Top + 8, 28, 28), "RESET PANEL",
                () => settlementPanel = new(12, 100, 420, 696), IconName: "world", Translucent: true, IconOnly: true,
                Description: "Restore this council to the left margin. Drag its title to move it; hold and drag the lower-right grip to resize it."));
        }
        buttons.Add(new Button(new Rectangle(SelectionBounds.Right - 28, SelectionBounds.Top, 28, 28), "X",
            () => selectionPopup = false, Translucent: true));
    }

    private void BuildSettlementQueueButtons(Settlement city, bool canOrder)
    {
        var bounds = SettlementQueueBounds;
        string current = city.Project == Project.None ? "No construction selected" :
            $"{DisplayWorkName(Campaign.ProjectName(city))} ~{campaign.ProductionTurnsRemaining(city)} TURNS";
        buttons.Add(new(new Rectangle(bounds.X, bounds.Y + 32, bounds.Width, 31), current,
            () => selectedProductionOrder = null, IconName: "stonework", Translucent: true, Active: city.Project != Project.None,
            Description: $"{Campaign.ProductionWorkAccrued(city):0.######} / {campaign.ProductionWorkRequired(city):0.######} work. " +
                "Accrued work is retained each turn; excess passes to the next order. Recruitment needs an available arrival tile."));
        var viewport = SettlementQueueViewport;
        int offset = ScrollPixels(PaneScrollbar("settlement-work-orders", VerticalScrollTrack(viewport), viewport, city.ProductionQueue.Count * 36));
        for (int i = 0; i < city.ProductionQueue.Count; i++)
        {
            int index = i;
            var row = new Rectangle(viewport.X, viewport.Y + i * 36 - offset, viewport.Width - 90, 31);
            if (!InScrollViewport(row, viewport)) continue;
            buttons.Add(new(row, $"{i + 1}. {DisplayWorkName(Campaign.OrderName(city.ProductionQueue[i]))} ~{campaign.ProductionQueueTurnsRemaining(city, i)}T",
                () => selectedProductionOrder = index, Clip: viewport, IconName: "writing", Translucent: true,
                Active: selectedProductionOrder == index,
                Description: $"Requires {campaign.ProductionOrderWork(city, i):0.######} work. The estimate carries excess work across earlier orders. Select to choose its construction parcel."));
            void Edit(int? destination)
            {
                ExecuteSelection(() => campaign.EditProductionQueue(0, city.Id, index, destination));
                if (!messageError) selectedProductionOrder = null;
            }
            bool editable = canOrder && city.Owner == 0;
            buttons.Add(new(new Rectangle(row.Right + 3, row.Y, 26, 31), "MOVE ORDER UP", () => Edit(index - 1),
                editable && index > 0, Clip: viewport, Mark: ButtonMark.Up,
                Description: index > 0 ? "Move this order one place earlier." : "This is already the first waiting order."));
            buttons.Add(new(new Rectangle(row.Right + 32, row.Y, 26, 31), "MOVE ORDER DOWN", () => Edit(index + 1),
                editable && index + 1 < city.ProductionQueue.Count, Clip: viewport, Mark: ButtonMark.Down,
                Description: index + 1 < city.ProductionQueue.Count ? "Move this order one place later." : "This is already the last waiting order."));
            buttons.Add(new(new Rectangle(row.Right + 61, row.Y, 26, 31), "REMOVE ORDER", () => Edit(null),
                editable, Clip: viewport, Mark: ButtonMark.Cross,
                Description: "Remove this waiting order without disturbing accrued work or the current project."));
        }
    }

    private void DrawSettlementQueue(Settlement city)
    {
        var bounds = SettlementQueueBounds;
        Icon("writing", new Rectangle(bounds.X, bounds.Y + 3, 26, 26), Gold);
        font.Draw(batch, $"WORK ORDERS ({city.ProductionQueue.Count})", bounds.X + 34, bounds.Y + 7, Gold, 2);
        font.Draw(batch, $"{Campaign.ProductionWorkAccrued(city):0.######} / {campaign.ProductionWorkRequired(city):0.######} work",
            bounds.X + 8, bounds.Y + 70, Light, 1, modern: true);
        if (city.ProductionQueue.Count == 0)
            font.Draw(batch, "No waiting orders", bounds.X + 8, bounds.Y + 98, Light, 1, modern: true);
    }

    private void DrawSelectionPopup()
    {
        var unit = View.Units.FirstOrDefault(u => u.Id == selectedUnit);
        var city = View.Settlements.FirstOrDefault(c => c.Id == selectedCity);
        if (unit is null && city is null) { selectionPopup = false; return; }
        BuildSelectionButtons();
        if (SettlementSelection && city is not null)
        {
            DrawSettlementCommands(city);
            return;
        }
        RoundedFill(SelectionBounds, new Color(26, 26, 26) * .78f, 12);
        RoundedStroke(SelectionBounds, Color.White * .42f, 12);
        int owner = unit?.Owner ?? city?.Owner ?? 0;
        if (View.Nations[owner].CivilizationId.Length > 0)
        {
            DrawCivilizationBackground(View.Nations[owner].CivilizationId, new Rectangle(24, 150, OrderWidth - 24, 68),
                BannerColor(owner), inscription: false);
            Fill(new Rectangle(24, 150, OrderWidth - 24, 68), Color.Black * .6f);
        }
        Icon(unit is null ? "stonework" : UnitIcon(unit),
            new Rectangle(24, 110, 26, 26), Light);
        font.Draw(batch, FitText(unit is null ? city!.Name : DisplayWorkName(Campaign.UnitName(unit)),
            OrderWidth - 150, 3), 58, 111, Gold, 3);
        Line(new Vector2(24, 143), new Vector2(SelectionBounds.Right - 12, 143), Light * .4f);
        DrawOrderLine(View.Nations[owner].Name, 157);
        DrawOrderLine(unit is not null ? $"Health {unit.Health} / 100  |  Movement {unit.Moves}" :
            $"Population {Campaign.EstimatedSettlementPopulation(city!):N0}  |  Unrest {city!.Unrest}", 180);
        DrawOrderLine(unit is not null ? UnitStatsLine(unit) : SettlementWorkLine(city!), 203);
        DrawSelectionDetails(unit, city);
        DrawButtons();
        DrawOrderLine($"{selectionActionCount} ORDERS" +
            (!Live ? "  |  RECORDED HISTORY" : owner != 0 ? "  |  FOREIGN COUNCIL" : ""), SelectionBounds.Bottom - 17);
        string fullName = unit is null ? city!.Name : Campaign.UnitName(unit);
        if (font.Width(fullName, 3) > OrderWidth - 150 && new Rectangle(58, 110, OrderWidth - 150, 28).Contains(mouse))
        {
            string[] lines = WrapText(fullName, 590, 1).ToArray();
            GlassPanel(new Rectangle(SelectionBounds.Right + 12, 150, 614, lines.Length * 24 + 24), hot: true);
            for (int row = 0; row < lines.Length; row++)
                font.Draw(batch, lines[row], SelectionBounds.Right + 24, 162 + row * 24, Light, 1);
        }
    }

    private void DrawSettlementCommands(Settlement city)
    {
        var bounds = SelectionBounds;
        int x = bounds.X + 12, y = bounds.Y;
        GlassPanel(SelectionBounds, radius: 20);
        if (View.Nations[city.Owner].CivilizationId.Length > 0)
        {
            DrawCivilizationBackground(View.Nations[city.Owner].CivilizationId, new Rectangle(x, y + 44, bounds.Width - 24, 68),
                BannerColor(city.Owner), inscription: false);
            Fill(new Rectangle(x, y + 44, bounds.Width - 24, 68), Color.Black * .65f);
        }
        Icon("stonework", new Rectangle(x, y + 10, 26, 26), Light);
        font.Draw(batch, FitText(city.Name, bounds.Width - 114, 3), x + 34, y + 9, Gold, 3);
        font.Draw(batch, FitText(View.Nations[city.Owner].Name, bounds.Width - 24, 1), x, y + 57, Light, 1);
        font.Draw(batch, FitText($"Persons {Campaign.EstimatedSettlementPopulation(city):N0}  Health {city.Health}/{Campaign.MaximumSettlementHealth(city)}  Unrest {city.Unrest}", bounds.Width - 24, 1), x, y + 83, Light, 1);
        var yields = campaign.SettlementYields(city);
        (string Icon, string Text)[] income =
        [
            ("stonework", $"Work +{yields.Work:0.######}"),
            ("gold", $"Gold +{yields.Gold}"),
            ("writing", $"Knowledge +{yields.Knowledge}"),
            ("chronicle", $"Culture +{yields.Culture}"),
            ("seeds", $"Food +{yields.Food}"),
            ("writing", "Each turn")
        ];
        for (int i = 0; i < income.Length; i++)
        {
            int column = x + i % 2 * (bounds.Width - 24) / 2, row = y + 122 + i / 2 * 22;
            Icon(income[i].Icon, new Rectangle(column, row, 16, 16), Light);
            font.Draw(batch, FitText(income[i].Text, (bounds.Width - 24) / 2 - 22, 1), column + 22, row + 3, Light, 1);
        }
        Line(new(x, y + 186), new(bounds.Right - 12, y + 186), Gold * .35f);
        font.Draw(batch, $"Treasury {View.Nations[city.Owner].Gold}", x, y + 194, Light, 1);
        DrawSettlementQueue(city);
        DrawSelectionDetails(null, city);
        DrawButtons();
        font.Draw(batch, $"{selectionActionCount} COMMAND ENTRIES", x, bounds.Bottom - 18, Light, 1);
        for (int i = 0; i < 3; i++)
            Line(new(bounds.Right - 17 + i * 5, bounds.Bottom - 5),
                new(bounds.Right - 5, bounds.Bottom - 17 + i * 5), Gold * .7f);
    }

    private string[] SelectionDetails(Unit? unit, Settlement? city)
    {
        string record = unit is not null ? CompanyRecord(unit) : city is null ? "" : string.Join(" / ",
            ConstructionCatalog.Structures.Where(s => Campaign.HasStructure(city, s))
                .Select(s => $"{DisplayWorkName(s.Name)}: {Campaign.DescribeBonus(s.Bonus)}")
                .Concat(city.KitBuildings.Select(id => $"{DisplayWorkName(CivilizationCatalog.Get(id).UniqueBuildingName)}: " +
                    Campaign.DescribeBonus(CivilizationCatalog.Get(id).Building))));
        if (record.Length == 0) record = unit is not null ? "No additional company provisions or equipment." : "No municipal works have been raised.";
        if (unit is not null && unit.StandingOrder != UnitStandingOrder.None)
            record = (unit.StandingOrder == UnitStandingOrder.Sleep ? "Resting until new orders arrive. " :
                "Resting on watch for approaching hostile companies. ") + record;
        return WrapText(record.Trim(), DetailsViewport.Width - 20, 1, modern: true).ToArray();
    }

    private void DrawSelectionDetails(Unit? unit, Settlement? city)
    {
        var viewport = DetailsViewport;
        RoundedFill(viewport, Color.Black * .25f, 8);
        string[] lines = SelectionDetails(unit, city);
        int offset = ScrollPixels(ScrollMotion("selection-details").Position);
        DrawUiClipped(viewport, () =>
        {
            for (int i = 0; i < lines.Length; i++)
                font.Draw(batch, lines[i], viewport.X + 8, viewport.Y + 8 + i * 20 - offset, Light, 1, modern: true);
        });
    }

    private void DrawOrderLine(string text, int y)
    {
        font.Draw(batch, FitText(text, OrderWidth - 26, 1), 24, y, Light, 1);
    }

    private Button RevealSelectionOrder(string prefix)
    {
        ResetScroll("orders");
        BuildSelectionButtons();
        while (true)
        {
            var button = buttons.FirstOrDefault(b => b.Caption.StartsWith(prefix, StringComparison.Ordinal));
            if (button is not null) return button;
            var motion = ScrollMotion("orders");
            if (motion.Position >= motion.Maximum)
                throw new InvalidOperationException($"Missing command '{prefix}' after inspecting all available categories.");
            motion.MoveTo(Math.Min(motion.Maximum, motion.Position + OrdersViewport.Height), immediate: true);
            BuildSelectionButtons();
        }
    }

    private void BeginConstructionPlacement(int cityId, int? queueIndex)
    {
        placementCity = cityId;
        placementQueueIndex = queueIndex;
        constructionPlots.Clear();
        var city = View.Settlements.First(c => c.Id == cityId);
        var frontier = new Queue<(int Plot, int Distance)>();
        var seen = new HashSet<int> { city.Plot };
        frontier.Enqueue((city.Plot, 0));
        while (frontier.TryDequeue(out var next))
        {
            if (View.Tiles[next.Plot].IsLand && Campaign.TerritoryOwner(View, next.Plot) == city.Owner &&
                Campaign.TerritorySettlement(View, next.Plot)?.Id == city.Id) constructionPlots.Add(next.Plot);
            if (next.Distance == 2) continue;
            foreach (int neighbor in View.Neighbors(next.Plot))
                if (seen.Add(neighbor)) frontier.Enqueue((neighbor, next.Distance + 1));
        }
        selectionPopup = false;
        Act(CommandResult.Ok("Choose a construction parcel on the settlement's land. Zoom in to select a one-mile parcel; Escape cancels."));
    }

    private void ChooseConstructionPlacement(Vector2 point)
    {
        if (placementCity is not int id) return;
        int plot = Hit(point);
        if (!View.ValidPlot(plot)) { Act(CommandResult.Fail("Choose land within the settlement's territory.")); return; }
        var center = subtileView ? SubtilePosition(point) : SubtileGeometry.PlotCenter(View, plot);
        if (subtileView)
        {
            var cell = SubtileGeometry.CellAt(SubtileScale.OneMile, center.XFeet, center.YFeet);
            center = SubtileGeometry.Center(SubtileScale.OneMile, cell.Q, cell.R);
            plot = SubtileGeometry.ParentPlot(View, center.XFeet, center.YFeet);
        }
        var site = new BuildSite(plot, center.XFeet, center.YFeet);
        Act(placementQueueIndex is int index ? campaign.PlaceQueuedProduction(0, id, index, site) : campaign.PlaceProduction(0, id, site));
        if (!messageError)
        {
            placementCity = placementQueueIndex = null;
            selectedUnit = null;
            selectedCity = id;
            selectionPopup = true;
        }
    }
}
