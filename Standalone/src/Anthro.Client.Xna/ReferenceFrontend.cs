using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{

    private void BuildGuidePage()
    {
        AddFrontendButton(720, 748, 460, "START TUTORIAL", () => RequestStart(true), height: 54);
    }

    private void DrawGuidePage()
    {
        TextLines(90, 240, ["Your people's banners mark their homeland.", "Select a company; hold the right button to preview a march, then release. Shift appends a waypoint.", "Select your settlement to recruit Brawlers or Settlers, raise a Granary or build a Market.", "Commissioning spends gold to complete its chosen work. Unrest forbids purchases.", "Settlers establish new holds at least three hexes apart.", "End the turn to gather food, gold, knowledge and work. Other councils issue their orders.", "Forests, hills, mountains, jungles and marshes cost two movement.", "Companies beginning on a road gain one movement. Friendly settlements heal their companies.", "Capture all enemy settlements to prevail. Browse earlier turns with [ and ].", "The guided chronicle begins on Randomized with Settlers, not pre-founded settlements.", "", "Press F1 during a chronicle for the complete field controls."]);
    }

    private void DrawContentPage()
    {
        Icon("world", new Rectangle(985, 245, 140, 140), Light);
        TextLines(90, 245, ["THE INSTALLED COLLECTION", "1:2 Scale Earth: 128 x 128. 1:1 Scale Earth: 249 x 249.", "Both use geographic coast/lake/river linework from public-domain Natural Earth.", "All charts use the Gall-Peters equal-area projection.", "Randomized: seeded continental generation in three sizes.", "New chronicles: 300 peoples by default, beginning with Settlers and companies.", "", "Sixteen original engraved symbols. Kalam handwriting and Uncial Antiqua headings.", "A world of coastlines, cultures and remembered journeys awaits.", "", "Follow the branches of knowledge and the inheritance of peoples.", "Preserve your journeys as separate chronicles.", "The hands behind this collection are named in the credits."]);
    }

    private void DrawLegendsPage()
    {
        Icon("chronicle", new Rectangle(985, 245, 140, 140), Light);
        TextLines(90, 245, hasCampaign ? ["THE CURRENT CHRONICLE", $"{MapName(campaign.State.Map)}  /  Turn {campaign.State.Turn}", $"{campaign.State.Nations[0].Name}: {campaign.State.Settlements.Count(c => c.Owner == 0)} holds", $"Unlocks recorded: {campaign.State.Nations[0].Unlocks.Count}", $"Gold in the treasury: {campaign.State.Nations[0].Gold}", $"Retained turn records: {campaign.History.Count}", "", "SEPARATE ARCHIVES", $"{saves.Count(s => s.Path.Contains("Archives"))} preserved chronicles await in the library.", "Return to a chronicle to explore its recorded seasons.", "Every chronicle carries its own inheritance."] : ["THE FIRST PAGE AWAITS", "Begin or restore a chronicle to view its record here.", "Separate archives are kept through the council's archive command.", "Every chronicle carries its own inheritance."]);
    }

    private void DrawCreditsPage()
    {
        TextLines(90, 245, ["ANTHROPROCENIA", "An independent chronicle by the Anthroprocenia project and its contributors.", "", "Built with .NET, MonoGame DesktopGL and FontStashSharp.", "Handwriting: Kalam by Indian Type Foundry.", "Headings: Uncial Antiqua by Astigmatic.", "Geography: Natural Earth public-domain data and the original Anthroprocenia atlas.", "Engraved symbols: original generated artwork prepared for this collection.", "", "Original worlds, symbols and chronicles created for Anthroprocenia.", "See ASSET_NOTICES.txt and the bundled licenses for complete notices."]);
    }
}
