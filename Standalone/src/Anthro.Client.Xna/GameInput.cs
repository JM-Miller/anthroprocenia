using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{

    private void ConfirmChoice()
    {
        optionalAudio.PlayEffect(AudioCue.Confirm);
        switch (confirmation)
        {
            case "QUIT":
                Exit();
                break;
            case "MENU":
                OpenScreen(Screen.Title);
                break;
            case "DIPLOMACY":
                (diplomaticConfirmation ?? throw new InvalidOperationException("No diplomatic choice awaits confirmation.")).Execute();
                break;
            case "FILE":
                (fileConfirmation ?? throw new InvalidOperationException("No file action awaits confirmation.")).Execute();
                break;
            case "START":
                StartCampaign();
                break;
            default:
                throw new InvalidOperationException("No recognized choice awaits confirmation.");
        }
        ClearConfirmation();
    }

    private void ClearConfirmation()
    {
        confirmation = null;
        diplomaticConfirmation = null;
        fileConfirmation = null;
    }

    private void CancelChoice()
    {
        optionalAudio.PlayEffect(AudioCue.Cancel);
        ClearConfirmation();
    }

    private void HandleConfirmationInput(KeyboardState keys, bool left)
    {
        BuildConfirmationButtons();
        if (KeyPressed(keys, Keys.Y) || KeyPressed(keys, Keys.Enter))
            ConfirmChoice();
        else if (KeyPressed(keys, Keys.N) || KeyPressed(keys, Keys.Escape))
            CancelChoice();
        else if (left)
        {
            Vector2 point = UiPoint(menuSurface, mouse);
            buttons.FirstOrDefault(b => b.Enabled && b.Contains(point))?.Activate();
        }
    }

    private void HandleHelpInput(KeyboardState keys, bool left)
    {
        if (KeyPressed(keys, Keys.F1) || KeyPressed(keys, Keys.Escape) || left)
        {
            // optionalAudio.PlayEffect(AudioCue.Cancel);
            help = false;
        }
    }

    private void HandleSelectionInput(KeyboardState keys, MouseState current, GameTime gameTime, bool left, bool right)
    {
        Vector2 mapMouse = mouse;
        mouse = UiPoint(menuSurface, mouse);
        bool manipulating = IsActive && UpdateSettlementPanel(left, current.LeftButton == ButtonState.Pressed);
        BuildSelectionButtons();
        bool scrolling = !manipulating && IsActive && UpdateScrollbars(current, left);
        if (KeyPressed(keys, Keys.Escape))
            selectionPopup = false;
        if (KeyPressed(keys, Keys.F) && Live)
            ExecuteSelection(() => campaign.Found(0, selectedUnit ?? -1));
        if (KeyPressed(keys, Keys.F5))
            Save();
        if (KeyPressed(keys, Keys.F9))
            Load();
        if (KeyPressed(keys, Keys.Space) && Live)
        {
            selectionPopup = false;
            EndTurn();
        }

        if (left && !scrolling && !manipulating)
        {
            var button = buttons.FirstOrDefault(b => b.Contains(mouse));
            if (button is not null && button.Enabled)
            {
                optionalAudio.PlayEffect(AudioCue.Click);
                button.Activate();
            }
            else if (!SelectionContains(mouse))
                SelectAt(mapMouse);
        }

        bool overPanel = manipulating || SelectionContains(mouse);
        UpdateMovementGesture(current, mapMouse, !overPanel && MapArea.Contains(mapMouse), keys);
        mouse = mapMouse;
        if (IsActive)
            UpdateMapCamera(keys, current, gameTime, !scrolling && !overPanel);
    }

    private void HandleFrontendInput(KeyboardState keys, MouseState current, GameTime gameTime, bool left)
    {
        Vector2 mapMouse = mouse;
        mouse = UiPoint(menuSurface, mouse);
        BuildFrontendButtons();
        var page = Page(screen);
        bool scrolling = IsActive && (page.UpdateScrolling is null ? UpdateScrollbars(current, left) :
            page.UpdateScrolling(current, left, keys, gameTime.ElapsedGameTime.TotalSeconds));
        if (KeyPressed(keys, Keys.Escape))
        {
            if (screen == Screen.Title)
                confirmation = "QUIT";
            else if (screen == Screen.Pause)
                OpenScreen(Screen.World);
            else
                OpenScreen(FrontendBack);
        }

        if (IsActive && screen != Screen.World)
            Page(screen).EditInput?.Invoke(keys);
        if (left && !scrolling)
        {
            var button = buttons.FirstOrDefault(b => b.Contains(mouse));
            if (button is not null && button.Enabled)
            {
                optionalAudio.PlayEffect(AudioCue.Click);
                button.Activate();
            }
        }

        if (screen == Screen.Chronicle && chroniclePlaying)
        {
            chronicleClock += gameTime.ElapsedGameTime.TotalSeconds * chronicleSpeed;
            if (chronicleClock >= 1)
            {
                chronicleClock = 0;
                Browse(1);
                journalPage = 0;
                if (Live)
                    chroniclePlaying = false;
            }
        }

        mouse = mapMouse;
    }

    private void HandleWorldInput(KeyboardState keys, MouseState current, GameTime gameTime, bool left, bool right)
    {
        if (movementChoosingTarget)
        {
            UpdateMovementGesture(current, mouse, MapArea.Contains(mouse), keys);
            if (IsActive) UpdateMapCamera(keys, current, gameTime);
            hover = MapArea.Contains(mouse) ? Hit(mouse) : -1;
            return;
        }
        draggingScrollbar = null;
        BuildButtons();
        if (KeyPressed(keys, Keys.F1))
            help = true;
        if (KeyPressed(keys, Keys.Tab))
            mapChrome = !mapChrome;
        if (KeyPressed(keys, Keys.Escape))
        {
            if (placementCity is not null)
            {
                placementCity = placementQueueIndex = null;
                Act(CommandResult.Ok("Construction placement canceled."));
            }
            else
                OpenScreen(Screen.Pause);
        }

        if (KeyPressed(keys, Keys.N))
            OpenScreen(Screen.Setup);
        if (KeyPressed(keys, Keys.F5))
            Save();
        if (KeyPressed(keys, Keys.F9))
            Load();
        if (KeyPressed(keys, Keys.Space) && Live)
            EndTurn();
        if (KeyPressed(keys, Keys.OemOpenBrackets))
            Browse(-1);
        if (KeyPressed(keys, Keys.OemCloseBrackets))
            Browse(1);
        if (KeyPressed(keys, Keys.F) && Live)
            ExecuteSelection(() => campaign.Found(0, selectedUnit ?? -1));
        if (left)
        {
            var button = buttons.FirstOrDefault(b => b.Contains(UiPoint(hudSurface, mouse)));
            if (button is not null)
            {
                if (button.Enabled)
                {
                    optionalAudio.PlayEffect(AudioCue.Click);
                    button.Activate();
                }
            }
            else if (MapArea.Contains(mouse))
            {
                if (placementCity is not null)
                    ChooseConstructionPlacement(mouse);
                else
                    SelectAt(mouse);
            }
        }

        UpdateMovementGesture(current, mouse, MapArea.Contains(mouse), keys);

        if (IsActive)
            UpdateMapCamera(keys, current, gameTime);
        hover = MapArea.Contains(mouse) ? Hit(mouse) : -1;
    }

    private bool KeyPressed(KeyboardState keys, Keys key) => IsActive && keys.IsKeyDown(key) && previousKeys.IsKeyUp(key);

    protected override void Update(GameTime gameTime)
    {
        var keys = Keyboard.GetState();
        var current = Mouse.GetState();
        (keys, current) = ReadGamepadInput(keys, current, gameTime.ElapsedGameTime.TotalSeconds);
        var layout = Layout();
        mouse = new Vector2((current.X - layout.Viewport.X) / layout.Scale, (current.Y - layout.Viewport.Y) / layout.Scale);
        bool left = IsActive && current.LeftButton == ButtonState.Pressed && previousMouse.LeftButton == ButtonState.Released;
        bool right = IsActive && current.RightButton == ButtonState.Pressed && previousMouse.RightButton == ButtonState.Released;
        if (StartupSplashActive)
        {
            int previousScene = startupTimeline.Scene;
            if (left || KeyPressed(keys, Keys.Enter) || KeyPressed(keys, Keys.Space) || KeyPressed(keys, Keys.Escape))
            {
            // optionalAudio.PlayEffect(AudioCue.Confirm);
            }

            startupTimeline.Update(gameTime.ElapsedGameTime.TotalSeconds, left || KeyPressed(keys, Keys.Enter) || KeyPressed(keys, Keys.Space) || KeyPressed(keys, Keys.Escape));
            if (startupTimeline.Scene != previousScene)
            {
            // optionalAudio.PlayEffect(AudioCue.Reveal);
            }

            previousMouse = current;
            previousKeys = keys;
            base.Update(gameTime);
            return;
        }

        mapSeconds += gameTime.ElapsedGameTime.TotalSeconds;
        messageSeconds -= gameTime.ElapsedGameTime.TotalSeconds;
        AdvanceScrollbars(gameTime.ElapsedGameTime.TotalSeconds);
        AdvanceUiAnimations(gameTime.ElapsedGameTime.TotalSeconds);
        UpdateTownscapeApproach(gameTime.ElapsedGameTime.TotalSeconds);
        if (confirmation is not null)
        {
            HandleConfirmationInput(keys, left);
        }
        else if (help)
        {
            HandleHelpInput(keys, left);
        }
        else if (selectionPopup && screen == Screen.World)
        {
            HandleSelectionInput(keys, current, gameTime, left, right);
        }
        else if (screen != Screen.World)
        {
            HandleFrontendInput(keys, current, gameTime, left);
        }
        else
        {
            HandleWorldInput(keys, current, gameTime, left, right);
        }

        int turnBeforeAutoplay = campaign.State.Turn;
        if (aiAutoplay)
        {
            if (screen != Screen.World || !Live || help || confirmation is not null || selectionPopup || campaign.State.Winner is not null || campaign.State.AwaitingCivilization)
                StopAutoplay();
            else
            {
                autoplayClock += gameTime.ElapsedGameTime.TotalSeconds;
                if (autoplayClock >= 1)
                {
                    autoplayClock = 0;
                    EndTurn();
                }
            }
        }

        previousMouse = current;
        previousKeys = keys;
        UpdateSmokeAutoplay(gameTime, turnBeforeAutoplay);
        UpdateOptionalAudio();
        base.Update(gameTime);
    }

    private MouseState previousMouse;

    private KeyboardState previousKeys;

    private Vector2 mouse;
}
