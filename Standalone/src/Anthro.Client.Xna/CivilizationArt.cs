using System.Text.Json;
using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private sealed class CivilizationArtManifest
    {
        public CivilizationArtEntry[] Civilizations { get; set; } = [];
    }

    private sealed class CivilizationArtEntry
    {
        public string Id { get; set; } = "";
        public string Icon { get; set; } = "";
        public string Scene { get; set; } = "";
    }

    private readonly Dictionary<string, CivilizationArtEntry> civilizationArt = [];
    private readonly Dictionary<string, (Texture2D Texture, LinkedListNode<string> Node)> civilizationScenes = [];
    private readonly LinkedList<string> sceneRecency = [];
    private readonly Dictionary<(string Id, uint Color), (Texture2D Texture, LinkedListNode<(string Id, uint Color)> Node)> homelandMaps = [];
    private readonly LinkedList<(string Id, uint Color)> homelandRecency = [];
    private string civilizationArtRoot = "";
    private const int ArtworkCacheLimit = 8;
    private const int HomelandMapWidth = HistoricalExtentCatalog.Width, HomelandMapHeight = HistoricalExtentCatalog.Height;
    private HistoricalExtentCatalog historicalExtents = null!;
    private Terrain[] homelandTerrain = [];
    private static readonly Color OldPaper = new(220, 194, 147);

    private void LoadCivilizationArt(string assets)
    {
        civilizationArtRoot = Path.GetFullPath(Path.Combine(assets, "Civilizations"));
        var manifest = JsonSerializer.Deserialize<CivilizationArtManifest>(
            File.ReadAllText(Path.Combine(civilizationArtRoot, "catalog.json"))) ??
            throw new InvalidDataException("Civilization artwork manifest is empty.");
        foreach (var entry in manifest.Civilizations)
        {
            if (!civilizationArt.TryAdd(entry.Id, entry))
                throw new InvalidDataException($"Duplicate civilization artwork '{entry.Id}'.");
            foreach (string relative in new[] { entry.Icon, entry.Scene })
            {
                string path = Path.GetFullPath(Path.Combine(civilizationArtRoot, relative));
                if (!path.StartsWith(civilizationArtRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                    !File.Exists(path) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"Missing or invalid civilization artwork '{entry.Id}': {relative}.");
            }
        }
        var expected = CivilizationCatalog.Eras.SelectMany(e => e.Civilizations).Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        if (!expected.SetEquals(civilizationArt.Keys))
            throw new InvalidDataException("Civilization artwork does not match the historical roster.");
        historicalExtents = new HistoricalExtentCatalog(Path.Combine(civilizationArtRoot, "Extents"));
        homelandTerrain = new Terrain[HomelandMapWidth * HomelandMapHeight];
        for (int y = 0; y < HomelandMapHeight; y++)
            for (int x = 0; x < HomelandMapWidth; x++)
                homelandTerrain[y * HomelandMapWidth + x] =
                    projectedEarth!.Sample((x + .5) / HomelandMapWidth, (y + .5) / HomelandMapHeight);
    }

    private string CivilizationIconKey(string id)
    {
        string key = "civilization-" + id;
        if (!icons.ContainsKey(key))
            LoadIcon(Path.Combine(civilizationArtRoot, civilizationArt[id].Icon), key);
        return key;
    }

    private string CivilizationIconKey(Nation nation) =>
        nation.CivilizationId.Length == 0 ? "council" : CivilizationIconKey(nation.CivilizationId);

    private Texture2D CivilizationScene(string id)
    {
        if (civilizationScenes.TryGetValue(id, out var cached))
        {
            sceneRecency.Remove(cached.Node);
            sceneRecency.AddLast(cached.Node);
            return cached.Texture;
        }
        if (civilizationScenes.Count == ArtworkCacheLimit)
        {
            string oldest = sceneRecency.First!.Value;
            civilizationScenes[oldest].Texture.Dispose();
            civilizationScenes.Remove(oldest);
            sceneRecency.RemoveFirst();
        }
        using var stream = File.OpenRead(Path.Combine(civilizationArtRoot, civilizationArt[id].Scene));
        var texture = Texture2D.FromStream(GraphicsDevice, stream);
        var pixels = new Color[texture.Width * texture.Height];
        texture.GetData(pixels);
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.FromNonPremultiplied(pixels[i].ToVector4());
        texture.SetData(pixels);
        civilizationScenes.Add(id, (texture, sceneRecency.AddLast(id)));
        return texture;
    }

    private Texture2D HomelandMap(string id, Color banner)
    {
        var key = (id, banner.PackedValue);
        if (homelandMaps.TryGetValue(key, out var cached))
        {
            homelandRecency.Remove(cached.Node);
            homelandRecency.AddLast(cached.Node);
            return cached.Texture;
        }
        if (homelandMaps.Count == ArtworkCacheLimit)
        {
            var oldest = homelandRecency.First!.Value;
            homelandMaps[oldest].Texture.Dispose();
            homelandMaps.Remove(oldest);
            homelandRecency.RemoveFirst();
        }
        var extent = historicalExtents.Entries[id];
        byte[] mask = historicalExtents.ReadMask(id);
        if (extent.Kind == "Unavailable") mask = EstimatedHomelandMask(id);
        var pixels = new Color[homelandTerrain.Length];
        for (int y = 0; y < HomelandMapHeight; y++)
        {
            for (int x = 0; x < HomelandMapWidth; x++)
            {
                int index = y * HomelandMapWidth + x;
                uint grain = unchecked((uint)(x * 73856093 ^ y * 19349663));
                bool land = homelandTerrain[index] is not (Terrain.Ocean or Terrain.Coast);
                Color color = land ? new Color(149, 124, 86) : OldPaper;
                color = Color.Lerp(color, new Color(189, 152, 105), (grain % 13) / 160f);
                if (land && mask.Length != 0 && mask[index] != 0)
                {
                    bool hatch = extent.Kind is "Culture" or "Unavailable" && (x + y) % 7 < 2;
                    color = Color.Lerp(color, banner, mask[index] / 255f * (hatch ? .65f : 1f));
                }
                else if (land)
                    color = Color.Lerp(color, Color.Black, .52f);
                pixels[index] = color;
            }
        }
        var texture = new Texture2D(GraphicsDevice, HomelandMapWidth, HomelandMapHeight);
        texture.SetData(pixels);
        homelandMaps.Add(key, (texture, homelandRecency.AddLast(key)));
        return texture;
    }

    private byte[] EstimatedHomelandMask(string id)
    {
        var home = HistoricalGeography.ForCivilization(id);
        (double Longitude, double Latitude) span = home.Region switch
        {
            "arctic" => (18, 8), "steppe" => (15, 7), "oceania" => (10, 7),
            "east-asia" => (7, 7), "southeast-asia" => (6, 5),
            "north-america-east" or "north-america-west" => (7, 5),
            "amazon" => (7, 5), _ => (4, 4)
        };
        var result = new byte[homelandTerrain.Length];
        for (int y = 0; y < HomelandMapHeight; y++)
        {
            double latitude = Math.Asin(1 - 2 * (y + .5) / HomelandMapHeight) * 180 / Math.PI;
            double dy = Math.Abs(latitude - home.Latitude) / span.Latitude;
            if (dy >= 1) continue;
            for (int x = 0; x < HomelandMapWidth; x++)
            {
                int index = y * HomelandMapWidth + x;
                if (homelandTerrain[index] is Terrain.Ocean or Terrain.Coast) continue;
                double longitude = (x + .5) / HomelandMapWidth * 360 - 180;
                double dx = Math.Abs(longitude - home.Longitude);
                dx = Math.Min(dx, 360 - dx) / span.Longitude;
                // A bounded, coast-clipped homeland region, not an asserted historical border.
                if (dx < 1 && dx + dy < 1.55) result[index] = 255;
            }
        }
        return result;
    }

    private void DrawCivilizationBackground(string id, Rectangle bounds, Color banner, bool inscription = true, bool territoryMap = false)
    {
        for (int distance = 12; distance >= 1; distance--)
        {
            var shadow = bounds;
            shadow.Inflate(distance, distance);
            RoundedFill(shadow, Color.Black * .038f, 8 + distance);
        }
        Texture2D scene = CivilizationScene(id);
        float ratio = bounds.Width / (float)bounds.Height;
        int sourceWidth = scene.Width, sourceHeight = scene.Height;
        if (sourceWidth / (float)sourceHeight > ratio) sourceWidth = (int)(sourceHeight * ratio);
        else sourceHeight = (int)(sourceWidth / ratio);
        batch.Draw(scene, bounds, new Rectangle((scene.Width - sourceWidth) / 2, (scene.Height - sourceHeight) / 2,
            sourceWidth, sourceHeight), Color.White);
        if (territoryMap)
        {
            int split = bounds.X + bounds.Width / 2, fade = Math.Max(1, bounds.Width / 6);
            for (int x = split - fade / 2; x < bounds.Right; x += 4)
                Fill(new Rectangle(x, bounds.Y, Math.Min(4, bounds.Right - x), bounds.Height),
                    OldPaper * Math.Clamp((x - split + fade / 2f) / fade, 0, 1));
            int width = bounds.Width / 2 - 12;
            int height = Math.Min(bounds.Height - 20, (int)(width / EarthProjection.AspectRatio));
            width = (int)(height * EarthProjection.AspectRatio);
            var map = new Rectangle(split + (bounds.Right - split - width) / 2, bounds.Center.Y - height / 2, width, height);
            var homeland = HomelandMap(id, banner);
            for (int x = map.Left; x < map.Right; x += 4)
            {
                int right = Math.Min(map.Right, x + 4);
                int sourceLeft = (x - map.Left) * homeland.Width / map.Width;
                int sourceRight = (right - map.Left) * homeland.Width / map.Width;
                batch.Draw(homeland, new Rectangle(x, map.Top, right - x, map.Height),
                    new Rectangle(sourceLeft, 0, sourceRight - sourceLeft, homeland.Height),
                    Color.White * Math.Clamp((x - split + fade / 2f) / fade, 0, 1));
            }
        }
        int vignette = Math.Clamp(Math.Min(bounds.Width, bounds.Height) / 5, 12, 52);
        for (int distance = 0; distance < vignette; distance++)
        {
            float falloff = 1 - distance / (float)vignette;
            Color shade = Color.Black * (.72f * falloff * falloff);
            Fill(new Rectangle(bounds.Left + distance, bounds.Top, 1, bounds.Height), shade);
            Fill(new Rectangle(bounds.Right - distance - 1, bounds.Top, 1, bounds.Height), shade);
            Fill(new Rectangle(bounds.Left, bounds.Top + distance, bounds.Width, 1), shade);
            Fill(new Rectangle(bounds.Left, bounds.Bottom - distance - 1, bounds.Width, 1), shade);
        }
        RoundedStroke(bounds, Gold * .55f, 8);
        if (!inscription) return;
        Icon(CivilizationIconKey(id), new Rectangle(bounds.X + 14, bounds.Y + 14, 40, 40), Color.White);
    }
}
