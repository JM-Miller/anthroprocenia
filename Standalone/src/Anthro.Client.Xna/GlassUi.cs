using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private static readonly Color GlassBackground = new(13, 21, 33);
    private bool drawingUi;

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
}
