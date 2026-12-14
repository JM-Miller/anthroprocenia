using System.Globalization;
using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{

    private bool seedFocus;

    private bool guidedStart;

    private MapKind setupMap = MapKind.FullScaleEarth;

    private int setupSize = 2;

    private int setupEra;

    private int setupCivilization;

    private int setupPlayers = 300;
    private int setupSpeed = 1;
    private TuningLevel setupDisasterFrequency = TuningLevel.Medium;
    private TuningLevel setupDisasterDamage = TuningLevel.Medium;
    private TuningLevel setupAiAggression = TuningLevel.Medium;
    private bool setupEraDropdown;
    private static readonly Rectangle SetupEraViewport = new(90, 296, 402, 300);
    private string setupPlayerText = "300";
    private bool setupPlayersFocus, setupPlayersSelectAll;
    private static readonly Rectangle PlayerSliderBounds = new(590, 330, 414, 28);

    private bool setupFieldGuide;
    private bool setupFogOfWar = true;

    private Screen setupReturn = Screen.Setup;

    private string seedText = "7241";

    private void RefreshSetupSeed()
    {
        string next;
        do
            next = System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MinValue, int.MaxValue)
                .ToString(CultureInfo.InvariantCulture);
        while (next == seedText);
        seedText = next;
    }

    private static readonly (int Width, int Height, string Name)[] Sizes = [(128, 128, "SMALL"), (192, 128, "STANDARD"), (249, 249, "LARGE")];

    private static string MapName(MapKind kind) => kind switch
    {
        MapKind.ColossalEarth => "1:2 Scale Earth",
        MapKind.FullScaleEarth => "1:1 Scale Earth",
        MapKind.Earthlike => "Randomized",
        _ => "First Chronicle"
    };

    private void RequestStart(bool tutorial = false)
    {
        guidedStart = tutorial;
        if (!tutorial && !TrySetupPlayerCount(out _))
        {
            Act(CommandResult.Fail("Enter a whole-number player count from 2 to 2500."));
            return;
        }
        if (!tutorial && !int.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
        {
            Act(CommandResult.Fail("Enter a whole-number seed between -2147483648 and 2147483647."));
            return;
        }

        if (hasCampaign)
            confirmation = "START";
        else
            StartCampaign();
    }

    private void StartCampaign()
    {
        int seed = guidedStart ? 7241 : int.Parse(seedText, CultureInfo.InvariantCulture);
        var size = Sizes[setupSize];
        try
        {
            campaign = Campaign.Create(seed, guidedStart ? MapKind.Earthlike : setupMap, guidedStart ? 128 : size.Width, guidedStart ? 128 : size.Height, guidedStart ? 0 : setupEra, guidedStart ? null : SelectedCivilization.Id, players: guidedStart ? 36 : setupPlayers, foundersOnly: true, gameSpeed: guidedStart ? 1 : setupSpeed,
                disasterFrequency: guidedStart ? TuningLevel.Low : setupDisasterFrequency,
                disasterDamage: guidedStart ? TuningLevel.Low : setupDisasterDamage,
                aiAggression: guidedStart ? TuningLevel.Low : setupAiAggression,
                fogOfWar: guidedStart || setupFogOfWar);
        }
        catch (Exception error)when (error is ArgumentException or InvalidDataException)
        {
            Act(CommandResult.Fail($"This chronicle cannot begin: {error.Message}"));
            return;
        }

        selectedUnit = campaign.State.Units.First(u => u.Owner == 0 && u.Kind == UnitKind.Founder).Id;
        setupEraDropdown = false;
        selectedCity = null;
        historyIndex = -1;
        zoom = 1;
        pan = Vector2.Zero;
        hasCampaign = true;
        help = guidedStart || setupFieldGuide || settings.FieldGuide;
        OpenScreen(Screen.World);
        FocusCompany();
        // optionalAudio.PlayEffect(AudioCue.Reveal);
        Act(CommandResult.Ok("A new chronicle begins. Earlier saves remain until you save or end a turn."));
    }

    private void AcceptCivilization()
    {
        // optionalAudio.PlayEffect(AudioCue.Confirm);
        if (screen == Screen.EraChoice)
        {
            Act(campaign.ChooseCivilization(0, SelectedCivilization.Id));
            if (messageError)
                return;
            OpenScreen(Screen.World);
            if (settings.AutoSave && !smokeTest)
                Save(false);
        }
        else
            OpenScreen(setupReturn);
    }

    private void EditSeed(KeyboardState keys)
    {
        if (!seedFocus)
            return;
        string previousText = seedText;
        foreach (var key in keys.GetPressedKeys().Where(k => previousKeys.IsKeyUp(k)))
        {
            if (key == Keys.Back && seedText.Length > 0)
                seedText = seedText[..^1];
            else if (key is Keys.OemMinus or Keys.Subtract && seedText.Length == 0)
                seedText = "-";
            else if (key >= Keys.D0 && key <= Keys.D9 && seedText.Length < 11)
                seedText += (char)('0' + (key - Keys.D0));
            else if (key >= Keys.NumPad0 && key <= Keys.NumPad9 && seedText.Length < 11)
                seedText += (char)('0' + (key - Keys.NumPad0));
            else if (key == Keys.Enter)
                seedFocus = false;
        }
        if (keys.IsKeyDown(Keys.LeftControl) && keys.IsKeyDown(Keys.A) && previousKeys.IsKeyUp(Keys.A))
            seedText = "";
        if (seedText != previousText)
        {
            // optionalAudio.PlayEffect(AudioCue.Input);
        }
    }

        private bool TrySetupPlayerCount(out int count) =>
            int.TryParse(setupPlayerText, NumberStyles.None, CultureInfo.InvariantCulture, out count) &&
            count is >= 2 and <= 2500;

        private void SetSetupPlayers(int count)
        {
            setupPlayers = Math.Clamp(count, 2, 2500);
            setupPlayerText = setupPlayers.ToString(CultureInfo.InvariantCulture);
            setupPlayersFocus = setupPlayersSelectAll = seedFocus = false;
        }

        private void EditSetupInput(KeyboardState keys)
        {
            if (!setupPlayersFocus)
            {
                EditSeed(keys);
                if (!seedFocus && screen == Screen.AdvancedSetup && PlayerSliderBounds.Contains(mouse))
                {
                    int step = keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift) ? 10 : 1;
                    if (KeyPressed(keys, Keys.Left)) SetSetupPlayers(setupPlayers - step);
                    if (KeyPressed(keys, Keys.Right)) SetSetupPlayers(setupPlayers + step);
                }
                return;
            }
            if ((keys.IsKeyDown(Keys.LeftControl) || keys.IsKeyDown(Keys.RightControl)) && KeyPressed(keys, Keys.A))
                setupPlayersSelectAll = true;
            foreach (var key in keys.GetPressedKeys().Where(k => previousKeys.IsKeyUp(k)))
            {
                if (key == Keys.Enter)
                {
                    if (TrySetupPlayerCount(out int count)) SetSetupPlayers(count);
                    else Act(CommandResult.Fail("Enter a whole-number player count from 2 to 2500."));
                }
                else if (key is Keys.Up or Keys.Down && TrySetupPlayerCount(out int count))
                    SetSetupPlayers(count + (key == Keys.Up ? 1 : -1));
                else if (key is Keys.Back or Keys.Delete)
                {
                    if (setupPlayersSelectAll) setupPlayerText = "";
                    else if (key == Keys.Back && setupPlayerText.Length > 0) setupPlayerText = setupPlayerText[..^1];
                    setupPlayersSelectAll = false;
                }
                else if (key is >= Keys.D0 and <= Keys.D9 or >= Keys.NumPad0 and <= Keys.NumPad9)
                {
                    if (setupPlayersSelectAll) setupPlayerText = "";
                    setupPlayersSelectAll = false;
                    if (setupPlayerText.Length < 10)
                        setupPlayerText += (char)('0' + (key >= Keys.NumPad0 ? key - Keys.NumPad0 : key - Keys.D0));
                }
            }
            if (TrySetupPlayerCount(out int valid)) setupPlayers = valid;
        }

    private void SelectSetupMap(MapKind kind)
    {
        if (setupMap == kind)
            return;
        setupMap = kind;
    // optionalAudio.PlayEffect(AudioCue.Select);
    }

    private void BuildSetupPage()
    {
        if (screen == Screen.AdvancedSetup)
        {
            BuildAdvancedSetupPopup();
            return;
        }
        void MapChoice(int y, MapKind kind) => buttons.Add(new Button(new Rectangle(90, y, 428, 52),
            MapName(kind).ToUpperInvariant(), () => SelectSetupMap(kind), IconName: "world", Active: setupMap == kind));
        MapChoice(236, MapKind.Earthlike);
        MapChoice(300, MapKind.ColossalEarth);
        MapChoice(364, MapKind.FullScaleEarth);
        AddFrontendButton(90, 446, 428, setupMap is MapKind.ColossalEarth or MapKind.FullScaleEarth ? setupMap == MapKind.FullScaleEarth ? "FIXED SIZE: 249 x 249" : "FIXED SIZE: 128 x 128" : $"SIZE: {Sizes[setupSize].Name}  {Sizes[setupSize].Width} x {Sizes[setupSize].Height}", () =>
        {
            setupSize = (setupSize + 1) % Sizes.Length;
        // optionalAudio.PlayEffect(AudioCue.Select);
        }, setupMap == MapKind.Earthlike, description: "Cycle the size of an Earthlike world. Larger charts leave more land and distance between the same number of starting peoples.");
        AddFrontendButton(90, 514, 428, $"SEED: {seedText}{(seedFocus ? " |" : "")}", () => { seedFocus = !seedFocus; setupPlayersFocus = false; }, description: "Click to edit the numbered seed for the opening conditions. Ctrl+A clears it; Enter finishes editing. A fixed Earth chart keeps its geography regardless of this number.");
        AddFrontendButton(320, 566, 198, "RANDOM SEED", () =>
        {
            string next = Random.Shared.Next().ToString(CultureInfo.InvariantCulture);
            if (seedText == next)
                return;
            seedText = next;
        // optionalAudio.PlayEffect(AudioCue.Input);
        }, height: 32);
        AddFrontendButton(90, 610, 428, CivilizationCatalog.Eras[setupEra].Name + (setupEraDropdown ? "  ^" : "  v"), () =>
        {
            setupEraDropdown = !setupEraDropdown;
            if (setupEraDropdown)
            {
                seedFocus = setupPlayersFocus = false;
                var motion = ScrollMotion("setup-eras");
                motion.Configure(CivilizationCatalog.Eras.Count * 40, SetupEraViewport.Height);
                motion.MoveTo(Math.Clamp(setupEra * 40 - 120, 0, motion.Maximum), immediate: true);
            }
        }, description: $"Open the starting-era dropdown; currently {CivilizationCatalog.Eras[setupEra].Name}. Choose any of the nine eras. Changing era resets the highlighted people, not an existing chronicle.");
        AddFrontendButton(90, 670, 428, SelectedCivilization.Name, () => { setupEraDropdown = false; OpenScreen(Screen.Civilizations); }, description: $"Browse the peoples available in {CivilizationCatalog.Eras[setupEra].Name}, inspect their gifts, and choose who will begin your new chronicle.");
        AddFrontendButton(870, 748, 310, "START GAME", () => RequestStart(),
            int.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) && TrySetupPlayerCount(out _), 54,
            "Begin with the selected number of players. Enter a whole number from 2 to 2500.");
        AddFrontendButton(590, 612, 570, $"CHRONICLE PACE: x{setupSpeed}", () =>
        {
            int index = Campaign.GameSpeeds.ToList().IndexOf(setupSpeed);
            setupSpeed = Campaign.GameSpeeds[(index + 1) % Campaign.GameSpeeds.Count];
        }, height: 38, description:
            $"Choose x1, x4, x12, x24, x36, x48 or x60. At x{setupSpeed}, each turn advances {setupSpeed} month(s); " +
            $"eras need approximately 1/{setupSpeed} as many turns. Recruitment, construction, knowledge, culture and road costs scale together. " +
            "Fractional construction work, knowledge and culture are preserved; gold prices round up to whole coins.");
        AddFrontendButton(580, 716, 270, "ADVANCED OPTIONS", () => { setupEraDropdown = false; OpenScreen(Screen.AdvancedSetup); }, height: 38,
            description: "Open advanced options for the number of peoples, disasters, diplomacy, fog of war, and the field guide.");
        if (setupEraDropdown)
            BuildSetupEraDropdown();
    }

    private void BuildAdvancedSetupPopup()
    {
            StepScrollbar("setup-players", PlayerSliderBounds, setupPlayers - 2, 2498, value => SetSetupPlayers(value + 2));
            AddFrontendButton(1020, 320, 140, $"{setupPlayerText}{(setupPlayersFocus ? " |" : "")}", () =>
            {
                setupPlayersFocus = setupPlayersSelectAll = true;
                seedFocus = false;
            }, description: "Enter an exact player count from 2 to 2500. Typing replaces the selected number; Enter confirms. Ctrl+A selects all. Up/Down adjusts by one.");
            AddFrontendButton(590, 390, 52, "-", () => SetSetupPlayers(setupPlayers - 1), setupPlayers > 2, description: "Remove one starting people.");
            AddFrontendButton(1108, 390, 52, "+", () => SetSetupPlayers(setupPlayers + 1), setupPlayers < 2500, description: "Add one starting people.");
            int[] presets = [2, 36, 100, 300, 2500];
            for (int i = 0; i < presets.Length; i++)
            {
                int count = presets[i];
                AddFrontendButton(650 + i * 90, 390, 82, count.ToString(CultureInfo.InvariantCulture), () => SetSetupPlayers(count), height: 44, description: $"Prepare {count} starting peoples, including your own banners.");
            }

            AddFrontendButton(590, 482, 570, $"DISASTERS: {DisasterLevelName(setupDisasterFrequency, false)}", () =>
                setupDisasterFrequency = NextTuningLevel(setupDisasterFrequency), height: 38,
                description: "Less often / Medium / More often / Much more often: x0.5 / x1 / x2 / x4 frequency. Seeded disaster windows are every 8 / 4 / 2 / 1 months; only eligible land strikes occur.");
            AddFrontendButton(590, 528, 570, $"DISASTER DAMAGE: {DisasterLevelName(setupDisasterDamage, true)}", () =>
                setupDisasterDamage = NextTuningLevel(setupDisasterDamage), height: 38,
                description: "Less severe / Medium / More severe / Much more severe: x0.5 / x1 / x2 / x4 damage to companies, food and construction work. Fractional losses round up; disasters cannot kill companies.");
            AddFrontendButton(590, 574, 570, $"AI AGGRESSION: {TuningLevelName(setupAiAggression)}", () =>
                setupAiAggression = NextTuningLevel(setupAiAggression), height: 38,
                description: "Low / Medium / High / Very high: AI considers 1 / 2 / 4 / 8 nearby rivals. Low seeks subjugation less often; Medium preserves normal diplomacy. High and Very high pursue wars against no-stronger rivals and wait longer before seeking peace.");
            AddFrontendButton(590, 622, 270, $"[{(setupFieldGuide ? "X" : " ")}] SHOW HELP", () => setupFieldGuide = !setupFieldGuide, height: 38, description: "Show the field guide when these new banners are raised.");
            AddFrontendButton(880, 622, 280, "RESTORE DEFAULTS", () =>
            {
                setupMap = MapKind.FullScaleEarth;
                setupSize = 2;
                setupEra = setupCivilization = 0;
                setupSpeed = 1;
                setupDisasterFrequency = setupDisasterDamage = setupAiAggression = TuningLevel.Medium;
                setupEraDropdown = false;
                ResetScroll("civilizations");
                ResetScroll("setup-eras");
                SetSetupPlayers(300);
                setupFieldGuide = false;
                setupFogOfWar = true;
                RefreshSetupSeed();
                seedFocus = false;
            }, height: 38, description: "Restore 1:1 Scale Earth, the opening era and first people, a fresh seed, 300 peoples, x1 pace, Medium disasters/aggression, fog of war, and no field guide.");
        AddFrontendButton(590, 670, 570, $"CHRONICLE PACE: x{setupSpeed}", () =>
        {
            int index = Campaign.GameSpeeds.ToList().IndexOf(setupSpeed);
            setupSpeed = Campaign.GameSpeeds[(index + 1) % Campaign.GameSpeeds.Count];
        }, height: 38, description: "Choose how many months pass with each council round.");
        AddFrontendButton(590, 716, 270, $"[{(setupFogOfWar ? "X" : " ")}] FOG OF WAR", () => setupFogOfWar = !setupFogOfWar,
            height: 38, description: "Conceal uncharted lands and distant companies in this new chronicle. This choice remains with its archives.");
        AddFrontendButton(870, 748, 310, "DONE", () => OpenScreen(Screen.Setup), height: 54);
    }

    private static TuningLevel NextTuningLevel(TuningLevel level) => level switch
    {
        TuningLevel.Low => TuningLevel.Medium, TuningLevel.Medium => TuningLevel.High,
        TuningLevel.High => TuningLevel.VeryHigh, TuningLevel.VeryHigh => TuningLevel.Low,
        _ => throw new ArgumentOutOfRangeException(nameof(level))
    };

    private static string TuningLevelName(TuningLevel level) => level switch
    {
        TuningLevel.Low => "LOW", TuningLevel.Medium => "MEDIUM",
        TuningLevel.High => "HIGH", TuningLevel.VeryHigh => "VERY HIGH",
        _ => throw new ArgumentOutOfRangeException(nameof(level))
    };

    private static string DisasterLevelName(TuningLevel level, bool damage) => level switch
    {
        TuningLevel.Low => damage ? "LESS SEVERE" : "LESS OFTEN",
        TuningLevel.Medium => "MEDIUM",
        TuningLevel.High => damage ? "MORE SEVERE" : "MORE OFTEN",
        TuningLevel.VeryHigh => damage ? "MUCH MORE SEVERE" : "MUCH MORE OFTEN",
        _ => throw new ArgumentOutOfRangeException(nameof(level))
    };

    private void BuildSetupEraDropdown()
    {
        var panel = new Rectangle(82, 286, 450, 316);
        buttons.RemoveAll(b => b.Bounds.Intersects(panel));
        double offset = PaneScrollbar("setup-eras", VerticalScrollTrack(SetupEraViewport), SetupEraViewport,
            CivilizationCatalog.Eras.Count * 40);
        for (int i = 0; i < CivilizationCatalog.Eras.Count; i++)
        {
            int index = i;
            var bounds = new Rectangle(90, SetupEraViewport.Y + i * 40 - ScrollPixels(offset), SetupEraViewport.Width, 38);
            if (!InScrollViewport(bounds, SetupEraViewport)) continue;
            buttons.Add(new Button(bounds, CivilizationCatalog.Eras[i].Name, () =>
            {
                if (setupEra != index)
                {
                    setupEra = index;
                    setupCivilization = 0;
                    ResetScroll("civilizations");
                }
                setupEraDropdown = false;
            }, Clip: SetupEraViewport, Active: i == setupEra,
                Description: $"Begin in {CivilizationCatalog.Eras[i].Name}. Selecting an era closes this list."));
        }
    }

    private void DrawSetupEraDropdown()
    {
        if (setupEraDropdown)
            GlassPanel(new Rectangle(82, 286, 450, 316));
    }

    private void BuildCivilizationsPage()
    {
        var civilizations = SetupCivilizations;
        var viewport = new Rectangle(90, 238, 424, 450);
        double offset = PaneScrollbar("civilizations", VerticalScrollTrack(viewport), viewport, civilizations.Count == 0 ? 0 : (civilizations.Count - 1) * 58 + 44);
        for (int i = 0; i < civilizations.Count; i++)
        {
            int index = i;
            var bounds = new Rectangle(90, 238 + i * 58 - ScrollPixels(offset), viewport.Width, 44);
            if (InScrollViewport(bounds, viewport))
                buttons.Add(new(bounds, civilizations[index].Name, () =>
                {
                    if (setupCivilization == index)
                        return;
                    setupCivilization = index;
                // optionalAudio.PlayEffect(AudioCue.Select);
                }, Clip: viewport, IconName: CivilizationIconKey(civilizations[index].Id), Active: index == setupCivilization,
                    Description: $"Inspect {civilizations[index].Name}: {civilizations[index].AbilityName}. " +
                    $"{Campaign.DescribeBonus(civilizations[index].Ability)}. The chart shows sourced cultural distributions or estimated ancestral outlines, not sovereign borders. Confirm below to adopt them."));
        }

        AddFrontendButton(760, 748, 420, screen == Screen.EraChoice ? "CONFIRM CIVILIZATION" : "CHOOSE CIVILIZATION", AcceptCivilization, height: 54);
        if (screen == Screen.EraChoice)
            AddFrontendButton(90, 748, 310, "PAUSE MENU", () => OpenScreen(Screen.Pause), height: 54);
    }

    private void DrawSetupPage()
    {
        DrawCivilizationBackground(SelectedCivilization.Id, new Rectangle(580, 238, 610, 166), CivilizationColor(SelectedCivilization.Id));
        TextLines(580, 420, setupMap is MapKind.ColossalEarth or MapKind.FullScaleEarth ? [MapName(setupMap).ToUpperInvariant(), "The familiar continents in the Gall-Peters projection.", setupMap == MapKind.FullScaleEarth ? "249 x 249 hexes. North lies at the top." : "128 x 128 hexes. North lies at the top.", "Geographic coastlines, lakes and rivers adorn the tiles.", $"{setupPlayers} peoples begin with Founders and companies.", "The seed does not alter this fixed geography."] : ["RANDOMIZED", "Familiar continental forms in the Gall-Peters projection.", "The seed shapes coastlines, forests and highlands.", "Ocean channels divide the Old World and New World.", "Choose Small, Standard or Large to set the scale.", $"{setupPlayers} peoples begin with Founders and companies."]);
        TextLines(90, 578, ["Click to type; Ctrl+A clears."], 1);
        TextLines(580, 660, [SelectedCivilization.Name, $"{setupPlayers} peoples  /  Conquest  /  Inherited traditions"], 1);
        DrawSetupEraDropdown();
    }

    private void DrawAdvancedSetupPage()
    {
        Icon(CivilizationIconKey(SelectedCivilization.Id), new Rectangle(590, 238, 52, 52), Light);
        TextLines(660, 248, [$"{setupPlayers:N0} PEOPLES", $"Your banners and {setupPlayers - 1:N0} neighbouring councils"], 1);
        font.Draw(batch, "2", 590, 365, Light, 1);
        font.Draw(batch, "2500", 966, 365, Light, 1);
        font.Draw(batch, "PLAYERS", 1020, 292, Light, 1);
        font.Draw(batch, "Wheel / Left-Right: one player", 635, 365, Light, 1);
        if (!TrySetupPlayerCount(out _))
            font.Draw(batch, "Enter a whole number from 2 to 2500.", 590, 466, Red, 1);
        TextLines(590, 452, ["More peoples crowd the available land and lengthen each passing month."], 1);
    }

    private void DrawCivilizationsPage()
    {
        var civilization = SelectedCivilization;
        DrawCivilizationBackground(civilization.Id, new Rectangle(580, 238, 610, 220), CivilizationColor(civilization.Id), territoryMap: screen == Screen.Civilizations);
        font.Draw(batch, CivilizationCatalog.Eras[setupEra].Name, 580, 478, Gold, 1);
        void Gift(int y, string name, KitBonus bonus)
        {
            font.Draw(batch, FitText(DisplayWorkName(name), 604, 1), 580, y, Gold, 1);
            font.Draw(batch, FitText(Campaign.DescribeBonus(bonus), 604, 1), 580, y + 22, Light, 1);
        }
        Gift(510, civilization.AbilityName, civilization.Ability);
        Gift(558, civilization.UniqueUnitName, civilization.Unit);
        Gift(606, civilization.UniqueBuildingName, civilization.Building);
        Gift(654, civilization.TraditionName + " (Inherited)", civilization.Tradition);
        font.Draw(batch, screen == Screen.EraChoice ? "Settlements, earlier buildings and traditions endure." : "Ability and unique company apply immediately; raise the heritage building.", 580, 722, Muted, 1);
    }
}
