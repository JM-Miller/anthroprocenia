using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private bool ProjectedEarth => View.Map is MapKind.Earthlike or MapKind.ColossalEarth or MapKind.FullScaleEarth;
    private float ProjectedVerticalScale => View.Height / (float)View.Width;
    private ProjectedHexMap? projectedEarth;
    private Texture2D? earthCoverage, earthRaster, earthPolitical;
    private VertexBuffer? earthAtlas;
    private int earthAtlasCount, earthAtlasStyle;
    private int earthRasterBuilds;
    private bool UsesProjectedRaster => View.Width * Radius * MathF.Sqrt(3) * HorizontalScale / earthCoverage!.Width > 2;
    private World? earthAtlasWorld;
    private (World? World, Vector2 Origin, float Radius, int Style, Rectangle Area) earthRasterKey;
    private static readonly SamplerState EarthSampler = new()
        { Filter = TextureFilter.Linear, AddressU = TextureAddressMode.Wrap, AddressV = TextureAddressMode.Clamp };

    private Color ProjectedColor(int plot, Terrain terrain) =>
        PlotColor(plot, terrain);

    private Color ProjectedTint(int plot)
    {
        Color tint = Color.White;
        if (!MapSeen(plot)) tint = Color.Lerp(tint, new Color(100, 100, 100), .65f);
        if (Layer("fogFootprint") && !Layer("fog") && View.SystemsEnabled && !Campaign.IsExplored(View, plot))
            tint *= .93f;
        return tint;
    }

    private int ProjectedStyle()
    {
        var hash = new HashCode();
        hash.Add(territorySignature);
        hash.Add(OwnBanner.PackedValue);
        foreach (var nation in View.Nations)
        {
            hash.Add(nation.OverlordId);
            hash.Add(nation.CivilizationId);
        }
        foreach (var relation in View.Relations)
        {
            hash.Add(relation.Actor);
            hash.Add(relation.Other);
            hash.Add(relation.Alliance);
        }
        foreach (var layer in settings.MapLayers) { hash.Add(layer.Key); hash.Add(layer.Value); }
        foreach (int plot in sight) hash.Add(plot);
        foreach (byte value in View.Explored) hash.Add(value);
        foreach (var tile in View.Tiles) hash.Add(tile.Terrain);
        return hash.ToHashCode();
    }

    private void DrawProjectedAtlas()
    {
        int style = ProjectedStyle();
        if (earthAtlasWorld != View || earthAtlasStyle != style)
        {
            var vertices = new VertexPositionColorTexture[View.Tiles.Length * 18];
            int index = 0;
            for (int plot = 0; plot < View.Tiles.Length; plot++)
            {
                if (!MapExplored(plot)) continue;
                Vector2 center = new((plot % View.Width + (plot / View.Width & 1) * .5f) * MathF.Sqrt(3),
                    plot / View.Width * 1.5f);
                Color color = ProjectedTint(plot);
                void Add(Vector2 point) => vertices[index++] = new(new Vector3(point, 0), color,
                    new((point.X + MathF.Sqrt(3) / 2) / (View.Width * MathF.Sqrt(3)),
                        (point.Y + .75f) / (View.Height * 1.5f)));
                for (int i = 0; i < 6; i++) { Add(center); Add(Corner(center, i, 1)); Add(Corner(center, i + 1, 1)); }
            }
            earthAtlas?.Dispose();
            earthAtlas = index == 0 ? null : new VertexBuffer(GraphicsDevice, VertexPositionColorTexture.VertexDeclaration,
                index, BufferUsage.WriteOnly);
            if (index > 0) earthAtlas!.SetData(vertices, 0, index);
            earthAtlasCount = index;
            earthAtlasWorld = View;
            earthAtlasStyle = style;
        }
        if (earthAtlasCount == 0) return;
        effect.TextureEnabled = true;
        effect.Texture = earthCoverage;
        GraphicsDevice.SamplerStates[0] = EarthSampler;
        GraphicsDevice.SetVertexBuffer(earthAtlas);
        foreach (float offset in VisibleMapCopies())
        {
            effect.World = Matrix.CreateScale(Radius * HorizontalScale, Radius, 1) *
                Matrix.CreateTranslation(Origin.X + offset, Origin.Y, 0);
            foreach (var pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                for (int start = 0; start < earthAtlasCount; start += 60000)
                    GraphicsDevice.DrawPrimitives(PrimitiveType.TriangleList, start, Math.Min(60000, earthAtlasCount - start) / 3);
            }
        }
        effect.TextureEnabled = false;
        effect.World = Matrix.Identity;
    }

    private void EnsureProjectedRaster()
    {
        var key = (View, Origin, Radius, ProjectedStyle(), MapArea);
        if (earthRaster is null || earthRasterKey != key)
        {
            const int width = 640;
            int height = Math.Max(1, (int)Math.Round(width * MapArea.Height / (double)MapArea.Width));
            var pixels = new Color[width * height];
            var owners = new int[pixels.Length];
            var seen = new bool[pixels.Length];
            double feetPerPixel = ParentRadiusFeet / Radius;
            for (int y = 0; y < height; y++)
            {
                double screenY = MapArea.Top + (y + .5) * MapArea.Height / height;
                double fy = (screenY - Origin.Y) * feetPerPixel;
                for (int x = 0; x < width; x++)
                {
                    double screenX = MapArea.Left + (x + .5) * MapArea.Width / width;
                    double fx = (screenX - Origin.X) * feetPerPixel / HorizontalScale;
                    var cell = projectedEarth!.CellAtFeet(View, fx, fy);
                    int index = y * width + x;
                    pixels[index] = cell.ParentPlot < 0 ? OceanColor : ProjectedColor(cell.ParentPlot, cell.Terrain);
                    owners[index] = FineTerritoryOwner(cell);
                    seen[index] = cell.ParentPlot >= 0 && MapSeen(cell.ParentPlot);
                }
            }
            if (earthRaster is null || earthRaster.Height != height)
            {
                earthRaster?.Dispose();
                earthPolitical?.Dispose();
                earthRaster = new Texture2D(GraphicsDevice, width, height);
                earthPolitical = new Texture2D(GraphicsDevice, width, height);
            }
            earthRaster.SetData(pixels);
            var outlines = new Color[pixels.Length];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x, owner = owners[index];
                    if (owner < 0 || !seen[index]) continue;
                    if (Layer("territory") && !UsesProjectedRaster)
                        outlines[index] = pixels[index];
                    if (!Layer("borders")) continue;
                    for (int distance = 1; distance <= 2; distance++)
                    {
                        bool edge = x >= distance && owners[index - distance] != owner ||
                            x + distance < width && owners[index + distance] != owner ||
                            y >= distance && owners[index - distance * width] != owner ||
                            y + distance < height && owners[index + distance * width] != owner;
                        if (!edge) continue;
                        outlines[index] = Color.Lerp(TerritoryColor(owner), Color.Black, .55f) * (distance == 1 ? .85f : .32f);
                        break;
                    }
                }
            earthPolitical!.SetData(outlines);
            earthRasterBuilds++;
            earthRasterKey = key;
        }
    }

    private void DrawProjectedRaster()
    {
        EnsureProjectedRaster();
        batch.Begin(samplerState: SamplerState.LinearClamp, rasterizerState: clipped,
            transformMatrix: Matrix.CreateScale(Layout().Scale));
        batch.Draw(earthRaster, MapArea, Color.White);
        batch.End();
    }
}
