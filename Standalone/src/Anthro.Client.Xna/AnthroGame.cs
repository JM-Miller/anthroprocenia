using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame : Game
{
    private readonly GraphicsDeviceManager graphics;
    private readonly bool smokeTest;
    private readonly string smokeView;
    private SpriteBatch batch = null!;
    private Texture2D pixel = null!;
    private ScrollFont font = null!;
    private readonly Dictionary<string, Texture2D> icons = [];
    private BasicEffect effect = null!;
    private readonly RasterizerState clipped = new() { CullMode = CullMode.None, ScissorTestEnable = true };
    private readonly RasterizerState unclipped = new() { CullMode = CullMode.None };
    private Campaign campaign = Campaign.Create(7241);
    private MouseState previousMouse;
    private KeyboardState previousKeys;
    private Vector2 mouse, pan;
    private float zoom = 1;
    private int? selectedUnit, selectedCity;
    private int hover = -1, historyIndex = -1, frames;
    private bool help;
    private bool aiAutoplay;
    private double autoplayClock;
    private int smokeStoppedTurn;
    private int smokeOathTreasury;
    private string? confirmation;
    private (string Prompt, Action Execute)? diplomaticConfirmation;
    private string message = "A new chronicle begins. Select your gold company; right-click an adjacent land hex.";
    private bool messageError;
    private readonly List<Button> buttons = [];
    private static readonly Rectangle MapArea = new(0, 0, 1280, 900);
    private static readonly Color Ink = new(39, 25, 17), Light = new(242, 222, 181),
        Gold = Ink, Parchment = Ink, Muted = new(86, 64, 45),
        Teal = new(38, 87, 67), Red = new(144, 43, 29), OwnBanner = new(195, 142, 43);
    private World View => historyIndex < 0 ? campaign.State : campaign.History[historyIndex];
    private bool Live => historyIndex < 0;
    private float HorizontalScale => (float)EarthProjection.AspectRatio * View.Height / View.Width * 1.5f / MathF.Sqrt(3);
    private float BaseRadius => Math.Min((MapArea.Width - 24) / ((View.Width + .5f) * MathF.Sqrt(3) * HorizontalScale),
        (MapArea.Height - 24) / (View.Height * 1.5f + .5f));
    private float Radius => BaseRadius * zoom;
    private float MinimumMapZoom => MapCartography.FitHeightZoom(BaseRadius, View.Height, MapArea.Height);
    private float MapSpanPixels => View.Width * MathF.Sqrt(3) * Radius * HorizontalScale;
    private Vector2 Origin => new(MapArea.Center.X - (View.Width - .5f) * MathF.Sqrt(3) * Radius * HorizontalScale / 2 + pan.X,
        MapArea.Center.Y - (View.Height - 1) * 1.5f * Radius / 2 + pan.Y);
    private sealed record Button(Rectangle Bounds, string Caption, Action Activate, bool Enabled = true,
        bool Circular = false, string IconName = "", bool Translucent = false, Rectangle? Clip = null, string Description = "",
        bool Active = false)
    {
        public bool Contains(Vector2 point) => (Clip is not Rectangle clip || clip.Contains(point)) && (Circular ?
            Vector2.DistanceSquared(point, new Vector2(Bounds.Center.X, Bounds.Center.Y)) <= Bounds.Width * Bounds.Width / 4f :
            Bounds.Contains(point));
    }
    private double messageSeconds = 6;

    public AnthroGame(bool smokeTest, string smokeView = "menu")
    {
        this.smokeTest = smokeTest;
        this.smokeView = smokeView;
        graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280, PreferredBackBufferHeight = 900,
            SynchronizeWithVerticalRetrace = true, GraphicsProfile = GraphicsProfile.Reach,
            PreferredDepthStencilFormat = DepthFormat.Depth24
        };
        IsMouseVisible = true;
        Content.RootDirectory = "Content";
        Window.AllowUserResizing = true;
        Window.Title = "Anthroprocenia";
        TargetElapsedTime = TimeSpan.FromSeconds(1d / 60);
    }

    protected override void LoadContent()
    {
        batch = new SpriteBatch(GraphicsDevice);
        pixel = new Texture2D(GraphicsDevice, 1, 1);
        pixel.SetData([Color.White]);
        circle = new Texture2D(GraphicsDevice, 64, 64);
        circle.SetData(Enumerable.Range(0, 4096).Select(i =>
        {
            float alpha = Math.Clamp(32 - Vector2.Distance(new Vector2(i % 64, i / 64), new Vector2(31.5f)), 0, 1);
            return new Color(alpha, alpha, alpha, alpha);
        }).ToArray());
        string assets = Path.Combine(AppContext.BaseDirectory, "Assets");
        font = new ScrollFont(Path.Combine(assets, "Fonts"));
        foreach (string path in Directory.GetFiles(Path.Combine(assets, "Icons"), "*.png").Order())
        {
            using var stream = File.OpenRead(path);
            var texture = Texture2D.FromStream(GraphicsDevice, stream);
            var pixels = new Color[texture.Width * texture.Height];
            texture.GetData(pixels);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Color.FromNonPremultiplied(pixels[i].ToVector4());
            texture.SetData(pixels);
            icons.Add(Path.GetFileNameWithoutExtension(path), texture);
        }
        effect = new BasicEffect(GraphicsDevice) { VertexColorEnabled = true, World = Matrix.Identity, View = Matrix.Identity,
            Projection = Matrix.CreateOrthographicOffCenter(0, 1280, 900, 0, 0, 1) };
        selectedUnit = campaign.State.Units.First(u => u.Owner == 0).Id;
        selectedCity = campaign.State.Settlements.First(c => c.Owner == 0).Id;
        // Optional: uncomment the matching block in OptionalPresentation.cs first.
        // LoadOptionalLeaderModels();
        // optionalAudio = new OptionalAudioPlayer(Content);
        // optionalAudio.PlayEffect(AudioCue.Splash);
        ReadSettings();
        RefreshSaves();
        LoadGeography(assets);
        hudSurface = new UiSurface(GraphicsDevice);
        menuSurface = new UiSurface(GraphicsDevice);
        toastMotion.Reset(UiPose.Entering);
        if (smokeTest)
        {
            if (smokeView == "oaths")
            {
                campaign = Campaign.Create(7241, MapKind.Earthlike, 40, 24, players: 3);
                var opening = campaign.EndTurn(autoplay: true);
                if (!opening.Success) throw new InvalidOperationException(opening.Message);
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
                if (oathSubmitSelf != true) throw new InvalidOperationException("Submission terms were not exclusive.");
                buttons.Single(b => b.Caption.Contains("OUR SUBMISSION", StringComparison.Ordinal)).Activate();
                if (oathSubmitSelf is not null) throw new InvalidOperationException("A removed submission term was restored.");
                buttons.Single(b => b.Caption.Contains("THEIR SUBMISSION", StringComparison.Ordinal)).Activate();
                buttons.Single(b => b.Caption.StartsWith("GOLD CONCESSION", StringComparison.Ordinal)).Activate();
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
                campaign.State.Nations[0].Gold = 10000;
                OpenScreen(Screen.World);
                selectedUnit = null;
                selectedCity = city.Id;
                selectionPopup = true;
                foreach (string name in new[] { "Granary", "Market", "Commons District", "Exchange District", "Civic Quarter" })
                {
                    BuildSelectionButtons();
                    buttons.Single(b => b.Caption.StartsWith($"RAISE {name} - ", StringComparison.Ordinal)).Activate();
                    if (messageError) throw new InvalidOperationException(message);
                    BuildSelectionButtons();
                    buttons.Single(b => b.Caption.StartsWith("Commission for ", StringComparison.Ordinal)).Activate();
                    if (messageError) throw new InvalidOperationException(message);
                }
            }
            else if (smokeView == "autoplay")
            {
                hasCampaign = true;
                OpenScreen(Screen.World);
                BuildButtons();
                buttons.Single(b => b.Caption == "ENTRUST THE COUNCIL").Activate();
            }
            else if (smokeView == "setup") OpenScreen(Screen.Setup);
            else if (smokeView is "earthlike" or "half-scale" or "full-scale")
            {
                setupMap = smokeView == "full-scale" ? MapKind.FullScaleEarth :
                    smokeView == "half-scale" ? MapKind.ColossalEarth : MapKind.Earthlike;
                StartCampaign();
            }
            else if (smokeView != "menu") throw new ArgumentException("Unknown smoke view.");
        }
    }

    private (Viewport Viewport, float Scale) Layout()
    {
        if (drawingOverlayTarget) return (new Viewport(0, 0, 1280, 900), 1);
        float scale = Math.Min(GraphicsDevice.PresentationParameters.BackBufferWidth / 1280f,
            GraphicsDevice.PresentationParameters.BackBufferHeight / 900f);
        int width = Math.Max(1, (int)(1280 * scale)), height = Math.Max(1, (int)(900 * scale));
        return (new Viewport((GraphicsDevice.PresentationParameters.BackBufferWidth - width) / 2,
            (GraphicsDevice.PresentationParameters.BackBufferHeight - height) / 2, width, height), scale);
    }

    protected override void Update(GameTime gameTime)
    {
        var keys = Keyboard.GetState();
        var current = Mouse.GetState();
        var layout = Layout();
        mouse = new Vector2((current.X - layout.Viewport.X) / layout.Scale, (current.Y - layout.Viewport.Y) / layout.Scale);
        bool Press(Keys key) => keys.IsKeyDown(key) && previousKeys.IsKeyUp(key);
        bool left = current.LeftButton == ButtonState.Pressed && previousMouse.LeftButton == ButtonState.Released;
        bool right = current.RightButton == ButtonState.Pressed && previousMouse.RightButton == ButtonState.Released;
        if (StartupSplashActive)
        {
            int previousScene = startupTimeline.Scene;
            if (left || Press(Keys.Enter) || Press(Keys.Space) || Press(Keys.Escape))
            {
                // optionalAudio.PlayEffect(AudioCue.Confirm);
            }
            startupTimeline.Update(gameTime.ElapsedGameTime.TotalSeconds, left || Press(Keys.Enter) ||
                Press(Keys.Space) || Press(Keys.Escape));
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
            if (Press(Keys.Y))
            {
                // optionalAudio.PlayEffect(AudioCue.Confirm);
                if (confirmation == "QUIT") Exit();
                else if (confirmation == "MENU") OpenScreen(Screen.Title);
                else if (confirmation == "DIPLOMACY")
                    (diplomaticConfirmation ?? throw new InvalidOperationException("No diplomatic choice awaits confirmation.")).Execute();
                else StartCampaign();
                confirmation = null;
                diplomaticConfirmation = null;
            }
            else if (Press(Keys.N) || Press(Keys.Escape))
            {
                // optionalAudio.PlayEffect(AudioCue.Cancel);
                confirmation = null;
                diplomaticConfirmation = null;
            }
        }
        else if (help)
        {
            if (Press(Keys.F1) || Press(Keys.Escape) || left)
            {
                // optionalAudio.PlayEffect(AudioCue.Cancel);
                help = false;
            }
        }
        else if (selectionPopup && screen == Screen.World)
        {
            Vector2 mapMouse = mouse;
            mouse = UiPoint(menuSurface, mouse);
            BuildSelectionButtons();
            bool scrolling = UpdateScrollbars(current, left);
            if (Press(Keys.Escape)) selectionPopup = false;
            if (Press(Keys.F) && Live) ExecuteSelection(() => campaign.Found(0, selectedUnit ?? -1));
            if (Press(Keys.F5)) Save();
            if (Press(Keys.F9)) Load();
            if (Press(Keys.Space) && Live) { selectionPopup = false; EndTurn(); }
            if (left && !scrolling)
            {
                var button = buttons.FirstOrDefault(b => b.Contains(mouse));
                if (button is not null && button.Enabled)
                {
                    // optionalAudio.PlayEffect(AudioCue.Click);
                    button.Activate();
                }
                else if (!SelectionBounds.Contains(mouse)) SelectAt(mapMouse);
            }
            if (right && !SelectionBounds.Contains(mouse) && Live)
                ExecuteSelection(() => campaign.Move(0, selectedUnit ?? -1, Hit(mapMouse)));
            bool overPanel = SelectionBounds.Contains(mouse);
            mouse = mapMouse;
            UpdateMapCamera(keys, current, gameTime, !scrolling && !overPanel);
        }
        else if (screen != Screen.World)
        {
            Vector2 mapMouse = mouse;
            mouse = UiPoint(menuSurface, mouse);
            BuildFrontendButtons();
            bool scrolling = UpdateScrollbars(current, left);
            if (Press(Keys.Escape))
            {
                if (screen == Screen.Title) confirmation = "QUIT";
                else if (screen == Screen.Pause) OpenScreen(Screen.World);
                else OpenScreen(frontendReturn);
            }
            if (screen == Screen.Setup) EditSeed(keys);
            if (left && !scrolling)
            {
                var button = buttons.FirstOrDefault(b => b.Contains(mouse));
                if (button is not null && button.Enabled)
                {
                    // optionalAudio.PlayEffect(AudioCue.Click);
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
                    if (Live) chroniclePlaying = false;
                }
            }
            mouse = mapMouse;
        }
        else
        {
            draggingScrollbar = null;
            BuildButtons();
            if (Press(Keys.F1)) help = true;
            if (Press(Keys.Tab)) mapChrome = !mapChrome;
            if (Press(Keys.Escape)) OpenScreen(Screen.Pause);
            if (Press(Keys.N)) OpenScreen(Screen.Setup);
            if (Press(Keys.F5)) Save();
            if (Press(Keys.F9)) Load();
            if (Press(Keys.Space) && Live) EndTurn();
            if (Press(Keys.OemOpenBrackets)) Browse(-1);
            if (Press(Keys.OemCloseBrackets)) Browse(1);
            if (Press(Keys.F) && Live) ExecuteSelection(() => campaign.Found(0, selectedUnit ?? -1));
            if (left)
            {
                var button = buttons.FirstOrDefault(b => b.Contains(UiPoint(hudSurface, mouse)));
                if (button is not null)
                {
                    if (button.Enabled)
                    {
                        // optionalAudio.PlayEffect(AudioCue.Click);
                        button.Activate();
                    }
                }
                else if (MapArea.Contains(mouse)) SelectAt(mouse);
            }
            if (right && MapArea.Contains(mouse) && Live)
            {
                Act(campaign.Move(0, selectedUnit ?? -1, Hit(mouse)));
                if (selectedUnit is int id && campaign.State.Units.All(u => u.Id != id)) selectedUnit = null;
            }
            UpdateMapCamera(keys, current, gameTime);
            hover = MapArea.Contains(mouse) ? Hit(mouse) : -1;
        }
        if (aiAutoplay)
        {
            if (!IsActive && !smokeTest || screen != Screen.World || !Live || help || confirmation is not null || selectionPopup ||
                campaign.State.Winner is not null || campaign.State.AwaitingCivilization)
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
        // UpdateOptionalAudio();
        base.Update(gameTime);
    }

    private void UpdateMapCamera(KeyboardState keys, MouseState current, GameTime gameTime, bool pointerEnabled = true)
    {
        if (screen != Screen.World || help || confirmation is not null) return;
        ClampMapCamera();
        var direction = new Vector2((keys.IsKeyDown(Keys.Left) ? 1 : 0) - (keys.IsKeyDown(Keys.Right) ? 1 : 0),
            (keys.IsKeyDown(Keys.Up) ? 1 : 0) - (keys.IsKeyDown(Keys.Down) ? 1 : 0));
        if (direction != Vector2.Zero) PanMap(Vector2.Normalize(direction) * 420 * (float)gameTime.ElapsedGameTime.TotalSeconds);
        if (keys.IsKeyDown(Keys.Home))
        {
            if (previousKeys.IsKeyUp(Keys.Home))
            {
                // optionalAudio.PlayEffect(AudioCue.Zoom);
            }
            subtileView = false;
            pan = Vector2.Zero;
            zoom = MinimumMapZoom;
        }
        if (!pointerEnabled || !MapArea.Contains(mouse)) return;
        if (current.MiddleButton == ButtonState.Pressed && previousMouse.MiddleButton == ButtonState.Pressed)
            PanMap(new Vector2(current.X - previousMouse.X, current.Y - previousMouse.Y) / Layout().Scale);
        int wheel = current.ScrollWheelValue - previousMouse.ScrollWheelValue;
        if (wheel != 0) ZoomMap(Math.Pow(1.2, wheel / 120d), mouse);
    }

    private Vector2 Center(int plot)
    {
        if (subtileView) return SubtilePlotCenter(plot);
        var point = Origin + new Vector2(
            (plot % View.Width + (plot / View.Width % 2) * .5f) * MathF.Sqrt(3) * Radius * HorizontalScale,
            plot / View.Width * 1.5f * Radius);
        point.X += MathF.Round((MapArea.Center.X - point.X) / MapSpanPixels) * MapSpanPixels;
        return point;
    }

    private IEnumerable<float> VisibleMapCopies()
    {
        float half = MathF.Sqrt(3) * Radius * HorizontalScale / 2;
        for (int copy = -1; copy <= 1; copy++)
        {
            float offset = copy * MapSpanPixels;
            if (Origin.X + offset - half <= MapArea.Right && Origin.X + offset + MapSpanPixels >= MapArea.Left)
                yield return offset;
        }
    }

    private bool Visible(int plot)
    {
        var center = Center(plot);
        return center.X + Radius * HorizontalScale >= MapArea.Left && center.X - Radius * HorizontalScale <= MapArea.Right &&
            center.Y + Radius >= MapArea.Top && center.Y - Radius <= MapArea.Bottom;
    }

    private Vector2 Corner(Vector2 center, int i, float radius) =>
        center + new Vector2(MathF.Cos(MathHelper.ToRadians(60 * i - 30)),
            MathF.Sin(MathHelper.ToRadians(60 * i - 30))) * radius;

    private int Hit(Vector2 point)
    {
        if (subtileView)
        {
            var position = SubtilePosition(point);
            return SubtileGeometry.ParentPlot(View, position.XFeet, position.YFeet);
        }
        for (int plot = 0; plot < View.Tiles.Length; plot++)
        {
            Vector2 difference = point - Center(plot);
            float x = Math.Abs(difference.X) / HorizontalScale, y = Math.Abs(difference.Y);
            if (x <= MathF.Sqrt(3) * Radius / 2 && y <= Radius && MathF.Sqrt(3) * y + x <= MathF.Sqrt(3) * Radius)
                return plot;
        }
        return -1;
    }

    private void Select(int plot, int? unitId = null, bool preferCity = false)
    {
        if (plot < 0) return;
        if (!MapExplored(plot))
        {
            selectedUnit = selectedCity = null;
            selectionPopup = false;
            Act(CommandResult.Ok("These lands remain beyond your scouts' sight."));
            return;
        }
        var candidates = View.Units.Where(u => UnitOnMap(u) && Layer("units") && MapSeen(plot) && u.Plot == plot)
            .OrderBy(u => u.Owner == 0 ? 0 : 1).ThenBy(u => u.Id).ToArray();
        var unit = preferCity ? null : candidates.FirstOrDefault(u => u.Id == unitId) ?? candidates.FirstOrDefault();
        selectedUnit = unit?.Id;
        selectedCity = Layer("settlements") && MapSeen(plot) ? View.Settlements.FirstOrDefault(c => c.Plot == plot)?.Id : null;
        if (unit is not null) message = $"{View.Nations[unit.Owner].Name}: {Campaign.UnitName(unit)}. Right-click an adjacent hex to march or attack.";
        else message = $"{View.Tiles[plot].Terrain}. Select a company to issue orders.";
        // optionalAudio.PlayEffect(AudioCue.Select);
        messageError = false;
        selectionPopup = unit is not null || selectedCity is not null;
    }

    private void Act(CommandResult result)
    {
        // optionalAudio.PlayEffect(result.Success ? AudioCue.Success : AudioCue.Error);
        message = result.Message;
        messageError = !result.Success;
        messageSeconds = 6;
        if (result.Success)
        {
            territoryWorld = null;
            terrainWorld = null;
            campaign.RefreshExploration();
        }
    }
    private void EndTurn()
    {
        // optionalAudio.PlayEffect(AudioCue.Turn);
        Act(campaign.EndTurn(aiAutoplay));
        if (!messageError && settings.AutoSave && !smokeTest) Save(false);
        if (messageError || campaign.State.Winner is not null) StopAutoplay();
        if (campaign.State.AwaitingCivilization) OpenScreen(Screen.World);
    }
    private void StopAutoplay()
    {
        aiAutoplay = false;
        autoplayClock = 0;
    }
    private void ToggleAutoplay()
    {
        if (aiAutoplay)
        {
            StopAutoplay();
            Act(CommandResult.Ok("Your council awaits your orders."));
            return;
        }
        if (!Live || campaign.State.Winner is not null || campaign.State.AwaitingCivilization)
        {
            Act(CommandResult.Fail("Return to an active chronicle before entrusting your council."));
            return;
        }
        aiAutoplay = true;
        autoplayClock = 0;
        Act(CommandResult.Ok("Your council commands your people. Select this seal again to reclaim command."));
    }
    private void Save(bool announce = true)
    {
        if (!Live) { Act(CommandResult.Fail("Return to the present before saving.")); return; }
        try
        {
            SaveGame.Write(campaign, SaveGame.DefaultPath);
            RefreshSaves();
            // optionalAudio.PlayEffect(AudioCue.Save);
            if (announce) Act(CommandResult.Ok("Campaign saved in Local AppData / AnthroproceniaStandalone."));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        { Act(CommandResult.Fail($"Save failed: {error.Message}")); }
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
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        { Act(CommandResult.Fail($"Load failed: {error.Message}")); }
    }
    private void Browse(int direction)
    {
        StopAutoplay();
        // optionalAudio.PlayEffect(AudioCue.Scroll);
        int index = historyIndex < 0 ? campaign.History.Count : historyIndex;
        index = Math.Clamp(index + direction, 0, campaign.History.Count);
        historyIndex = index == campaign.History.Count ? -1 : index;
        selectedUnit = null;
        selectedCity = null;
        Act(CommandResult.Ok(Live ? "Returned to the present." : "The past stands recorded. Return to the present to issue orders."));
    }

    private void BuildButtons()
    {
        buttons.Clear();
        scrollbars.Clear();
        void Seal(int x, int y, string caption, string icon, Action action, bool enabled = true, bool active = false) =>
            buttons.Add(new Button(new Rectangle(x, y, 48, 48), caption, action, enabled, true, icon,
                Description: caption switch
                {
                    "RESTORE MAP CONTROLS [TAB]" => "Restore the council seals and atlas controls.",
                    "COUNCIL [ESC]" => "Open the council to preserve your chronicle, consult archives and preferences, or leave the atlas.",
                    "BRANCHING TREES" => "Examine branches of knowledge, customs, armaments and heritage, and choose research for your people.",
                    "GOVERNMENT / POLICIES" => "Review forms of government and customs, draft reforms, and ratify your chosen reforms.",
                    "DIPLOMATIC COUNCILS" => "Meet other peoples, review relations, and consider treaties and declarations.",
                    "WORLD CHRONICLE" => "Survey recorded turns. Return to the present before issuing new orders.",
                    "MAP VISIBILITY" => "Choose which realms, landmarks, routes and other details the atlas displays.",
                    "FOCUS COMPANY" => "Center the atlas on your selected company, or another of your companies if none is selected.",
                    "END TURN [SPACE]" => "Conclude your orders so other peoples may act and your settlements may gather their yields.",
                    "RETURN TO THE PRESENT" => "Leave the recorded past and return to the latest turn, where your people await orders.",
                    "ENTRUST THE COUNCIL" => "Entrust your people's companies, research and settlements to the council; advance one month each second. Menus and succession return command to you.",
                    "RECLAIM COMMAND" => "Reclaim command from your council and stop the passing months.",
                    _ => throw new InvalidOperationException($"Missing council-seal explanation: {caption}")
                }, Active: active));
        if (!mapChrome)
        {
            Seal(616, 830, "RESTORE MAP CONTROLS [TAB]", "world", () => mapChrome = true);
            return;
        }
        Seal(20, 20, "COUNCIL [ESC]", "council", () => OpenScreen(Screen.Pause));
        Seal(80, 20, "BRANCHING TREES", "writing", () => OpenProgression(false), Live);
        Seal(140, 20, "GOVERNMENT / POLICIES", "council", () => OpenProgression(true), Live);
        Seal(200, 20, "DIPLOMATIC COUNCILS", "diplomacy", () => OpenScreen(Screen.Diplomacy));
        Seal(260, 20, "WORLD CHRONICLE", "chronicle", () => OpenScreen(Screen.Chronicle));
        Seal(320, 20, "MAP VISIBILITY", "world", () => OpenScreen(Screen.Layers));
        Seal(380, 20, "FOCUS COMPANY", "founder", FocusCompany, View.Units.Any(u => u.Owner == 0));
        Seal(1150, 830, aiAutoplay ? "RECLAIM COMMAND" : "ENTRUST THE COUNCIL", "council", ToggleAutoplay,
            Live && campaign.State.Winner is null && !campaign.State.AwaitingCivilization, aiAutoplay);
        Seal(1210, 830, Live ? "END TURN [SPACE]" : "RETURN TO THE PRESENT", "chronicle", Live ? EndTurn : Present);
    }

    protected override void Draw(GameTime gameTime)
    {
        bool mapUnderlay = screen == Screen.World || MapOverlay;
        GraphicsDevice.Clear(mapUnderlay ? OceanColor : GlassBackground);
        var layout = Layout();
        GraphicsDevice.Viewport = layout.Viewport;
        if (StartupSplashActive)
        {
            DrawStartupSplash(layout.Scale);
            base.Draw(gameTime);
            return;
        }
        RenderUiSurface(hudSurface, mapUnderlay ? mapChrome ? "atlas" : "atlas-hidden" : null, 0, DrawInterface);
        string? menuKey = screen != Screen.World || help || confirmation is not null || selectionPopup
            ? $"{screen}:{help}:{confirmation}:{(selectionPopup ? selectedUnit : null)}:{(selectionPopup ? selectedCity : null)}" : null;
        RenderUiSurface(menuSurface, menuKey, help || confirmation is not null ? .55f : MapOverlay ? .36f : 0, () =>
        {
            if (screen != Screen.World) DrawFrontend();
            if (help || confirmation is not null) DrawModal();
            else if (screen == Screen.World && selectionPopup) DrawSelectionPopup();
        });
        GraphicsDevice.Clear(mapUnderlay ? OceanColor : GlassBackground);
        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: Matrix.CreateScale(layout.Scale));
        Fill(MapArea, mapUnderlay ? OceanColor : GlassBackground);
        if (!mapUnderlay)
        {
            batch.Draw(circle, new Rectangle(-320, -420, 1600, 1600), new Color(44, 91, 123) * .1f);
            batch.Draw(circle, new Rectangle(650, 200, 1100, 1100), new Color(75, 139, 137) * .06f);
        }
        drawingUi = false;
        batch.End();
        if (mapUnderlay)
        {
        sight = Campaign.VisiblePlots(View);
        EnsureTerritory();
        EnsureGeographicMembership();
        GraphicsDevice.ScissorRectangle = new Rectangle(layout.Viewport.X + (int)(MapArea.X * layout.Scale),
            layout.Viewport.Y + (int)(MapArea.Y * layout.Scale), (int)(MapArea.Width * layout.Scale), (int)(MapArea.Height * layout.Scale));
        GraphicsDevice.BlendState = BlendState.AlphaBlend;
        GraphicsDevice.DepthStencilState = DepthStencilState.None;
        GraphicsDevice.RasterizerState = clipped;
        if (subtileView) DrawSubtiles(layout.Scale);
        else
        {
            DrawTerrain();
            DrawGeography();
            batch.Begin(samplerState: SamplerState.PointClamp, rasterizerState: clipped, transformMatrix: Matrix.CreateScale(layout.Scale));
            DrawFeatureLayers();
            DrawMapDetails();
            DrawCountriesAndRelations();
            batch.End();
        }
        // DrawOptionalLeaderScene(layout.Viewport, layout.Scale);
        }
        CompositeUiSurface(hudSurface);
        CompositeUiSurface(menuSurface);
        base.Draw(gameTime);
        if (smokeTest && smokeView == "autoplay" && frames == 119)
        {
            BuildButtons();
            if (!aiAutoplay || campaign.State.Turn < 2 ||
                !buttons.Single(b => b.Caption == "RECLAIM COMMAND").Active)
                throw new InvalidOperationException("Autoplay did not advance through its highlighted council seal.");
            buttons.Single(b => b.Caption == "RECLAIM COMMAND").Activate();
            smokeStoppedTurn = campaign.State.Turn;
        }
        if (smokeTest && ++frames == (smokeView == "autoplay" ? 180 : 20))
        {
            if (smokeView == "oaths" && (screen != Screen.Oaths || oathSubmitSelf != false || oathGold != 25 ||
                campaign.State.Nations[0].Gold != smokeOathTreasury ||
                campaign.State.Nations.Any(n => n.OverlordId is not null)))
                throw new InvalidOperationException("Editing an unsubmitted oath enacted terms or spent its concession.");
            if (smokeView == "cartography" &&
                (countryLetterPlans.Count != 2 || countryLetterPlans.Values.Any(p => p.Letters.Length == 0 ||
                    p.Letters.Any(letter => letter.ScaleY < .35)) || countryLabelHits.Count != 2 ||
                    countryLetterPlans.Any(p => p.Value.Letters.Any(letter =>
                        !CountryLetterWithinTerritory(p.Key, p.Value.AnchorPlot, letter)))))
                throw new InvalidOperationException("Country labels did not fit owned land or civilization seals did not render.");
            if (smokeView == "construction" &&
                (!selectionPopup || campaign.State.Settlements.First(c => c.Owner == 0).Structures.Count != 3 ||
                    !buttons.Any(b => b.Caption == "MUNICIPAL RECORD")))
                throw new InvalidOperationException("Municipal orders did not complete their districts and quarter.");
            if (smokeView == "autoplay")
            {
                if (aiAutoplay || campaign.State.Turn != smokeStoppedTurn)
                    throw new InvalidOperationException("Reclaiming command did not stop autoplay.");
                BuildButtons();
                buttons.Single(b => b.Caption == "ENTRUST THE COUNCIL").Activate();
                OpenScreen(Screen.Pause);
                if (aiAutoplay) throw new InvalidOperationException("Opening a menu did not stop autoplay.");
                OpenScreen(Screen.World);
            }
            string directory = Path.GetDirectoryName(SaveGame.DefaultPath)!;
            Directory.CreateDirectory(directory);
            var data = new Color[GraphicsDevice.PresentationParameters.BackBufferWidth * GraphicsDevice.PresentationParameters.BackBufferHeight];
            GraphicsDevice.GetBackBufferData(data);
            using var image = new Texture2D(GraphicsDevice, GraphicsDevice.PresentationParameters.BackBufferWidth,
                GraphicsDevice.PresentationParameters.BackBufferHeight);
            image.SetData(data);
            string stem = smokeView == "menu" ? "smoke-test" : $"smoke-{smokeView}";
            using (var stream = File.Create(Path.Combine(directory, stem + ".png")))
                image.SaveAsPng(stream, image.Width, image.Height);
            File.WriteAllText(Path.Combine(directory, stem + ".txt"),
                $"Rendered {frames} frames; screen {screen}; map {View.Map}; {View.Width}x{View.Height}; {View.Tiles.Length} hexes; " +
                $"turn {View.Turn}; date {View.Date}; autoplay {aiAutoplay}; MonoGame DesktopGL.\n");
            Exit();
        }
    }

    private void DrawTerrain()
    {
        if (terrainWorld != View) BuildTerrain();
        GraphicsDevice.SetVertexBuffer(terrainBuffer);
        foreach (float offset in VisibleMapCopies())
        {
            effect.World = Matrix.CreateScale(Radius * HorizontalScale, Radius, 1) *
                Matrix.CreateTranslation(Origin.X + offset, Origin.Y, 0);
            foreach (var pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                for (int start = 0; start < terrainVertexCount; start += 60000)
                    GraphicsDevice.DrawPrimitives(PrimitiveType.TriangleList, start, Math.Min(60000, terrainVertexCount - start) / 3);
            }
        }
        effect.World = Matrix.Identity;
    }

    private VertexBuffer? terrainBuffer;
    private World? terrainWorld;
    private int terrainVertexCount;

    private void BuildTerrain()
    {
        List<VertexPositionColor> vertices = [];
        void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            vertices.Add(new VertexPositionColor(new Vector3(a, 0), color));
            vertices.Add(new VertexPositionColor(new Vector3(b, 0), color));
            vertices.Add(new VertexPositionColor(new Vector3(c, 0), color));
        }
        for (int plot = 0; plot < View.Tiles.Length; plot++)
        {
            Vector2 center = new((plot % View.Width + (plot / View.Width % 2) * .5f) * MathF.Sqrt(3),
                plot / View.Width * 1.5f);
            var terrain = View.Tiles[plot].Terrain;
            Color color = PlotColor(plot);
            for (int i = 0; i < 6; i++) Triangle(center, Corner(center, i, 1), Corner(center, i + 1, 1), color);
            if (!MapExplored(plot) || !Layer("naturalFeatures")) continue;
            if (terrain is Terrain.Forest or Terrain.Jungle)
                for (int i = -1; i <= 1; i++)
                {
                    var tree = center + new Vector2(i * .4f, i == 0 ? -.15f : .12f);
                    Triangle(tree + new Vector2(0, -.5f), tree + new Vector2(-.23f, .22f),
                        tree + new Vector2(.23f, .22f), new Color(28, 61, 48));
                }
            if (terrain is Terrain.Hills or Terrain.Mountain)
            {
                Triangle(center + new Vector2(-.6f, .25f), center + new Vector2(0, -.55f),
                    center + new Vector2(.55f, .25f), new Color(71, 83, 70));
                Triangle(center + new Vector2(-.15f, -.3f), center + new Vector2(0, -.55f),
                    center + new Vector2(.16f, -.3f), new Color(197, 194, 153));
            }
        }
        terrainBuffer?.Dispose();
        terrainVertexCount = vertices.Count;
        terrainBuffer = new VertexBuffer(GraphicsDevice, VertexPositionColor.VertexDeclaration, vertices.Count, BufferUsage.WriteOnly);
        terrainBuffer.SetData(vertices.ToArray());
        terrainWorld = View;
    }

    private void Fill(Rectangle rectangle, Color color) => batch.Draw(pixel, rectangle, color);
    private void Line(Vector2 from, Vector2 to, Color color, float thickness = 1)
    {
        var delta = to - from;
        batch.Draw(pixel, from, null, color, MathF.Atan2(delta.Y, delta.X), Vector2.Zero, new Vector2(delta.Length(), thickness), SpriteEffects.None, 0);
    }
    private void Frame(Rectangle rectangle, Color color)
    {
        Fill(new Rectangle(rectangle.X, rectangle.Y, rectangle.Width, 1), color);
        Fill(new Rectangle(rectangle.X, rectangle.Bottom - 1, rectangle.Width, 1), color);
        Fill(new Rectangle(rectangle.X, rectangle.Y, 1, rectangle.Height), color);
        Fill(new Rectangle(rectangle.Right - 1, rectangle.Y, 1, rectangle.Height), color);
    }
    private void Hex(Vector2 center, float radius, Color color, float width = 1)
    {
        for (int i = 0; i < 6; i++) Line(Corner(center, i, radius), Corner(center, i + 1, radius), color, width);
    }
    private void MapHex(Vector2 center, float radius, Color color, float width = 1)
    {
        Vector2 Point(int i)
        {
            Vector2 corner = Corner(Vector2.Zero, i, radius);
            return center + new Vector2(corner.X * HorizontalScale, corner.Y);
        }
        for (int i = 0; i < 6; i++) Line(Point(i), Point(i + 1), color, width);
    }
    private void DrawMapDetails()
    {
        EnsureTerritory();
        for (int plot = 0; plot < View.Tiles.Length; plot++)
        {
            if (!Visible(plot) || !MapExplored(plot)) continue;
            var center = Center(plot);
            DrawLayerDetails(plot, center);
            if (Radius < 6) continue;
            if (settings.ShowGrid && View.Tiles[plot].IsLand) MapHex(center, Radius, Color.White * .065f);
            if (Layer("roads") && View.Tiles[plot].Road)
                Line(center - new Vector2(Radius * .55f, 0), center + new Vector2(Radius * .55f, 0), Gold * .7f, 3);
            if (plot == hover) MapHex(center, Radius * .96f, Parchment * .85f, 2);
        }
        foreach (var city in View.Settlements)
        {
            if (!Layer("settlements") || !MapSeen(city.Plot) || !Visible(city.Plot)) continue;
            var center = Center(city.Plot);
            Color color = BannerColor(city.Owner);
            if (Radius < 7)
            {
                if (Layer("buildingDots")) Fill(new Rectangle((int)center.X - 2, (int)center.Y - 2, 4, 4), color);
                continue;
            }
            if (Layer("buildingDots"))
            {
            Hex(center, Radius * .64f, color, 2);
            Fill(new Rectangle((int)center.X - 9, (int)center.Y - 10, 18, 15), Ink);
            Fill(new Rectangle((int)center.X - 8, (int)center.Y - 9, 5, 14), color);
            Fill(new Rectangle((int)center.X + 3, (int)center.Y - 9, 5, 14), color);
            Fill(new Rectangle((int)center.X - 4, (int)center.Y - 4, 8, 8), color);
            }
            if (city.Unrest > 0 && Layer("occupationStripes"))
                for (int i = -1; i <= 1; i++) Line(center + new Vector2(-12, i * 6), center + new Vector2(12, i * 6 - 6), Red, 2);
            if (Layer("townLabels")) DrawAtlasLabel(city.Name, center + new Vector2(0, 27), Ink);
            if (Layer("buildingLabels"))
            {
                var names = new List<string>();
                names.AddRange(ConstructionCatalog.Structures.Where(s => Campaign.HasStructure(city, s)).Select(s => s.Name));
                names.AddRange(city.KitBuildings.Select(id => CivilizationCatalog.Get(id).UniqueBuildingName));
                DrawAtlasLabel(string.Join(" / ", names), center + new Vector2(0, 46), Ink);
            }
        }
        foreach (var unit in View.Units.OrderBy(u => u.Id))
        {
            if (!UnitOnMap(unit) || !Layer("units") || !MapSeen(unit.Plot) || !Visible(unit.Plot)) continue;
            var center = UnitCenter(unit);
            Color color = BannerColor(unit.Owner);
            if (Radius < 7)
            {
                if (Layer("unitDots")) Fill(new Rectangle((int)center.X - 1, (int)center.Y - 1, 3, 3), color);
                continue;
            }
            Hex(center, 14, new Color(232, 210, 159), 9);
            Hex(center, 14, selectedUnit == unit.Id ? Color.White : color, 2);
            Icon(UnitIcon(unit),
                new Rectangle((int)center.X - 13, (int)center.Y - 13, 26, 26), Ink);
            Fill(new Rectangle((int)center.X - 8, (int)center.Y + 11, 16, 3), Ink);
            Fill(new Rectangle((int)center.X - 8, (int)center.Y + 11, Math.Max(1, unit.Health * 16 / 100), 2), color);
            if (Layer("previousMovement") && unit.PreviousPlot >= 0 && View.Turn - unit.PreviousMoveTurn <= 1)
            {
                Vector2 from = WrapNear(Center(unit.PreviousPlot), center), delta = center - from;
                if (delta.LengthSquared() > 1)
                {
                    delta = Vector2.Normalize(delta);
                    var side = new Vector2(-delta.Y, delta.X);
                    Line(from, center, color * .7f, 2);
                    Line(center, center - delta * 9 + side * 4, color, 2);
                    Line(center, center - delta * 9 - side * 4, color, 2);
                }
            }
            if (selectedUnit == unit.Id)
            {
                if (Campaign.UnitType(unit)?.Role == UnitRole.SupplyLine) DrawSupplyRadius(unit);
                foreach (int neighbor in View.Neighbors(unit.Plot))
                    if (View.Tiles[neighbor].IsLand) MapHex(Center(neighbor), Radius * .88f, Parchment * .55f);
            }
        }
    }

    private void PanelBox(Rectangle rectangle, string title)
    {
        GlassPanel(rectangle);
        Icon(title.Contains("CHRONICLE") ? "chronicle" : title.Contains("COUNCIL") ? "council" : "writing",
            new Rectangle(rectangle.X + 14, rectangle.Y + 10, 28, 28), Ink);
        font.Draw(batch, title, rectangle.X + 52, rectangle.Y + 18, Gold);
        Line(new Vector2(rectangle.X + 18, rectangle.Y + 43), new Vector2(rectangle.Right - 18, rectangle.Y + 43), Light * .16f);
    }

    private void DrawInterface()
    {
        var nation = View.Nations[0];
        if (mapChrome)
        {
        GlassPanel(new Rectangle(455, 20, 800, 46), radius: 14);
        font.Draw(batch, $"{nation.Name}  |  {View.Date}  |  TURN {View.Turn}", 470, 29, Ink, 1);
        font.Draw(batch, $"GOLD {nation.Gold}   KNOWLEDGE {nation.Science}   CULTURE {nation.Culture}   PEOPLES {View.Nations.Count}" +
            (Live ? "" : "   / RECORDED HISTORY"), 470, 49, Ink, 1);
        }
        BuildButtons();
        DrawButtons();
        if (subtileView && mapChrome) DrawSubtileLegend();
        if (toastMotion.Pose.Opacity > 0)
        {
            int offset = (int)toastMotion.Pose.OffsetY;
            float opacity = (float)toastMotion.Pose.Opacity;
            GlassPanel(new Rectangle(20, 846 + offset, 1115, 37), radius: 12, opacity: opacity);
            font.Wrapped(batch, toastText, 30, 855 + offset, 130, (toastError ? Red : Ink) * opacity, 2);
        }
        if (View.Winner is int winner)
        {
            PanelBox(new Rectangle(196, 315, 610, 160), "A CHAPTER CLOSES");
            font.Draw(batch, View.Nations[winner].Name, 224, 379, winner == 0 ? Gold : Teal, 3);
            font.Draw(batch, "PREVAILS. EXPLORE THE CHRONICLE OR BEGIN ANEW.", 224, 430, Parchment, 1);
        }
    }

    private void DrawButtons()
    {
        foreach (var group in buttons.GroupBy(b => b.Clip))
        {
            void DrawGroup()
            {
                foreach (var button in group) DrawGlassButton(button);
            }
            if (group.Key is Rectangle clip) DrawUiClipped(clip, DrawGroup);
            else DrawGroup();
        }
        DrawScrollbars();
        DrawButtonTooltip(buttons.FirstOrDefault(b => b.Contains(mouse)));
    }

    private void DrawGlassButton(Button button)
    {
        bool hot = button.Contains(mouse) && button.Enabled;
        float glow = ButtonGlow(button, hot);
        GlassPanel(button.Bounds, hot || button.Active, button.Enabled, button.Circular ? button.Bounds.Width / 2 : 10, glow: glow);
        if (button.Circular)
        {
            Icon(button.IconName, new Rectangle(button.Bounds.X + 8, button.Bounds.Y + 8, 32, 32),
                button.Enabled ? Light : Muted);
            return;
        }
        string glyph = button.Caption switch
        {
            "GUARD" => "guard", "FOUNDER" => "founder", "GRANARY" => "granary", "MARKET" => "market",
            "SAVE" or "LOAD" or "PRESENT" => "chronicle",
            "COMMISSION WITH GOLD" => "gold", "NEW GAME" or "BEGIN CHRONICLE" => "world",
            _ when button.Caption.StartsWith("RECRUIT", StringComparison.Ordinal) => "guard",
            _ => "writing"
        };
        Color buttonInk = button.Enabled ? Light : Muted;
        Icon(glyph, new Rectangle(button.Bounds.X + 5, button.Bounds.Center.Y - 13, 26, 26), buttonInk);
        int size = button.Translucent || font.Width(button.Caption) + 40 > button.Bounds.Width ? 1 : 2;
        font.Draw(batch, FitText(button.Caption, button.Bounds.Width - 39, size),
            button.Bounds.X + 36, button.Bounds.Center.Y - 6, buttonInk, size);
    }

    private string FitText(string text, int width, int size)
    {
        if (font.Width(text, size) <= width) return text;
        while (text.Length > 0 && font.Width(text + "...", size) > width) text = text[..^1];
        return text + "...";
    }

    private string[] WrapText(string text, int width, int size)
    {
        var lines = new List<string>();
        string line = "";
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && font.Width(candidate, size) > width) { lines.Add(line); line = word; }
            else line = candidate;
        }
        if (line.Length > 0) lines.Add(line);
        return lines.ToArray();
    }

    private void DrawModal()
    {
        PanelBox(new Rectangle(150, 135, 980, 620), help ? "THE FIRST CHRONICLE - FIELD GUIDE" : "BEFORE YOU DEPART");
        string[] lines = help
            ? ["YOU COMMAND THE GOLD BANNERS AMONG 300 PEOPLES.",
               "LEFT CLICK: SELECT A COMPANY OR SETTLEMENT.",
               "ORDER SCROLLS LIST AVAILABLE ACTIONS AND STACKED COMPANIES.",
               "RIGHT CLICK: MOVE OR ATTACK AN ADJACENT LAND HEX.",
               "ROUGH LAND COSTS 2 MOVEMENT. BOATS AND AIRCRAFT HAVE THEIR OWN DOMAINS.",
               "SPACE: END TURN. F: FOUND WITH SELECTED FOUNDERS.",
               "SELECT A HOLD TO QUEUE WORK OR COMMISSION WITH GOLD.",
               "GRANARIES ADD FOOD. MARKETS ADD GOLD. CITIES HEAL.",
               "F5 SAVES. F9 LOADS. EACH END TURN ALSO AUTOSAVES.",
               "ROUND SEALS OPEN KNOWLEDGE, DIPLOMACY, HISTORY AND MAP LAYERS.",
               "ARROWS / MIDDLE DRAG: PAN. WHEEL: ZOOM DOWN TO FIVE-FOOT HEXES.",
               "N: NEW WORLD. ESC: COUNCIL MENU. Y / N: CONFIRM / CANCEL.",
               "CAPTURE EVERY ENEMY HOLD TO PREVAIL.",
               "CHOOSE A SUCCESSOR AT THE DAWN OF EACH NEW ERA.",
               "TAB: HIDE / RESTORE CONTROLS. FOG FOLLOWS YOUR SCOUTS.",
               "F1, ESC OR CLICK TO CLOSE."]
            : ["SAVE WITH F5 BEFORE LEAVING IF YOU WANT TO KEEP",
               "MOVES MADE SINCE THE LAST END TURN.",
               "", confirmation == "QUIT" ? "QUIT THIS CHRONICLE?" :
               confirmation == "MENU" ? "RETURN TO THE MAIN MENU? YOUR CURRENT CHRONICLE REMAINS IN MEMORY." :
               confirmation == "DIPLOMACY" ? diplomaticConfirmation!.Value.Prompt :
               "BEGIN A NEW WORLD AND DISCARD UNSAVED PLAY?",
               "PRESS Y TO CONFIRM. PRESS N OR ESC TO CANCEL."];
        int y = 204;
        foreach (string line in lines)
        {
            font.Draw(batch, line, 178, y, line.Contains("PROTOTYPE") ? Red : Parchment);
            y += 31;
        }
    }

    protected override void UnloadContent()
    {
        // optionalAudio.Stop();
        hudSurface.Dispose();
        menuSurface.Dispose();
        effect.Dispose();
        terrainBuffer?.Dispose();
        coastlineBuffer?.Dispose();
        riverBuffer?.Dispose();
        batch.Dispose();
        pixel.Dispose();
        circle.Dispose();
        font.Dispose();
        foreach (var icon in icons.Values) icon.Dispose();
        clipped.Dispose();
        unclipped.Dispose();
        base.UnloadContent();
    }

    private void Icon(string name, Rectangle target, Color tint)
    {
        if (drawingUi)
        {
            if (tint == Ink) tint = Light;
            else if (tint == Muted) tint = new Color(150, 173, 191);
            else if (tint == Teal) tint = new Color(147, 226, 205);
            else if (tint == Red) tint = new Color(255, 156, 142);
        }
        batch.Draw(icons[name], target, tint);
    }

    private void Present()
    {
        // optionalAudio.PlayEffect(AudioCue.Select);
        historyIndex = -1;
    }

}
