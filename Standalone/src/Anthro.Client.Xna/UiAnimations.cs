using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private const int UiRenderResolution = 2;
    private sealed class UiSurface : IDisposable
    {
        internal RenderTarget2D Current, Previous;
        internal readonly UiMotion Entrance = new(), Exit = new();
        internal string? Key;
        internal bool HasImage, HasPrevious;
        internal float Scrim, PreviousScrim;

        internal UiSurface(GraphicsDevice device)
        {
            Current = new(device, 1280 * UiRenderResolution, 900 * UiRenderResolution, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            Previous = new(device, 1280 * UiRenderResolution, 900 * UiRenderResolution, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }

        internal void Prepare(string? key, float scrim)
        {
            if (Key == key) return;
            if (HasImage)
            {
                (Previous, Current) = (Current, Previous);
                HasPrevious = true;
                PreviousScrim = Scrim;
                Exit.Reset(Entrance.Pose);
                Exit.Hide();
            }
            HasImage = false;
            Key = key;
            Scrim = scrim;
            Entrance.Reset(UiPose.Entering);
            if (key is not null) Entrance.Show();
        }

        public void Dispose() { Current.Dispose(); Previous.Dispose(); }
    }

    private UiSurface hudSurface = null!, menuSurface = null!;
    private UiSurface? activeUiSurface;
    private bool drawingOverlayTarget;
    private readonly Dictionary<string, (float Value, double Time)> buttonGlows = [];
    private readonly UiMotion toastMotion = new();
    private string? toastWanted;
    private string toastText = "";
    private bool toastError;

    private void AdvanceUiAnimations(double seconds)
    {
        hudSurface.Entrance.Advance(seconds);
        hudSurface.Exit.Advance(seconds);
        menuSurface.Entrance.Advance(seconds);
        menuSurface.Exit.Advance(seconds);
        toastMotion.Advance(seconds);
        string? wanted = mapChrome && messageSeconds > 0 || messageError ? message : null;
        if (wanted == toastWanted) return;
        toastWanted = wanted;
        if (wanted is null) toastMotion.Hide();
        else
        {
            toastText = wanted;
            toastError = messageError;
            toastMotion.Reset(UiPose.Entering);
            toastMotion.Show();
        }
    }

    private Vector2 UiPoint(UiSurface surface, Vector2 point)
    {
        var local = surface.Entrance.Pose.ToLocal(point.X, point.Y);
        return new((float)local.X, (float)local.Y);
    }

    private float ButtonGlow(Button button, bool hot)
    {
        string id = $"{screen}:{button.Clip}:{button.Caption}:{button.Circular}";
        var old = buttonGlows.GetValueOrDefault(id, (0f, mapSeconds));
        float blend = (float)(1 - Math.Exp(-24 * Math.Max(0, mapSeconds - old.Item2)));
        float value = MathHelper.Lerp(old.Item1, hot ? 1 : 0, blend);
        buttonGlows[id] = (value, mapSeconds);
        return value;
    }

    private void RenderUiSurface(UiSurface surface, string? key, float scrim, Action draw)
    {
        surface.Prepare(key, scrim);
        var layout = Layout();
        if (key is not null)
        {
            GraphicsDevice.SetRenderTarget(surface.Current);
            GraphicsDevice.Clear(Color.Transparent);
            drawingOverlayTarget = true;
            drawingUi = true;
            activeUiSurface = surface;
            Vector2 originalMouse = mouse;
            mouse = UiPoint(surface, mouse);
            batch.Begin(samplerState: SamplerState.LinearClamp, rasterizerState: unclipped,
                transformMatrix: Matrix.CreateScale(UiRenderResolution));
            draw();
            batch.End();
            activeUiSurface = null;
            mouse = originalMouse;
            drawingOverlayTarget = false;
            GraphicsDevice.SetRenderTarget(null);
            GraphicsDevice.Viewport = layout.Viewport;
            surface.HasImage = true;
        }
    }

    private void CompositeUiSurface(UiSurface surface)
    {
        var layout = Layout();
        batch.Begin(samplerState: SamplerState.LinearClamp, rasterizerState: unclipped,
            transformMatrix: Matrix.CreateScale(layout.Scale));
        float dim = Math.Max((float)surface.Entrance.Pose.Opacity * surface.Scrim,
            surface.HasPrevious ? (float)surface.Exit.Pose.Opacity * surface.PreviousScrim : 0);
        if (dim > 0) Fill(MapArea, GlassBackground * dim);
        void Composite(Texture2D texture, UiPose pose)
        {
            if (pose.Opacity <= 0) return;
            batch.Draw(texture, new Vector2(640, 450 + (float)pose.OffsetY), null,
                Color.White * (float)pose.Opacity, 0, new Vector2(texture.Width / 2f, texture.Height / 2f),
                (float)pose.Scale / UiRenderResolution, SpriteEffects.None, 0);
        }
        if (surface.HasPrevious) Composite(surface.Previous, surface.Exit.Pose);
        if (surface.HasImage) Composite(surface.Current, surface.Entrance.Pose);
        batch.End();
    }
}
