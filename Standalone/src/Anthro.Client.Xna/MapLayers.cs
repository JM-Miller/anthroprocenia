using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private IReadOnlySet<int> sight = new HashSet<int>();
    private readonly Dictionary<int, Rectangle> countryLabelHits = [];
    private readonly List<(int Owner, MapLetter Letter)> countryLetters = [];
    private int[] labelOwnerMask = [];
    private readonly Dictionary<int, (string Name, int AnchorPlot, MapLetter[] Letters)> countryLetterPlans = [];
    private (World? World, float Radius, float Horizontal, bool Arches) countryLetteringKey;
    private World? geographyWorld;
    private int[] continentMembership = [], regionMembership = [];
    private double mapSeconds;
    private Texture2D circle = null!;
    private static readonly Color OceanColor = new(27, 55, 74);
    private Color TerritoryInk(int plot)
    {
        Color color = PlotColor(plot);
        return MapCartography.UseWhiteInk(color.R, color.G, color.B) ? Color.White : Color.Black;
    }

    private Color PlotColor(int plot)
    {
        if (!MapExplored(plot)) return new Color(17, 22, 24);
        var terrain = View.Tiles[plot].Terrain;
        Color color = terrain switch
        {
            Terrain.Ocean or Terrain.Coast => OceanColor,
            Terrain.Forest => new(49, 87, 67), Terrain.Hills => new(116, 116, 83),
            Terrain.Desert => new(193, 159, 94), Terrain.Plains => new(149, 150, 88),
            Terrain.Tundra => new(139, 151, 135), Terrain.Snow => new(221, 225, 209),
            Terrain.Mountain => new(102, 101, 95), Terrain.Jungle => new(26, 78, 51),
            Terrain.Marsh => new(81, 119, 106), _ => new(90, 116, 76)
        };
        if (View.Tiles[plot].IsLand)
        {
            if (plot % 3 == 0) color = Color.Lerp(color, Color.White, .035f);
            if (Layer("territory") && MapSeen(plot) && territoryOwners[plot] >= 0)
                color = Color.Lerp(color, BannerColor(territoryOwners[plot]), .82f);
            if (Layer("fogFootprint") && !Layer("fog") && View.SystemsEnabled && !Campaign.IsExplored(View, plot))
                color = Color.Lerp(color, GlassBackground, .07f);
        }
        return !View.Tiles[plot].IsLand || MapSeen(plot) ? color : Color.Lerp(color, new Color(69, 73, 72), .65f);
    }

    private bool MapExplored(int plot) => !Layer("fog") || Campaign.IsExplored(View, plot);
    private bool MapSeen(int plot) => !Layer("fog") || !View.SystemsEnabled || sight.Contains(plot);

    private Vector2 WrapNear(Vector2 point, Vector2 reference)
    {
        float span = View.Width * MathF.Sqrt(3) * Radius * HorizontalScale;
        if (Math.Abs(point.X - reference.X) > span / 2)
            point.X -= MathF.Sign(point.X - reference.X) * span;
        return point;
    }

    private void EnsureGeographicMembership()
    {
        if (geographyWorld == View) return;
        continentMembership = Enumerable.Repeat(-1, View.Tiles.Length).ToArray();
        regionMembership = Enumerable.Repeat(-1, View.Tiles.Length).ToArray();
        for (int i = 0; i < View.Features.Count; i++)
        {
            var feature = View.Features[i];
            int[]? membership = feature.Kind == MapFeatureKind.Continent ? continentMembership :
                feature.Kind is MapFeatureKind.Region or MapFeatureKind.Subregion ? regionMembership : null;
            if (membership is null) continue;
            foreach (int plot in feature.Plots) membership[plot] = i;
        }
        geographyWorld = View;
    }

    private void DrawLayerDetails(int plot, Vector2 center)
    {
        if (!MapSeen(plot)) return;
        int owner = View.Tiles[plot].IsLand ? territoryOwners[plot] : -1;
        foreach (int neighbor in View.Neighbors(plot))
        {
            if (neighbor <= plot && MapSeen(neighbor)) continue;
            Vector2 other = WrapNear(Center(neighbor), center);
            Vector2 midpoint = (center + other) / 2;
            Vector2 delta = new((other.X - center.X) / HorizontalScale, other.Y - center.Y);
            Vector2 tangent = Vector2.Normalize(new Vector2(-delta.Y, delta.X)) * Radius * .5f;
            tangent.X *= HorizontalScale;
            int otherOwner = View.Tiles[neighbor].IsLand && MapSeen(neighbor) ? territoryOwners[neighbor] : -1;
            bool political = (owner >= 0 || otherOwner >= 0) && otherOwner != owner;
            if (political && Layer("borders"))
            {
                float width = Math.Clamp(Radius * .16f, 1.5f, 7);
                if (owner >= 0) DrawTerritoryOutline(midpoint - tangent, midpoint + tangent, center, owner, width);
                if (otherOwner >= 0) DrawTerritoryOutline(midpoint - tangent, midpoint + tangent, other, otherOwner, width);
            }
            if (Radius >= 6 && Layer("regionBorders") && continentMembership[plot] != continentMembership[neighbor])
                Line(midpoint - tangent, midpoint + tangent, Light * .8f, 2);
            if (Radius >= 6 && Layer("regionBoundaries") && regionMembership[plot] != regionMembership[neighbor])
                Line(midpoint - tangent, midpoint + tangent, Ink * .6f);
        }
    }

    private void DrawTerritoryOutline(Vector2 from, Vector2 to, Vector2 interior, int owner, float width)
    {
        Vector2 inward = Vector2.Normalize(interior - (from + to) / 2);
        Vector2 edge = to - from;
        Vector2 normal = Vector2.Normalize(new Vector2(-edge.Y, edge.X));
        Color dark = Color.Lerp(BannerColor(owner), Color.Black, .55f);
        const int bands = 6;
        float thickness = width / bands;
        for (int band = bands - 1; band >= 0; band--)
        {
            Vector2 offset = inward * ((band + .5f) * thickness) - normal * thickness / 2;
            Line(from + offset, to + offset, dark * (.9f * (1 - band / (float)bands)), thickness);
        }
    }

    private void DrawSupplyRadius(Unit line)
    {
        if (line.TransportId is not null) return;
        var area = View.Neighbors(line.Plot).Append(line.Plot).ToHashSet();
        foreach (int plot in area)
        {
            Vector2 center = Center(plot);
            foreach (int neighbor in View.Neighbors(plot).Where(p => !area.Contains(p)))
            {
                Vector2 other = WrapNear(Center(neighbor), center), midpoint = (center + other) / 2;
                Vector2 delta = new((other.X - center.X) / HorizontalScale, other.Y - center.Y);
                Vector2 tangent = Vector2.Normalize(new Vector2(-delta.Y, delta.X)) * Radius * .5f;
                tangent.X *= HorizontalScale;
                Line(midpoint - tangent, midpoint + tangent, Light * .85f, 2);
            }
        }
    }

    private void DrawFeatureLayers()
    {
        foreach (var feature in View.Features)
        {
            if (feature.Kind == MapFeatureKind.River && Layer("rivers") && Radius >= 4)
                for (int i = 1; i < feature.Plots.Count; i++)
                    if (Visible(feature.Plots[i]) && MapExplored(feature.Plots[i]) && MapExplored(feature.Plots[i - 1]))
                        Line(WrapNear(Center(feature.Plots[i - 1]), Center(feature.Plots[i])),
                            Center(feature.Plots[i]), new Color(73, 162, 193), 2);
            if (!MapExplored(feature.Plot)) continue;
            if (!Visible(feature.Plot)) continue;
            var center = Center(feature.Plot);
            if (feature.Kind == MapFeatureKind.Resource && Layer("resources") && Radius >= 6)
            {
                center += new Vector2(Radius * .55f);
                string icon = feature.Bonus.Food > 0 ? "seeds" : feature.Bonus.Gold > 0 ? "gold" : "stonework";
                batch.Draw(circle, new Rectangle((int)center.X - 9, (int)center.Y - 9, 18, 18), Light * .85f);
                Icon(icon, new Rectangle((int)center.X - 8, (int)center.Y - 8, 16, 16), Ink);
            }
            if (feature.Kind == MapFeatureKind.NaturalWonder && Layer("wonders"))
            {
                Hex(center, Math.Clamp(Radius * .45f, 4, 18), Light, 2);
                if (Radius >= 6) DrawAtlasLabel(feature.Name, center + new Vector2(0, -22), Ink);
            }
            bool label = feature.Kind switch
            {
                MapFeatureKind.Continent or MapFeatureKind.Region => Layer("regionNames"),
                MapFeatureKind.Subregion => Layer("regionLabels"),
                MapFeatureKind.Island => Layer("islandNames"),
                MapFeatureKind.Water => Layer("waterNames"),
                MapFeatureKind.Mountain => Layer("mountainNames"),
                MapFeatureKind.River => Layer("riverNames"),
                _ => false
            };
            if (label) DrawAtlasLabel(feature.Name, center, Ink);
        }
        if (Layer("disasters"))
            foreach (var disaster in View.Disasters.Where(d => View.Turn - d.Turn <= 3))
                if (Visible(disaster.Plot) && MapExplored(disaster.Plot))
                {
                    var center = Center(disaster.Plot);
                    Hex(center, Math.Max(5, Radius * .65f), Red, 3);
                    DrawAtlasLabel(disaster.Name, center + new Vector2(0, -25), Red);
                }
    }

    private void DrawAtlasLabel(string text, Vector2 center, Color color, float? width = null,
        float rotation = 0, string? secondLine = null, float scale = 1)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        string[] lines = secondLine is null ? [text] : [text, secondLine];
        double natural = lines.Max(line => font.Width(line, 1)) * scale;
        foreach (var letter in CountryLettering.Layout(lines, line => font.Width(line, 1),
            width ?? natural, scale, rotation, Layer("labelArches") && text.Length >= 4 ? 9 * scale : 0))
        {
            font.Draw(batch, letter.Text, center.X + (float)letter.X, center.Y + (float)letter.Y, color, 1,
                outline: true, rotation: (float)letter.Angle,
                scale: new Vector2((float)letter.ScaleX, (float)letter.ScaleY));
        }
    }

    private void DrawCountriesAndRelations()
    {
        ClearCountryLabels();
        bool letteringChanged = labelOwnerMask.Length != territoryOwners.Length;
        if (letteringChanged) labelOwnerMask = new int[territoryOwners.Length];
        var anchors = new Dictionary<int, int>();
        foreach (var city in View.Settlements.OrderBy(c => c.Id)) anchors.TryAdd(city.Owner, city.Plot);
        foreach (var unit in View.Units.OrderByDescending(u => u.Kind).ThenBy(u => u.Id)) anchors.TryAdd(unit.Owner, unit.Plot);
        var territories = new Dictionary<int, List<int>>();
        for (int plot = 0; plot < territoryOwners.Length; plot++)
        {
            int owner = View.Tiles[plot].IsLand && MapSeen(plot) ? territoryOwners[plot] : -1;
            if (labelOwnerMask[plot] != owner) { labelOwnerMask[plot] = owner; letteringChanged = true; }
            if (owner >= 0)
            {
                if (!territories.TryGetValue(owner, out var owned)) territories.Add(owner, owned = []);
                owned.Add(plot);
            }
        }
        var letteringKey = (View, Radius, HorizontalScale, Layer("labelArches"));
        if (letteringChanged || countryLetteringKey != letteringKey)
        {
            countryLetterPlans.Clear();
            countryLetteringKey = letteringKey;
        }
        foreach (var (owner, plots) in territories.OrderBy(pair => pair.Key == 0 ? 0 : 1)
            .ThenByDescending(pair => pair.Value.Count).ThenBy(pair => pair.Key))
        {
            int plot = MapCartography.TerritoryAnchor(View, plots);
            if (!Visible(plot))
            {
                var visible = plots.Where(Visible).ToArray();
                if (visible.Length == 0) continue;
                plot = MapCartography.TerritoryAnchor(View, visible);
            }
            Vector2 center = Center(plot);
            if (Layer("countryLabels"))
            {
                DrawCountryName(owner, plots, plot);
            }
            if (Layer("civIcons"))
            {
                int iconY = (int)center.Y - 34;
                if (Layer("countryLabels") && countryLetterPlans.TryGetValue(owner, out var plan) && plan.Letters.Length > 0)
                    iconY = (int)(center.Y + plan.Letters.Max(letter => letter.Corners().Max(p => p.Y)) + 12);
                var iconBounds = new Rectangle((int)center.X - 12, iconY, 24, 24);
                Icon("council", iconBounds, TerritoryInk(plot));
                countryLabelHits[owner] = iconBounds;
            }
        }
        if (!Layer("treaties") && !Layer("tradeRoutes") && !Layer("warNames")) return;
        foreach (var relation in View.Relations)
        {
            if (!anchors.TryGetValue(relation.PartyA, out int a) || !anchors.TryGetValue(relation.PartyB, out int b) ||
                !MapSeen(a) || !MapSeen(b) || !Visible(a) && !Visible(b)) continue;
            Vector2 from = Center(a), to = WrapNear(Center(b), from);
            bool trade = Campaign.HasTrade(View, relation.PartyA, relation.PartyB);
            bool hostile = Campaign.AreHostile(View, relation.PartyA, relation.PartyB);
            if (Layer("tradeRoutes") && trade || Layer("treaties") && !hostile)
            {
                Color color = trade && Layer("tradeRoutes") ? OwnBanner : Teal;
                Line(from, to, color * .65f, 3);
                Vector2 direction = to - from;
                if (direction.LengthSquared() > 1)
                {
                    direction = Vector2.Normalize(direction);
                    Vector2 tip = Vector2.Lerp(from, to, .6f), side = new(-direction.Y, direction.X);
                    Line(tip, tip - direction * 13 + side * 6, color, 2);
                    Line(tip, tip - direction * 13 - side * 6, color, 2);
                }
            }
            if (Layer("warNames") && hostile)
                DrawAtlasLabel(View.Nations[relation.PartyA].Name + " / " + View.Nations[relation.PartyB].Name,
                    (from + to) / 2, Red);
        }
    }

    private void DrawTownscapeBackdrop(Settlement city, Vector2 center)
    {
        float scale = (float)(pixelsPerFoot * 8);
        var extent = new Rectangle((int)(center.X - 40 * scale * HorizontalScale), (int)(center.Y - 40 * scale),
            Math.Max(1, (int)(80 * scale * HorizontalScale)), Math.Max(1, (int)(80 * scale)));
        if (!MapArea.Intersects(extent)) return;
        Vector2 Point(float x, float y) => center + new Vector2(x * scale * HorizontalScale, y * scale);
        Rectangle Part(float x, float y, int width, int height) =>
            new((int)Point(x, y).X, (int)Point(x, y).Y,
                Math.Max(1, (int)(width * scale * HorizontalScale)), Math.Max(1, (int)(height * scale)));
        if (Layer("townGround"))
        {
            Fill(Part(-24, -12, 48, 28), new Color(105, 121, 67) * .65f);
            for (int i = 0; i < 4; i++) Line(Point(-23, 8 + i * 3), Point(23, 8 + i * 3), OwnBanner * .7f);
        }
        if (Layer("townDecorations"))
            for (int i = 0; i < 4; i++)
                MapHex(Point(-24 + i * 16, -18), 3 * scale, Teal, 2);
        if (Layer("townWalls") && city.Population >= 3) MapHex(center, 31 * scale, Ink * .7f, 2);
        if (Layer("townWaterfront") && View.Neighbors(city.Plot).Any(p => !View.Tiles[p].IsLand))
            for (int i = -1; i <= 1; i++)
                Line(Point(i * 8, 13), Point(i * 8, 31), Light, 3);
        if (Layer("townCreeks"))
        {
            Line(Point(-26, -16), Point(8, 22),
                new Color(73, 162, 193), 2);
            MapHex(Point(9, 23), 4 * scale, new Color(73, 162, 193), 3);
        }
        if (Layer("townAccents"))
            for (int i = -1; i <= 1; i += 2)
                Fill(Part(i * 23, 9 + (float)Math.Sin(mapSeconds * 3 + i), 2, 4), new Color(228, 131, 47));
    }
}
