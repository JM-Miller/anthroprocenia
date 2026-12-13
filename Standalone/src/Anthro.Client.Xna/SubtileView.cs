using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private bool subtileView;
    private double cameraFeetX, cameraFeetY, pixelsPerFoot;
    private double townTargetX, townTargetY, townApproachSeconds;
    private Vector2 townPivot;
    private int? approachingTownPlot;
    private readonly List<VertexPositionColor> subtileVertices = [];
    private VertexPositionColor[] subtileMesh = [];
    private readonly List<(int CityId, Rectangle Bounds)> townscapeHits = [];
    private double ParentRadiusFeet => SubtileGeometry.ParentWidthFeet(View) / Math.Sqrt(3);
    private double SubtileThreshold => Math.Min(MapArea.Width * .68, MapArea.Height * .85);
    private double EntryPixelsPerFoot => Math.Max(
        SubtileThreshold / SubtileGeometry.ParentWidthFeet(View), 48 / SubtileGeometry.WidthsFeet[0]) / HorizontalScale;
    private SubtileScale DetailScale => SubtileGeometry.ChooseScale(pixelsPerFoot, HorizontalScale, SubtileThreshold);

    private (double XFeet, double YFeet) SubtilePosition(Vector2 point) =>
        (cameraFeetX + (point.X - MapArea.Center.X) / (pixelsPerFoot * HorizontalScale),
         cameraFeetY + (point.Y - MapArea.Center.Y) / pixelsPerFoot);

    private Vector2 SubtileScreen(double xFeet, double yFeet) => new(
        (float)((xFeet - cameraFeetX) * pixelsPerFoot * HorizontalScale + MapArea.Center.X),
        (float)((yFeet - cameraFeetY) * pixelsPerFoot + MapArea.Center.Y));

    private Vector2 SubtilePlotCenter(int plot)
    {
        var position = SubtileGeometry.PlotCenter(View, plot);
        double span = View.Width * SubtileGeometry.ParentWidthFeet(View);
        double x = position.XFeet + Math.Round((cameraFeetX - position.XFeet) / span) * span;
        return SubtileScreen(x, position.YFeet);
    }

    private void ApproachTownscape(int plot, Vector2 pivot, bool streets)
    {
        var position = SubtileGeometry.PlotCenter(View, plot);
        townTargetX = position.XFeet;
        townTargetY = position.YFeet;
        if (streets)
        {
            var city = View.Settlements.FirstOrDefault(c => c.Plot == plot);
            if (city is null) return;
            var hearth = SubtileGeometry.TownscapeParts(View, position.XFeet, position.YFeet, 1000, 1000, 0)
                .Where(part => part.CityId == city.Id && part.Kind == "house")
                .OrderBy(part => Math.Pow(part.XFeet - position.XFeet, 2) + Math.Pow(part.YFeet - position.YFeet, 2))
                .Take(1).ToArray();
            if (hearth.Length > 0) { townTargetX = hearth[0].XFeet; townTargetY = hearth[0].YFeet; }
        }
        approachingTownPlot = plot;
        townPivot = pivot;
        townApproachSeconds = .65;
    }

    private void UpdateTownscapeApproach(double seconds)
    {
        if (!subtileView) { approachingTownPlot = null; townApproachSeconds = 0; return; }
        if (screen != Screen.World || townApproachSeconds <= 0 || help || confirmation is not null) return;
        townApproachSeconds = Math.Max(0, townApproachSeconds - seconds);
        double x = townTargetX - (townPivot.X - MapArea.Center.X) / (pixelsPerFoot * HorizontalScale);
        double y = townTargetY - (townPivot.Y - MapArea.Center.Y) / pixelsPerFoot;
        double span = View.Width * SubtileGeometry.ParentWidthFeet(View);
        double dx = x - cameraFeetX;
        dx -= Math.Round(dx / span) * span;
        double blend = townApproachSeconds == 0 ? 1 : 1 - Math.Exp(-12 * seconds);
        cameraFeetX += dx * blend;
        cameraFeetY += (y - cameraFeetY) * blend;
        ClampSubtileCamera();
    }

    private void PanMap(Vector2 displacement)
    {
        townApproachSeconds = 0;
        approachingTownPlot = null;
        if (displacement != Vector2.Zero)
        {
            // optionalAudio.PlayEffect(AudioCue.Pan);
        }
        if (!subtileView) { pan += displacement; ClampMapCamera(); return; }
        cameraFeetX -= displacement.X / (pixelsPerFoot * HorizontalScale);
        cameraFeetY -= displacement.Y / pixelsPerFoot;
        ClampSubtileCamera();
    }

    private void ClampSubtileCamera()
    {
        double span = View.Width * SubtileGeometry.ParentWidthFeet(View);
        cameraFeetX = (cameraFeetX % span + span) % span;
        cameraFeetY = MapCartography.ClampDetailY(cameraFeetY, ParentRadiusFeet, View.Height, pixelsPerFoot, MapArea.Height);
    }

    private void ClampMapCamera()
    {
        if (subtileView) { ClampSubtileCamera(); return; }
        zoom = Math.Max(zoom, MinimumMapZoom);
        pan.X = (float)MapCartography.WrapOffset(pan.X, MapSpanPixels);
        pan.Y = MapCartography.ClampVerticalPan(pan.Y, Radius, View.Height, MapArea.Height);
    }

    private void ZoomMap(double factor, Vector2 pivot)
    {
        // optionalAudio.PlayEffect(AudioCue.Zoom);
        if (factor < 1) townApproachSeconds = 0;
        if (subtileView)
        {
            var previousDetail = DetailScale;
            var before = SubtilePosition(pivot);
            pixelsPerFoot = Math.Clamp(pixelsPerFoot * factor, EntryPixelsPerFoot / 1.2,
                960 / (SubtileGeometry.WidthsFeet[^1] * HorizontalScale));
            cameraFeetX = before.XFeet - (pivot.X - MapArea.Center.X) / (pixelsPerFoot * HorizontalScale);
            cameraFeetY = before.YFeet - (pivot.Y - MapArea.Center.Y) / pixelsPerFoot;
            ClampSubtileCamera();
            if (factor > 1 && approachingTownPlot is int town &&
                previousDetail < SubtileScale.FiveHundredFeet && DetailScale >= SubtileScale.FiveHundredFeet)
                ApproachTownscape(town, pivot, streets: true);
            if (pixelsPerFoot < EntryPixelsPerFoot)
            {
                float baseRadius = Radius / zoom;
                zoom = (float)(pixelsPerFoot * ParentRadiusFeet / baseRadius);
                subtileView = false;
                pan = new Vector2(
                    (float)((View.Width - .5) * Math.Sqrt(3) * Radius * HorizontalScale / 2 -
                        cameraFeetX * pixelsPerFoot * HorizontalScale),
                    (float)((View.Height - 1) * 1.5 * Radius / 2 - cameraFeetY * pixelsPerFoot));
                ClampMapCamera();
            }
            return;
        }
        int targetPlot = Hit(pivot);
        bool townTarget = factor > 1 && targetPlot >= 0 && Layer("settlements") && MapSeen(targetPlot) &&
            View.Settlements.Any(city => city.Plot == targetPlot);
        float previousZoom = zoom;
        zoom = MapCartography.ZoomBy(zoom, factor, MinimumMapZoom);
        var middle = new Vector2(MapArea.Center.X, MapArea.Center.Y);
        pan = (pan + middle - pivot) * (zoom / previousZoom) + pivot - middle;
        if (townTarget && Radius > 32)
            pan += (pivot - Center(targetPlot)) * .4f;
        ClampMapCamera();
        if (Radius / ParentRadiusFeet < EntryPixelsPerFoot) return;
        cameraFeetX = (MapArea.Center.X - Origin.X) * ParentRadiusFeet / (Radius * HorizontalScale);
        cameraFeetY = (MapArea.Center.Y - Origin.Y) * ParentRadiusFeet / Radius;
        pixelsPerFoot = Radius / ParentRadiusFeet;
        subtileView = true;
        ClearCountryLabels();
        ClampSubtileCamera();
        if (townTarget) ApproachTownscape(targetPlot, pivot, streets: DetailScale >= SubtileScale.FiveHundredFeet);
    }

    private void DrawSubtiles(float renderScale)
    {
        double width = MapArea.Width / (pixelsPerFoot * HorizontalScale);
        double height = MapArea.Height / pixelsPerFoot;
        var scale = DetailScale;
        float radius = (float)(SubtileGeometry.WidthsFeet[(int)scale] * pixelsPerFoot / Math.Sqrt(3));
        var cells = SubtileGeometry.VisibleCells(View, scale, cameraFeetX, cameraFeetY, width, height).ToArray();
        subtileVertices.Clear();
        townscapeHits.Clear();
        foreach (var cell in cells)
        {
            if (cell.ParentPlot < 0) continue;
            var center = SubtileScreen(cell.XFeet, cell.YFeet);
            Color color = SubtileColor(cell.ParentPlot);
            for (int i = 0; i < 6; i++)
            {
                Vector2 a = Corner(Vector2.Zero, i, radius), b = Corner(Vector2.Zero, i + 1, radius);
                subtileVertices.Add(new(new Vector3(center, 0), color));
                subtileVertices.Add(new(new Vector3(center + new Vector2(a.X * HorizontalScale, a.Y), 0), color));
                subtileVertices.Add(new(new Vector3(center + new Vector2(b.X * HorizontalScale, b.Y), 0), color));
            }
        }
        effect.World = Matrix.Identity;
        if (subtileVertices.Count > 0)
        {
            if (subtileMesh.Length < subtileVertices.Count) subtileMesh = new VertexPositionColor[subtileVertices.Count];
            subtileVertices.CopyTo(subtileMesh);
            foreach (var pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, subtileMesh, 0, subtileVertices.Count / 3);
            }
        }
        batch.Begin(samplerState: SamplerState.PointClamp, rasterizerState: clipped, transformMatrix: Matrix.CreateScale(renderScale));
        foreach (var cell in cells)
        {
            if (cell.ParentPlot < 0 || !MapExplored(cell.ParentPlot)) continue;
            var center = SubtileScreen(cell.XFeet, cell.YFeet);
            if (settings.DetailGrid && View.Tiles[cell.ParentPlot].IsLand) MapHex(center, radius, Color.White * .08f);
            if (Layer("naturalFeatures") && View.Tiles[cell.ParentPlot].Terrain is Terrain.Forest or Terrain.Jungle &&
                ((cell.Q * 31 + cell.R * 17) & 3) == 0)
            {
                float tree = Math.Min(8, (float)(18 * pixelsPerFoot));
                if (tree >= 1)
                    batch.Draw(circle, new Rectangle((int)(center.X - tree), (int)(center.Y - tree),
                        Math.Max(1, (int)(tree * 2)), Math.Max(1, (int)(tree * 2))), new Color(29, 65, 43));
            }
        }
        if (DetailScale >= SubtileScale.FiftyFeet)
        {
        foreach (var city in View.Settlements)
            if (Layer("settlements") && MapSeen(city.Plot))
                DrawTownscapeBackdrop(city, Center(city.Plot));
        foreach (var part in SubtileGeometry.TownscapeParts(View, cameraFeetX, cameraFeetY, width, height, mapSeconds))
        {
            int plot = SubtileGeometry.ParentPlot(View, part.XFeet, part.YFeet);
            if (plot < 0 || !MapSeen(plot) || !TownscapePartVisible(part.Kind)) continue;
            DrawTownscapePart(part);
        }
        }
        DrawSubtileMarkers();
        batch.End();
    }

    private Color SubtileColor(int plot) => PlotColor(plot);

    private bool TownscapePartVisible(string kind) => kind switch
    {
        "house" or "granary" or "market" or "heritage" or "municipal" => Layer("settlements") && Layer("townRoofs"),
        "road" => Layer("townRoads"),
        "park" => Layer("townGround"),
        "wall" => Layer("townWalls"),
        "quay" => Layer("townWaterfront"),
        "water" => Layer("townCreeks"),
        "person" => Layer("walkerDots"),
        "hat" => Layer("walkerHats"),
        "tree" => Layer("townDecorations"),
        "resource" => Layer("resources"),
        "wonder" => Layer("wonders"),
        "fire" => Layer("disasters"),
        _ => throw new InvalidDataException($"Unknown townscape part: {kind}")
    };

    private void DrawTownscapePart(TownscapePart part)
    {
        var center = SubtileScreen(part.XFeet, part.YFeet);
        float width = (float)(part.WidthFeet * pixelsPerFoot * HorizontalScale);
        float height = (float)(part.HeightFeet * pixelsPerFoot);
        if (width < .8f && height < .8f) return;
        var bounds = new Rectangle((int)(center.X - width / 2), (int)(center.Y - height / 2),
            Math.Max(1, (int)width), Math.Max(1, (int)height));
        Color owner = part.Owner == -1 ? Ink : BannerColor(part.Owner);
        if (part.Kind is "person" or "hat" or "tree")
        {
            batch.Draw(circle, bounds, part.Kind == "tree" ? new Color(29, 65, 43) : part.Kind == "hat" ? Light : owner);
            return;
        }
        Color color = part.Kind switch
        {
            "road" => new Color(161, 133, 87), "park" => new Color(112, 130, 73),
            "water" => new Color(54, 117, 140), "wall" => new Color(149, 139, 118),
            "quay" => new Color(107, 81, 53), "fire" => Red,
            _ => new Color(206, 178, 126)
        };
        Fill(bounds, color);
        if (part.Kind is "house" or "granary" or "market" or "heritage" or "municipal")
        {
            if (bounds.Width >= 4 && bounds.Height >= 4) townscapeHits.Add((part.CityId, bounds));
            Frame(bounds, Ink * .8f);
            Line(new Vector2(bounds.Center.X, bounds.Top), new Vector2(bounds.Center.X, bounds.Bottom), Ink * .55f);
            if (Layer("townAccents") && bounds.Width >= 12)
            {
                Fill(new Rectangle(bounds.X + 2, bounds.Y + 2, Math.Max(2, bounds.Width / 6),
                    Math.Max(2, bounds.Height / 6)), owner);
                Fill(new Rectangle(bounds.Center.X - 2, bounds.Bottom - Math.Max(2, bounds.Height / 7),
                    4, Math.Max(2, bounds.Height / 7)), Ink);
            }
            if (Layer("buildingLabels") && bounds.Width >= font.Width(part.Name, 1) + 10)
                DrawAtlasLabel(part.Name, center, Ink);
        }
    }

    private void DrawSubtileMarkers()
    {
        ClearCountryLabels();
        foreach (var city in View.Settlements)
        {
            if (!MapSeen(city.Plot) || !Layer("settlements")) continue;
            var center = Center(city.Plot);
            if (!MapArea.Contains(center)) continue;
            if (Layer("buildingDots"))
                Hex(center, 10, selectedCity == city.Id ? Light : BannerColor(city.Owner), 3);
            if (Layer("townLabels")) DrawAtlasLabel(city.Name, center + new Vector2(0, 27), Ink);
            if (city.Unrest > 0 && Layer("occupationStripes"))
                for (int i = -1; i <= 1; i++)
                    Line(center + new Vector2(-12, i * 6), center + new Vector2(12, i * 6 - 6), Red, 2);
        }
        foreach (var unit in View.Units.OrderBy(u => u.Id))
        {
            if (!UnitOnMap(unit) || !MapSeen(unit.Plot) || !Layer("units")) continue;
            var center = UnitCenter(unit);
            if (!MapArea.Contains(center)) continue;
            Hex(center, 14, Light, 9);
            Hex(center, 14, selectedUnit == unit.Id ? Color.White : BannerColor(unit.Owner), 2);
            Icon(UnitIcon(unit),
                new Rectangle((int)center.X - 13, (int)center.Y - 13, 26, 26), Ink);
        }
    }

    private void DrawSubtileLegend()
    {
        string scale = DetailScale switch
        {
            SubtileScale.TenMiles => "10 MILES", SubtileScale.OneMile => "1 MILE",
            SubtileScale.FiveHundredFeet => "500 FEET", SubtileScale.FiftyFeet => "50 FEET",
            SubtileScale.FiveFeet => "5 FEET", _ => throw new InvalidOperationException()
        };
        var bounds = new Rectangle(20, 790, 566, 40);
        GlassPanel(bounds, radius: 12);
        Icon("world", new Rectangle(28, 797, 26, 26), Light);
        font.Draw(batch, $"HEX WIDTH: {scale}   |   WHEEL: ZOOM   HOME: ATLAS", 63, 805, Light, 1);
    }
}
