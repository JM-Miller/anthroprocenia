using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private GamePadState previousPad;
    private MouseState previousPhysicalMouse;
    private Vector2 gamepadCursor = new(640, 450);
    private bool gamepadActive, gamepadHelp;
    private double gamepadRepeat;
    private int gamepadWheel;

    private (KeyboardState Keys, MouseState Mouse) ReadGamepadInput(KeyboardState keys, MouseState current, double seconds) =>
        ApplyGamepadInput(GamePad.GetState(PlayerIndex.One, GamePadDeadZone.Circular), keys, current, seconds);

    private (KeyboardState Keys, MouseState Mouse) ApplyGamepadInput(GamePadState pad, KeyboardState keys,
        MouseState current, double seconds)
    {
        bool wasActive = gamepadActive;
        bool Press(Buttons button) => pad.IsButtonDown(button) && previousPad.IsButtonUp(button);
        bool physical = current.X != previousPhysicalMouse.X || current.Y != previousPhysicalMouse.Y ||
            current.LeftButton != previousPhysicalMouse.LeftButton || current.RightButton != previousPhysicalMouse.RightButton ||
            current.ScrollWheelValue != previousPhysicalMouse.ScrollWheelValue || keys.GetPressedKeys().Length > 0;
        if (physical) gamepadActive = false;
        bool padInput = pad.ThumbSticks.Left.LengthSquared() > .01f || pad.ThumbSticks.Right.LengthSquared() > .01f ||
            pad.Triggers.Left > .2f || pad.Triggers.Right > .2f || pad != previousPad;
        if (pad.IsConnected && IsActive && padInput) gamepadActive = true;
        if (gamepadActive && !wasActive) gamepadWheel = current.ScrollWheelValue;
        if (!pad.IsConnected)
        {
            if (previousPad.IsConnected)
                Act(CommandResult.Fail("Gamepad disconnected. Mouse and keyboard controls remain available."));
            gamepadActive = false;
        }
        var layout = Layout();
        if (gamepadActive && IsActive)
        {
            var stick = pad.ThumbSticks.Left;
            gamepadCursor += new Vector2(stick.X, -stick.Y) * stick.Length() * 700 * (float)seconds;
            gamepadCursor += new Vector2((pad.IsButtonDown(Buttons.DPadRight) ? 1 : 0) -
                (pad.IsButtonDown(Buttons.DPadLeft) ? 1 : 0), (pad.IsButtonDown(Buttons.DPadDown) ? 1 : 0) -
                (pad.IsButtonDown(Buttons.DPadUp) ? 1 : 0)) * 150 * (float)seconds;
            gamepadCursor = Vector2.Clamp(gamepadCursor, Vector2.Zero, new(1279, 899));
        }
        else if (physical)
            gamepadCursor = new((current.X - layout.Viewport.X) / layout.Scale, (current.Y - layout.Viewport.Y) / layout.Scale);

        if (gamepadActive && IsActive && gamepadKeyboard is null && !gamepadHelp && confirmation is null &&
            (setupPlayersFocus || seedFocus || saveNameFocus))
            OpenFocusedGamepadKeyboard();
        if (gamepadActive && IsActive && Press(Buttons.Back))
        {
            gamepadHelp = !gamepadHelp;
            if (gamepadHelp) StopAutoplay();
        }

        var injected = keys.GetPressedKeys().ToList();
        bool overlay = gamepadKeyboard is not null || gamepadHelp;
        if (overlay)
        {
            BuildGamepadOverlayButtons();
            if (IsActive && (Press(Buttons.B) || keys.IsKeyDown(Keys.Escape))) CloseGamepadOverlay();
            else if (IsActive && (Press(Buttons.A) ||
                current.LeftButton == ButtonState.Pressed && previousPhysicalMouse.LeftButton == ButtonState.Released))
                gamepadOverlayButtons.FirstOrDefault(b => b.Bounds.Contains(gamepadCursor))?.Activate();
            injected.Clear();
        }
        else if (gamepadActive && IsActive)
        {
            bool appendRoute = screen == Screen.World && pad.IsButtonDown(Buttons.X) &&
                pad.IsButtonDown(Buttons.RightShoulder);
            if (appendRoute) injected.Add(Keys.LeftShift);
            if (Press(Buttons.B)) injected.Add(confirmation is null ? Keys.Escape : Keys.N);
            if (confirmation is not null && Press(Buttons.A)) injected.Add(Keys.Y);
            if (Press(Buttons.Start))
                OpenScreen(hasCampaign ? screen == Screen.Pause ? Screen.World : Screen.Pause : Screen.Title);
            if (Press(Buttons.Y) && screen == Screen.World && confirmation is null && !help)
                selectionPopup = !selectionPopup;
            if (screen == Screen.World && !help && confirmation is null && pad.ThumbSticks.Right.LengthSquared() > .01f)
                PanMap(new Vector2(-pad.ThumbSticks.Right.X, pad.ThumbSticks.Right.Y) * 420 * (float)seconds);
            if (screen is Screen.Branches or Screen.Lineage)
            {
                branchPan += new Vector2(-pad.ThumbSticks.Right.X, pad.ThumbSticks.Right.Y) * 420 * (float)seconds;
                ClampBranches();
            }
            if (screen == Screen.Trees)
                researchPan += new Vector2(-pad.ThumbSticks.Right.X, pad.ThumbSticks.Right.Y) * 420 * (float)seconds;
            gamepadRepeat -= seconds;
            if (gamepadRepeat <= 0)
            {
                gamepadRepeat = .12;
                if (screen == Screen.World && !help && confirmation is null)
                {
                    int zoomDirection = (pad.Triggers.Right > .2f ? 1 : 0) - (pad.Triggers.Left > .2f ? 1 : 0);
                    if (zoomDirection != 0) ZoomMap(Math.Pow(1.2, zoomDirection), gamepadCursor);
                }
                else if (screen is Screen.Branches or Screen.Lineage)
                {
                    int direction = (pad.Triggers.Right > .2f ? 1 : 0) - (pad.Triggers.Left > .2f ? 1 : 0);
                    if (direction != 0) ZoomBranches(MathF.Pow(1.2f, direction), gamepadCursor);
                }
                else if (screen == Screen.Trees)
                {
                    int direction = (pad.Triggers.Right > .2f ? 1 : 0) - (pad.Triggers.Left > .2f ? 1 : 0);
                    if (direction != 0) ZoomResearch(MathF.Pow(1.2f, direction), gamepadCursor);
                }
                if (pad.IsButtonDown(Buttons.LeftShoulder)) gamepadWheel += 120;
                if (pad.IsButtonDown(Buttons.RightShoulder) && !appendRoute) gamepadWheel -= 120;
                if (screen == Screen.AdvancedSetup && PlayerSliderBounds.Contains(gamepadCursor))
                {
                    if (pad.IsButtonDown(Buttons.DPadLeft)) injected.Add(Keys.Left);
                    if (pad.IsButtonDown(Buttons.DPadRight)) injected.Add(Keys.Right);
                }
            }
        }
        previousPad = pad;
        previousPhysicalMouse = current;
        if (!gamepadActive && !overlay) return (keys, current);
        var position = new Vector2(layout.Viewport.X, layout.Viewport.Y) + gamepadCursor * layout.Scale;
        return (new KeyboardState(injected.ToArray()), new MouseState((int)position.X, (int)position.Y, gamepadWheel,
            !overlay && confirmation is null && IsActive && pad.IsButtonDown(Buttons.A) ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released, !overlay && IsActive && pad.IsButtonDown(Buttons.X) ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released, ButtonState.Released));
    }

    private void DrawGamepadOverlay(float scale)
    {
        if (!gamepadActive && gamepadKeyboard is null && !gamepadHelp) return;
        batch.Begin(samplerState: SamplerState.LinearClamp, rasterizerState: unclipped,
            transformMatrix: Matrix.CreateScale(scale));
        if (gamepadKeyboard is not null || gamepadHelp)
        {
            Fill(MapArea, Color.Black * .6f);
            PanelBox(new(110, 180, 1060, 570), gamepadHelp ? "GAMEPAD CONTROLS" : gamepadKeyboard!.Title);
            BuildGamepadOverlayButtons();
            if (gamepadHelp)
                TextLines(150, 245, [
                    "LEFT STICK: cursor / D-PAD: fine cursor movement",
                    "A: select or drag / Hold X: preview; release: move or attack",
                    "X + RB: append a movement waypoint",
                    "B: back or cancel / Y: unit and settlement commands",
                    "RIGHT STICK: pan map or branching atlas",
                    "LT / RT: zoom out / in / LB / RB: scroll or map zoom",
                    "LB / RB: scroll long tile records under the cursor",
                    "START: pause / resume / VIEW: these controls",
                    "Text fields open an on-screen keyboard. A confirms; B cancels.",
                    "Confirmations: A accepts; B declines.",
                    "Every menu, construction site and diplomatic control uses the cursor."
                ], 1);
            else
            {
                font.Draw(batch, gamepadKeyboard!.Text + " |", 150, 238, Light, 2);
                if (gamepadKeyboardError.Length > 0)
                    font.Draw(batch, gamepadKeyboardError, 150, 284, Red, 1);
            }
            foreach (var button in gamepadOverlayButtons) DrawGlassButton(button);
        }
        else
        {
            GlassPanel(new(24, 846, 800, 38));
            font.Draw(batch, "GAMEPAD: A SELECT / X ORDER / Y COMMANDS / B BACK / VIEW CONTROLS", 38, 857, Light, 1);
        }
        Line(gamepadCursor - new Vector2(9, 0), gamepadCursor + new Vector2(9, 0), Color.Black, 4);
        Line(gamepadCursor - new Vector2(0, 9), gamepadCursor + new Vector2(0, 9), Color.Black, 4);
        Line(gamepadCursor - new Vector2(8, 0), gamepadCursor + new Vector2(8, 0), Color.White, 2);
        Line(gamepadCursor - new Vector2(0, 8), gamepadCursor + new Vector2(0, 8), Color.White, 2);
        batch.End();
    }
}
