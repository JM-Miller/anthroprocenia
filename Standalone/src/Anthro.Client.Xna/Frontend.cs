using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private enum Screen { Title, Setup, World, Pause, Load, Options, Guide, Content, Legends, Credits, Civilizations, EraChoice, Trees, Policies, Layers, Chronicle, Diplomacy, Lineage, Oaths }
    private sealed class ClientSettings
    {
        public bool AutoSave { get; set; } = true;
        public bool Fullscreen { get; set; }
        public bool VSync { get; set; } = true;
        public bool ShowGrid { get; set; }
        public bool DetailGrid { get; set; } = true;
        public bool HighContrast { get; set; }
        public bool FieldGuide { get; set; }
        public Dictionary<string, bool> MapLayers { get; set; } = [];
    }

    private sealed record SaveSlot(string Path, string Name, DateTime Modified);
    private Screen screen = Screen.Title, frontendReturn = Screen.Title;
    private ClientSettings settings = new();
    private readonly List<SaveSlot> saves = [];
    private bool hasCampaign, seedFocus, guidedStart;
    private MapKind setupMap = MapKind.Earthlike;
    private int setupSize = 1, setupEra, setupCivilization;
    private string seedText = "7241";
    private static readonly (int Width, int Height, string Name)[] Sizes =
        [(128, 128, "SMALL"), (192, 128, "STANDARD"), (249, 249, "LARGE")];
    private static string SettingsPath => Path.Combine(Path.GetDirectoryName(SaveGame.DefaultPath)!, "settings.json");
    private static readonly JsonSerializerOptions SettingsJson = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    private static string MapName(MapKind kind) => kind switch
    {
        MapKind.ColossalEarth => "Half-Scale", MapKind.FullScaleEarth => "Full Scale",
        MapKind.Earthlike => "Earthlike", _ => "First Chronicle"
    };

    private void OpenScreen(Screen target)
    {
        StopAutoplay();
        if (target == Screen.World && hasCampaign && campaign.State.AwaitingCivilization)
        {
            setupEra = campaign.State.Era;
            setupCivilization = 0;
            ResetScroll("civilizations");
            target = Screen.EraChoice;
        }
        Screen previousScreen = screen;
        if (screen is Screen.Title or Screen.Pause or Screen.World) frontendReturn = screen;
        screen = target;
        if (previousScreen != target)
        {
            // PlayOptionalUiTransition(previousScreen, target);
        }
        EndScrollbarDrag();
        chroniclePlaying = false;
        selectionPopup = false;
        seedFocus = false;
        if (target == Screen.Setup) guidedStart = false;
        if (target is Screen.Load or Screen.Title) RefreshSaves();
    }

    private void RequestStart(bool tutorial = false)
    {
        guidedStart = tutorial;
        if (!tutorial && !int.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
        {
            Act(CommandResult.Fail("Enter a whole-number seed between -2147483648 and 2147483647."));
            return;
        }
        if (hasCampaign) confirmation = "START";
        else StartCampaign();
    }

    private void StartCampaign()
    {
        int seed = guidedStart ? 7241 : int.Parse(seedText, CultureInfo.InvariantCulture);
        var size = Sizes[setupSize];
        try
        {
            campaign = Campaign.Create(seed, guidedStart ? MapKind.Earthlike : setupMap,
                guidedStart ? 128 : size.Width, guidedStart ? 128 : size.Height,
                guidedStart ? 0 : setupEra, guidedStart ? null : SelectedCivilization.Id, players: 300);
        }
        catch (Exception error) when (error is ArgumentException or InvalidDataException)
        {
            Act(CommandResult.Fail($"This chronicle cannot begin: {error.Message}"));
            return;
        }
        selectedUnit = campaign.State.Units.First(u => u.Owner == 0 && u.Kind == UnitKind.Founder).Id;
        selectedCity = null;
        historyIndex = -1;
        zoom = 1;
        pan = Vector2.Zero;
        hasCampaign = true;
        help = guidedStart || settings.FieldGuide;
        OpenScreen(Screen.World);
        FocusCompany();
        // optionalAudio.PlayEffect(AudioCue.Reveal);
        Act(CommandResult.Ok("A new chronicle begins. Earlier saves remain until you save or end a turn."));
    }
    private CivilizationDefinition SelectedCivilization => CivilizationCatalog.Eras[setupEra].Civilizations[setupCivilization];

    private void AcceptCivilization()
    {
        // optionalAudio.PlayEffect(AudioCue.Confirm);
        if (screen == Screen.EraChoice)
        {
            Act(campaign.ChooseCivilization(0, SelectedCivilization.Id));
            if (messageError) return;
            OpenScreen(Screen.World);
            if (settings.AutoSave && !smokeTest) Save(false);
        }
        else OpenScreen(Screen.Setup);
    }

    private void EditSeed(KeyboardState keys)
    {
        if (!seedFocus) return;
        string previousText = seedText;
        foreach (var key in keys.GetPressedKeys().Where(k => previousKeys.IsKeyUp(k)))
        {
            if (key == Keys.Back && seedText.Length > 0) seedText = seedText[..^1];
            else if (key is Keys.OemMinus or Keys.Subtract && seedText.Length == 0) seedText = "-";
            else if (key >= Keys.D0 && key <= Keys.D9 && seedText.Length < 11)
                seedText += (char)('0' + (key - Keys.D0));
            else if (key >= Keys.NumPad0 && key <= Keys.NumPad9 && seedText.Length < 11)
                seedText += (char)('0' + (key - Keys.NumPad0));
            else if (key == Keys.Enter) seedFocus = false;
        }
        if (keys.IsKeyDown(Keys.LeftControl) && keys.IsKeyDown(Keys.A) && previousKeys.IsKeyUp(Keys.A))
            seedText = "";
        if (seedText != previousText)
        {
            // optionalAudio.PlayEffect(AudioCue.Input);
        }
    }

    private void RefreshSaves()
    {
        saves.Clear();
        try
        {
            var paths = new List<string>();
            if (File.Exists(SaveGame.DefaultPath)) paths.Add(SaveGame.DefaultPath);
            if (File.Exists(SaveGame.DefaultPath + ".bak")) paths.Add(SaveGame.DefaultPath + ".bak");
            string directory = Path.Combine(Path.GetDirectoryName(SaveGame.DefaultPath)!, "Archives");
            if (Directory.Exists(directory)) paths.AddRange(Directory.GetFiles(directory, "*.json"));
            foreach (string path in paths)
                saves.Add(new SaveSlot(path, path == SaveGame.DefaultPath ? "LATEST CAMPAIGN" :
                    path.EndsWith(".bak", StringComparison.Ordinal) ? "PREVIOUS CAMPAIGN" : Path.GetFileNameWithoutExtension(path),
                    File.GetLastWriteTime(path)));
            saves.Sort((a, b) => b.Modified.CompareTo(a.Modified));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { Act(CommandResult.Fail($"Cannot list chronicles: {error.Message}")); }
    }

    private void Archive()
    {
        try
        {
            string path = Path.Combine(Path.GetDirectoryName(SaveGame.DefaultPath)!, "Archives",
                $"Chronicle-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}.json");
            SaveGame.Write(campaign, path);
            RefreshSaves();
            Act(CommandResult.Ok("A separate copy of the chronicle has been preserved."));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        { Act(CommandResult.Fail($"Archive failed: {error.Message}")); }
    }

    private void ReadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return;
            if (new FileInfo(SettingsPath).Length > 4096) throw new InvalidDataException("Settings file is too large.");
            var loaded = JsonSerializer.Deserialize<ClientSettings>(File.ReadAllText(SettingsPath), SettingsJson)
                ?? throw new InvalidDataException("Settings file is empty.");
            if (loaded.MapLayers is null || loaded.MapLayers.Keys.Any(key => !MapLayers.Any(layer => layer.Key == key)))
                throw new InvalidDataException("Unknown map visibility settings.");
            settings = loaded;
            ApplySettings();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        { Act(CommandResult.Fail($"Cannot read settings: {error.Message}")); }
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

    private void SelectSetupMap(MapKind kind)
    {
        if (setupMap == kind) return;
        setupMap = kind;
        // optionalAudio.PlayEffect(AudioCue.Select);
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
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { Act(CommandResult.Fail($"Settings are active but could not be saved: {error.Message}")); }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private void BuildFrontendButtons()
    {
        buttons.Clear();
        scrollbars.Clear();
        void Add(int x, int y, int width, string text, Action action, bool enabled = true, int height = 44,
            string description = "") =>
            buttons.Add(new Button(new Rectangle(x, y, width, height), text, action, enabled, Description: description));
        if (screen == Screen.Title)
        {
            Add(86, 222, 372, "RESUME", () => { if (hasCampaign) OpenScreen(Screen.World); else Load(); },
                hasCampaign || File.Exists(SaveGame.DefaultPath));
            Add(86, 278, 372, "NEW GAME", () => OpenScreen(Screen.Setup));
            Add(86, 334, 372, "LOAD GAME", () => OpenScreen(Screen.Load), saves.Count > 0);
            Add(86, 390, 372, "TUTORIAL / FIELD GUIDE", () => OpenScreen(Screen.Guide));
            Add(86, 446, 372, "LEGENDS / CHRONICLES", () => OpenScreen(Screen.Legends));
            Add(86, 502, 372, "OPTIONS", () => OpenScreen(Screen.Options));
            Add(86, 558, 372, "ADDITIONAL CONTENT", () => OpenScreen(Screen.Content));
            Add(86, 614, 372, "CREDITS", () => OpenScreen(Screen.Credits));
            Add(86, 700, 372, "EXIT TO DESKTOP", () => confirmation = "QUIT");
        }
        else if (screen == Screen.Setup)
        {
            Add(90, 236, 428, (setupMap == MapKind.Earthlike ? "> " : "") + "EARTHLIKE",
                () => SelectSetupMap(MapKind.Earthlike), height: 52);
            Add(90, 300, 428, (setupMap == MapKind.ColossalEarth ? "> " : "") + "HALF-SCALE",
                () => SelectSetupMap(MapKind.ColossalEarth), height: 52);
            Add(90, 364, 428, (setupMap == MapKind.FullScaleEarth ? "> " : "") + "FULL SCALE",
                () => SelectSetupMap(MapKind.FullScaleEarth), height: 52);
            Add(90, 446, 428, setupMap is MapKind.ColossalEarth or MapKind.FullScaleEarth ?
                setupMap == MapKind.FullScaleEarth ? "FIXED SIZE: 249 x 249" : "FIXED SIZE: 128 x 128" :
                $"SIZE: {Sizes[setupSize].Name}  {Sizes[setupSize].Width} x {Sizes[setupSize].Height}",
                () =>
                {
                    setupSize = (setupSize + 1) % Sizes.Length;
                    // optionalAudio.PlayEffect(AudioCue.Select);
                }, setupMap == MapKind.Earthlike, description:
                    "Cycle the size of an Earthlike world. Larger charts leave more land and distance between the same number of starting peoples.");
            Add(90, 514, 428, $"SEED: {seedText}{(seedFocus ? " |" : "")}", () => seedFocus = !seedFocus,
                description: "Click to edit the numbered seed for the opening conditions. Ctrl+A clears it; Enter finishes editing. A fixed Earth chart keeps its geography regardless of this number.");
            Add(320, 566, 198, "RANDOM SEED", () =>
            {
                string next = Random.Shared.Next().ToString(CultureInfo.InvariantCulture);
                if (seedText == next) return;
                seedText = next;
                // optionalAudio.PlayEffect(AudioCue.Input);
            }, height: 32);
            Add(90, 610, 428, CivilizationCatalog.Eras[setupEra].Name, () =>
            {
                setupEra = (setupEra + 1) % CivilizationCatalog.Eras.Count;
                setupCivilization = 0;
                ResetScroll("civilizations");
                // optionalAudio.PlayEffect(AudioCue.Select);
            }, description: $"Cycle the new chronicle's starting era, currently {CivilizationCatalog.Eras[setupEra].Name}. Changing era resets the highlighted people; it does not change an existing chronicle.");
            Add(90, 670, 428, SelectedCivilization.Name, () => OpenScreen(Screen.Civilizations),
                description: $"Browse the peoples available in {CivilizationCatalog.Eras[setupEra].Name}, inspect their gifts, and choose who will begin your new chronicle.");
            Add(870, 748, 310, "BEGIN CHRONICLE", () => RequestStart(),
                int.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out _), 54);
        }
        else if (screen == Screen.Pause)
        {
            Add(90, 235, 428, "RETURN TO THE CHRONICLE", () => OpenScreen(Screen.World));
            Add(90, 295, 428, "SAVE GAME", () => Save(), Live);
            Add(90, 355, 428, "ARCHIVE A SEPARATE COPY", Archive, Live);
            Add(90, 415, 428, "LOAD GAME", () => OpenScreen(Screen.Load), saves.Count > 0);
            Add(90, 475, 428, "NEW GAME", () => OpenScreen(Screen.Setup));
            Add(90, 535, 428, "OPTIONS", () => OpenScreen(Screen.Options));
            Add(90, 595, 428, "FIELD GUIDE", () => OpenScreen(Screen.Guide));
            Add(600, 595, 280, "WORLD CHRONICLE", () => OpenScreen(Screen.Chronicle));
            Add(900, 595, 280, "DIPLOMATIC COUNCILS", () => OpenScreen(Screen.Diplomacy));
            Add(600, 655, 280, "BRANCHING TREES", () => OpenProgression(false), Live);
            Add(900, 655, 280, "GOVERNMENT / POLICIES", () => OpenProgression(true), Live);
            Add(90, 655, 428, "MAIN MENU", () => confirmation = "MENU");
            Add(90, 735, 428, "EXIT TO DESKTOP", () => confirmation = "QUIT");
        }
        else if (screen == Screen.Load)
        {
            var viewport = new Rectangle(90, 238, 1034, 430);
            double offset = PaneScrollbar("saved-chronicles", VerticalScrollTrack(viewport),
                viewport, saves.Count == 0 ? 0 : (saves.Count - 1) * 75 + 54);
            for (int i = 0; i < saves.Count; i++)
            {
                var slot = saves[i];
                var bounds = new Rectangle(90, 238 + i * 75 - ScrollPixels(offset), viewport.Width, 54);
                if (InScrollViewport(bounds, viewport))
                    buttons.Add(new(bounds, $"{slot.Name}   /   {slot.Modified:g}",
                        () => LoadFrom(slot.Path), Clip: viewport,
                        Description: $"Restore {slot.Name}, preserved {slot.Modified:g}. This replaces the open world with its saved turn, so preserve any current orders you wish to keep first."));
            }
        }
        else if (screen == Screen.Options)
        {
            string Mark(bool value) => value ? "ON" : "OFF";
            Add(90, 242, 500, $"AUTOSAVE EACH TURN: {Mark(settings.AutoSave)}",
                () => ChangeSetting(() => settings.AutoSave = !settings.AutoSave),
                description: "Toggle automatic preservation of the latest chronicle after each turn. Separate archives are never replaced by autosave.");
            Add(90, 310, 500, $"FULLSCREEN: {Mark(settings.Fullscreen)}",
                () => ChangeSetting(() => settings.Fullscreen = !settings.Fullscreen),
                description: "Switch between the resizable window and a borderless fullscreen view. Your display choice is remembered.");
            Add(90, 378, 500, $"VERTICAL SYNC: {Mark(settings.VSync)}",
                () => ChangeSetting(() => settings.VSync = !settings.VSync),
                description: "Synchronize drawing with the display's refresh to reduce tearing, or turn synchronization off.");
            Add(90, 446, 500, $"HEX GRID: {Mark(settings.ShowGrid)}",
                () => ChangeSetting(() => settings.ShowGrid = !settings.ShowGrid),
                description: "Toggle the atlas hex grid to judge tile boundaries and adjacent moves without changing terrain or movement costs.");
            Add(90, 514, 500, $"HIGH-CONTRAST LETTERING: {Mark(settings.HighContrast)}",
                () => ChangeSetting(() => settings.HighContrast = !settings.HighContrast),
                description: "Brighten pale handwriting for stronger contrast against the glass panels. The handwritten typefaces remain unchanged.");
            Add(90, 582, 500, $"FIELD GUIDE ON NEW CHRONICLES: {Mark(settings.FieldGuide)}",
                () => ChangeSetting(() => settings.FieldGuide = !settings.FieldGuide),
                description: "Choose whether the field guide opens automatically when a new chronicle begins. F1 can open it later.");
        }
        else if (screen == Screen.Guide)
        {
            Add(720, 748, 460, "BEGIN GUIDED CHRONICLE", () => RequestStart(true), height: 54);
        }
        else if (screen is Screen.Civilizations or Screen.EraChoice)
        {
            var civilizations = CivilizationCatalog.Eras[setupEra].Civilizations;
            var viewport = new Rectangle(90, 238, 424, 450);
            double offset = PaneScrollbar("civilizations", VerticalScrollTrack(viewport),
                viewport, civilizations.Count == 0 ? 0 : (civilizations.Count - 1) * 58 + 44);
            for (int i = 0; i < civilizations.Count; i++)
            {
                int index = i;
                var bounds = new Rectangle(90, 238 + i * 58 - ScrollPixels(offset), viewport.Width, 44);
                if (InScrollViewport(bounds, viewport))
                    buttons.Add(new(bounds, (index == setupCivilization ? "> " : "") + civilizations[index].Name,
                        () =>
                        {
                            if (setupCivilization == index) return;
                            setupCivilization = index;
                            // optionalAudio.PlayEffect(AudioCue.Select);
                        }, Clip: viewport, Description:
                            $"Inspect {civilizations[index].Name}: {civilizations[index].AbilityName}. " +
                            $"{Campaign.DescribeBonus(civilizations[index].Ability)}. This only highlights the people and shows their gifts; confirm below to adopt them."));
            }
            Add(760, 748, 420, screen == Screen.EraChoice ? "CARRY THE CHRONICLE FORWARD" : "CHOOSE CIVILIZATION",
                AcceptCivilization, height: 54);
            if (screen == Screen.EraChoice) Add(90, 748, 310, "COUNCIL MENU", () => OpenScreen(Screen.Pause), height: 54);
        }
        else if (screen is Screen.Trees or Screen.Policies) BuildProgressionButtons(screen == Screen.Policies);
        else if (screen == Screen.Lineage) BuildLineageButtons();
        else if (screen is Screen.Layers or Screen.Chronicle or Screen.Diplomacy or Screen.Oaths) BuildMapMenuButtons();
        if (screen is not (Screen.Title or Screen.Pause or Screen.EraChoice))
            Add(90, 748, 310, "BACK", () => OpenScreen(screen == Screen.Civilizations ? Screen.Setup :
                screen == Screen.Lineage ? Screen.Trees : screen == Screen.Oaths ? Screen.Diplomacy : frontendReturn), height: 54);
    }

    private void DrawFrontend()
    {
        if (!MapOverlay)
        {
        GlassPanel(new Rectangle(24, 20, 1232, 124));
        Icon("aurelian", new Rectangle(54, 40, 74, 74), Light);
        font.Draw(batch, "Anthroprocenia", 148, 57, Parchment, 3);
        font.Draw(batch, "FROM THE FIRST EMBER TO THE LAST CHRONICLE", 149, 98, Gold, 1);
        Line(new Vector2(54, 136), new Vector2(1226, 136), Gold * .7f, 2);
        }
        BuildFrontendButtons();
        if (screen == Screen.Title)
        {
            PanelBox(new Rectangle(54, 170, 436, 644), "THE CHRONICLES AWAIT");
            PanelBox(new Rectangle(550, 210, 674, 552), "A WORLD TO REMEMBER");
            Icon("world", new Rectangle(778, 278, 220, 220), Light);
            Hex(new Vector2(888, 388), 146, Gold * .25f, 2);
            TextLines(586, 545, [
                "Raise your first banners. Shape the lands around you.",
                "Let every settlement, discovery and struggle",
                "leave its mark upon the scroll of history.",
                "",
                "ATLAS: HALF-SCALE / FULL SCALE / EARTHLIKE",
                "NINE ERAS  /  PEOPLES AND THEIR INHERITANCE"
            ]);
        }
        else
        {
            PanelBox(new Rectangle(54, 170, 1172, 654), screen switch
            {
                Screen.Setup => "NEW GAME - CHOOSE YOUR WORLD", Screen.Pause => "THE COUNCIL AT REST",
                Screen.Load => "RESTORE A CHRONICLE", Screen.Options => "THE SCRIBE'S PREFERENCES",
                Screen.Guide => "THE FIRST CHRONICLE - FIELD GUIDE", Screen.Content => "ADDITIONAL CONTENT - THE COLLECTION",
                Screen.Legends => "LEGENDS AND CHRONICLES", Screen.Civilizations => "CHOOSE YOUR PEOPLE",
                Screen.EraChoice => "A NEW ERA - CHOOSE YOUR SUCCESSORS", Screen.Trees => "THE BRANCHES OF KNOWLEDGE",
                Screen.Oaths => "NEGOTIATE TERMS",
                Screen.Policies => "GOVERNMENT AND POLICIES", Screen.Layers => "SEALS OF THE ATLAS",
                Screen.Chronicle => "THE WORLD CHRONICLE", Screen.Diplomacy => "COUNCILS BETWEEN PEOPLES",
                Screen.Lineage => "THE THREADS OF PEOPLES",
                _ => "THE HANDS BEHIND THE SCROLL"
            });
            switch (screen)
            {
                case Screen.Layers:
                case Screen.Chronicle:
                case Screen.Diplomacy:
                case Screen.Oaths:
                    DrawMapMenu();
                    break;
                case Screen.Setup:
                    Icon("world", new Rectangle(840, 240, 150, 150), Light);
                    TextLines(580, 420, setupMap is MapKind.ColossalEarth or MapKind.FullScaleEarth ? [
                        MapName(setupMap).ToUpperInvariant(),
                        "The familiar continents in the Gall-Peters projection.",
                        setupMap == MapKind.FullScaleEarth ? "249 x 249 hexes. North lies at the top." : "128 x 128 hexes. North lies at the top.",
                        "Geographic coastlines, lakes and rivers adorn the tiles.",
                        "300 peoples begin with Founders and companies.",
                        "The seed does not alter this fixed geography."
                    ] : [
                        "EARTHLIKE",
                        "Familiar continental forms in the Gall-Peters projection.",
                        "The seed shapes coastlines, forests and highlands.",
                        "Ocean channels divide the Old World and New World.",
                        "Choose Small, Standard or Large to set the scale.",
                        "300 peoples begin with Founders and companies."
                    ]);
                    TextLines(90, 578, ["Click to type; Ctrl+A clears."], 1);
                    TextLines(580, 660, [SelectedCivilization.Name, "300 players  /  Conquest  /  Inherited traditions"], 1);
                    break;
                case Screen.Pause:
                    Icon("chronicle", new Rectangle(810, 245, 180, 180), Light);
                    TextLines(600, 475, [
                        $"{MapName(View.Map)}  /  {View.Width} x {View.Height}",
                        $"Turn {campaign.State.Turn}  /  {campaign.State.Date}",
                        "Save before departing to preserve your latest orders.",
                        "An archive is a separate, named copy.",
                        "Escape returns to the present page."
                    ]);
                    break;
                case Screen.Options:
                    TextLines(650, 255, [
                        "Preferences take effect immediately and are retained.",
                        "Resize the window to choose its dimensions.",
                        "Fullscreen uses a borderless presentation.",
                        "",
                        "CONTROLS",
                        "Left click: select. Right click: march or attack.",
                        "Middle drag: pan. Wheel: zoom. Home: whole atlas.",
                        "Space: end turn. F: found. F5 / F9: save / load.",
                        "[ and ]: history. F1: field guide. Escape: council.",
                        "",
                        "Your preferences accompany each new journey."
                    ], 1);
                    break;
                case Screen.Load:
                    if (saves.Count == 0) TextLines(90, 250, ["No preserved chronicles have been found."]);
                    font.Draw(batch, $"{saves.Count} PRESERVED CHRONICLES", 470, 766, Muted, 1);
                    break;
                case Screen.Guide:
                    TextLines(90, 240, [
                        "You lead the gold Aurelian League. The teal Verdant Union is your rival.",
                        "Select a company with the left button; right-click an adjacent land hex to march or fight.",
                        "Select your settlement to recruit Guards or Founders, raise a Granary or build a Market.",
                        "Commissioning spends gold to complete its chosen work. Unrest forbids purchases.",
                        "Founders establish new holds at least three hexes apart. Each people may have three.",
                        "End the turn to gather food, gold, knowledge and work. The other 299 peoples issue orders.",
                        "Forests, hills, mountains, jungles and marshes cost two movement. Water cannot be crossed.",
                        "Companies beginning on a road gain one movement. Friendly settlements heal their companies.",
                        "Capture all enemy settlements to prevail. Browse earlier turns with [ and ].",
                        "The guided chronicle begins on Earthlike with Founders, not pre-founded settlements.",
                        "",
                        "Press F1 during a chronicle for the complete field controls."
                    ]);
                    break;
                case Screen.Content:
                    Icon("world", new Rectangle(985, 245, 140, 140), Light);
                    TextLines(90, 245, [
                        "THE INSTALLED COLLECTION",
                        "Half-Scale: 128 x 128 atlas. Full Scale: 249 x 249 atlas.",
                        "Both use geographic coast/lake/river linework from public-domain Natural Earth.",
                        "All charts use the Gall-Peters equal-area projection.",
                        "Earthlike: seeded continental generation in three sizes.",
                        "New chronicles: 300 active peoples, beginning with a Founder and Guard each.",
                        "",
                        "Sixteen original engraved symbols. Kalam handwriting and Uncial Antiqua headings.",
                        "A world of coastlines, cultures and remembered journeys awaits.",
                        "",
                        "Follow the branches of knowledge and the inheritance of peoples.",
                        "Preserve your journeys as separate chronicles.",
                        "The hands behind this collection are named in the credits."
                    ]);
                    break;
                case Screen.Legends:
                    Icon("chronicle", new Rectangle(985, 245, 140, 140), Light);
                    TextLines(90, 245, hasCampaign ? [
                        "THE CURRENT CHRONICLE",
                        $"{MapName(campaign.State.Map)}  /  Turn {campaign.State.Turn}",
                        $"{campaign.State.Nations[0].Name}: {campaign.State.Settlements.Count(c => c.Owner == 0)} holds",
                        $"Unlocks recorded: {campaign.State.Nations[0].Unlocks.Count}",
                        $"Gold in the treasury: {campaign.State.Nations[0].Gold}",
                        $"Retained turn records: {campaign.History.Count}",
                        "", "SEPARATE ARCHIVES",
                        $"{saves.Count(s => s.Path.Contains("Archives"))} preserved chronicles await in the library.",
                        "Return to a chronicle to explore its recorded seasons.",
                        "Every chronicle carries its own inheritance."
                    ] : [
                        "THE FIRST PAGE AWAITS",
                        "Begin or restore a chronicle to view its record here.",
                        "Separate archives are kept through the council's archive command.",
                        "Every chronicle carries its own inheritance."
                    ]);
                    break;
                case Screen.Civilizations:
                case Screen.EraChoice:
                    var civilization = SelectedCivilization;
                    TextLines(580, 238, [CivilizationCatalog.Eras[setupEra].Name, civilization.Name], 2);
                    KitText(580, 324, civilization.AbilityName, civilization.Ability);
                    KitText(580, 402, civilization.UniqueUnitName + " (GUARD)", civilization.Unit);
                    KitText(580, 480, civilization.UniqueBuildingName, civilization.Building);
                    KitText(580, 558, civilization.TraditionName + " (INHERITED)", civilization.Tradition);
                    font.Draw(batch, screen == Screen.EraChoice ? "Settlements, earlier buildings and traditions endure." :
                        "Ability and unique company apply immediately; raise the heritage building.", 580, 722, Muted, 1);
                    break;
                case Screen.Credits:
                    TextLines(90, 245, [
                        "ANTHROPROCENIA",
                        "An independent chronicle by the Anthroprocenia project and its contributors.",
                        "",
                        "Built with .NET, MonoGame DesktopGL and FontStashSharp.",
                        "Handwriting: Kalam by Indian Type Foundry.",
                        "Headings: Uncial Antiqua by Astigmatic.",
                        "Geography: Natural Earth public-domain data and the original Anthroprocenia atlas.",
                        "Engraved symbols: original generated artwork prepared for this collection.",
                        "",
                        "Original worlds, symbols and chronicles created for Anthroprocenia.",
                        "See ASSET_NOTICES.txt and the bundled licenses for complete notices."
                    ]);
                    break;
                case Screen.Trees:
                case Screen.Policies:
                    DrawProgression(screen == Screen.Policies);
                    break;
                case Screen.Lineage:
                    DrawLineage();
                    break;
            }

        }
        DrawButtons();
        if (messageError) font.Wrapped(batch, message, 56, 850, 96, Red, 2);
        else font.Draw(batch, "PAPYRUS. INK. MEMORY.", 54, 856, Muted, 1);
    }

    private void KitText(int x, int y, string name, KitBonus bonus)
    {
        font.Draw(batch, name, x, y, Gold, 1);
        font.Wrapped(batch, Campaign.DescribeBonus(bonus), x, y + 25, 46, Parchment, 2);
    }

    private void TextLines(int x, int y, string[] lines, int size = 2)
    {
        foreach (string line in lines)
        {
            font.Draw(batch, line, x, y, Parchment, size);
            y += size == 1 ? 27 : 36;
        }
    }
}
