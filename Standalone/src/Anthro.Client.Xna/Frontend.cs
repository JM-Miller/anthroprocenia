using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private enum Screen { Title, Setup, AdvancedSetup, World, Pause, Load, Save, Options, Guide, Content, Legends, Credits, Civilizations, EraChoice, Trees, Policies, Layers, Chronicle, Diplomacy, Lineage, Oaths, Branches, Deals, Endeavors, SwitchCivilization }
    private Screen screen = Screen.Title, frontendReturn = Screen.Title;
    private Screen FrontendBack => Page(screen).Back?.Invoke() ?? frontendReturn;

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
        if (previousScreen == Screen.SwitchCivilization && target != Screen.SwitchCivilization)
            LeaveCivilizationSwitch();
        if (target == Screen.Setup && previousScreen is not (Screen.Setup or Screen.AdvancedSetup or Screen.Civilizations))
            RefreshSetupSeed();
        if (target is Screen.Title or Screen.Setup or Screen.AdvancedSetup or Screen.Civilizations)
            campaignMusicStarted = false;
        if (target == Screen.Civilizations && screen is Screen.Setup or Screen.AdvancedSetup) setupReturn = screen;
        if (screen is Screen.Title or Screen.Pause or Screen.World) frontendReturn = screen;
        screen = target;
        if (previousScreen != target)
        {
            PlayOptionalUiTransition(previousScreen, target);
            movementHolding = movementChoosingTarget = false;
        }
        EndScrollbarDrag();
        chroniclePlaying = false;
        selectionPopup = false;
        placementCity = placementQueueIndex = null;
        seedFocus = false;
        setupPlayersFocus = setupPlayersSelectAll = false;
        saveNameFocus = false;
        if (target == Screen.Setup) guidedStart = false;
        if (target is Screen.Load or Screen.Save or Screen.Title) RefreshSaves();
        if (target is Screen.Load or Screen.Save) selectedSavePath = saves.FirstOrDefault()?.Path;
    }
    private IReadOnlyList<CivilizationDefinition> SetupCivilizations => screen == Screen.EraChoice ?
        campaign.CivilizationSuccessors(0) : CivilizationCatalog.Eras[setupEra].Civilizations;
    private CivilizationDefinition SelectedCivilization => SetupCivilizations[setupCivilization];

    private void KitText(int x, int y, string name, KitBonus bonus)
    {
        font.Draw(batch, name, x, y, Gold, 1);
        font.Wrapped(batch, Campaign.DescribeBonus(bonus), x, y + 25, 46, Parchment, 2);
    }

    private void TextLines(int x, int y, string[] lines, int size = 2)
    {
        foreach (string line in lines)
        {
            font.Draw(batch, line, x, y, Parchment, size, modern: size == 1);
            y += size == 1 ? 27 : 36;
        }
    }
}
