using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame : Game
{
    private readonly GraphicsDeviceManager graphics;
    private SpriteBatch batch = null!;
    private Texture2D pixel = null!;
    private ScrollFont font = null!;
    private BasicEffect effect = null!;
    private readonly RasterizerState clipped = new() { CullMode = CullMode.None, ScissorTestEnable = true };
    private readonly RasterizerState unclipped = new() { CullMode = CullMode.None };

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
        optionalAudio = new OptionalAudioPlayer(Content);
        optionalAudio.SetScene(false, false);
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
        LoadIcons(assets);
        effect = new BasicEffect(GraphicsDevice) { VertexColorEnabled = true, World = Matrix.Identity, View = Matrix.Identity,
            Projection = Matrix.CreateOrthographicOffCenter(0, 1280, 900, 0, 0, 1) };
        selectedUnit = campaign.State.Units.First(u => u.Owner == 0).Id;
        selectedCity = campaign.State.Settlements.First(c => c.Owner == 0).Id;
        // Optional: uncomment the matching block in OptionalPresentation.cs first.
        // LoadOptionalLeaderModels();
        // optionalAudio.PlayEffect(AudioCue.Splash);
        ReadSettings();
        RefreshSaves();
        LoadGeography(assets);
        LoadCivilizationArt(assets);
        hudSurface = new UiSurface(GraphicsDevice);
        menuSurface = new UiSurface(GraphicsDevice);
        toastMotion.Reset(UiPose.Entering);
        if (smokeTest) SetupSmokeView();
    }

    protected override void Draw(GameTime gameTime)
    {
        bool mapUnderlay = screen == Screen.World || MapOverlay;
        GraphicsDevice.Clear(mapUnderlay ? OceanColor : GlassBackground);
        var layout = Layout();
        GraphicsDevice.Viewport = layout.Viewport;
        UpdateOptionalMusic(!StartupSplashActive && mapUnderlay);
        if (StartupSplashActive)
        {
            DrawStartupSplash(layout.Scale);
            base.Draw(gameTime);
            RunSmokeFrame();
            return;
        }
        RenderUiSurface(hudSurface, mapUnderlay && screen != Screen.SwitchCivilization ? mapChrome ? "atlas" : "atlas-hidden" : null, 0, DrawInterface);
        string? menuKey = screen != Screen.World || help || confirmation is not null || selectionPopup
            ? $"{screen}:{help}:{confirmation}:{(selectionPopup ? selectedUnit : null)}:{(selectionPopup ? selectedCity : null)}" : null;
        RenderUiSurface(menuSurface, menuKey, help || confirmation is not null ? .55f : screen == Screen.SwitchCivilization ? 0 : MapOverlay ? .36f : 0, () =>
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
            batch.Begin(samplerState: SamplerState.LinearClamp, rasterizerState: clipped, transformMatrix: Matrix.CreateScale(layout.Scale));
            DrawFeatureLayers();
            DrawMapDetails();
            DrawCountriesAndRelations();
            DrawCivilizationSwitchHighlight();
            batch.End();
        }
        // DrawOptionalLeaderScene(layout.Viewport, layout.Scale);
        }
        CompositeUiSurface(hudSurface);
        CompositeUiSurface(menuSurface);
        DrawGamepadOverlay(layout.Scale);
        base.Draw(gameTime);
        RunSmokeFrame();
    }

    protected override void UnloadContent()
    {
        titleEarth?.Dispose();
        titleGradient?.Dispose();
        earthCoverage?.Dispose();
        earthAtlas?.Dispose();
        earthRaster?.Dispose();
        earthPolitical?.Dispose();
        optionalAudio.Dispose();
        hudSurface.Dispose();
        menuSurface.Dispose();
        effect.Dispose();
        terrainBuffer?.Dispose();
        coastlineBuffer?.Dispose();
        riverBuffer?.Dispose();
        batch.Dispose();
        pixel.Dispose();
        circle.Dispose();
        switchShadow?.Dispose();
        font.Dispose();
        foreach (var icon in icons.Values) icon.Dispose();
        foreach (var icon in monochromeIcons.Values) icon.Dispose();
        foreach (var scene in civilizationScenes.Values) scene.Texture.Dispose();
        foreach (var map in homelandMaps.Values) map.Texture.Dispose();
        clipped.Dispose();
        unclipped.Dispose();
        base.UnloadContent();
    }

}
