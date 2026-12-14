using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private void SetupGamepadSmoke()
    {
        GamePadState Pad(params Buttons[] pressed) => new(Vector2.Zero, Vector2.Zero, 0, 0, pressed);
        var physical = new MouseState(0, 0, 360, ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released);
        (KeyboardState Keys, MouseState Mouse) Input(params Buttons[] pressed) =>
            ApplyGamepadInput(Pad(pressed), new KeyboardState(), physical, .016);
        OpenScreen(Screen.AdvancedSetup);
        previousPad = new GamePadState();
        gamepadActive = false;
        var click = Input(Buttons.A);
        if (click.Mouse.LeftButton != ButtonState.Pressed || click.Mouse.ScrollWheelValue != 360 ||
            Input(Buttons.A).Mouse.LeftButton != ButtonState.Pressed)
            throw new InvalidOperationException("Controller select/drag or wheel synchronization failed.");
        if (Input(Buttons.X).Mouse.RightButton != ButtonState.Pressed)
            throw new InvalidOperationException("Controller targeting did not create a context action.");
        if (!Input(Buttons.B).Keys.IsKeyDown(Keys.Escape))
            throw new InvalidOperationException("Controller Back did not create a navigation action.");
        Input();
        confirmation = "START";
        if (!Input(Buttons.A).Keys.IsKeyDown(Keys.Y) || Input(Buttons.A).Mouse.LeftButton != ButtonState.Released)
            throw new InvalidOperationException("Controller confirmation accepts or clicks through incorrectly.");
        if (!Input(Buttons.B).Keys.IsKeyDown(Keys.N))
            throw new InvalidOperationException("Controller confirmation cannot be declined.");
        confirmation = null;
        Input();
        SetSetupPlayers(137);
        BuildFrontendButtons();
        buttons.Single(b => b.Bounds.X == 1020 && b.Bounds.Y == 320).Activate();
        Input();
        if (gamepadKeyboard is not { Numeric: true } || !gamepadActive)
            throw new InvalidOperationException("Controller player-count field did not open its numeric keyboard.");
        gamepadKeyboard.Text = "2501";
        ConfirmGamepadText();
        if (gamepadKeyboard is null || gamepadKeyboardError.Length == 0 || setupPlayers != 137)
            throw new InvalidOperationException("Invalid controller entry was not explicitly rejected.");
        gamepadKeyboard.Text = "138";
        ConfirmGamepadText();
        if (gamepadKeyboard is not null || setupPlayers != 138 || setupPlayerText != "138")
            throw new InvalidOperationException("Valid controller entry did not synchronize the player slider.");
        messageError = false;
        seedFocus = true;
        OpenFocusedGamepadKeyboard();
        gamepadKeyboard!.Text = "-2147483648";
        ConfirmGamepadText();
        if (seedText != "-2147483648") throw new InvalidOperationException("Controller signed seed failed.");
        seedText = "7241";
        saveNameFocus = true;
        OpenFocusedGamepadKeyboard();
        gamepadKeyboard!.Text = "River Chronicle";
        ConfirmGamepadText();
        if (saveName != "River Chronicle") throw new InvalidOperationException("Controller save-name entry failed.");
        hasCampaign = true;
        OpenScreen(Screen.World);
        if (!Input(Buttons.X, Buttons.RightShoulder).Keys.IsKeyDown(Keys.LeftShift))
            throw new InvalidOperationException("Controller cannot append a movement waypoint.");
        OpenBranches();
        float before = branchZoom;
        ApplyGamepadInput(new GamePadState(Vector2.Zero, new Vector2(1, 0), 0, 1, Array.Empty<Buttons>()), new KeyboardState(), physical, .2);
        if (branchZoom <= before) throw new InvalidOperationException("Controller atlas trigger zoom failed.");
        OpenProgression(false);
        before = researchZoom;
        gamepadRepeat = 0;
        ApplyGamepadInput(new GamePadState(Vector2.Zero, new Vector2(1, 0), 0, 1, Array.Empty<Buttons>()), new KeyboardState(), physical, .2);
        if (researchZoom <= before || researchPan == Vector2.Zero)
            throw new InvalidOperationException("Controller research pan/zoom failed.");
        OpenScreen(Screen.AdvancedSetup);
        setupPlayersFocus = true;
        OpenFocusedGamepadKeyboard();
        previousPad = Pad();
        ApplyGamepadInput(default, new KeyboardState(), physical, .016);
        if (gamepadActive || gamepadKeyboard is null || !messageError)
            throw new InvalidOperationException("Controller disconnection did not preserve the keyboard and report the loss.");
        var layout = Layout();
        Vector2 cancel = new Vector2(layout.Viewport.X, layout.Viewport.Y) + new Vector2(1050, 630) * layout.Scale;
        ApplyGamepadInput(default, new KeyboardState(), new MouseState((int)cancel.X, (int)cancel.Y, 360,
            ButtonState.Pressed, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released), .016);
        if (gamepadKeyboard is not null) throw new InvalidOperationException("Mouse cannot cancel text entry after controller loss.");
        messageError = false;
        setupPlayersFocus = true;
        OpenFocusedGamepadKeyboard();
        if (smokeView == "gamepad-help")
        {
            CloseGamepadOverlay();
            gamepadHelp = true;
        }
        previousPad = default;
        gamepadActive = false;
    }
}
