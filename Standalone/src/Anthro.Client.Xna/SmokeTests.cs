using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{

    private void SetupSmokeView()
    {
        if (SetupSwitchCivilizationSmoke()) return;
        if (smokeView == "civilization-colors")
        {
            foreach (var (modern, first, hue) in new (string, string, Func<Color, bool>)[]
            {
                ("e2-romans", "e0-italics", c => c.B > c.R + 20 && c.R > c.G + 30),
                ("e7-british", "e0-celts", c => c.R > 190 && c.G > 100 && c.B > 100 && c.R > c.G),
                ("e8-netherlanders", "e0-germanic", c => c.R > 200 && c.G > 100 && c.B < 60),
                ("e5-aztecs", "e1-nahuas", c => c.G > c.R * 2 && c.G > c.B),
                ("e8-chinese", "e0-xia", c => c.G > c.R * 2 && c.G > c.B)
            })
            {
                if (CivilizationColor(modern) != CivilizationColor(first) || !hue(CivilizationColor(modern)))
                    throw new InvalidOperationException("A civilization or its earliest predecessor has the wrong primary color: " + modern);
            }
            var previousSettings = settings;
            settings = new ClientSettings();
            View.FogOfWarEnabled = false;
            territoryOwners = Enumerable.Repeat(0, View.Tiles.Length).ToArray();
            int land = Array.FindIndex(View.Tiles, t => t.IsLand);
            if (land < 0) throw new InvalidOperationException("No land for territorial color validation.");
            var nation = View.Nations[0];
            nation.CivilizationId = "e2-romans";
            int before = ProjectedStyle();
            Color roman = PlotColor(land, Terrain.Plains);
            nation.CivilizationId = "e6-dutch";
            Color dutch = PlotColor(land, Terrain.Plains);
            if (roman == dutch || roman.B <= roman.G || dutch.R <= dutch.B || before == ProjectedStyle())
                throw new InvalidOperationException("Territorial tint or cached atlas style did not change with civilization.");
            settings = previousSettings;
            setupEra = 2;
            setupCivilization = CivilizationCatalog.Eras[2].Civilizations.ToList().FindIndex(c => c.Id == "e2-romans");
            OpenScreen(Screen.Civilizations);
            CheckHomelandShading("e2-romans");
            CheckHomelandShading("e5-kainenkehaka");
            CheckHomelandShading("e5-silla");
            return;
        }
        if (smokeView == "opening-defaults")
        {
            var savedSettings = settings;
            settings = new ClientSettings();
            if (setupMap != MapKind.FullScaleEarth || setupPlayers != 300 || setupPlayerText != "300" ||
                !setupFogOfWar || !View.FogOfWarEnabled || !settings.ShowGrid || !settings.DetailGrid ||
                MapLayers.Any(layer => !Layer(layer.Key)))
                throw new InvalidOperationException("New-game or visibility defaults are not fully selected.");
            for (int i = 0; i < 5; i++)
            {
                OpenScreen(Screen.Title);
                string old = seedText;
                OpenScreen(Screen.Setup);
                if (seedText == old || !int.TryParse(seedText, out _))
                    throw new InvalidOperationException("Opening New Game did not generate a fresh valid seed.");
            }
            seedText = "-12345";
            OpenScreen(Screen.AdvancedSetup);
            OpenScreen(Screen.Civilizations);
            OpenScreen(Screen.AdvancedSetup);
            OpenScreen(Screen.Setup);
            if (seedText != "-12345")
                throw new InvalidOperationException("Returning from setup options replaced the chosen seed.");
            BuildFrontendButtons();
            var charts = buttons.Where(b => b.Bounds.X == 90 && b.Bounds.Y is 236 or 300 or 364).ToArray();
            if (charts.Count(b => b.Active) != 1 || charts.Single(b => b.Active).Caption != "1:1 SCALE EARTH" ||
                buttons.Any(b => b.Caption.StartsWith(">", StringComparison.Ordinal)))
                throw new InvalidOperationException("Chart selection still uses text markers instead of a selected highlight.");
            OpenScreen(Screen.AdvancedSetup);
            BuildFrontendButtons();
            buttons.Single(b => b.Caption == "[X] FOG OF WAR").Activate();
            if (setupFogOfWar || buttons.Any(b => !FrontendPanelBounds.Contains(b.Bounds)))
                throw new InvalidOperationException("Advanced options do not form a contained fog-setting popup.");
            OpenScreen(Screen.Setup);
            if (seedText != "-12345")
                throw new InvalidOperationException("Closing advanced options replaced the edited seed.");
            settings.MapLayers["borders"] = false;
            settings.ShowGrid = false;
            settings.DetailGrid = false;
            settings = System.Text.Json.JsonSerializer.Deserialize<ClientSettings>(
                System.Text.Json.JsonSerializer.Serialize(settings, SettingsJson), SettingsJson)!;
            if (Layer("borders") || settings.ShowGrid || settings.DetailGrid || !Layer("units"))
                throw new InvalidOperationException("Explicit saved visibility choices were replaced by defaults.");
            settings = savedSettings;
            return;
        }
        if (smokeView == "confirmations")
        {
            OpenScreen(Screen.Pause);
            int executed = 0;
            foreach (string kind in new[] { "QUIT", "MENU", "START", "FILE", "DIPLOMACY" })
            {
                confirmation = kind;
                fileConfirmation = ("Replace this archive?", () => executed++);
                diplomaticConfirmation = ("Ratify this treaty?", () => executed++);
                BuildConfirmationButtons();
                if (buttons.Count != 2 || buttons.Any(b => !new Rectangle(150, 135, 980, 620).Contains(b.Bounds)))
                    throw new InvalidOperationException("Confirmation controls are missing or outside the panel.");
                mouse = buttons.Single(b => b.Caption == "CANCEL").Bounds.Center.ToVector2();
                HandleConfirmationInput(default, true);
                if (confirmation is not null || fileConfirmation is not null || diplomaticConfirmation is not null || executed != 0)
                    throw new InvalidOperationException("Clicking Cancel executed or retained a pending choice.");
            }
            foreach (string kind in new[] { "FILE", "DIPLOMACY" })
            {
                confirmation = kind;
                fileConfirmation = ("Replace this archive?", () => executed++);
                diplomaticConfirmation = ("Ratify this treaty?", () => executed++);
                BuildConfirmationButtons();
                mouse = buttons.Single(b => b.Caption == "CONFIRM").Bounds.Center.ToVector2();
                HandleConfirmationInput(default, true);
                if (confirmation is not null || fileConfirmation is not null || diplomaticConfirmation is not null)
                    throw new InvalidOperationException("Clicking Confirm did not clear the pending choice.");
            }
            if (executed != 2) throw new InvalidOperationException("Confirm did not execute each choice exactly once.");
            confirmation = "MENU";
            return;
        }
        if (smokeView == "audio-era")
        {
            hasCampaign = true;
            OpenScreen(Screen.World);
            for (int era = 0; era < EraMusic.Length; era++)
            {
                campaign.State.Era = era;
                UpdateOptionalMusic(true);
                string directory = Path.Combine(AppContext.BaseDirectory, "Content", "Audio", "Music", EraMusic[era].ToString());
                string[] available = Directory.Exists(directory) ? Directory.GetFiles(directory, "*.ogg") : [];
                if (available.Length == 0)
                    available = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Content", "Audio", "Music", "EarlyAncient"), "*.ogg");
                if (Microsoft.Xna.Framework.Media.MediaPlayer.State != Microsoft.Xna.Framework.Media.MediaState.Playing ||
                    !available.Any(path => Path.GetFileNameWithoutExtension(path) == Microsoft.Xna.Framework.Media.MediaPlayer.Queue.ActiveSong.Name))
                    throw new InvalidOperationException("The available era score or explicit fallback was not selected: " + EraMusic[era]);
            }
            campaign.State.Era = 0;
            UpdateOptionalMusic(true);
            string[] early = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Content", "Audio", "Music", "EarlyAncient"), "*.ogg")
                .Order(StringComparer.Ordinal).ToArray();
            if (early.Length > 1)
            {
                Microsoft.Xna.Framework.Media.MediaPlayer.Stop();
                optionalAudio.Update();
                if (Microsoft.Xna.Framework.Media.MediaPlayer.Queue.ActiveSong.Name != Path.GetFileNameWithoutExtension(early[1]))
                    throw new InvalidOperationException("An era playlist did not advance to its next recording.");
            }
            return;
        }
        if (smokeView is "studio-splash" or "title-splash")
        {
            if (smokeView == "title-splash") startupTimeline.Update(3.2, false);
            startupTimeline.Update(.8, false);
            return;
        }
        if (smokeView is "main-menu" or "audio")
        {
            OpenScreen(Screen.Title);
            BuildFrontendButtons();
            if (buttons.Count != 9 || buttons.Any(b => b.Bounds.Center.X != 640) || Page(Screen.Title).StandardPanel)
                throw new InvalidOperationException("The main menu is not a distinct centered nine-option layout.");
            if (smokeView == "audio")
            {
                UpdateOptionalMusic(false);
                if (Microsoft.Xna.Framework.Media.MediaPlayer.State != Microsoft.Xna.Framework.Media.MediaState.Playing)
                    throw new InvalidOperationException("The main-menu score did not start.");
                var menuSong = Microsoft.Xna.Framework.Media.MediaPlayer.Queue.ActiveSong;
                optionalAudio.PlayEffect(AudioCue.Click);
                optionalAudio.PlayEffect(AudioCue.Highlight);
                optionalAudio.PlayEffect(AudioCue.Open);
                hasCampaign = true;
                OpenScreen(Screen.Setup);
                UpdateOptionalMusic(false);
                OpenScreen(Screen.Load);
                UpdateOptionalMusic(false);
                OpenScreen(Screen.World);
                UpdateOptionalMusic(false);
                if (campaignMusicStarted || Microsoft.Xna.Framework.Media.MediaPlayer.Queue.ActiveSong != menuSong)
                    throw new InvalidOperationException("Menu music changed before the map was displayed.");
                UpdateOptionalMusic(true);
                if (Microsoft.Xna.Framework.Media.MediaPlayer.State != Microsoft.Xna.Framework.Media.MediaState.Playing)
                    throw new InvalidOperationException("The campaign score did not start.");
                var campaignSong = Microsoft.Xna.Framework.Media.MediaPlayer.Queue.ActiveSong;
                if (!campaignMusicStarted || campaignSong == menuSong ||
                    !Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Content", "Audio", "Music", "EarlyAncient"), "*.ogg")
                        .Any(path => Path.GetFileNameWithoutExtension(path) == campaignSong.Name))
                    throw new InvalidOperationException("Displaying the map did not select its era score.");
                OpenScreen(Screen.Pause);
                UpdateOptionalMusic(false);
                if (Microsoft.Xna.Framework.Media.MediaPlayer.Queue.ActiveSong != campaignSong)
                    throw new InvalidOperationException("Pausing restarted or replaced campaign music.");
                for (int era = 1; era < EraMusic.Length; era++)
                {
                    campaign.State.Era = era;
                    UpdateOptionalMusic(true);
                    if (Microsoft.Xna.Framework.Media.MediaPlayer.State != Microsoft.Xna.Framework.Media.MediaState.Playing)
                        throw new InvalidOperationException("An era without recordings lost its fallback score.");
                }
                OpenScreen(Screen.Title);
                UpdateOptionalMusic(false);
                if (campaignMusicStarted || Microsoft.Xna.Framework.Media.MediaPlayer.Queue.ActiveSong != menuSong)
                    throw new InvalidOperationException("Returning to the title did not restore menu music.");
            }
            return;
        }
        if (smokeView is "move-action-left" or "move-action-right")
        {
            hasCampaign = true;
            OpenScreen(Screen.World);
            var unit = campaign.State.Units.First(u => u.Owner == 0);
            selectedUnit = unit.Id;
            selectedCity = null;
            selectionPopup = true;
            BuildSelectionButtons();
            buttons.Single(b => b.Caption == "MOVE").Activate();
            if (!movementChoosingTarget || !movementHolding || selectionPopup)
                throw new InvalidOperationException("Move did not arm a persistent destination preview.");
            int target = campaign.State.Neighbors(unit.Plot).First(p => campaign.CanMove(0, unit.Id, p).Success);
            var point = Center(target);
            previousMouse = default;
            UpdateMovementGesture(default, point, true, new KeyboardState());
            if (!movementHolding || movementPreviewTarget != target)
                throw new InvalidOperationException("Move preview did not persist without a held mouse button.");
            var click = new MouseState(0, 0, 0,
                smokeView == "move-action-left" ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released,
                smokeView == "move-action-right" ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released);
            UpdateMovementGesture(click, point, true, new KeyboardState());
            if (movementChoosingTarget || movementHolding || unit.Plot != target || messageError)
                throw new InvalidOperationException("The chosen tile did not become the movement target.");
            BeginMoveOrder(unit.Id);
            UpdateMovementGesture(default, point, true, new KeyboardState(Keys.Escape));
            if (movementHolding || movementChoosingTarget)
                throw new InvalidOperationException("Escape did not cancel destination selection.");
            BuildButtons();
            buttons.Single(b => b.Caption == "FOCUS CAPITAL").Activate();
            if (selectedUnit is not null || selectedCity != campaign.State.Settlements.Where(c => c.Owner == 0).MinBy(c => c.Id)!.Id)
                throw new InvalidOperationException("Focus Capital did not select the player's capital.");
            return;
        }
        if (smokeView == "panel-corners")
        {
            hasCampaign = true;
            foreach (var target in Enum.GetValues<Screen>().Where(s => s is not (Screen.World or Screen.Title)))
            {
                OpenScreen(target);
                BuildFrontendButtons();
                if (!Page(target).ShowClose) continue;
                var close = buttons.Single(b => b.Caption == "X");
                if (!FrontendPanelBounds.Contains(close.Bounds) ||
                    close.Bounds.Right != FrontendPanelBounds.Right || close.Bounds.Top != FrontendPanelBounds.Top)
                    throw new InvalidOperationException($"{target}'s close button crosses its panel corner.");
            }
            OpenScreen(Screen.Pause);
        }
        else if (smokeView == "end-turn-focus")
        {
            hasCampaign = true;
            OpenScreen(Screen.World);
            int turn = campaign.State.Turn;
            BuildButtons();
            var seal = buttons.Single(b => b.Caption == "END TURN [SPACE]");
            if (!seal.Enabled) throw new InvalidOperationException("A blocked end-turn seal is not clickable.");
            seal.Activate();
            var unit = campaign.State.Units.First(u => u.Owner == 0);
            if (selectedUnit != unit.Id || !selectionPopup || campaign.State.Turn != turn)
                throw new InvalidOperationException("End turn did not select its first unordered company.");
            campaign.Wait(0, unit.Id);
            var city = campaign.State.Settlements.First(c => c.Owner == 0);
            city.Project = Project.None;
            EndTurn();
            if (selectedCity != city.Id || selectedUnit is not null || !selectionPopup || campaign.State.Turn != turn)
                throw new InvalidOperationException("End turn did not select its idle settlement.");
            campaign = Campaign.Create(7241, civilizationId: CivilizationCatalog.Eras[0].Civilizations[0].Id, players: 3);
            var founder = campaign.State.Units.First(u => u.Owner == 0 && u.Kind == UnitKind.Founder);
            campaign.Found(0, founder.Id);
            foreach (var company in campaign.State.Units.Where(u => u.Owner == 0)) campaign.Wait(0, company.Id);
            var nation = campaign.State.Nations[0];
            string technology = nation.TechResearch;
            nation.TechResearch = "";
            EndTurn();
            if (screen != Screen.Trees || progressionTree != ProgressionTree.Technology || campaign.State.Turn != 1)
                throw new InvalidOperationException("End turn did not open its missing technology research.");
            nation.TechResearch = technology;
            nation.CivicResearch = "";
            OpenScreen(Screen.World);
            EndTurn();
            if (screen != Screen.Trees || progressionTree != ProgressionTree.Civic || campaign.State.Turn != 1)
                throw new InvalidOperationException("End turn did not open its missing civic research.");
        }
        else if (smokeView is "advanced-options" or "era-dropdown")
        {
            OpenScreen(smokeView == "advanced-options" ? Screen.AdvancedSetup : Screen.Setup);
            if (smokeView == "era-dropdown")
            {
                BuildFrontendButtons();
                buttons.Single(b => b.Bounds.X == 90 && b.Bounds.Y == 610 &&
                    b.Caption.Contains(CivilizationCatalog.Eras[setupEra].Name, StringComparison.Ordinal)).Activate();
                ScrollMotion("setup-eras").MoveTo(60, immediate: true);
                BuildFrontendButtons();
                buttons.Single(b => b.Caption == CivilizationCatalog.Eras[8].Name).Activate();
                if (setupEra != 8 || setupCivilization != 0)
                    throw new InvalidOperationException("Era dropdown failed to select/reset the new-game civilization.");
                BuildFrontendButtons();
                buttons.Single(b => b.Bounds.X == 90 && b.Bounds.Y == 610 &&
                    b.Caption.Contains(CivilizationCatalog.Eras[setupEra].Name, StringComparison.Ordinal)).Activate();
            }
        }
        else if (smokeView is "civilization-art" or "historical-extent" or "cultural-extent" or "unavailable-extent")
        {
            foreach (var civilization in CivilizationCatalog.Eras.SelectMany(e => e.Civilizations))
            {
                CivilizationIconKey(civilization.Id);
                CivilizationScene(civilization.Id);
                HomelandMap(civilization.Id, CivilizationColor(civilization.Id));
                if (historicalExtents.Entries[civilization.Id].Kind == "Unavailable" &&
                    !EstimatedHomelandMask(civilization.Id).Any(value => value != 0))
                    throw new InvalidOperationException($"No estimated homeland is visible for {civilization.Id}.");
            }
            if (civilizationScenes.Count > ArtworkCacheLimit || homelandMaps.Count > ArtworkCacheLimit)
                throw new InvalidOperationException("Civilization artwork exceeds its texture-cache budget.");
            string id = smokeView switch
            {
                "historical-extent" => "e5-inca",
                "cultural-extent" => "e5-kainenkehaka",
                "unavailable-extent" => "e5-silla",
                _ => "e2-romans"
            };
            setupEra = CivilizationCatalog.Get(id).EraId;
            setupCivilization = SetupCivilizations.ToList().FindIndex(c => c.Id == id);
            OpenScreen(Screen.Civilizations);
        }
        else if (smokeView is "unit-panel" or "settlement-panel" or "settlement-layout" or "diplomacy-art")
        {
            campaign = Campaign.Create(7241, MapKind.Earthlike, 40, 24, players: 3, gameSpeed: 12);
            hasCampaign = true;
            var founder = campaign.State.Units.First(u => u.Owner == 0 && u.Kind == UnitKind.Founder);
            if (!campaign.Found(0, founder.Id).Success) throw new InvalidOperationException("Artwork smoke cannot found its hold.");
            var city = campaign.State.Settlements.First(c => c.Owner == 0);
            if (smokeView == "diplomacy-art")
            {
                campaign.State.MetNations.Add(1);
                contactNation = 1;
                OpenScreen(Screen.Diplomacy);
            }
            else
            {
                OpenScreen(Screen.World);
                selectedUnit = smokeView == "unit-panel" ? campaign.State.Units.First(u => u.Owner == 0).Id : null;
                selectedCity = city.Id;
                selectionPopup = true;
                if (smokeView == "settlement-layout")
                {
                    var original = SelectionBounds;
                    mouse = new Vector2(original.X + 16, original.Y + 16);
                    if (!UpdateSettlementPanel(true, true)) throw new InvalidOperationException("Settlement title cannot be dragged.");
                    mouse += new Vector2(120, 0);
                    UpdateSettlementPanel(false, true);
                    UpdateSettlementPanel(false, false);
                    if (SelectionBounds.X != original.X + 120) throw new InvalidOperationException("Dragging did not move the settlement panel.");
                    mouse = new Vector2(SelectionBounds.Right - 8, SelectionBounds.Bottom - 8);
                    if (!UpdateSettlementPanel(true, true)) throw new InvalidOperationException("Settlement resize grip is inactive.");
                    mouse += new Vector2(100, -100);
                    UpdateSettlementPanel(false, true);
                    UpdateSettlementPanel(false, false);
                    if (SelectionBounds.Width != original.Width + 100 || SelectionBounds.Height != original.Height - 100 ||
                        !SelectionBounds.Contains(OrdersViewport) || !SelectionBounds.Contains(DetailsViewport))
                        throw new InvalidOperationException("Resizing loses settlement content or bounds.");
                    BuildSelectionButtons();
                    buttons.Single(b => b.Caption == "RESET PANEL").Activate();
                    if (SelectionBounds != original) throw new InvalidOperationException("Settlement layout reset failed.");
                }
            }
        }
        else if (smokeView == "territory-zoom")
        {
            campaign = Campaign.Create(7241, MapKind.Earthlike, 128, 128, players: 3, foundersOnly: true);
            hasCampaign = true;
            var founder = campaign.State.Units.First(u => u.Owner == 0 && u.Kind == UnitKind.Founder);
            if (!campaign.Found(0, founder.Id).Success) throw new InvalidOperationException("Territory zoom cannot found its hold.");
            settings.MapLayers["territory"] = true;
            settings.MapLayers["borders"] = false;
            View.FogOfWarEnabled = false;
            OpenScreen(Screen.World);
            selectionPopup = false;
            zoom = MinimumMapZoom;
            pan = Vector2.Zero;
            ClampMapCamera();
            EnsureTerritory();
            EnsureProjectedRaster();
            var pixels = new Color[earthPolitical!.Width * earthPolitical.Height];
            earthPolitical.GetData(pixels);
            if (UsesProjectedRaster || !pixels.Any(p => p.A >= 250))
                throw new InvalidOperationException("Zoomed-out territory fill loses opacity or incorrectly depends on borders.");
        }
        else if (smokeView is "connected-roads" or "connected-roads-mile" or "connected-roads-wrap")
        {
            hasCampaign = true;
            settings.MapLayers["roads"] = true;
            OpenScreen(Screen.World);
            var city = campaign.State.Settlements.First(c => c.Owner == 0);
            campaign.State.Tiles[city.Plot].Road = true;
            foreach (int plot in campaign.State.Neighbors(city.Plot))
                campaign.State.Tiles[plot].Road = true;
            foreach (int plot in campaign.State.Neighbors(city.Plot).SelectMany(campaign.State.Neighbors))
                campaign.State.Tiles[plot].Road = true;
            if (smokeView == "connected-roads-mile")
            {
                var position = SubtileGeometry.PlotCenter(View, city.Plot);
                subtileView = true;
                cameraFeetX = position.XFeet;
                cameraFeetY = position.YFeet;
                pixelsPerFoot = 18 / (SubtileGeometry.WidthsFeet[(int)SubtileScale.OneMile] * HorizontalScale);
                ClampSubtileCamera();
            }
            else if (smokeView == "connected-roads-wrap")
            {
                foreach (var tile in campaign.State.Tiles) tile.Road = false;
                foreach (int plot in new[] { View.Width * (View.Height / 2), View.Width * (View.Height / 2 + 1) - 1 })
                {
                    campaign.State.Tiles[plot].Road = true;
                    campaign.State.Tiles[plot].Terrain = Terrain.Grass;
                }
            }
            selectionPopup = false;
        }
        else if (smokeView is "gamepad-keyboard" or "gamepad-help")
            SetupGamepadSmoke();
        else if (smokeView is "research-turns" or "lineage-zoom")
        {
            campaign = Campaign.Create(7241, MapKind.Earthlike, 40, 24, players: 3, gameSpeed: 12);
            hasCampaign = true;
            var founder = campaign.State.Units.First(u => u.Owner == 0 && u.Kind == UnitKind.Founder);
            if (!campaign.Found(0, founder.Id).Success) throw new InvalidOperationException("Research smoke cannot found its hold.");
            if (smokeView == "lineage-zoom")
            {
                OpenLineage("civ:e2-romans");
                BuildFrontendButtons();
                if (!branchPath.Contains("civ:e4-byzantines"))
                    throw new InvalidOperationException("Lineage zoom omitted a Roman successor.");
                float before = branchZoom;
                buttons.Single(b => b.Caption == "+").Activate();
                if (branchZoom <= before) throw new InvalidOperationException("Lineage zoom controls failed.");
            }
            else
            {
                OpenProgression(false);
                progressionTree = ProgressionTree.Technology;
                progressionSelection = "tech-0-3";
                BuildFrontendButtons();
                if (!buttons.Any(b => b.Caption.Contains(" TURNS]", StringComparison.Ordinal)) ||
                    !buttons.Single(b => b.Caption == "QUEUE THIS RESEARCH").Description.Contains("Requires", StringComparison.Ordinal) ||
                    ProgressionDetailLines().Any(line => line.StartsWith("Cost ", StringComparison.Ordinal)))
                    throw new InvalidOperationException("Research did not replace visible costs with turn forecasts and cost tooltips.");
                buttons.Single(b => b.Caption == "QUEUE THIS RESEARCH").Activate();
                BuildFrontendButtons();
                if (!campaign.State.Nations[0].TechQueue.SequenceEqual(new[] { "tech-0-1", "tech-0-2", "tech-0-3" }) ||
                    !buttons.Any(b => b.Active) || !buttons.Any(b => b.Mark == ButtonMark.Cross))
                    throw new InvalidOperationException("Research queue controls or active research highlight are absent.");
                var nodes = VisibleProgressionNodes();
                for (int i = 0; i < nodes.Length; i++)
                    for (int j = i + 1; j < nodes.Length; j++)
                        if (ProgressionNodeBounds(i, progressionTree).Intersects(ProgressionNodeBounds(j, progressionTree)))
                            throw new InvalidOperationException("Research nodes overlap after hierarchical layout.");
                float before = researchZoom;
                ZoomResearch(1.25f, ResearchViewport.Center.ToVector2());
                if (researchZoom <= before) throw new InvalidOperationException("Research zoom failed.");
                ZoomResearch(1 / 1.25f, ResearchViewport.Center.ToVector2());
            }
        }
        else if (smokeView == "frontend-pages")
        {
            hasCampaign = true;
            OpenScreen(Screen.Setup);
            foreach (var target in new[] { Screen.AdvancedSetup, Screen.Civilizations })
            {
                OpenScreen(target);
                BuildFrontendButtons();
                buttons.Single(b => b.Caption == "X").Activate();
                if (screen != Screen.Setup)
                    throw new InvalidOperationException($"{target} did not return to its setup page.");
            }
            OpenProgression(false);
            OpenBranches();
            BuildFrontendButtons();
            buttons.Single(b => b.Caption == "X").Activate();
            if (screen != Screen.Trees)
                throw new InvalidOperationException("The branching atlas lost its research return page.");
            OpenScreen(Screen.Diplomacy);
            OpenScreen(Screen.Deals);
            BuildFrontendButtons();
            buttons.Single(b => b.Caption == "X").Activate();
            if (screen != Screen.Diplomacy)
                throw new InvalidOperationException("Negotiation lost its diplomatic return page.");
            OpenScreen(Screen.Title);
            BuildFrontendButtons();
            buttons.Single(b => b.Caption == "NEW GAME").Activate();
            if (screen != Screen.Setup)
                throw new InvalidOperationException("The main menu did not activate its registered setup controls.");
        }
        else if (smokeView == "oaths")
        {
            campaign = Campaign.Create(7241, MapKind.Earthlike, 40, 24, players: 3);
            var opening = campaign.EndTurn(autoplay: true);
            if (!opening.Success)
                throw new InvalidOperationException(opening.Message);
            hasCampaign = true;
            contactNation = 1;
            smokeOathTreasury = campaign.State.Nations[0].Gold;
            OpenOathNegotiation();
            BuildFrontendButtons();
            if (oathSubmitSelf is not null || buttons.Single(b => b.Caption == "PROPOSE OATH").Enabled)
                throw new InvalidOperationException("An oath term was selected without an order.");
            buttons.Single(b => b.Caption.Contains("THEIR SUBMISSION", StringComparison.Ordinal)).Activate();
            BuildFrontendButtons();
            buttons.Single(b => b.Caption.Contains("OUR SUBMISSION", StringComparison.Ordinal)).Activate();
            if (oathSubmitSelf != true)
                throw new InvalidOperationException("Submission terms were not exclusive.");
            buttons.Single(b => b.Caption.Contains("OUR SUBMISSION", StringComparison.Ordinal)).Activate();
            if (oathSubmitSelf is not null)
                throw new InvalidOperationException("A removed submission term was restored.");
            buttons.Single(b => b.Caption.Contains("THEIR SUBMISSION", StringComparison.Ordinal)).Activate();
            buttons.Single(b => b.Caption.StartsWith("GOLD CONCESSION", StringComparison.Ordinal)).Activate();
        }
        else if (smokeView == "commands")
        {
            hasCampaign = true;
            OpenScreen(Screen.World);
            selectedCity = null;
            selectionPopup = true;
            BuildSelectionButtons();
            if (OrderWidth != 360 || !buttons.Any(b => b.Section && b.Caption.StartsWith("MOVEMENT", StringComparison.Ordinal)) || !buttons.Any(b => b.Caption == "X") ||
                buttons.Any(b => b.Caption == "UNIT DETAILS") || SelectionDetails(campaign.State.Units.First(u => u.Id == selectedUnit), null).Length == 0)
                throw new InvalidOperationException("Field command groups or close control are missing.");
            var movementGroup = buttons.Single(b => b.Section && b.Caption.StartsWith("MOVEMENT", StringComparison.Ordinal));
            if (!movementGroup.Enabled)
                throw new InvalidOperationException("Command categories cannot be expanded.");
            movementGroup.Activate();
            BuildSelectionButtons();
            if (buttons.Any(b => b.Caption == "MOVE"))
                throw new InvalidOperationException("Collapsing a command category leaves its orders visible.");
            buttons.Single(b => b.Section && b.Caption.StartsWith("MOVEMENT", StringComparison.Ordinal)).Activate();
            BuildSelectionButtons();
            var settlementSwitch = buttons.Single(b => b.Caption == "SETTLEMENT COMMANDS");
            if (settlementSwitch.Clip is not null || !settlementSwitch.IconOnly || settlementSwitch.Bounds.Y != SelectionBounds.Top + 8)
                throw new InvalidOperationException("The settlement switch is not a top-menu icon button.");
            settlementSwitch.Activate();
            BuildSelectionButtons();
            if (OrderWidth != 420 || SelectionBounds.X != 12 || !buttons.Any(b => b.Caption == "PURCHASE" && b.Clip is null) || !buttons.Any(b => b.Section && b.Caption.StartsWith("SETTLERS", StringComparison.Ordinal)) || !buttons.Any(b => b.Section && b.Caption.StartsWith("BUILDING WORKS", StringComparison.Ordinal)))
                throw new InvalidOperationException("Municipal production groups are missing.");
            buttons.Single(b => b.Caption == "UNIT COMMANDS").Activate();
            BuildSelectionButtons();
            if (OrderWidth != 360)
                throw new InvalidOperationException("The unit switch does not restore tactical commands.");
            buttons.Single(b => b.Caption == "SETTLEMENT COMMANDS").Activate();
        }
        else if (smokeView == "contacts")
        {
            campaign = Campaign.Create(7241, MapKind.ColossalEarth, players: 3);
            hasCampaign = true;
            campaign.State.MetNations.Clear();
            campaign.State.MetNations.Add(1);
            contactNation = 1;
            OpenScreen(Screen.Diplomacy);
            BuildFrontendButtons();
            if (!buttons.Any(b => b.Caption == campaign.State.Nations[1].Name) || buttons.Any(b => b.Caption == campaign.State.Nations[2].Name) || !buttons.Any(b => b.Caption == "NEGOTIATE TREATY") || !buttons.Any(b => b.Caption == "X" && b.Bounds.Right >= 1200))
                throw new InvalidOperationException("Diplomacy exposes unmet peoples or lacks its new controls.");
        }
        else if (smokeView is "tiles" or "tile-overflow")
        {
            hasCampaign = true;
            OpenScreen(Screen.World);
            selectionPopup = false;
            selectedCity = null;
            selectedUnit = null;
            if (smokeView == "tile-overflow")
            {
                int plot = View.Settlements.First(c => c.Owner == 0).Plot;
                for (int i = 0; i < 33; i++)
                    campaign.State.Units.Add(new() { Id = campaign.State.NextId++, Owner = 0, Plot = plot });
            }
        }
        else if (smokeView == "cartography")
        {
            hasCampaign = true;
            settings.MapLayers["borders"] = true;
            settings.MapLayers["countryLabels"] = true;
            settings.MapLayers["civIcons"] = true;
            settings.MapLayers["labelArches"] = true;
            OpenScreen(Screen.World);
        }
        else if (smokeView == "construction")
        {
            hasCampaign = true;
            var city = campaign.State.Settlements.First(c => c.Owner == 0);
            city.Project = Project.None;
            campaign.State.Nations[0].Gold = 10000;
            OpenScreen(Screen.World);
            selectedUnit = null;
            selectedCity = city.Id;
            selectionPopup = true;
            foreach (string name in new[]
            {
                "Granary",
                "Market",
                "Commons District",
                "Exchange District",
                "Civic Quarter"
            })
            {
                RevealSelectionOrder($"{name} ~").Activate();
                if (messageError)
                    throw new InvalidOperationException(message);
                BuildSelectionButtons();
                buttons.Single(b => b.Caption == "PURCHASE").Activate();
                if (messageError)
                    throw new InvalidOperationException(message);
            }

            BuildSelectionButtons();
            if (buttons.Any(b => b.Caption == "SETTLEMENT DETAILS") || !SelectionDetails(null, city).Any(line => line.Contains("Commons", StringComparison.Ordinal)))
                throw new InvalidOperationException("Municipal works are not permanently displayed in the settlement panel.");
        }
        else if (smokeView is "deals" or "endeavors" or "diplomatic-inbox")
        {
            campaign = Campaign.Create(7241, MapKind.Earthlike, 40, 24, players: 3, foundersOnly: true);
            for (int actor = 0; actor < 3; actor++)
            {
                campaign.State.ActivePlayer = actor;
                var founder = campaign.State.Units.First(u => u.Owner == actor && u.Kind == UnitKind.Founder);
                var found = campaign.Found(actor, founder.Id);
                if (!found.Success)
                    throw new InvalidOperationException(found.Message);
            }

            campaign.State.ActivePlayer = 0;
            campaign.State.MetNations.Add(1);
            campaign.State.Nations[0].Gold = campaign.State.Nations[0].Culture = 1000;
            hasCampaign = true;
            contactNation = 1;
            if (smokeView == "diplomatic-inbox")
            {
                campaign.State.MetNations.Add(2);
                campaign.State.Nations[1].Gold = campaign.State.Nations[1].Culture = 1000;
                campaign.State.ActivePlayer = 1;
                if (!campaign.ProposeEndeavor(1, 0, DiplomaticEndeavor.OpenBorders).Success)
                    throw new InvalidOperationException("The cooperative offer did not reach the player.");
                campaign.State.ActivePlayer = 0;
                OpenDiplomaticInbox();
                BuildFrontendButtons();
                buttons.Single(b => b.Caption == "ACCEPT OFFER").Activate();
                if (messageError || campaign.State.DiplomaticProposals.Count != 0 ||
                    !campaign.State.Relations.Single().MilitaryAccess)
                    throw new InvalidOperationException("Inbox acceptance did not enact mutual passage.");
                campaign.State.ActivePlayer = 2;
                if (!campaign.ProposeTreaty(2, 0, DiplomaticTreaty.Alliance).Success)
                    throw new InvalidOperationException("The treaty offer did not reach the player.");
                campaign.State.ActivePlayer = 0;
                BuildFrontendButtons();
                buttons.Single(b => b.Caption == "DECLINE OFFER").Activate();
                if (messageError || campaign.State.DiplomaticProposals.Count != 0 || Campaign.AreAllied(campaign.State, 0, 2))
                    throw new InvalidOperationException("Declining a treaty unexpectedly enacted it.");
                campaign.State.ActivePlayer = 1;
                if (!campaign.ProposeTreaty(1, 0, DiplomaticTreaty.Alliance).Success)
                    throw new InvalidOperationException("A pending offer could not be displayed.");
                campaign.State.ActivePlayer = 0;
                OpenScreen(Screen.Diplomacy);
                BuildFrontendButtons();
                buttons.Single(b => b.Caption.StartsWith("COURIER OFFERS", StringComparison.Ordinal)).Activate();
                BuildFrontendButtons();
                if (!buttons.Single(b => b.Caption == "ACCEPT OFFER").Enabled)
                    throw new InvalidOperationException("The incoming offer has no enabled response controls.");
            }
            else if (smokeView == "deals")
            {
                OpenDeal();
                proposedDeal.Offer.Add(new(DealAsset.Gold, 25));
                BuildFrontendButtons();
                if (!buttons.Single(b => b.Caption == "PROPOSE TREATY").Enabled)
                    throw new InvalidOperationException("Legal treaty terms are unavailable.");
            }
            else
            {
                OpenScreen(Screen.Endeavors);
                BuildFrontendButtons();
                if (!buttons.Any(b => b.Caption == "ASSASSINATE LEADER") || !buttons.Single(b => b.Caption == "ENCOURAGE TRADE").Enabled ||
                    !buttons.Single(b => b.Caption == "OPEN BORDERS").Enabled ||
                    !buttons.Single(b => b.Caption == "TRADE MAPS").Enabled)
                    throw new InvalidOperationException("The diplomatic endeavors are missing.");
            }
        }
        else if (smokeView is "construction-placement" or "production-queue")
        {
            hasCampaign = true;
            var city = campaign.State.Settlements.First(c => c.Owner == 0);
            city.Project = Project.None;
            campaign.State.Nations[0].Gold = 10000;
            foreach (var order in new ProductionOrder[]
            {
                new(Project.Structure, "palisade"),
                new(Project.Granary),
                new(Project.Market),
                new(Project.Structure, "terraced-fields")
            }

            )
            {
                var queued = campaign.EnqueueProduction(0, city.Id, order);
                if (!queued.Success)
                    throw new InvalidOperationException(queued.Message);
            }

            OpenScreen(Screen.World);
            selectedUnit = null;
            selectedCity = city.Id;
            if (smokeView == "production-queue")
            {
                selectionPopup = true;
                BuildSelectionButtons();
                if (SettlementQueueBounds.Left != SelectionBounds.Right + 12 ||
                    !SettlementQueueBounds.Contains(SettlementQueueViewport) ||
                    buttons.Any(b => b.Section && b.Caption.StartsWith("PRODUCTION QUEUE", StringComparison.Ordinal)))
                    throw new InvalidOperationException("Production queue is not detached to the right of the settlement panel.");
                if (city.ProductionQueue.Count != 3)
                    throw new InvalidOperationException("Production queue controls are missing.");
                if (!SettlementWorkLine(city).Contains(" TURNS", StringComparison.Ordinal) ||
                    !buttons.Any(b => b.Caption.Contains(" TURNS", StringComparison.Ordinal) && b.Description.Contains("work", StringComparison.Ordinal)))
                    throw new InvalidOperationException("Production queue lacks turn forecasts or underlying work tooltips.");
                var first = RevealSelectionOrder("1. ");
                buttons.Single(b => b.Caption == "MOVE ORDER DOWN" && b.Bounds.Y == first.Bounds.Y).Activate();
                if (city.ProductionQueue[0].Project != Project.Market)
                    throw new InvalidOperationException("Production queue cannot move an order later.");
                first = RevealSelectionOrder("1. ");
                buttons.Single(b => b.Caption == "REMOVE ORDER" && b.Bounds.Y == first.Bounds.Y).Activate();
                if (city.ProductionQueue.Count != 2 || city.ProductionQueue.Any(o => o.Project == Project.Market))
                    throw new InvalidOperationException("Production queue cannot remove a waiting order.");
                first = RevealSelectionOrder("2. ");
                buttons.Single(b => b.Caption == "MOVE ORDER UP" && b.Bounds.Y == first.Bounds.Y).Activate();
                if (city.ProductionQueue[0].DefinitionId != "terraced-fields")
                    throw new InvalidOperationException("Production queue cannot move an order earlier.");
                BuildSelectionButtons();
                var exit = buttons.Single(b => b.Caption == "X");
                if (exit.Bounds.Right != SelectionBounds.Right || exit.Bounds.Top != SelectionBounds.Top)
                    throw new InvalidOperationException("Settlement close button is not aligned with its panel corner.");
                if (buttons.Any(b => b.Section && (b.Caption.Contains("[+") || b.Caption.Contains("[-"))))
                    throw new InvalidOperationException("Category rows contain text-based expansion controls.");
            }
            else
            {
                BeginConstructionPlacement(city.Id, null);
                if (constructionPlots.Count == 0)
                    throw new InvalidOperationException("No legal construction tiles are highlighted.");
                zoom = 10;
                pan = new Vector2(MapArea.Center.X, MapArea.Center.Y) - Center(city.Plot);
                ClampMapCamera();
            }
        }
        else if (smokeView is "movement-path" or "movement-queue" or "movement-hold")
        {
            hasCampaign = true;
            var unit = campaign.State.Units.First(u => u.Owner == 0);
            int target = Enumerable.Range(0, campaign.State.Tiles.Length).First(p => campaign.State.Tiles[p].IsLand && campaign.State.Distance(unit.Plot, p) == 4 && campaign.MovementPath(0, unit.Id, p).Count >= 3);
            CommandResult result;
            if (smokeView == "movement-hold")
            {
                OpenScreen(Screen.World);
                selectedUnit = unit.Id;
                selectedCity = null;
                int start = unit.Plot;
                var point = Center(target);
                var held = new MouseState(0, 0, 0, ButtonState.Released, ButtonState.Released,
                    ButtonState.Pressed, ButtonState.Released, ButtonState.Released);
                previousMouse = default;
                UpdateMovementGesture(held, point, true, new KeyboardState());
                if (!movementHolding || unit.Plot != start || unit.TargetPlot >= 0 || movementPreviewTarget != target)
                    throw new InvalidOperationException("Right-hold preview changed the company before release.");
                previousMouse = held;
                UpdateMovementGesture(default, point, true, new KeyboardState());
                if (movementHolding || unit.Plot == start)
                    throw new InvalidOperationException("Releasing a held route did not issue the movement order.");
                result = CommandResult.Ok("Held movement preview and release verified.");
            }
            else result = campaign.SetMovementTarget(0, unit.Id, target);
            if (!result.Success || unit.TargetPlot < 0)
                throw new InvalidOperationException(result.Message);
            if (smokeView == "movement-queue")
            {
                int queued = campaign.State.Neighbors(target).First(p => p != unit.Plot &&
                    campaign.MovementPath(0, unit.Id, p).Count > 1 && campaign.State.Tiles[p].IsLand);
                result = campaign.SetMovementTarget(0, unit.Id, queued, append: true);
                if (!result.Success || unit.MovementQueue.Count != 1 ||
                    campaign.MovementRoute(0, unit.Id).Last() != queued)
                    throw new InvalidOperationException("Queued movement does not extend the preview route.");
            }
            OpenScreen(Screen.World);
            selectedUnit = unit.Id;
            selectedCity = null;
            zoom = 3;
            pan = new Vector2(MapArea.Center.X, MapArea.Center.Y) - Center(unit.Plot);
            ClampMapCamera();
        }
        else if (smokeView is "autoplay" or "background-autoplay")
        {
            hasCampaign = true;
            if (smokeView == "background-autoplay")
                campaign.State.DefaultPeace = true;
            OpenScreen(Screen.World);
            BuildButtons();
            buttons.Single(b => b.Caption == "AUTOPLAY").Activate();
        }
        else if (smokeView is "branches" or "branches-overview")
        {
            hasCampaign = true;
            branchFilter = null;
            OpenBranches();
            if (branchItems.Count != ProgressionCatalog.Nodes.Count)
                throw new InvalidOperationException("The all-era canvas omits progression nodes.");
            SelectBranch("civ:e0-italics");
            foreach (string id in new[]
            {
                "civ:e1-latins",
                "civ:e2-romans",
                "civ:e4-byzantines",
                "civ:e8-san-marino"
            }

            )
                if (!branchPath.Contains(id))
                    throw new InvalidOperationException($"The Italic lineage omits {id}.");
            FitBranches(true);
            float before = branchZoom;
            ZoomBranches(1.25f, BranchViewport.Center.ToVector2());
            if (branchZoom <= before)
                throw new InvalidOperationException("Tree zoom does not change.");
            if (smokeView == "branches-overview")
            {
                branchZoom = .025f;
                ClampBranches();
            }
        }
        else if (smokeView == "advanced-setup")
        {
            OpenScreen(Screen.AdvancedSetup);
            BuildFrontendButtons();
            var slider = scrollbars.Single(b => b.Id == "setup-players");
            MoveScrollbar(slider, 0);
            if (setupPlayers != 2)
                throw new InvalidOperationException("Player slider minimum is not two.");
            MoveScrollbar(slider, 2498);
            if (setupPlayers != 2500)
                throw new InvalidOperationException("Player slider maximum is not 2500.");
            MoveScrollbar(slider, 0);
            setupPlayersFocus = setupPlayersSelectAll = true;
            previousKeys = new KeyboardState();
            EditSetupInput(new KeyboardState(Keys.D1, Keys.D3, Keys.D7));
            EditSetupInput(new KeyboardState(Keys.Enter));
            if (setupPlayers != 137 || setupPlayerText != "137" || setupPlayersFocus)
                throw new InvalidOperationException("Exact player entry did not synchronize and confirm 137.");
            foreach (string invalid in new[] { "", "1", "2501", "2147483648" })
            {
                setupPlayerText = invalid;
                BuildFrontendButtons();
                if (buttons.Single(b => b.Caption == "START GAME").Enabled || setupPlayers != 137)
                    throw new InvalidOperationException("Invalid player entry can start or corrupt the last valid count.");
            }
            SetSetupPlayers(137);
            setupPlayersFocus = true;
            EditSetupInput(new KeyboardState(Keys.LeftControl, Keys.A));
            EditSetupInput(new KeyboardState(Keys.Back));
            if (setupPlayerText != "") throw new InvalidOperationException("Select-all and Backspace did not clear the count.");
            SetSetupPlayers(137);
            BuildFrontendButtons();
            buttons.Single(b => b.Caption.StartsWith("CHRONICLE PACE", StringComparison.Ordinal)).Activate();
            setupFieldGuide = false;
            StartCampaign();
            if (messageError || campaign.State.Nations.Count != 137 || campaign.State.GameSpeed != 4 || campaign.State.Settlements.Count != 0)
                throw new InvalidOperationException("Advanced setup does not create the selected Founder-only campaign.");
            OpenScreen(Screen.AdvancedSetup);
        }
        else if (smokeView == "saved-files")
        {
            hasCampaign = true;
            OpenScreen(Screen.Save);
            string path = Path.Combine(Path.GetTempPath(), $"anthro-files-{Guid.NewGuid():N}.json");
            try
            {
                SaveFile(path);
                if (messageError)
                    throw new InvalidOperationException(message);
                byte[] before = File.ReadAllBytes(path);
                RequestSaveFile(path);
                if (confirmation != "FILE" || fileConfirmation is null || !before.SequenceEqual(File.ReadAllBytes(path)))
                    throw new InvalidOperationException("Overwrite occurs without confirmation.");
                confirmation = null;
                fileConfirmation = null;
                RequestLoadFile(path);
                if (confirmation != "FILE" || fileConfirmation is null)
                    throw new InvalidOperationException("Load lacks its replacement confirmation.");
                fileConfirmation.Value.Execute();
                if (messageError)
                    throw new InvalidOperationException(message);
                confirmation = null;
                fileConfirmation = null;
                OpenScreen(Screen.Load);
                BuildFrontendButtons();
                if (!buttons.Any(b => b.Caption == "LOAD") || !buttons.Any(b => b.Caption == "REFRESH"))
                    throw new InvalidOperationException("Load screen lacks standard file controls.");
            }
            finally
            {
                if (File.Exists(path))
                    File.Delete(path);
                if (File.Exists(path + ".bak"))
                    File.Delete(path + ".bak");
            }
        }
        else if (smokeView is "projection-atlas" or "projection-regional" or "projection-mile" or "projection-earthlike" or "fine-borders")
        {
            setupMap = smokeView == "projection-earthlike" ? MapKind.Earthlike : MapKind.FullScaleEarth;
            if (smokeView == "projection-earthlike")
                setupSize = 1;
            setupPlayers = 2;
            setupFieldGuide = false;
            View.FogOfWarEnabled = false;
            settings.DetailGrid = true;
            StartCampaign();
            if (messageError)
                throw new InvalidOperationException(message);
            zoom = 1;
            pan = Vector2.Zero;
            subtileView = false;
            var point = EarthProjection.Project(-123, 38);
            double parent = SubtileGeometry.ParentWidthFeet(View);
            double fx = -parent / 2 + point.X * parent * View.Width;
            double fy = -parent * Math.Sqrt(3) / 4 + point.Y * parent * View.Height * Math.Sqrt(3) / 2;
            if (smokeView is "projection-mile" or "projection-earthlike" or "fine-borders")
            {
                subtileView = true;
                cameraFeetX = fx;
                cameraFeetY = fy;
                pixelsPerFoot = 18 / (ProjectedHexMap.WidthFeet(View) * HorizontalScale);
                ClampSubtileCamera();
                if (smokeView == "fine-borders")
                {
                    settings.MapLayers["borders"] = settings.MapLayers["territory"] = true;
                    var cells = projectedEarth!.VisibleCells(View, cameraFeetX, cameraFeetY,
                        MapArea.Width / (pixelsPerFoot * HorizontalScale), MapArea.Height / pixelsPerFoot).ToArray();
                    var land = cells.Where(c => c.ParentPlot >= 0 && c.Terrain is not (Terrain.Ocean or Terrain.Coast))
                        .Select(c => c.ParentPlot).Distinct().Order().ToArray();
                    if (land.Length < 2) throw new InvalidOperationException("Fine border fixture lacks adjoining inland plots.");
                    foreach (int plot in cells.Where(c => c.ParentPlot >= 0).Select(c => c.ParentPlot).Distinct())
                        campaign.State.TileOwners[plot] = plot == land[land.Length / 2] ? 0 : 1;
                }
            }
            else if (smokeView == "projection-regional")
            {
                zoom = 20;
                var target = Origin + new Vector2((float)(fx / ParentRadiusFeet * Radius * HorizontalScale), (float)(fy / ParentRadiusFeet * Radius));
                pan += MapArea.Center.ToVector2() - target;
                ClampMapCamera();
            }
        }
        else if (smokeView == "setup")
            OpenScreen(Screen.Setup);
        else if (smokeView is "earthlike" or "half-scale" or "full-scale")
        {
            setupMap = smokeView == "full-scale" ? MapKind.FullScaleEarth : smokeView == "half-scale" ? MapKind.ColossalEarth : MapKind.Earthlike;
            StartCampaign();
        }
        else if (smokeView != "menu")
            throw new ArgumentException("Unknown smoke view.");
    }

    private void UpdateSmokeAutoplay(GameTime gameTime, int turnBeforeAutoplay)
    {
        if (!smokeTest || smokeView != "background-autoplay")
            return;
        if (!IsActive && campaign.State.Turn > turnBeforeAutoplay)
            smokeUnfocusedTurns++;
        smokeBackgroundSeconds += gameTime.ElapsedGameTime.TotalSeconds;
        if (smokeBackgroundSeconds >= 50)
        {
            if (smokeUnfocusedTurns < 2)
                throw new InvalidOperationException($"Autoplay advanced only {smokeUnfocusedTurns} unfocused turns.");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(SaveGame.DefaultPath)!, "smoke-background-autoplay.txt"), $"Autoplay advanced {smokeUnfocusedTurns} turns while the actual game window was inactive.");
            Exit();
        }
    }

    private void CheckHomelandShading(string id)
    {
        var mask = historicalExtents.ReadMask(id);
        if (historicalExtents.Entries[id].Kind == "Unavailable") mask = EstimatedHomelandMask(id);
        var texture = HomelandMap(id, CivilizationColor(id));
        var pixels = new Color[texture.Width * texture.Height];
        texture.GetData(pixels);
        int outside = Enumerable.Range(0, pixels.Length).First(i =>
            homelandTerrain[i] is not (Terrain.Ocean or Terrain.Coast) && (mask.Length == 0 || mask[i] == 0));
        int ocean = Array.FindIndex(homelandTerrain, t => t is Terrain.Ocean or Terrain.Coast);
        if (pixels[outside].R >= 100 || pixels[outside].G >= 90 || pixels[outside].B >= 70 ||
            pixels[ocean].R < 170 || pixels[ocean].G < 150)
            throw new InvalidOperationException("Unhighlighted land was not shaded independently of the oceans: " + id);
        if (historicalExtents.Entries[id].Kind != "Culture")
        {
            int highlighted = Enumerable.Range(0, pixels.Length).Where(i =>
                homelandTerrain[i] is not (Terrain.Ocean or Terrain.Coast) && mask[i] != 0).MaxBy(i => mask[i]);
            var alternate = new Color[pixels.Length];
            HomelandMap(id, new Color(230, 126, 34)).GetData(alternate);
            if (mask[highlighted] == 255 && pixels[highlighted] != CivilizationColor(id) ||
                pixels[highlighted] == alternate[highlighted] || pixels[highlighted].R <= pixels[outside].R)
                throw new InvalidOperationException("The highlighted extent was shadowed or used a generic color: " + id);
        }
    }

    private bool TitleLettersOverlap(MapLetter first, MapLetter second)
    {
        var a = first.Corners(.4, titleLabelFontHeight);
        var b = second.Corners(.4, titleLabelFontHeight);
        bool Overlap(double x, double y) =>
            a.Max(p => p.X * x + p.Y * y) > b.Min(p => p.X * x + p.Y * y) &&
            b.Max(p => p.X * x + p.Y * y) > a.Min(p => p.X * x + p.Y * y);
        double c = Math.Cos(first.Angle), s = Math.Sin(first.Angle);
        return Overlap(c, s) && Overlap(-s, c);
    }

    private void RunSmokeFrame()
    {
        if (smokeTest && frames == 19) CheckCivilizationSwitchSmoke();
        if (smokeTest && smokeView == "autoplay" && frames == 119)
        {
            BuildButtons();
            if (!aiAutoplay || campaign.State.Turn < 2 || !buttons.Single(b => b.Caption == "STOP AUTOPLAY").Active)
                throw new InvalidOperationException("Autoplay did not advance through its highlighted council seal.");
            buttons.Single(b => b.Caption == "STOP AUTOPLAY").Activate();
            smokeStoppedTurn = campaign.State.Turn;
        }

        if (smokeTest && smokeView != "background-autoplay" && ++frames == (smokeView == "autoplay" ? 180 : 20))
        {
            if (smokeView == "main-menu" && (titleEarth is null || titleGradient is null || titleEarthBuilds != 1 ||
                titleSubregionEdges < 1000 || titleBorderPixels < 1000 ||
                titleIsolatedBorderPixels > titleBorderPixels / 20 || titleMapLabels.Count != titleLabelNames.Length ||
                titleMapLabels.Any(label => label.Letters.Any(letter => letter.ScaleY != TitleLabelHeight)) ||
                titleMapLabels.Any(label => label.Letters.Where((letter, index) =>
                    label.Letters.Skip(index + 1).Any(other => TitleLettersOverlap(letter, other))).Any()) ||
                titleMapLabels.Where((label, index) => titleMapLabels.Skip(index + 1).Any(other => label.Bounds.Intersects(other.Bounds))).Any()))
                throw new InvalidOperationException("The papyrus Earth menu failed complete collision-free lettering: " +
                    string.Join("; ", titleLabelFailures));
            if (smokeView is "studio-splash" or "title-splash" &&
                (Microsoft.Xna.Framework.Media.MediaPlayer.State != Microsoft.Xna.Framework.Media.MediaState.Playing ||
                Microsoft.Xna.Framework.Media.MediaPlayer.Queue.ActiveSong.Name != "MainMenuMusic"))
                throw new InvalidOperationException("Menu music was not playing from application startup.");
            if (smokeView == "fine-borders" && (fineCoastalEdges == 0 || fineInlandEdges == 0))
                throw new InvalidOperationException("Fine political outlines did not render both coastal and inland shared edges.");
            if (smokeView.StartsWith("connected-roads", StringComparison.Ordinal) &&
                (roadConnectionsDrawn == 0 || smokeView == "connected-roads-wrap" && roadConnectionsDrawn != 2))
                throw new InvalidOperationException($"{smokeView} rendered {roadConnectionsDrawn} connections; expected visible close-view or both wrapped edge segments.");
            if (smokeView.StartsWith("projection-", StringComparison.Ordinal) && (!ProjectedEarth || View.Tiles.Length != (smokeView == "projection-earthlike" ? 192 * 128 : 249 * 249) || smokeView == "projection-regional" && (earthRaster is null || earthRasterBuilds != 1) || (smokeView is "projection-mile" or "projection-earthlike") && (!subtileView || DetailScale != SubtileScale.OneMile)))
                throw new InvalidOperationException("Projected visuals changed gameplay dimensions or failed their cached detail level.");
            if (smokeView == "oaths" && (screen != Screen.Oaths || oathSubmitSelf != false || oathGold != 25 || campaign.State.Nations[0].Gold != smokeOathTreasury || campaign.State.Nations.Any(n => n.OverlordId is not null)))
                throw new InvalidOperationException("Editing an unsubmitted oath enacted terms or spent its concession.");
            if (smokeView == "cartography" && (countryLetterPlans.Count != 2 || countryLetterPlans.Values.Any(p => p.Letters.Length == 0 || p.Letters.Any(letter => letter.ScaleY < .35)) || countryLabelHits.Count != 2 || countryLetterPlans.Any(p => p.Value.Letters.Any(letter => !CountryLetterWithinTerritory(p.Key, p.Value.AnchorPlot, letter)))))
                throw new InvalidOperationException("Country labels did not fit owned land or civilization seals did not render.");
            if (smokeView == "construction" && (!selectionPopup || campaign.State.Settlements.First(c => c.Owner == 0).Structures.Count != 3 || buttons.Any(b => b.Caption == "SETTLEMENT DETAILS")))
                throw new InvalidOperationException("Municipal orders did not complete their districts and quarter.");
            if (smokeView == "autoplay")
            {
                if (aiAutoplay || campaign.State.Turn != smokeStoppedTurn)
                    throw new InvalidOperationException("Reclaiming command did not stop autoplay.");
                BuildButtons();
                buttons.Single(b => b.Caption == "AUTOPLAY").Activate();
                OpenScreen(Screen.Pause);
                if (aiAutoplay)
                    throw new InvalidOperationException("Opening a menu did not stop autoplay.");
                OpenScreen(Screen.World);
            }

            string directory = Path.GetDirectoryName(SaveGame.DefaultPath)!;
            Directory.CreateDirectory(directory);
            var data = new Color[GraphicsDevice.PresentationParameters.BackBufferWidth * GraphicsDevice.PresentationParameters.BackBufferHeight];
            GraphicsDevice.GetBackBufferData(data);
            using var image = new Texture2D(GraphicsDevice, GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
            image.SetData(data);
            string stem = smokeView == "menu" ? "smoke-test" : $"smoke-{smokeView}";
            using (var stream = File.Create(Path.Combine(directory, stem + ".png")))
                image.SaveAsPng(stream, image.Width, image.Height);
            File.WriteAllText(Path.Combine(directory, stem + ".txt"), $"Rendered {frames} frames; screen {screen}; map {View.Map}; {View.Width}x{View.Height}; {View.Tiles.Length} hexes; " + $"turn {View.Turn}; date {View.Date}; autoplay {aiAutoplay}; MonoGame DesktopGL.\n");
            if (smokeView == "main-menu")
                File.AppendAllText(Path.Combine(directory, stem + ".txt"),
                    $"Menu: {titleSubregionEdges} one-mile edges; {titleBorderPixels} border pixels; {titleIsolatedBorderPixels} isolated; {titleMapLabels.Count}/{titleLabelNames.Length} labels.\n");
            Exit();
        }
    }

    private readonly bool smokeTest;

    private readonly string smokeView;

    private int frames;

    private int smokeUnfocusedTurns;

    private double smokeBackgroundSeconds;

    private int smokeStoppedTurn;

    private int smokeOathTreasury;
}
