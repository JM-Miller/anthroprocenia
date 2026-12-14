using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private string saveName = "New Save";
    private bool saveNameFocus;
    private string? selectedSavePath;
    private (string Prompt, Action Execute)? fileConfirmation;

    private static bool ValidSaveName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 60 || name != name.Trim() ||
            name.EndsWith(".", StringComparison.Ordinal) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return false;
        string stem = name.Split('.')[0].ToUpperInvariant();
        return stem is not ("CON" or "PRN" or "AUX" or "NUL") &&
            !(stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) ||
                stem.StartsWith("LPT", StringComparison.Ordinal)) && stem[3] is >= '1' and <= '9');
    }

    private string NamedSavePath => Path.Combine(Path.GetDirectoryName(SaveGame.DefaultPath)!, "Archives", saveName + ".json");

    private void EditSaveName(KeyboardState keys)
    {
        if (!saveNameFocus) return;
        foreach (var key in keys.GetPressedKeys().Where(k => previousKeys.IsKeyUp(k)))
        {
            if (key == Keys.Back && saveName.Length > 0) saveName = saveName[..^1];
            else if (key == Keys.Enter) saveNameFocus = false;
            else if (saveName.Length < 60)
            {
                bool shift = keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift);
                if (key >= Keys.A && key <= Keys.Z && !keys.IsKeyDown(Keys.LeftControl) && !keys.IsKeyDown(Keys.RightControl))
                    saveName += (char)((shift ? 'A' : 'a') + key - Keys.A);
                else if (key >= Keys.D0 && key <= Keys.D9) saveName += (char)('0' + key - Keys.D0);
                else if (key == Keys.Space) saveName += " ";
                else if (key == Keys.OemMinus) saveName += shift ? "_" : "-";
            }
        }
        if (keys.IsKeyDown(Keys.LeftControl) && keys.IsKeyDown(Keys.A) && previousKeys.IsKeyUp(Keys.A)) saveName = "";
    }

    private void RequestFileAction(string prompt, Action execute)
    {
        StopAutoplay();
        fileConfirmation = (prompt, execute);
        confirmation = "FILE";
    }

    private void RequestSaveFile(string path)
    {
        if (!Live) { Act(CommandResult.Fail("Return to the current turn before saving.")); return; }
        if (File.Exists(path)) RequestFileAction($"OVERWRITE {Path.GetFileName(path)}?", () => SaveFile(path));
        else SaveFile(path);
    }

    private void SaveFile(string path)
    {
        if (!hasCampaign || !Live) { Act(CommandResult.Fail("Return to the current turn before saving.")); return; }
        try
        {
            SaveGame.Write(campaign, path);
            selectedSavePath = path;
            RefreshSaves();
            Act(CommandResult.Ok($"Saved {Path.GetFileName(path)}."));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        { Act(CommandResult.Fail($"Save failed: {error.Message}")); }
    }

    private void RequestLoadFile(string path)
    {
        if (hasCampaign) RequestFileAction($"LOAD {Path.GetFileName(path)}? UNSAVED CHANGES WILL BE LOST.", () => LoadFrom(path));
        else LoadFrom(path);
    }

    private void BuildSaveButtons()
    {
        bool saving = screen == Screen.Save;
        var viewport = new Rectangle(90, saving ? 330 : 238, 1034, saving ? 340 : 430);
        double offset = PaneScrollbar("saved-chronicles", VerticalScrollTrack(viewport), viewport,
            saves.Count == 0 ? 0 : (saves.Count - 1) * 75 + 54);
        foreach (var entry in saves.Select((slot, index) => (slot, index)))
        {
            var slot = entry.slot;
            var bounds = new Rectangle(90, viewport.Top + entry.index * 75 - ScrollPixels(offset), viewport.Width, 54);
            if (InScrollViewport(bounds, viewport))
                buttons.Add(new(bounds, $"{(selectedSavePath == slot.Path ? "> " : "")}{slot.Name}   /   {slot.Modified:g}",
                    () => selectedSavePath = slot.Path, Clip: viewport,
                    Description: $"{Path.GetFileName(slot.Path)}. Select this file, then choose {(saving ? "Save to overwrite it" : "Load to restore it")}."));
        }
        if (saving)
        {
            buttons.Add(new(new Rectangle(90, 238, 1034, 44), $"FILE NAME: {saveName}{(saveNameFocus ? " |" : "")}",
                () => saveNameFocus = !saveNameFocus, Description: "Type a file name without an extension. Ctrl+A clears it; Enter finishes editing."));
            buttons.Add(new(new Rectangle(530, 748, 310, 54), "SAVE AS", () =>
            {
                if (!ValidSaveName(saveName)) { Act(CommandResult.Fail("Enter a valid file name.")); return; }
                RequestSaveFile(NamedSavePath);
            }, hasCampaign && Live && ValidSaveName(saveName), Description: "Save the current turn as a named file. An existing file requires overwrite confirmation."));
            buttons.Add(new(new Rectangle(870, 748, 310, 54), "SAVE", () => RequestSaveFile(selectedSavePath!),
                hasCampaign && Live && selectedSavePath is not null &&
                    !selectedSavePath.EndsWith(".bak", StringComparison.OrdinalIgnoreCase),
                Description: "Overwrite the selected save after confirmation. The previous file is retained as a backup."));
        }
        else
            buttons.Add(new(new Rectangle(870, 748, 310, 54), "LOAD", () => RequestLoadFile(selectedSavePath!),
                selectedSavePath is not null, Description: "Load the selected file. Confirm before replacing an open campaign."));
        buttons.Add(new(new Rectangle(90, 748, 310, 54), "REFRESH", RefreshSaves,
            Description: "Refresh the list of saved files."));
    }

    private void DrawSaveScreen()
    {
        if (screen == Screen.Save)
            TextLines(90, 290, ["Select a file to overwrite, or enter a name and choose Save As."], 1);
        else if (saves.Count == 0) TextLines(90, 250, ["No saved files found."]);
        if (messageError) font.Wrapped(batch, message, 90, 690, 90, Red, 2);
    }

    private void Save(bool announce = true)
    {
        if (!Live)
        {
            Act(CommandResult.Fail("Return to the present before saving."));
            return;
        }

        try
        {
            SaveGame.Write(campaign, SaveGame.DefaultPath);
            RefreshSaves();
            // optionalAudio.PlayEffect(AudioCue.Save);
            if (announce)
                Act(CommandResult.Ok("Campaign saved in Local AppData / AnthroproceniaStandalone."));
        }
        catch (Exception error)when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Act(CommandResult.Fail($"Save failed: {error.Message}"));
        }
    }

    private void Load() => LoadFrom(SaveGame.DefaultPath);

    private void LoadFrom(string path)
    {
        try
        {
            var loaded = SaveGame.Read(path);
            StopAutoplay();
            campaign = loaded;
            historyIndex = -1;
            selectedUnit = loaded.State.Units.Where(u => u.Owner == 0).OrderByDescending(u => u.Kind).FirstOrDefault()?.Id;
            selectedCity = loaded.State.Settlements.FirstOrDefault(c => c.Owner == 0)?.Id;
            hasCampaign = true;
            pan = Vector2.Zero;
            zoom = 1;
            OpenScreen(Screen.World);
            FocusCompany();
            // optionalAudio.PlayEffect(AudioCue.Load);
            Act(CommandResult.Ok("The saved chronicle is restored."));
        }
        catch (Exception error)when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Act(CommandResult.Fail($"Load failed: {error.Message}"));
        }
    }

    private sealed record SaveSlot(string Path, string Name, DateTime Modified);

    private readonly List<SaveSlot> saves = [];

    private void RefreshSaves()
    {
        saves.Clear();
        try
        {
            var paths = new List<string>();
            if (File.Exists(SaveGame.DefaultPath))
                paths.Add(SaveGame.DefaultPath);
            if (File.Exists(SaveGame.DefaultPath + ".bak"))
                paths.Add(SaveGame.DefaultPath + ".bak");
            string directory = Path.Combine(Path.GetDirectoryName(SaveGame.DefaultPath)!, "Archives");
            if (Directory.Exists(directory))
                paths.AddRange(Directory.GetFiles(directory, "*.json"));
            foreach (string path in paths)
                saves.Add(new SaveSlot(path, path == SaveGame.DefaultPath ? "LATEST SAVE" : path.EndsWith(".bak", StringComparison.Ordinal) ? "PREVIOUS SAVE" : Path.GetFileNameWithoutExtension(path), File.GetLastWriteTime(path)));
            saves.Sort((a, b) => b.Modified.CompareTo(a.Modified));
        }
        catch (Exception error)when (error is IOException or UnauthorizedAccessException)
        {
            Act(CommandResult.Fail($"Cannot list saved files: {error.Message}"));
        }
    }

    private void Archive()
    {
        try
        {
            string path = Path.Combine(Path.GetDirectoryName(SaveGame.DefaultPath)!, "Archives", $"Chronicle-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}.json");
            SaveGame.Write(campaign, path);
            RefreshSaves();
            Act(CommandResult.Ok("A separate copy of the chronicle has been preserved."));
        }
        catch (Exception error)when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Act(CommandResult.Fail($"Archive failed: {error.Message}"));
        }
    }

    private void DrawSavePage()
    {
        DrawSaveScreen();
        font.Draw(batch, $"{saves.Count} PRESERVED CHRONICLES", 470, 766, Muted, 1);
    }
}
