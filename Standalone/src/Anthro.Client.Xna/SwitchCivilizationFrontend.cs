using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private int switchCivilization = -1, switchAnchor = -1;
    private HashSet<int> switchTerritory = [];
    private (Vector2 Pan, float Zoom, bool Subtiles, double X, double Y, double Pixels)? switchCamera;
    private Texture2D? switchShadow;
    private (World? World, int Owner, Vector2 Origin, float Radius, int Territory) switchShadowKey;
    private static readonly Rectangle SwitchPanel = new(24, 110, 360, 738);

    private void OpenCivilizationSwitch()
    {
        if (!hasCampaign || !Live || campaign.State.Winner is not null) return;
        switchCamera = (pan, zoom, subtileView, cameraFeetX, cameraFeetY, pixelsPerFoot);
        switchCivilization = -1;
        ResetScroll("switch-civilizations");
        OpenScreen(Screen.SwitchCivilization);
        var first = campaign.State.Nations.FirstOrDefault(n => campaign.CanSwitchActiveCivilization(n.Id).Success);
        if (first is not null) SelectSwitchCivilization(first.Id);
    }

    private void LeaveCivilizationSwitch()
    {
        if (switchCamera is { } saved)
        {
            pan = saved.Pan;
            zoom = saved.Zoom;
            subtileView = saved.Subtiles;
            cameraFeetX = saved.X;
            cameraFeetY = saved.Y;
            pixelsPerFoot = saved.Pixels;
        }
        switchCamera = null;
        terrainWorld = earthAtlasWorld = null;
        earthRasterKey = default;
        switchShadowKey = default;
    }

    private void SelectSwitchCivilization(int owner)
    {
        switchCivilization = owner;
        subtileView = false;
        EnsureTerritory();
        switchTerritory = Enumerable.Range(0, territoryOwners.Length)
            .Where(p => View.Tiles[p].IsLand && territoryOwners[p] == owner).ToHashSet();
        var holdings = View.Settlements.Where(c => c.Owner == owner).Select(c => c.Plot)
            .Concat(View.Units.Where(u => u.Owner == owner && u.TransportId is null).Select(u => u.Plot)).ToArray();
        if (switchTerritory.Count == 0)
            switchTerritory.UnionWith(holdings);
        switchAnchor = switchTerritory.Count > 0
            ? MapCartography.TerritoryAnchor(View, switchTerritory.ToArray())
            : View.Nations[owner].HomelandPlot;
        if (!View.ValidPlot(switchAnchor)) return;
        pan = Vector2.Zero;
        zoom = MinimumMapZoom;
        var anchor = Center(switchAnchor);
        var points = switchTerritory.Concat(holdings).Select(p => WrapNear(Center(p), anchor)).ToArray();
        if (points.Length > 0)
        {
            float width = points.Max(p => p.X) - points.Min(p => p.X) + Radius * HorizontalScale * 8;
            float height = points.Max(p => p.Y) - points.Min(p => p.Y) + Radius * 8;
            zoom *= Math.Clamp(Math.Min(760 / Math.Max(1, width), 650 / Math.Max(1, height)), 1, 18);
        }
        pan = new Vector2(818, 466) - Center(switchAnchor);
        ClampMapCamera();
        terrainWorld = earthAtlasWorld = null;
        earthRasterKey = default;
        switchShadowKey = default;
    }

    private void BuildCivilizationSwitchButtons()
    {
        AddFrontendButton(1088, 32, 144, "CLOSE", () => OpenScreen(Screen.Pause), height: 40);
        var viewport = new Rectangle(40, 200, 314, 480);
        var candidates = View.Nations.Where(n => n.Id != 0 &&
            (View.Units.Any(u => u.Owner == n.Id) || View.Settlements.Any(c => c.Owner == n.Id)))
            .OrderBy(n => n.Name, StringComparer.Ordinal).ThenBy(n => n.Id).ToArray();
        int offset = ScrollPixels(PaneScrollbar("switch-civilizations", VerticalScrollTrack(viewport),
            viewport, candidates.Length * 48));
        for (int i = 0; i < candidates.Length; i++)
        {
            int owner = candidates[i].Id;
            var row = new Rectangle(viewport.X, viewport.Y + i * 48 - offset, viewport.Width, 42);
            if (!InScrollViewport(row, viewport)) continue;
            buttons.Add(new(row, (owner == switchCivilization ? "> " : "") + candidates[i].Name,
                () => SelectSwitchCivilization(owner), Clip: viewport,
                IconName: CivilizationIconKey(candidates[i]),
                Description: "Inspect this existing civilization's territory without changing the campaign."));
        }
        var legal = campaign.CanSwitchActiveCivilization(switchCivilization);
        AddFrontendButton(40, 784, 328, "CONFIRM SWITCH", ConfirmCivilizationSwitch,
            Live && legal.Success, height: 46, description: legal.Message);
    }

    private void DrawCivilizationSwitch()
    {
        GlassPanel(new Rectangle(24, 20, 1232, 68));
        Icon("council", new Rectangle(42, 34, 36, 36), Light);
        font.Draw(batch, "SWITCH ACTIVE CIVILIZATION", 96, 42, Gold, 2);
        PanelBox(SwitchPanel, "EXISTING AI CIVILIZATIONS");
        font.Draw(batch, "CHOOSE A COUNCIL TO COMMAND", 40, 169, Light, 1);
        if (switchCivilization < 1)
        {
            font.Wrapped(batch, "No surviving AI civilization is available.", 40, 216, 30, Parchment, 2);
            return;
        }
        font.Wrapped(batch, View.Nations[switchCivilization].Name, 40, 698, 28, Gold, 2);
        font.Wrapped(batch, "Your previous people become AI. No possessions or agreements change hands.",
            40, 744, 43, Parchment, 1);
    }

    private void ConfirmCivilizationSwitch()
    {
        if (!Live) return;
        var result = campaign.SwitchActiveCivilization(switchCivilization);
        if (!result.Success) { Act(result); return; }
        switchCamera = null;
        StopAutoplay();
        selectedUnit = campaign.State.Units.FirstOrDefault(u => u.Owner == 0 && u.TransportId is null)?.Id;
        selectedCity = selectedUnit is null ? campaign.State.Settlements.FirstOrDefault(c => c.Owner == 0)?.Id : null;
        contactNation = -1;
        proposedDeal = new();
        negotiationMapReturn = null;
        negotiationMapCampaign = null;
        negotiationMapPlots.Clear();
        dealWarEnemy = null;
        diplomaticInbox = false;
        oathSubmitSelf = null;
        oathIndependence = false;
        oathGold = 0;
        ClearConfirmation();
        ClearCountryLabels();
        countryLetterPlans.Clear();
        countrySealPlans.Clear();
        geographyWorld = null;
        tileTooltipWorld = null;
        territoryWorld = null;
        terrainWorld = earthAtlasWorld = null;
        earthRasterKey = default;
        routeKey = default;
        ResetScroll("diplomatic-contacts");
        ResetScroll("courier-offers");
        OpenScreen(Screen.World);
        int plot = campaign.State.Settlements.FirstOrDefault(c => c.Owner == 0)?.Plot ??
            campaign.State.Units.FirstOrDefault(u => u.Owner == 0 && u.TransportId is null)?.Plot ?? switchAnchor;
        if (campaign.State.ValidPlot(plot)) FocusPlot(plot);
        Act(result);
    }

    private void DrawCivilizationSwitchHighlight()
    {
        if (screen != Screen.SwitchCivilization || switchCivilization < 1) return;
        var key = (View, switchCivilization, Origin, Radius, territorySignature);
        if (switchShadow is null || switchShadowKey != key)
        {
            const int width = 640, height = 450;
            var colors = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var point = new Vector2((x + .5f) * 2, (y + .5f) * 2);
                    bool chosen;
                    if (ProjectedEarth)
                    {
                        double factor = ParentRadiusFeet / Radius;
                        var cell = projectedEarth!.CellAtFeet(View, (point.X - Origin.X) * factor / HorizontalScale,
                            (point.Y - Origin.Y) * factor);
                        chosen = FineTerritoryOwner(cell) == switchCivilization ||
                            cell.ParentPlot >= 0 && territoryOwners[cell.ParentPlot] < 0 && switchTerritory.Contains(cell.ParentPlot);
                    }
                    else chosen = switchTerritory.Contains(SwitchPlotAt(point));
                    colors[y * width + x] = chosen ? Color.Transparent : Color.Black * .6f;
                }
            switchShadow ??= new Texture2D(GraphicsDevice, width, height);
            switchShadow.SetData(colors);
            switchShadowKey = key;
        }
        batch.Draw(switchShadow, MapArea, Color.White);
        // Reuse the atlas' arched lettering above the shadow. Founder-only peoples
        // have no political footprint yet, so still receive a readable inscription.
        if (!View.ValidPlot(switchAnchor)) return;
        if (countryLetterPlans.TryGetValue(switchCivilization, out var plan) && plan.Letters.Length > 0)
            DrawCountryLetters(switchCivilization, plan.Letters, Center(plan.AnchorPlot));
        else DrawAtlasLabel(View.Nations[switchCivilization].Name, Center(switchAnchor), Color.White,
            width: 420, scale: 1.25f);
    }

    private int SwitchPlotAt(Vector2 point)
    {
        float x = (point.X - Origin.X) / (Radius * HorizontalScale);
        float y = (point.Y - Origin.Y) / Radius;
        int row = (int)MathF.Round(y / 1.5f);
        int best = -1;
        float distance = float.MaxValue;
        for (int r = row - 1; r <= row + 1; r++)
        {
            if (r < 0 || r >= View.Height) continue;
            int column = (int)MathF.Round(x / MathF.Sqrt(3) - (r & 1) * .5f);
            for (int c = column - 1; c <= column + 1; c++)
            {
                float dx = x - (c + (r & 1) * .5f) * MathF.Sqrt(3), dy = y - r * 1.5f;
                if (dx * dx + dy * dy >= distance) continue;
                distance = dx * dx + dy * dy;
                best = r * View.Width + (c % View.Width + View.Width) % View.Width;
            }
        }
        return y < -1 || y > (View.Height - 1) * 1.5f + 1 ? -1 : best;
    }
}
