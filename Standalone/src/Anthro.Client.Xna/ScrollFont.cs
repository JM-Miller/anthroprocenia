using System.Globalization;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Anthro.Client;

internal sealed class ScrollFont : IDisposable
{
    private const int RasterResolution = 8;
    private const int BodyRasterResolution = 16;
    private readonly FontSystem handwriting = new();
    private readonly FontSystem headings = new();
    private readonly FontSystem mapNames = new();
    public bool HighContrast { get; set; }

    public ScrollFont(string directory)
    {
        byte[] handwrittenFace = File.ReadAllBytes(Path.Combine(directory, "Kalam-Regular.ttf"));
        handwriting.AddFont(handwrittenFace);
        headings.AddFont(File.ReadAllBytes(Path.Combine(directory, "UncialAntiqua-Regular.ttf")));
        headings.AddFont(handwrittenFace);
        mapNames.AddFont(File.ReadAllBytes(Path.Combine(directory, "Lato-Regular.ttf")));
    }

    private static string Inscription(string text) => text.Any(char.IsLower) ? text :
        CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant());

    private SpriteFontBase Font(int size, bool modern = false, int resolution = RasterResolution) => modern ? mapNames.GetFont(17 * resolution) :
        size >= 3 ? headings.GetFont(28 * resolution) : handwriting.GetFont((size == 1 ? 17 : 23) * resolution);

    public void Draw(SpriteBatch batch, string text, float x, float y, Color color, int size = 2, bool outline = false,
        float rotation = 0, Vector2? scale = null, bool gradientShadow = false, bool modern = false)
    {
        if (string.IsNullOrEmpty(text)) return;
        Vector2 drawScale = scale ?? Vector2.One;
        var offset = new Vector2(0, -(size == 3 ? 5 : size == 1 ? 4 : 7) * drawScale.Y);
        var position = new Vector2(x, y) + Vector2.Transform(offset, Matrix.CreateRotationZ(rotation));
        int resolution = modern ? BodyRasterResolution : RasterResolution;
        var face = Font(size, modern, resolution);
        drawScale /= resolution;
        string inscription = Inscription(text);
        void Write(Vector2 point, Color shade) =>
            face.DrawText(batch, inscription, point, shade, rotation: rotation, scale: drawScale);
        float opacity = color.A / 255f;
        if (opacity == 0) return;
        var original = new Vector3(color.R, color.G, color.B) / opacity;
        bool Near(int r, int g, int b) => Vector3.DistanceSquared(original, new Vector3(r, g, b)) < 24;
        Color tint = Near(86, 64, 45) ? new(179, 197, 211) :
            Near(144, 43, 29) ? new(255, 156, 142) :
            Near(38, 87, 67) ? new(147, 226, 205) :
            Near(39, 25, 17) || Near(242, 222, 181) ? new(237, 244, 250) :
            new Color((int)original.X, (int)original.Y, (int)original.Z);
        if (HighContrast && tint.R + tint.G + tint.B > 500) tint = Color.White;
        if (outline)
        {
            Color edge = Color.Black * (.9f * opacity);
            Write(position - Vector2.UnitX, edge);
            Write(position + Vector2.UnitX, edge);
            Write(position - Vector2.UnitY, edge);
            Write(position + Vector2.UnitY, edge);
        }
        if (gradientShadow)
        {
            for (int radius = 3; radius >= 1; radius--)
                for (int direction = 0; direction < 8; direction++)
                {
                    float angle = direction * MathF.PI / 4;
                    var shadow = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                    Write(position + shadow, Color.Black * ((4 - radius) * .16f * opacity));
                }
        }
        else Write(position + new Vector2(1.2f, 1.8f), Color.Black * (.8f * opacity));
        Write(position, tint * opacity);
    }

    public float Width(string text, int size = 2, bool modern = false)
    {
        int resolution = modern ? BodyRasterResolution : RasterResolution;
        return Font(size, modern, resolution).MeasureString(Inscription(text)).X / resolution;
    }

    public float Height(int size = 2, bool modern = false)
    {
        int resolution = modern ? BodyRasterResolution : RasterResolution;
        return Font(size, modern, resolution).MeasureString("Ag").Y / resolution;
    }

    public void Wrapped(SpriteBatch batch, string text, int x, int y, int columns, Color color, int maxLines = 4)
    {
        var line = "";
        int lines = 0;
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = line + (line.Length == 0 ? "" : " ") + word;
            if (line.Length > 0 && Width(candidate) > columns * 12)
            {
                Draw(batch, line, x, y, color);
                y += 26;
                if (++lines >= maxLines) return;
                line = word;
            }
            else line = candidate;
        }
        Draw(batch, line, x, y, color);
    }

    public void Dispose()
    {
        handwriting.Dispose();
        headings.Dispose();
        mapNames.Dispose();
    }
}
