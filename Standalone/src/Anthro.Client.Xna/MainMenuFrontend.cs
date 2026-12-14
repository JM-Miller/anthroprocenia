using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{

    private void BuildTitlePage()
    {
        AddFrontendButton(440, 292, 400, "RESUME", () =>
        {
            if (hasCampaign)
                OpenScreen(Screen.World);
            else
                Load();
        }, hasCampaign || File.Exists(SaveGame.DefaultPath));
        AddFrontendButton(440, 346, 400, "NEW GAME", () => OpenScreen(Screen.Setup));
        AddFrontendButton(440, 400, 400, "LOAD GAME", () => OpenScreen(Screen.Load), saves.Count > 0);
        AddFrontendButton(440, 454, 400, "TUTORIAL / HELP", () => OpenScreen(Screen.Guide));
        AddFrontendButton(440, 508, 400, "STATISTICS", () => OpenScreen(Screen.Legends));
        AddFrontendButton(440, 562, 400, "OPTIONS", () => OpenScreen(Screen.Options));
        AddFrontendButton(440, 616, 400, "ADDITIONAL CONTENT", () => OpenScreen(Screen.Content));
        AddFrontendButton(440, 670, 400, "CREDITS", () => OpenScreen(Screen.Credits));
        AddFrontendButton(440, 724, 400, "EXIT TO DESKTOP", () => confirmation = "QUIT");
    }

    private void BuildPausePage()
    {
        AddFrontendButton(90, 235, 428, "RESUME", () => OpenScreen(Screen.World));
        AddFrontendButton(90, 295, 428, "SAVE", () => OpenScreen(Screen.Save), Live);
        AddFrontendButton(90, 355, 428, "QUICK SAVE", () => Save(), Live);
        AddFrontendButton(90, 415, 428, "LOAD GAME", () => OpenScreen(Screen.Load), saves.Count > 0);
        AddFrontendButton(90, 475, 428, "NEW GAME", () => OpenScreen(Screen.Setup));
        AddFrontendButton(600, 415, 580, "SWITCH ACTIVE CIVILIZATION", OpenCivilizationSwitch,
            hasCampaign && Live && campaign.State.Winner is null,
            description: "Choose an existing AI civilization to command. Your previous people become AI; all possessions and agreements endure.");
        AddFrontendButton(90, 535, 428, "OPTIONS", () => OpenScreen(Screen.Options));
        AddFrontendButton(90, 595, 428, "HELP", () => OpenScreen(Screen.Guide));
        AddFrontendButton(600, 595, 280, "HISTORY", () => OpenScreen(Screen.Chronicle));
        AddFrontendButton(900, 595, 280, "DIPLOMACY", () => OpenScreen(Screen.Diplomacy));
        AddFrontendButton(600, 655, 280, "RESEARCH", () => OpenProgression(false), Live);
        AddFrontendButton(900, 655, 280, "GOVERNMENT / POLICIES", () => OpenProgression(true), Live);
        AddFrontendButton(90, 655, 428, "MAIN MENU", () => confirmation = "MENU");
        AddFrontendButton(90, 735, 428, "EXIT TO DESKTOP", () => confirmation = "QUIT");
        AddFrontendButton(600, 735, 580, "ALL ERAS / TREES", OpenBranches, description: "Explore every branching tree across all nine eras in one zoomable canvas.");
    }

    private void DrawTitlePage()
    {
        DrawTitleEarth();
        Icon("aurelian", new Rectangle(600, 34, 80, 80), Light);
        const string title = "Anthroprocenia";
        const float titleScale = 1.55f;
        font.Draw(batch, title, 640 - font.Width(title, 3) * titleScale / 2, 136, Gold, 3,
            scale: new Vector2(titleScale));
        const string subtitle = "FROM THE FIRST EMBER TO THE LAST CHRONICLE";
        font.Draw(batch, subtitle, 640 - font.Width(subtitle, 1) / 2, 216, Light, 1);
        Line(new Vector2(370, 250), new Vector2(910, 250), Gold * .5f, 2);
        Hex(new Vector2(640, 250), 8, Gold, 2);
        Line(new Vector2(420, 790), new Vector2(860, 790), Gold * .5f, 2);
        const string motto = "PAPYRUS. INK. MEMORY.";
        font.Draw(batch, motto, 640 - font.Width(motto, 1) / 2, 820, Light, 1);
    }

    private void DrawPausePage()
    {
        Icon("chronicle", new Rectangle(810, 245, 180, 180), Light);
        TextLines(600, 475, [$"{MapName(View.Map)}  /  {View.Width} x {View.Height}", $"Turn {campaign.State.Turn}  /  {campaign.State.Date}", "Save before departing to preserve your latest orders.", "An archive is a separate, named copy.", "Escape returns to the present page."]);
    }
}
