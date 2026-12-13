using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private readonly StartupTimeline startupTimeline = new();
    private bool StartupSplashActive => !smokeTest && !startupTimeline.Complete;

    private void DrawStartupSplash(float renderScale)
    {
        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: Matrix.CreateScale(renderScale));
        Fill(MapArea, GlassBackground);
        if (startupTimeline.Scene == 0)
        {
            Hex(new Vector2(640, 366), 133, Light * .8f, 2);
            Hex(new Vector2(640, 366), 125, Light * .3f);
            Icon("council", new Rectangle(554, 280, 172, 172), Light);
            font.Draw(batch, "STUDIO NAME", 640 - font.Width("STUDIO NAME", 3) / 2, 536, Light, 3);
            font.Draw(batch, "GAME DEVELOPMENT STUDIO", 640 - font.Width("GAME DEVELOPMENT STUDIO", 1) / 2, 583, Light, 1);
        }
        batch.End();
        if (startupTimeline.Scene == 1)
        {
            const float titleScale = 2.6f;
            batch.Begin(samplerState: SamplerState.LinearClamp,
                transformMatrix: Matrix.CreateScale(renderScale * titleScale));
            const string title = "Anthroprocenia";
            font.Draw(batch, title, 640 / titleScale - font.Width(title, 3) / 2, 450 / titleScale - 10, Light, 3);
            batch.End();
        }
        batch.Begin(transformMatrix: Matrix.CreateScale(renderScale));
        Fill(MapArea, GlassBackground * (1 - startupTimeline.Opacity));
        batch.End();
    }
}
