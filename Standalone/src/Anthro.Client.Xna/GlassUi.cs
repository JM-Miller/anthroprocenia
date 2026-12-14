using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Anthro.Core;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private static readonly Color GlassBackground = new(13, 21, 33);
    private bool drawingUi;

    private void DrawGlassMarker(Vector2 center, string symbol, bool selected, int? health = null, int maximumHealth = 100)
    {
        var bounds = new Rectangle((int)MathF.Round(center.X - 5.5f), (int)MathF.Round(center.Y - 5.5f), 11, 11);
        RoundedFill(bounds, new Color(32, 32, 32) * .55f, 5);
        RoundedStroke(bounds, Color.White * (selected ? .85f : .4f), 5);
        Line(new(bounds.Left + 3, bounds.Top + 1), new(bounds.Right - 3, bounds.Top + 1), Color.White * .3f);
        var texture = monochromeIcons[symbol];
        var source = iconSources[symbol];
        batch.Draw(texture, IconContentBounds(new Rectangle(bounds.X + 2, bounds.Y + 2, 7, 7), source.Width, source.Height), source,
            Color.White * (selected ? .95f : .8f));
        if (health is int value)
        {
            Fill(new Rectangle(bounds.X + 3, bounds.Bottom - 2, 5, 1), Color.Black * .45f);
            Fill(new Rectangle(bounds.X + 3, bounds.Bottom - 2, Math.Clamp(value, 0, maximumHealth) * 5 / maximumHealth, 1), Color.White * .7f);
        }
    }

    private void DrawSettlementLabel(Settlement city, Vector2 center)
    {
        bool capital = Campaign.IsCapital(View, city);
        float naturalWidth = font.Width(city.Name, 1) * .7f + (capital ? 22 : 12);
        float fit = Math.Min(1, Radius * HorizontalScale * 1.5f / Math.Max(1, naturalWidth));
        float scale = .7f * fit;
        int width = Math.Max(1, (int)Math.Ceiling(naturalWidth * fit));
        var bounds = new Rectangle((int)center.X - width / 2, (int)(center.Y - 8 * fit), width, Math.Max(1, (int)(18 * fit)));
        RoundedFill(bounds, new Color(24, 24, 24) * .48f, (int)(6 * fit));
        float x = bounds.Left + 6 * fit;
        if (capital)
        {
            var star = new Vector2(x + 3 * fit, bounds.Center.Y);
            for (int i = 0; i < 10; i++)
            {
                Vector2 Point(int vertex)
                {
                    float angle = vertex * MathF.PI / 5 - MathF.PI / 2;
                    return star + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (vertex % 2 == 0 ? 4 : 2) * fit;
                }
                Line(Point(i), Point(i + 1), Color.White * .85f, 1);
            }
            x += 10 * fit;
        }
        font.Draw(batch, city.Name, x, bounds.Top + 5 * fit, Color.White * .9f, 1, scale: new Vector2(scale));
    }

    private void RoundedFill(Rectangle bounds, Color color, int radius)
    {
        radius = Math.Clamp(radius, 0, Math.Min(bounds.Width, bounds.Height) / 2);
        if (radius == 0) { Fill(bounds, color); return; }
        Fill(new Rectangle(bounds.X + radius, bounds.Y, bounds.Width - radius * 2, bounds.Height), color);
        Fill(new Rectangle(bounds.X, bounds.Y + radius, radius, bounds.Height - radius * 2), color);
        Fill(new Rectangle(bounds.Right - radius, bounds.Y + radius, radius, bounds.Height - radius * 2), color);
        batch.Draw(circle, new Rectangle(bounds.X, bounds.Y, radius, radius), new Rectangle(0, 0, 32, 32), color);
        batch.Draw(circle, new Rectangle(bounds.Right - radius, bounds.Y, radius, radius), new Rectangle(32, 0, 32, 32), color);
        batch.Draw(circle, new Rectangle(bounds.X, bounds.Bottom - radius, radius, radius), new Rectangle(0, 32, 32, 32), color);
        batch.Draw(circle, new Rectangle(bounds.Right - radius, bounds.Bottom - radius, radius, radius), new Rectangle(32, 32, 32, 32), color);
    }

    private void RoundedStroke(Rectangle bounds, Color color, int radius)
    {
        radius = Math.Clamp(radius, 1, Math.Min(bounds.Width, bounds.Height) / 2);
        Line(new(bounds.Left + radius, bounds.Top), new(bounds.Right - radius, bounds.Top), color);
        Line(new(bounds.Left + radius, bounds.Bottom), new(bounds.Right - radius, bounds.Bottom), color);
        Line(new(bounds.Left, bounds.Top + radius), new(bounds.Left, bounds.Bottom - radius), color);
        Line(new(bounds.Right, bounds.Top + radius), new(bounds.Right, bounds.Bottom - radius), color);
        (Vector2 Center, float Start)[] arcs =
        [
            (new(bounds.Left + radius, bounds.Top + radius), MathF.PI),
            (new(bounds.Right - radius, bounds.Top + radius), MathF.PI * 1.5f),
            (new(bounds.Right - radius, bounds.Bottom - radius), 0),
            (new(bounds.Left + radius, bounds.Bottom - radius), MathF.PI * .5f)
        ];
        foreach (var arc in arcs)
            for (int i = 0; i < 10; i++)
            {
                float a = arc.Start + i * MathF.PI / 20, b = a + MathF.PI / 20;
                Line(arc.Center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius,
                    arc.Center + new Vector2(MathF.Cos(b), MathF.Sin(b)) * radius, color);
            }
    }

    private void GlassPanel(Rectangle rectangle, bool hot = false, bool enabled = true, int radius = 16,
        float? glow = null, float opacity = 1)
    {
        if (rectangle.Width <= 0 || rectangle.Height <= 0) return;
        var shadow = rectangle;
        shadow.Offset(0, 4);
        float warmth = glow ?? (hot ? 1 : 0);
        RoundedFill(shadow, Color.Black * (.18f * opacity), radius + 1);
        RoundedFill(rectangle, Color.Lerp(new Color(24, 39, 56), new Color(59, 83, 103), warmth) *
            ((enabled ? .68f : .45f) * opacity), radius);
        RoundedStroke(rectangle, new Color(192, 220, 237) * ((enabled ? .27f + .38f * warmth : .12f) * opacity), radius);
        if (rectangle.Width > radius * 2 + 8)
            Line(new(rectangle.Left + radius, rectangle.Top + 2), new(rectangle.Right - radius, rectangle.Top + 2),
                Color.White * ((.1f + .14f * warmth) * opacity));
    }

    private void DrawUiClipped(Rectangle clip, Action draw)
    {
        clip = Rectangle.Intersect(clip, MapArea);
        if (clip.Width <= 0 || clip.Height <= 0) return;
        var layout = Layout();
        var previous = GraphicsDevice.ScissorRectangle;
        batch.End();
        GraphicsDevice.ScissorRectangle = new Rectangle(layout.Viewport.X + (int)(clip.X * layout.Scale),
            layout.Viewport.Y + (int)(clip.Y * layout.Scale), (int)(clip.Width * layout.Scale), (int)(clip.Height * layout.Scale));
        batch.Begin(samplerState: SamplerState.LinearClamp, rasterizerState: clipped,
            transformMatrix: Matrix.CreateScale(layout.Scale));
        draw();
        batch.End();
        GraphicsDevice.ScissorRectangle = previous;
        batch.Begin(samplerState: SamplerState.LinearClamp, rasterizerState: unclipped,
            transformMatrix: Matrix.CreateScale(layout.Scale));
    }

    private static readonly Color Ink = new(39, 25, 17);

    private static readonly Color Light = new(242, 222, 181);

    private static readonly Color Gold = Ink;

    private static readonly Color Parchment = Ink;

    private static readonly Color Muted = new(86, 64, 45);

    private static readonly Color Teal = new(38, 87, 67);

    private static readonly Color Red = new(144, 43, 29);

    private Color OwnBanner => TerritoryColor(0);
}
