using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{

    private (Viewport Viewport, float Scale) Layout()
    {
        if (drawingOverlayTarget)
            return (new Viewport(0, 0, 1280 * UiRenderResolution, 900 * UiRenderResolution), UiRenderResolution);
        float scale = Math.Min(GraphicsDevice.PresentationParameters.BackBufferWidth / 1280f, GraphicsDevice.PresentationParameters.BackBufferHeight / 900f);
        int width = Math.Max(1, (int)(1280 * scale)), height = Math.Max(1, (int)(900 * scale));
        return (new Viewport((GraphicsDevice.PresentationParameters.BackBufferWidth - width) / 2, (GraphicsDevice.PresentationParameters.BackBufferHeight - height) / 2, width, height), scale);
    }

    private void UpdateMapCamera(KeyboardState keys, MouseState current, GameTime gameTime, bool pointerEnabled = true)
    {
        if (screen != Screen.World || help || confirmation is not null)
            return;
        ClampMapCamera();
        var direction = new Vector2((keys.IsKeyDown(Keys.Left) ? 1 : 0) - (keys.IsKeyDown(Keys.Right) ? 1 : 0), (keys.IsKeyDown(Keys.Up) ? 1 : 0) - (keys.IsKeyDown(Keys.Down) ? 1 : 0));
        if (direction != Vector2.Zero)
            PanMap(Vector2.Normalize(direction) * 420 * (float)gameTime.ElapsedGameTime.TotalSeconds);
        if (keys.IsKeyDown(Keys.Home))
        {
            if (previousKeys.IsKeyUp(Keys.Home))
            {
            // optionalAudio.PlayEffect(AudioCue.Zoom);
            }

            subtileView = false;
            pan = Vector2.Zero;
            zoom = MinimumMapZoom;
        }

        if (!pointerEnabled || !MapArea.Contains(mouse))
            return;
        if (current.MiddleButton == ButtonState.Pressed && previousMouse.MiddleButton == ButtonState.Pressed)
            PanMap(new Vector2(current.X - previousMouse.X, current.Y - previousMouse.Y) / Layout().Scale);
        int wheel = current.ScrollWheelValue - previousMouse.ScrollWheelValue;
        if (wheel != 0 && tileTooltipPlot == hover && tileTooltipLines.Length > TileTooltipRows &&
            (gamepadActive || keys.IsKeyDown(Keys.LeftControl) || keys.IsKeyDown(Keys.RightControl)))
        {
            tileTooltipOffset = Math.Clamp(tileTooltipOffset - wheel / 120 * 3, 0, tileTooltipLines.Length - TileTooltipRows);
            return;
        }
        if (wheel != 0)
            ZoomMap(Math.Pow(1.2, wheel / 120d), mouse);
    }

    private Vector2 Center(int plot)
    {
        if (subtileView)
            return SubtilePlotCenter(plot);
        var point = Origin + new Vector2((plot % View.Width + (plot / View.Width % 2) * .5f) * MathF.Sqrt(3) * Radius * HorizontalScale, plot / View.Width * 1.5f * Radius);
        point.X += MathF.Round((MapArea.Center.X - point.X) / MapSpanPixels) * MapSpanPixels;
        return point;
    }

    private IEnumerable<float> VisibleMapCopies()
    {
        float half = MathF.Sqrt(3) * Radius * HorizontalScale / 2;
        for (int copy = -1; copy <= 1; copy++)
        {
            float offset = copy * MapSpanPixels;
            if (Origin.X + offset - half <= MapArea.Right && Origin.X + offset + MapSpanPixels >= MapArea.Left)
                yield return offset;
        }
    }

    private bool Visible(int plot)
    {
        var center = Center(plot);
        float radius = subtileView ? (float)(ParentRadiusFeet * pixelsPerFoot) : Radius;
        return center.X + radius * HorizontalScale >= MapArea.Left && center.X - radius * HorizontalScale <= MapArea.Right &&
            center.Y + radius >= MapArea.Top && center.Y - radius <= MapArea.Bottom;
    }

    private Vector2 Corner(Vector2 center, int i, float radius) => center + new Vector2(MathF.Cos(MathHelper.ToRadians(60 * i - 30)), MathF.Sin(MathHelper.ToRadians(60 * i - 30))) * radius;

    private int Hit(Vector2 point)
    {
        if (subtileView)
        {
            var position = SubtilePosition(point);
            return SubtileGeometry.ParentPlot(View, position.XFeet, position.YFeet);
        }

        for (int plot = 0; plot < View.Tiles.Length; plot++)
        {
            Vector2 difference = point - Center(plot);
            float x = Math.Abs(difference.X) / HorizontalScale, y = Math.Abs(difference.Y);
            if (x <= MathF.Sqrt(3) * Radius / 2 && y <= Radius && MathF.Sqrt(3) * y + x <= MathF.Sqrt(3) * Radius)
                return plot;
        }

        return -1;
    }

    private Vector2 pan;

    private float zoom = 1;

    private int hover = -1;

    private static readonly Rectangle MapArea = new(0, 0, 1280, 900);

    private float HorizontalScale => (float)EarthProjection.AspectRatio * View.Height / View.Width * 1.5f / MathF.Sqrt(3);

    private float BaseRadius => Math.Min((MapArea.Width - 24) / ((View.Width + .5f) * MathF.Sqrt(3) * HorizontalScale), (MapArea.Height - 24) / (View.Height * 1.5f + .5f));

    private float Radius => BaseRadius * zoom;

    private float MinimumMapZoom => MapCartography.FitHeightZoom(BaseRadius, View.Height, MapArea.Height);

    private float MapSpanPixels => View.Width * MathF.Sqrt(3) * Radius * HorizontalScale;

    private Vector2 Origin => new(MapArea.Center.X - (View.Width - .5f) * MathF.Sqrt(3) * Radius * HorizontalScale / 2 + pan.X, MapArea.Center.Y - (View.Height - 1) * 1.5f * Radius / 2 + pan.Y);
}
