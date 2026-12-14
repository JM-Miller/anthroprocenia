using Anthro.Core;
using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private (World? World, int Turn, int Unit, int Plot, int Moves, int Target, bool Holding, bool Append, string Queue) routeKey;
    private IReadOnlyList<int> previewRoute = [];
    private bool movementHolding, movementAppend;
    private bool movementChoosingTarget;
    private int movementGestureUnit = -1, movementPreviewTarget = -1;

    private void BeginMoveOrder(int unitId)
    {
        selectedUnit = unitId;
        selectionPopup = false;
        movementHolding = movementChoosingTarget = true;
        movementAppend = false;
        movementGestureUnit = unitId;
        movementPreviewTarget = -1;
        Act(CommandResult.Ok("Choose a destination with either mouse button. Escape cancels the march."));
    }

    private void UpdateMovementGesture(Microsoft.Xna.Framework.Input.MouseState current, Vector2 point,
        bool allowed, Microsoft.Xna.Framework.Input.KeyboardState keys)
    {
        if (!IsActive || !Live || screen != Screen.World || keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Escape))
        {
            movementHolding = false;
            movementChoosingTarget = false;
            return;
        }
        if (movementChoosingTarget)
        {
            movementPreviewTarget = allowed ? Hit(point) : -1;
            movementAppend = keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftShift) ||
                keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.RightShift);
            bool clicked = current.LeftButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed &&
                previousMouse.LeftButton == Microsoft.Xna.Framework.Input.ButtonState.Released ||
                current.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed &&
                previousMouse.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Released;
            if (clicked && movementPreviewTarget >= 0)
            {
                movementHolding = movementChoosingTarget = false;
                ExecuteSelection(() => campaign.SetMovementTarget(0, movementGestureUnit, movementPreviewTarget, movementAppend));
                selectionPopup = false;
            }
            return;
        }
        bool pressed = current.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
        if (pressed && previousMouse.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Released && allowed &&
            selectedUnit is int id && View.Units.Any(u => u.Id == id && u.Owner == 0 && UnitOnMap(u)))
        {
            movementHolding = true;
            movementGestureUnit = id;
        }
        if (!movementHolding) return;
        movementPreviewTarget = allowed ? Hit(point) : -1;
        if (pressed)
        {
            movementAppend = keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftShift) ||
                keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.RightShift);
            return;
        }
        movementHolding = false;
        if (selectedUnit == movementGestureUnit && movementPreviewTarget >= 0)
        {
            bool popup = selectionPopup;
            ExecuteSelection(() => campaign.SetMovementTarget(0, movementGestureUnit, movementPreviewTarget, movementAppend));
            if (!popup) selectionPopup = false;
        }
    }

    private void DrawMovementPreview()
    {
        var unit = View.Units.FirstOrDefault(u => u.Id == selectedUnit && u.Owner == 0 && UnitOnMap(u));
        if (unit is null || !Live) return;
        int target = movementHolding ? movementPreviewTarget : unit.TargetPlot;
        bool append = movementHolding && movementAppend;
        var key = (View, View.Turn, unit.Id, unit.Plot, unit.Moves, target, movementHolding, append, string.Join(",", unit.MovementQueue));
        if (routeKey != key)
        {
            routeKey = key;
            previewRoute = Campaign.IsExplored(View, target) ?
                campaign.MovementRoute(0, unit.Id, movementHolding ? target : null, append) : [];
        }
        int previousTurn = 1;
        foreach (var arrival in campaign.MovementArrivalTurns(0, unit.Id, previewRoute))
        {
            if (arrival.Turn != previousTurn && arrival.Turn > 1 && MapExplored(arrival.Plot))
            {
                Vector2 point = Center(arrival.Plot);
                var bounds = new Rectangle((int)point.X - 8, (int)point.Y - 8, 16, 16);
                RoundedFill(bounds, Color.Black * .8f, 8);
                string number = arrival.Turn.ToString(System.Globalization.CultureInfo.InvariantCulture);
                font.Draw(batch, number, point.X - font.Width(number, 1) * .35f, point.Y - 4,
                    Gold, 1, scale: new Vector2(.7f));
            }
            previousTurn = arrival.Turn;
        }
        for (int i = 1; i < previewRoute.Count; i++)
        {
            if (!MapExplored(previewRoute[i])) continue;
            var to = Center(previewRoute[i]);
            var from = WrapNear(Center(previewRoute[i - 1]), to);
            var delta = to - from;
            if (delta.LengthSquared() < 4) continue;
            var direction = Vector2.Normalize(delta);
            var tip = to - direction * Math.Min(12, delta.Length() / 4);
            Color color = !movementHolding && unit.TargetPlot >= 0 ? Color.White * .85f : new Color(144, 214, 192) * .8f;
            Line(from + direction * 8, tip, color, 2);
            var side = new Vector2(-direction.Y, direction.X) * 4;
            Line(tip, tip - direction * 8 + side, color, 2);
            Line(tip, tip - direction * 8 - side, color, 2);
        }
    }

    private void DrawConstructionHighlights()
    {
        if (placementCity is not int id)
        {
            var recruitment = View.Settlements.FirstOrDefault(c => c.Id == selectedCity && c.Owner == 0);
            if (recruitment is null || recruitment.Project is not (Project.UnitType or Project.Guard or Project.Founder)) return;
            var type = recruitment.Project == Project.UnitType ? UnitRoster.Get(recruitment.ProjectUnitTypeId) : null;
            foreach (int plot in View.Neighbors(recruitment.Plot).Prepend(recruitment.Plot))
                if ((type is not null ? Campaign.DomainAllows(View, type, plot) : plot == recruitment.Plot) &&
                    !View.Units.Any(u => UnitOnMap(u) && u.Plot == plot && (u.Owner != 0 ||
                        type is not null && u.TypeId == type.Id || type is null && u.Kind ==
                        (recruitment.Project == Project.Founder ? UnitKind.Founder : UnitKind.Guard))))
                    MapHex(Center(plot), Radius * .9f, new Color(112, 232, 166) * .7f, 2);
            return;
        }
        var city = View.Settlements.FirstOrDefault(c => c.Id == id && c.Owner == 0);
        if (city is null) return;
        EnsureTerritory();
        foreach (int plot in constructionPlots)
            if (Visible(plot) && MapExplored(plot))
                MapHex(Center(plot), Radius * .9f, new Color(112, 232, 166) * .7f, 2);
    }
}
