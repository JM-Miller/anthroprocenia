using System.Text.Json;
using System.Text.Json.Serialization;
using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{

    private sealed class ClientSettings
    {
        public bool AutoSave { get; set; } = true;
        public bool Fullscreen { get; set; }
        public bool VSync { get; set; } = true;
        public bool ShowGrid { get; set; } = true;
        public bool DetailGrid { get; set; } = true;
        public bool HighContrast { get; set; }
        public bool FieldGuide { get; set; }
        public Dictionary<string, bool> MapLayers { get; set; } = [];
    }

    private ClientSettings settings = new();

    private static string SettingsPath => Path.Combine(Path.GetDirectoryName(SaveGame.DefaultPath)!, "settings.json");

    private static readonly JsonSerializerOptions SettingsJson = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    private void ReadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return;
            if (new FileInfo(SettingsPath).Length > 4096)
                throw new InvalidDataException("Settings file is too large.");
            var loaded = JsonSerializer.Deserialize<ClientSettings>(File.ReadAllText(SettingsPath), SettingsJson) ?? throw new InvalidDataException("Settings file is empty.");
            if (loaded.MapLayers is not null && loaded.MapLayers.Remove("fog"))
                Console.WriteLine("[Settings] Fog of war is now chosen per chronicle in advanced new-game options.");
            if (loaded.MapLayers is null || loaded.MapLayers.Keys.Any(key => !MapLayers.Any(layer => layer.Key == key)))
                throw new InvalidDataException("Unknown map visibility settings.");
            settings = loaded;
            ApplySettings();
        }
        catch (Exception error)when (error is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            Act(CommandResult.Fail($"Cannot read settings: {error.Message}"));
        }
    }

    private void ApplySettings()
    {
        graphics.HardwareModeSwitch = false;
        graphics.IsFullScreen = settings.Fullscreen;
        graphics.SynchronizeWithVerticalRetrace = settings.VSync;
        graphics.ApplyChanges();
        font.HighContrast = settings.HighContrast;
    }

    private void ChangeSetting(Action change)
    {
        change();
        // optionalAudio.PlayEffect(AudioCue.Toggle);
        ApplySettings();
        PersistSettings();
    }

    private void PersistSettings()
    {
        string temporary = SettingsPath + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, SettingsJson));
            File.Move(temporary, SettingsPath, true);
            Act(CommandResult.Ok("Your preferences have been inscribed."));
        }
        catch (Exception error)when (error is IOException or UnauthorizedAccessException)
        {
            Act(CommandResult.Fail($"Settings are active but could not be saved: {error.Message}"));
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private void BuildOptionsPage()
    {
        string Mark(bool value) => value ? "ON" : "OFF";
        AddFrontendButton(90, 242, 500, $"AUTOSAVE EACH TURN: {Mark(settings.AutoSave)}", () => ChangeSetting(() => settings.AutoSave = !settings.AutoSave), description: "Toggle automatic preservation of the latest chronicle after each turn. Separate archives are never replaced by autosave.");
        AddFrontendButton(90, 310, 500, $"FULLSCREEN: {Mark(settings.Fullscreen)}", () => ChangeSetting(() => settings.Fullscreen = !settings.Fullscreen), description: "Switch between the resizable window and a borderless fullscreen view. Your display choice is remembered.");
        AddFrontendButton(90, 378, 500, $"VERTICAL SYNC: {Mark(settings.VSync)}", () => ChangeSetting(() => settings.VSync = !settings.VSync), description: "Synchronize drawing with the display's refresh to reduce tearing, or turn synchronization off.");
        AddFrontendButton(90, 446, 500, $"HEX GRID: {Mark(settings.ShowGrid)}", () => ChangeSetting(() => settings.ShowGrid = !settings.ShowGrid), description: "Toggle the atlas hex grid to judge tile boundaries and adjacent moves without changing terrain or movement costs.");
        AddFrontendButton(90, 514, 500, $"HIGH-CONTRAST LETTERING: {Mark(settings.HighContrast)}", () => ChangeSetting(() => settings.HighContrast = !settings.HighContrast), description: "Brighten pale handwriting for stronger contrast against the glass panels. The handwritten typefaces remain unchanged.");
        AddFrontendButton(90, 582, 500, $"FIELD GUIDE ON NEW CHRONICLES: {Mark(settings.FieldGuide)}", () => ChangeSetting(() => settings.FieldGuide = !settings.FieldGuide), description: "Choose whether the field guide opens automatically when a new chronicle begins. F1 can open it later.");
    }

    private void DrawOptionsPage()
    {
        TextLines(650, 255, ["Preferences take effect immediately and are retained.", "Resize the window to choose its dimensions.", "Fullscreen uses a borderless presentation.", "", "CONTROLS", "Left click: select. Right click: march or attack.", "Middle drag: pan. Wheel: zoom. Home: whole atlas.", "Space: end turn. F: found. F5 / F9: save / load.", "[ and ]: history. F1: field guide. Escape: council.", "", "Your preferences accompany each new journey."], 1);
    }
}
