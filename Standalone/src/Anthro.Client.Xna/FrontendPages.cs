using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private sealed record FrontendPage(string Title, Action Draw, Action? BuildButtons = null,
        Func<Screen>? Back = null, bool ShowClose = true, bool StandardPanel = true,
        Action<KeyboardState>? EditInput = null,
        Func<MouseState, bool, KeyboardState, double, bool>? UpdateScrolling = null);

    private Dictionary<Screen, FrontendPage>? frontendPages;

    private FrontendPage Page(Screen target)
    {
        frontendPages ??= CreateFrontendPages();
        return frontendPages.TryGetValue(target, out var page) ? page :
            throw new InvalidOperationException($"No frontend page is registered for {target}.");
    }

    private Dictionary<Screen, FrontendPage> CreateFrontendPages()
    {
        var pages = new Dictionary<Screen, FrontendPage>
        {
            [Screen.Title] = new("MAIN MENU", DrawTitlePage, BuildTitlePage, ShowClose: false, StandardPanel: false),
            [Screen.Setup] = new("NEW GAME", DrawSetupPage, BuildSetupPage, EditInput: EditSetupInput),
            [Screen.AdvancedSetup] = new("ADVANCED NEW GAME", DrawAdvancedSetupPage, BuildSetupPage,
                Back: () => Screen.Setup, EditInput: EditSetupInput),
            [Screen.Pause] = new("PAUSE", DrawPausePage, BuildPausePage, ShowClose: false),
            [Screen.SwitchCivilization] = new("SWITCH ACTIVE CIVILIZATION", DrawCivilizationSwitch,
                BuildCivilizationSwitchButtons, Back: () => Screen.Pause, ShowClose: false, StandardPanel: false),
            [Screen.Load] = new("LOAD", DrawSavePage, BuildSaveButtons),
            [Screen.Save] = new("SAVE", DrawSavePage, BuildSaveButtons, EditInput: EditSaveName),
            [Screen.Options] = new("OPTIONS", DrawOptionsPage, BuildOptionsPage),
            [Screen.Guide] = new("HELP", DrawGuidePage, BuildGuidePage),
            [Screen.Content] = new("ADDITIONAL CONTENT", DrawContentPage),
            [Screen.Legends] = new("STATISTICS", DrawLegendsPage),
            [Screen.Credits] = new("CREDITS", DrawCreditsPage),
            [Screen.Civilizations] = new("CIVILIZATIONS", DrawCivilizationsPage, BuildCivilizationsPage,
                Back: () => setupReturn),
            [Screen.EraChoice] = new("CHOOSE CIVILIZATION", DrawCivilizationsPage, BuildCivilizationsPage, ShowClose: false),
            [Screen.Trees] = new("RESEARCH", () => DrawProgression(false), () => BuildProgressionButtons(false), UpdateScrolling: UpdateResearchTree),
            [Screen.Policies] = new("GOVERNMENT AND POLICIES", () => DrawProgression(true), () => BuildProgressionButtons(true)),
            [Screen.Layers] = new("MAP LAYERS", DrawMapMenu, BuildMapMenuButtons),
            [Screen.Chronicle] = new("HISTORY", DrawMapMenu, BuildMapMenuButtons),
            [Screen.Diplomacy] = new("DIPLOMACY", DrawMapMenu, BuildMapMenuButtons),
            [Screen.Oaths] = new("SUBJUGATION", DrawMapMenu, BuildMapMenuButtons, Back: () => Screen.Diplomacy),
            [Screen.Lineage] = new("CIVILIZATION LINEAGES", DrawLineage, BuildLineageButtons, Back: () => Screen.Trees, UpdateScrolling: UpdateBranches),
            [Screen.Branches] = new("ALL ERAS / BRANCHING TREES", DrawBranches, BuildBranchButtons,
                Back: () => Screen.Trees, UpdateScrolling: UpdateBranches),
            [Screen.Deals] = new("NEGOTIATE TREATY", DrawNegotiation, BuildNegotiationButtons, Back: () => Screen.Diplomacy),
            [Screen.Endeavors] = new("DIPLOMATIC ENDEAVORS", DrawNegotiation, BuildNegotiationButtons, Back: () => Screen.Diplomacy)
        };
        foreach (var target in Enum.GetValues<Screen>())
            if (target != Screen.World && !pages.ContainsKey(target))
                throw new InvalidOperationException($"Register the frontend page for {target}.");
        return pages;
    }

    private void AddFrontendButton(int x, int y, int width, string text, Action action, bool enabled = true,
        int height = 44, string description = "") =>
        buttons.Add(new Button(new Rectangle(x, y, width, height), text, action, enabled, Description: description));

    private Rectangle FrontendPanelBounds => screen == Screen.AdvancedSetup ? new(548, 205, 652, 597) : new(54, 170, 1172, 654);

    private void BuildFrontendButtons()
    {
        buttons.Clear();
        scrollbars.Clear();
        var page = Page(screen);
        page.BuildButtons?.Invoke();
        if (page.ShowClose)
            AddFrontendButton(FrontendPanelBounds.Right - 38, FrontendPanelBounds.Top, 38, "X", () => OpenScreen(FrontendBack), height: 38);
    }

    private void DrawFrontend()
    {
        if (screen == Screen.AdvancedSetup)
        {
            Vector2 originalMouse = mouse;
            mouse = new Vector2(-10000);
            screen = Screen.Setup;
            PanelBox(FrontendPanelBounds, "NEW GAME");
            DrawSetupPage();
            BuildFrontendButtons();
            DrawButtons();
            screen = Screen.AdvancedSetup;
            mouse = originalMouse;
            Fill(new Rectangle(0, 0, 1280, 900), Color.Black * .48f);
        }
        if (!MapOverlay && screen != Screen.Title)
        {
            GlassPanel(new Rectangle(24, 20, 1232, 124));
            Icon("aurelian", new Rectangle(54, 40, 74, 74), Light);
            font.Draw(batch, "Anthroprocenia", 148, 57, Parchment, 3);
            font.Draw(batch, "FROM THE FIRST EMBER TO THE LAST CHRONICLE", 149, 98, Gold, 1);
            Line(new Vector2(54, 136), new Vector2(1226, 136), Gold * .7f, 2);
        }
        BuildFrontendButtons();
        var page = Page(screen);
        if (page.StandardPanel) PanelBox(FrontendPanelBounds, page.Title);
        page.Draw();
        DrawButtons();
        if (messageError) font.Wrapped(batch, message, 56, 850, 96, Red, 2);
        else if (screen != Screen.Title) font.Draw(batch, "PAPYRUS. INK. MEMORY.", 54, 856, Muted, 1);
    }
}
