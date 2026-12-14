using Anthro.Core;
using System.Globalization;
using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private sealed class GamepadKeyboard(string title, string text, bool numeric, bool signed, Action<string> apply)
    {
        public string Title { get; } = title;
        public string Text { get; set; } = text;
        public bool Numeric { get; } = numeric;
        public bool Signed { get; } = signed;
        public bool Uppercase { get; set; }
        public Action<string> Apply { get; } = apply;
    }
    private GamepadKeyboard? gamepadKeyboard;
    private string gamepadKeyboardError = "";
    private readonly List<Button> gamepadOverlayButtons = [];

    private void OpenFocusedGamepadKeyboard()
    {
        gamepadKeyboardError = "";
        if (setupPlayersFocus)
            gamepadKeyboard = new("PLAYER COUNT: 2 TO 2500", setupPlayerText, true, false, text =>
            {
                if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int count) || count is < 2 or > 2500)
                    throw new ArgumentException("Enter a whole-number player count from 2 to 2500.");
                SetSetupPlayers(count);
            });
        else if (seedFocus)
            gamepadKeyboard = new("WORLD SEED", seedText, true, true, text =>
            {
                if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                    throw new ArgumentException("Enter a whole-number seed within the signed 32-bit range.");
                seedText = text;
            });
        else if (saveNameFocus)
            gamepadKeyboard = new("SAVE FILE NAME", saveName, false, false, text =>
            {
                if (!ValidSaveName(text)) throw new ArgumentException("Enter a valid file name, up to 60 characters.");
                saveName = text;
            });
    }

    private void CloseGamepadOverlay()
    {
        gamepadKeyboard = null;
        gamepadHelp = false;
        setupPlayersFocus = seedFocus = saveNameFocus = false;
        setupPlayersSelectAll = false;
        gamepadKeyboardError = "";
    }

    private void ConfirmGamepadText()
    {
        var keyboard = gamepadKeyboard ?? throw new InvalidOperationException("No gamepad text entry is active.");
        try { keyboard.Apply(keyboard.Text); }
        catch (ArgumentException error)
        {
            gamepadKeyboardError = error.Message;
            Act(CommandResult.Fail(error.Message));
            return;
        }
        CloseGamepadOverlay();
        Act(CommandResult.Ok("Entry confirmed."));
    }

    private void BuildGamepadOverlayButtons()
    {
        gamepadOverlayButtons.Clear();
        void Add(int x, int y, int width, string caption, Action action) =>
            gamepadOverlayButtons.Add(new(new Rectangle(x, y, width, 42), caption, action));
        if (gamepadHelp)
        {
            if (hasCampaign)
            {
                Add(150, 610, 260, "ATLAS CONTROLS", () => mapChrome = !mapChrome);
                Add(430, 610, 260, "FIELD GUIDE", () => { CloseGamepadOverlay(); help = true; OpenScreen(Screen.World); });
            }
            Add(850, 675, 250, "CLOSE", CloseGamepadOverlay);
            return;
        }
        var keyboard = gamepadKeyboard;
        if (keyboard is null) return;
        string[] rows = keyboard.Numeric ? ["1234567890"] : ["1234567890", "qwertyuiop", "asdfghjkl", "zxcvbnm-_. "];
        for (int row = 0; row < rows.Length; row++)
            for (int column = 0; column < rows[row].Length; column++)
            {
                char letter = rows[row][column];
                string value = keyboard.Uppercase ? char.ToUpperInvariant(letter).ToString() : letter.ToString();
                Add(150 + column * 88, 330 + row * 52, 82, value == " " ? "SPACE" : value, () =>
                {
                    if (keyboard.Text.Length < (keyboard.Numeric ? 11 : 60)) keyboard.Text += value;
                    gamepadKeyboardError = "";
                });
            }
        if (keyboard.Signed) Add(150, 394, 150, "-", () => keyboard.Text = keyboard.Text.StartsWith("-", StringComparison.Ordinal) ?
            keyboard.Text[1..] : "-" + keyboard.Text);
        if (!keyboard.Numeric) Add(150, 548, 180, "CASE", () => keyboard.Uppercase = !keyboard.Uppercase);
        Add(350, 610, 180, "CLEAR", () => keyboard.Text = "");
        Add(550, 610, 220, "BACKSPACE", () => { if (keyboard.Text.Length > 0) keyboard.Text = keyboard.Text[..^1]; });
        Add(790, 610, 160, "CONFIRM", ConfirmGamepadText);
        Add(970, 610, 160, "CANCEL", CloseGamepadOverlay);
    }
}
