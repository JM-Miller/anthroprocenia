using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{

    private void Fill(Rectangle rectangle, Color color) => batch.Draw(pixel, rectangle, color);

    private void Line(Vector2 from, Vector2 to, Color color, float thickness = 1)
    {
        var delta = to - from;
        batch.Draw(pixel, from, null, color, MathF.Atan2(delta.Y, delta.X), Vector2.Zero, new Vector2(delta.Length(), thickness), SpriteEffects.None, 0);
    }

    private void RoundedBranchLink(Vector2 from, Vector2 to, Color color, float width = 3)
    {
        float middle = (from.X + to.X) / 2;
        ReadOnlySpan<Vector2> points = stackalloc Vector2[] { from, new(middle, from.Y), new(middle, to.Y), to };
        for (int layer = 2; layer >= 0; layer--)
        {
            Vector2 offset = layer == 0 ? Vector2.Zero : new(1, 2);
            Color ink = layer == 0 ? color : Color.Black * (layer == 1 ? .3f : .12f);
            float thickness = width + layer * 3;
            Vector2 last = from + offset;
            for (int i = 1; i < points.Length - 1; i++)
            {
                Vector2 incoming = points[i - 1] - points[i], outgoing = points[i + 1] - points[i];
                float radius = Math.Min(16, Math.Min(incoming.Length(), outgoing.Length()) / 2);
                if (radius < .1f) { Line(last, points[i] + offset, ink, thickness); last = points[i] + offset; continue; }
                Vector2 start = points[i] + Vector2.Normalize(incoming) * radius + offset;
                Vector2 end = points[i] + Vector2.Normalize(outgoing) * radius + offset;
                Line(last, start, ink, thickness);
                last = start;
                for (int segment = 1; segment <= 6; segment++)
                {
                    float t = segment / 6f;
                    Vector2 next = (1 - t) * (1 - t) * start +
                        2 * (1 - t) * t * (points[i] + offset) + t * t * end;
                    Line(last, next, ink, thickness);
                    last = next;
                }
            }
            Line(last, to + offset, ink, thickness);
        }
    }

    private void Frame(Rectangle rectangle, Color color)
    {
        Fill(new Rectangle(rectangle.X, rectangle.Y, rectangle.Width, 1), color);
        Fill(new Rectangle(rectangle.X, rectangle.Bottom - 1, rectangle.Width, 1), color);
        Fill(new Rectangle(rectangle.X, rectangle.Y, 1, rectangle.Height), color);
        Fill(new Rectangle(rectangle.Right - 1, rectangle.Y, 1, rectangle.Height), color);
    }

    private void Hex(Vector2 center, float radius, Color color, float width = 1)
    {
        for (int i = 0; i < 6; i++)
            Line(Corner(center, i, radius), Corner(center, i + 1, radius), color, width);
    }

    private void MapHex(Vector2 center, float radius, Color color, float width = 1, float verticalScale = 1)
    {
        Vector2 Point(int i)
        {
            Vector2 corner = Corner(Vector2.Zero, i, radius);
            return center + new Vector2(corner.X * HorizontalScale, corner.Y * verticalScale);
        }

        for (int i = 0; i < 6; i++)
            Line(Point(i), Point(i + 1), color, width);
    }

    private void PanelBox(Rectangle rectangle, string title)
    {
        GlassPanel(rectangle);
        Icon(title.Contains("CHRONICLE") ? "chronicle" : title.Contains("COUNCIL") ? "council" : "writing", new Rectangle(rectangle.X + 14, rectangle.Y + 10, 28, 28), Ink);
        font.Draw(batch, title, rectangle.X + 52, rectangle.Y + 18, Gold);
        Line(new Vector2(rectangle.X + 18, rectangle.Y + 43), new Vector2(rectangle.Right - 18, rectangle.Y + 43), Light * .16f);
    }

    private string FitText(string text, int width, int size, bool modern = false)
    {
        if (font.Width(text, size, modern) <= width)
            return text;
        while (text.Length > 0 && font.Width(text + "...", size, modern) > width)
            text = text[..^1];
        return text + "...";
    }

    private string[] WrapText(string text, int width, int size, bool modern = false)
    {
        var lines = new List<string>();
        string line = "";
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && font.Width(candidate, size, modern) > width)
            {
                lines.Add(line);
                line = word;
            }
            else
                line = candidate;
        }

        if (line.Length > 0)
            lines.Add(line);
        return lines.ToArray();
    }

    private void Icon(string name, Rectangle target, Color tint)
    {
        if (name == "magnifying-glass")
        {
            float size = Math.Min(target.Width, target.Height);
            var center = target.Center.ToVector2() - new Vector2(size * .12f);
            float radius = size * .27f;
            for (int i = 0; i < 24; i++)
            {
                float a = i * MathHelper.TwoPi / 24, b = (i + 1) * MathHelper.TwoPi / 24;
                Line(center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius,
                    center + new Vector2(MathF.Cos(b), MathF.Sin(b)) * radius, tint, 2);
            }
            Line(center + new Vector2(radius * .7f), center + new Vector2(size * .48f), tint, 3);
            return;
        }
        if (drawingUi)
        {
            if (tint == Ink)
                tint = Light;
            else if (tint == Muted)
                tint = new Color(150, 173, 191);
            else if (tint == Teal)
                tint = new Color(147, 226, 205);
            else if (tint == Red)
                tint = new Color(255, 156, 142);
        }

        var texture = icons[name];
        var source = iconSources[name];
        batch.Draw(texture, IconContentBounds(target, source.Width, source.Height), source, tint);
    }

    private static Rectangle IconContentBounds(Rectangle target, int width, int height)
    {
        float scale = Math.Min(target.Width / (float)width, target.Height / (float)height);
        int w = Math.Max(1, (int)Math.Round(width * scale)), h = Math.Max(1, (int)Math.Round(height * scale));
        return new(target.Center.X - w / 2, target.Center.Y - h / 2, w, h);
    }
}
