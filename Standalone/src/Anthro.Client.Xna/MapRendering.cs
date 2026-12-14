using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{

    private void DrawTerrain()
    {
        if (ProjectedEarth && UsesProjectedRaster)
        {
            DrawProjectedRaster();
            return;
        }

        if (terrainWorld != View)
            BuildTerrain();
        GraphicsDevice.SetVertexBuffer(terrainBuffer);
        foreach (float offset in VisibleMapCopies())
        {
            effect.World = Matrix.CreateScale(Radius * HorizontalScale, Radius, 1) * Matrix.CreateTranslation(Origin.X + offset, Origin.Y, 0);
            foreach (var pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                for (int start = 0; start < terrainVertexCount; start += 60000)
                    GraphicsDevice.DrawPrimitives(PrimitiveType.TriangleList, start, Math.Min(60000, terrainVertexCount - start) / 3);
            }
        }

        effect.World = Matrix.Identity;
        if (ProjectedEarth)
            DrawProjectedAtlas();
    }

    private void BuildTerrain()
    {
        List<VertexPositionColor> vertices = [];
        void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            vertices.Add(new VertexPositionColor(new Vector3(a, 0), color));
            vertices.Add(new VertexPositionColor(new Vector3(b, 0), color));
            vertices.Add(new VertexPositionColor(new Vector3(c, 0), color));
        }

        for (int plot = 0; plot < View.Tiles.Length; plot++)
        {
            Vector2 center = new((plot % View.Width + (plot / View.Width % 2) * .5f) * MathF.Sqrt(3), plot / View.Width * 1.5f);
            var terrain = View.Tiles[plot].Terrain;
            Color color = ProjectedEarth ? MapExplored(plot) ? OceanColor : new Color(17, 22, 24) : PlotColor(plot);
            for (int i = 0; i < 6; i++)
                Triangle(center, Corner(center, i, 1), Corner(center, i + 1, 1), color);
            if (ProjectedEarth || !MapExplored(plot) || !Layer("naturalFeatures"))
                continue;
            if (terrain is Terrain.Forest or Terrain.Jungle)
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * 2.39996f + plot % 7;
                    var tree = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (.22f + i % 4 * .14f);
                    Triangle(tree + new Vector2(0, -.15f), tree + new Vector2(-.08f, .09f), tree + new Vector2(.08f, .09f), new Color(28, 61, 48));
                }

            if (terrain is Terrain.Hills or Terrain.Mountain)
                for (int i = 0; i < 7; i++)
                {
                    float angle = i * 2.39996f + plot % 5;
                    var peak = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (i % 3 * .23f);
                    Triangle(peak + new Vector2(-.16f, .13f), peak + new Vector2(0, -.22f), peak + new Vector2(.16f, .13f), new Color(71, 83, 70));
                    Triangle(peak + new Vector2(-.06f, -.12f), peak + new Vector2(0, -.22f), peak + new Vector2(.06f, -.12f), new Color(197, 194, 153));
                }
        }

        terrainBuffer?.Dispose();
        terrainVertexCount = vertices.Count;
        terrainBuffer = new VertexBuffer(GraphicsDevice, VertexPositionColor.VertexDeclaration, vertices.Count, BufferUsage.WriteOnly);
        terrainBuffer.SetData(vertices.ToArray());
        terrainWorld = View;
    }

    private void DrawMapDetails()
    {
        roadConnectionsDrawn = 0;
        EnsureTerritory();
        DrawProjectedPoliticalBorders();
        DrawMovementPreview();
        DrawConstructionHighlights();
        for (int plot = 0; plot < View.Tiles.Length; plot++)
        {
            if (!Visible(plot) || !MapExplored(plot))
                continue;
            var center = Center(plot);
            DrawLayerDetails(plot, center);
            if (Radius < 6)
                continue;
            if (settings.ShowGrid && View.Tiles[plot].IsLand)
                MapHex(center, Radius, Color.White * .065f);
            if (Layer("roads") && View.Tiles[plot].Road)
                DrawConnectedRoad(plot);
            if (plot == hover)
                MapHex(center, Radius * .96f, Parchment * .85f, 2);
        }

        foreach (var city in View.Settlements)
        {
            if (!Layer("settlements") || !MapSeen(city.Plot) || !Visible(city.Plot))
                continue;
            var center = Center(city.Plot);
            if (Radius < 7)
            {
                if (Layer("buildingDots"))
                    Fill(new Rectangle((int)center.X - 1, (int)center.Y - 1, 2, 2), Color.White * .65f);
                continue;
            }

            if (Layer("buildingDots"))
                DrawGlassMarker(center, "stonework", selectedCity == city.Id, city.Health, Campaign.MaximumSettlementHealth(city));
            if (city.Unrest > 0 && Layer("occupationStripes"))
                for (int i = -1; i <= 1; i++)
                    Line(center + new Vector2(-12, i * 6), center + new Vector2(12, i * 6 - 6), Red, 2);
            if (Layer("townLabels"))
                DrawSettlementLabel(city, center + new Vector2(0, Math.Min(19, Radius * .35f)));
            if (Layer("buildingLabels"))
            {
                var names = new List<string>();
                names.AddRange(ConstructionCatalog.Structures.Where(s => Campaign.HasStructure(city, s) &&
                    !city.PlacedStructures.Any(p => p.Id == s.Id)).Select(s => DisplayWorkName(s.Name)));
                names.AddRange(city.KitBuildings.Where(id => !city.PlacedStructures.Any(p => p.Id == "heritage:" + id))
                    .Select(id => DisplayWorkName(CivilizationCatalog.Get(id).UniqueBuildingName)));
                DrawTileLabel(string.Join(" / ", names), city.Plot, center - new Vector2(0, Radius * .35f), Ink);
            }
        }

        if (Layer("buildingLabels"))
            foreach (var city in View.Settlements)
                foreach (var group in city.PlacedStructures.GroupBy(s => s.Site.Plot))
                {
                    string name = string.Join(" / ", group.Select(s => s.Id.StartsWith("heritage:", StringComparison.Ordinal)
                        ? DisplayWorkName(CivilizationCatalog.Get(s.Id[9..]).UniqueBuildingName)
                        : DisplayWorkName(ConstructionCatalog.Get(s.Id).Name)));
                    DrawTileLabel(name, group.Key, Center(group.Key) - new Vector2(0, Radius * .35f), Ink);
                }

        foreach (var unit in View.Units.OrderBy(u => u.Id))
        {
            if (!UnitOnMap(unit) || !Layer("units") || !MapSeen(unit.Plot) || !Visible(unit.Plot))
                continue;
            var center = UnitCenter(unit);
            Color color = BannerColor(unit.Owner);
            if (Radius < 7)
            {
                if (Layer("unitDots"))
                    Fill(new Rectangle((int)center.X - 1, (int)center.Y - 1, 2, 2), Color.White * .65f);
                continue;
            }

            DrawGlassMarker(center, UnitIcon(unit), selectedUnit == unit.Id, unit.Health);
            if (Layer("previousMovement") && unit.PreviousPlot >= 0 && View.Turn - unit.PreviousMoveTurn <= 1)
            {
                Vector2 from = WrapNear(Center(unit.PreviousPlot), center), delta = center - from;
                if (delta.LengthSquared() > 1)
                {
                    delta = Vector2.Normalize(delta);
                    var side = new Vector2(-delta.Y, delta.X);
                    Line(from, center, color * .7f, 2);
                    Line(center, center - delta * 9 + side * 4, color, 2);
                    Line(center, center - delta * 9 - side * 4, color, 2);
                }
            }

            if (selectedUnit == unit.Id)
            {
                if (Campaign.UnitType(unit)?.Role == UnitRole.SupplyLine)
                    DrawSupplyRadius(unit);
                foreach (int neighbor in View.Neighbors(unit.Plot))
                    if (View.Tiles[neighbor].IsLand)
                        MapHex(Center(neighbor), Radius * .88f, Parchment * .55f);
            }
        }
        DrawNegotiationMapHighlight();
    }

    private VertexBuffer? terrainBuffer;

    private World? terrainWorld;

    private int terrainVertexCount;
}
