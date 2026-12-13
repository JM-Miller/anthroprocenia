using Anthro.Core;
using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private static readonly (string Key, string Name, bool Default)[] MapLayers =
    [
        ("territory", "Territory", true), ("borders", "Borders", true),
        ("allianceColors", "Alliance colors", true), ("treaties", "Diplomatic treaties", false),
        ("occupationStripes", "Occupation stripes", true), ("regionBorders", "Continent boundaries", false),
        ("regionBoundaries", "Region boundaries", false), ("fog", "Fog of war", true),
        ("fogFootprint", "Revealed terrain", true), ("countryLabels", "Civilization names", true),
        ("civIcons", "Civilization icons", true), ("settlements", "Settlements", true),
        ("naturalFeatures", "Natural features", true), ("labelArches", "Country/geographic text arching", true),
        ("buildingDots", "Building dots/squares", true), ("units", "Units", true),
        ("unitDots", "Unit dots/triangles", true), ("previousMovement", "Unit previous movement arrows", true),
        ("wonders", "Wonders", true), ("resources", "Resources", true),
        ("tradeRoutes", "Trade routes", false), ("regionNames", "Region names", false),
        ("regionLabels", "Subregion names", false), ("islandNames", "Island names", false),
        ("waterNames", "Body of water names", false), ("mountainNames", "Mountain range names", false),
        ("riverNames", "River names", false), ("warNames", "War names", true),
        ("rivers", "Rivers", true), ("roads", "Roads", true),
        ("buildingLabels", "Building and improvement names", false), ("townLabels", "Townscape names", true),
        ("disasters", "Disasters", true), ("townRoofs", "Townscape buildings", true),
        ("townDecorations", "Townscape decorations", true), ("townGround", "Townscape parks and fields", true),
        ("townWalls", "Townscape walls", true), ("townWaterfront", "Townscape quays", true),
        ("townRoads", "Townscape roads", true), ("townCreeks", "Townscape creeks and pools", true),
        ("townAccents", "Townscape fires and accents", true), ("walkerDots", "Walker dots and crowds", true),
        ("walkerHats", "Walker hats", true)
    ];
    private int contactNation = -1;
    private bool? oathSubmitSelf;
    private bool oathIndependence;
    private int oathGold;
    private static readonly int[] OathConcessions = [0, 25, 100, 250, 1000];
    private int journalPage { set => ResetScroll("chronicle-entries"); }
    private bool chroniclePlaying;
    private double chronicleClock;
    private int chronicleSpeed = 1;
    private bool mapChrome = true;
    private bool MapOverlay => hasCampaign && screen is not (Screen.World or Screen.Title);
    private bool Layer(string key) => settings.MapLayers.TryGetValue(key, out bool value) ? value :
        MapLayers.First(p => p.Key == key).Default;

    private void ToggleLayer(string key)
    {
        settings.MapLayers[key] = !Layer(key);
        // optionalAudio.PlayEffect(AudioCue.Toggle);
        if (key == "units" && !Layer(key)) selectedUnit = null;
        if (key == "settlements" && !Layer(key)) selectedCity = null;
        terrainWorld = null;
        PersistSettings();
    }

    private void OpenContact(int owner)
    {
        if (owner == 0) return;
        contactNation = owner;
        OpenScreen(Screen.Diplomacy);
    }

    private void ConfirmDiplomaticAction(string prompt, Action execute)
    {
        StopAutoplay();
        diplomaticConfirmation = (prompt, execute);
        confirmation = "DIPLOMACY";
    }

    private void OpenOathNegotiation(bool independence = false)
    {
        oathIndependence = independence;
        oathSubmitSelf = null;
        oathGold = 0;
        OpenScreen(Screen.Oaths);
    }

    private CommandResult OathLegality() => oathIndependence
        ? campaign.CanDemandIndependence(0, oathGold)
        : oathSubmitSelf is bool direction
            ? campaign.CanProposeSubmission(0, contactNation, direction, oathGold)
            : CommandResult.Fail("Choose one direction of submission before proposing an oath.");

    private void SubmitOath()
    {
        var legal = OathLegality();
        if (!legal.Success) { Act(legal); return; }
        int target = contactNation, gold = oathGold;
        if (oathIndependence)
            ConfirmDiplomaticAction("DEMAND INDEPENDENCE? REFUSAL MAY BRING WAR.", () =>
            {
                var result = campaign.DemandIndependence(0, gold);
                Act(result);
                if (result.Success) OpenScreen(Screen.Diplomacy);
            });
        else
        {
            var result = campaign.ProposeSubmission(0, target, oathSubmitSelf!.Value, gold);
            Act(result);
            if (result.Success) OpenScreen(Screen.Diplomacy);
        }
    }

    private void BuildMapMenuButtons()
    {
        void Add(int x, int y, int width, string label, Action action, bool enabled = true, int height = 40,
            string description = "") =>
            buttons.Add(new Button(new Rectangle(x, y, width, height), label, action, enabled, Description: description));
        if (screen == Screen.Layers)
        {
            for (int i = 0; i < MapLayers.Length; i++)
            {
                var layer = MapLayers[i];
                Add(80 + i % 4 * 282, 225 + i / 4 * 42, 274,
                    $"[{(Layer(layer.Key) ? "X" : " ")}] {layer.Name}", () => ToggleLayer(layer.Key), height: 34,
                    description: $"{(Layer(layer.Key) ? "Hide" : "Show")} this map layer. {DescribeLayer(layer.Key)} Your visibility preference is remembered.");
            }
            Add(80, 704, 274, $"[{(settings.ShowGrid ? "X" : " ")}] Hex grid",
                () =>
                {
                    settings.ShowGrid = !settings.ShowGrid;
                    // optionalAudio.PlayEffect(AudioCue.Toggle);
                    PersistSettings();
                }, height: 34, description: "Toggle tile outlines on the atlas to judge adjacent positions and movement. This changes only the chart's presentation.");
            Add(926, 645, 274, $"[{(settings.DetailGrid ? "X" : " ")}] Detail hex grid",
                () =>
                {
                    settings.DetailGrid = !settings.DetailGrid;
                    // optionalAudio.PlayEffect(AudioCue.Toggle);
                    PersistSettings();
                }, height: 34, description: "Toggle the fine hex grid used at close range among streets and hearths, independently of the atlas grid.");
            Add(362, 704, 274, "RESTORE LAYER DEFAULTS", () =>
            {
                settings.MapLayers.Clear();
                settings.ShowGrid = false;
                settings.DetailGrid = true;
                terrainWorld = null;
                // optionalAudio.PlayEffect(AudioCue.Select);
                PersistSettings();
            }, height: 34);
            Add(644, 704, 130, "ZOOM +", () => ZoomMap(1.2, new Vector2(MapArea.Center.X, MapArea.Center.Y)), height: 34);
            Add(782, 704, 130, "ZOOM -", () => ZoomMap(1 / 1.2, new Vector2(MapArea.Center.X, MapArea.Center.Y)), height: 34);
            Add(926, 704, 274, "HIDE MAP CONTROLS [TAB]", () =>
            {
                mapChrome = false;
                OpenScreen(Screen.World);
            }, height: 34);
        }
        else if (screen == Screen.Chronicle)
        {
            Add(80, 225, 160, "|< FIRST", () =>
            {
                Browse(-campaign.History.Count);
                ResetScroll("chronicle-entries");
                // optionalAudio.PlayEffect(AudioCue.Select);
            });
            Add(250, 225, 160, chroniclePlaying ? "PAUSE" : "PLAY", () =>
            {
                if (Live) Browse(-campaign.History.Count);
                chroniclePlaying = !chroniclePlaying;
                chronicleClock = 0;
                // optionalAudio.PlayEffect(AudioCue.Select);
            });
            Add(420, 225, 160, "PRESENT >|", () =>
            {
                Present();
                // optionalAudio.PlayEffect(AudioCue.Select);
            });
            Add(930, 225, 220, $"SPEED {chronicleSpeed}x",
                () =>
                {
                    chronicleSpeed = chronicleSpeed == 4 ? 1 : chronicleSpeed * 2;
                    // optionalAudio.PlayEffect(AudioCue.Select);
                });
            StepScrollbar("chronicle-time", new Rectangle(600, 235, 300, 22),
                Live ? campaign.History.Count : historyIndex, campaign.History.Count, value =>
                {
                    chroniclePlaying = false;
                    Browse(value - (Live ? campaign.History.Count : historyIndex));
                    ResetScroll("chronicle-entries");
                });
            var viewport = ChronicleViewport;
            PaneScrollbar("chronicle-entries", VerticalScrollTrack(viewport),
                viewport, ChronicleLines().Length * 25 + 8);
        }
        else if (screen == Screen.Oaths)
        {
            if (contactNation < 1 || contactNation >= View.Nations.Count) return;
            if (oathIndependence)
                Add(90, 350, 1060, "GRANT INDEPENDENCE [BOUND TERM]", () => { }, false,
                    description: "Your request requires the overlord to release your realm. This term cannot be removed; cancel the audience to withdraw it without declaring war.");
            else
            {
            Add(90, 350, 510, $"[{(oathSubmitSelf == false ? "X" : " ")}] THEIR SUBMISSION",
                () => oathSubmitSelf = oathSubmitSelf == false ? null : false,
                description: "Ask the other ruler to acknowledge your overlordship. Remove this term by selecting it again; only one direction of submission may be offered.");
            Add(640, 350, 510, $"[{(oathSubmitSelf == true ? "X" : " ")}] OUR SUBMISSION",
                () => oathSubmitSelf = oathSubmitSelf == true ? null : true,
                description: "Offer your own realm's submission. Settlements and companies remain under your command; remove this term by selecting it again.");
            }
            Add(90, 420, 510, $"GOLD CONCESSION: {oathGold}", () =>
            {
                int index = Array.IndexOf(OathConcessions, oathGold);
                oathGold = OathConcessions[(index + 1) % OathConcessions.Length];
            }, description: "Choose the gold your treasury offers with the proposed oath. No gold changes hands unless the other ruler accepts.");
            Add(850, 700, 300, oathIndependence ? "SUBMIT DEMAND" : "PROPOSE OATH", SubmitOath,
                Live && OathLegality().Success,
                description: oathIndependence
                    ? "Confirm your demand for release and its concession. Refusal attempts an independence war; blocked war leaves the oath in force."
                    : "Offer the selected oath and concession. The other ruler may refuse. Only acceptance transfers the gold and establishes submission.");
        }
        else if (screen == Screen.Diplomacy)
        {
            var peoples = View.Nations.Where(n => n.Id != 0).ToArray();
            var viewport = new Rectangle(80, 225, 394, 425);
            double offset = PaneScrollbar("diplomatic-contacts", VerticalScrollTrack(viewport),
                viewport, peoples.Length == 0 ? 0 : (peoples.Length - 1) * 48 + 40);
            for (int i = 0; i < peoples.Length; i++)
            {
                var nation = peoples[i];
                var bounds = new Rectangle(80, 225 + i * 48 - ScrollPixels(offset), viewport.Width, 40);
                if (InScrollViewport(bounds, viewport))
                    buttons.Add(new(bounds, nation.Name, () =>
                    {
                        if (contactNation == nation.Id) return;
                        contactNation = nation.Id;
                        // optionalAudio.PlayEffect(AudioCue.Select);
                    }, Clip: viewport, Description:
                        $"Open the diplomatic record for {nation.Name}, showing relations, gifts, holds and companies. Selecting this people does not propose a treaty or declare war."));
            }
            if (contactNation < 1 || contactNation >= View.Nations.Count) return;
            bool canPropose = Live && campaign.State.Winner is null && !campaign.State.AwaitingCivilization;
            string audience = View.Nations[contactNation].Name;
            Add(550, 546, 280, "OFFER PEACE", () => Act(campaign.ProposeTreaty(0, contactNation, DiplomaticTreaty.Peace)), canPropose,
                description: $"Ask {audience} to end hostilities. They may refuse; further proposals must wait for the next diplomatic audience.");
            int targetNation = contactNation;
            if (View.Nations[contactNation].OverlordId == 0)
                Add(850, 546, 280, "RELEASE SUBJECT", () =>
                    ConfirmDiplomaticAction("RELEASE THIS SUBJECT FROM ITS OATH?", () => Act(campaign.ReleaseSubject(0, targetNation))),
                    Live && campaign.CanReleaseSubject(0, contactNation).Success,
                    description: $"Release {audience} from your overlordship. Their independent colors return; existing treaties remain in force.");
            else if (View.Nations[0].OverlordId == contactNation)
                Add(850, 546, 280, "DEMAND INDEPENDENCE", () => OpenOathNegotiation(true), canPropose,
                    description: "Open an audience with a bound independence term and a gold concession. Submitting requires confirmation; canceling never starts a war.");
            else
                Add(850, 546, 280, "PROPOSE ALLIANCE", () => Act(campaign.ProposeTreaty(0, targetNation, DiplomaticTreaty.Alliance)), canPropose,
                    description: $"Ask {audience} to unite their banners with yours. Acceptance depends on relative strength and this audience; an existing agreement cannot be proposed again.");
            Add(550, 602, 280, "OFFER TRADE ACCORD", () => Act(campaign.ProposeTreaty(0, contactNation, DiplomaticTreaty.Trade)), canPropose,
                description: $"Ask {audience} for trade. Both peoples need capitals and free trade-route capacity, and the proposal may be refused.");
            Add(850, 602, 280, "DECLARE WAR", () => Act(campaign.ProposeTreaty(0, contactNation, DiplomaticTreaty.War)), canPropose,
                description: $"Begin hostilities with {audience}, ending peaceful agreements between your peoples. Their acceptance is not required.");
            if (View.Nations[contactNation].OverlordId != 0 && View.Nations[0].OverlordId != contactNation)
                Add(550, 658, 580, "NEGOTIATE SUBMISSION", () => OpenOathNegotiation(), canPropose,
                    description: "Choose either ruler's submission and a gold concession. Both realms must retain holds and remain independent; an oath is enacted only after acceptance.");
            var capital = View.Settlements.FirstOrDefault(c => c.Owner == contactNation);
            var company = View.Units.FirstOrDefault(u => u.Owner == contactNation);
            if (capital is not null || company is not null)
                Add(550, 710, 280, "LOCATE THEIR BANNERS", () =>
                {
                    int plot = capital?.Plot ?? company!.Plot;
                    OpenScreen(Screen.World);
                    subtileView = false;
                    pan += new Vector2(MapArea.Center.X, MapArea.Center.Y) - Center(plot);
                });
        }
    }

    private static Rectangle ChronicleViewport => new(80, 336, 1044, 330);
    private string[] ChronicleLines() => Enumerable.Reverse(View.Chronicle)
        .SelectMany(entry => WrapText(entry, ChronicleViewport.Width, 1)).ToArray();

    private void DrawMapMenu()
    {
        if (screen == Screen.Layers)
            font.Draw(batch, "Each seal governs one layer of the atlas.", 80, 682, Muted, 1);
        else if (screen == Screen.Chronicle)
        {
            font.Draw(batch, $"TURN {View.Turn}  /  {View.Date}  /  {(Live ? "THE PRESENT" : "RECORDED HISTORY")}",
                80, 291, Ink);
            var viewport = ChronicleViewport;
            int offset = ScrollPixels(ScrollMotion("chronicle-entries").Position);
            string[] lines = ChronicleLines();
            DrawUiClipped(viewport, () =>
            {
                for (int row = 0; row < lines.Length; row++)
                {
                    int y = viewport.Y + 4 + row * 25 - offset;
                    if (y + 25 > viewport.Top && y < viewport.Bottom)
                        font.Draw(batch, lines[row], viewport.X, y, Light, 1);
                }
            });
        }
        else if (screen == Screen.Oaths && contactNation > 0 && contactNation < View.Nations.Count)
        {
            font.Wrapped(batch, $"YOUR COUNCIL AND {View.Nations[contactNation].Name}", 90, 245, 75, Light, 2);
            font.Draw(batch, "Choose an oath of submission and the gold offered with it.", 90, 310, Muted, 1);
            font.Wrapped(batch, oathIndependence
                ? "Request release from your overlord. Accepted gold is paid only when independence is granted. " +
                    "Refusal attempts a formal independence war; conflicting alliances can prevent it and leave your oath in force."
                : "Both realms retain their settlements and companies. The subject acknowledges an overlord, " +
                "shares safe passage and answers allied wars. Tribute grants the overlord a share of positive yields " +
                "without taking those yields from the subject.", 90, 505, 80, Light, 4);
            font.Draw(batch, "No term is enacted until the other ruler accepts.", 90, 632, Muted, 1);
            var legal = OathLegality();
            if (!legal.Success) font.Wrapped(batch, legal.Message, 90, 669, 62, Red, 2);
        }
        else if (screen == Screen.Diplomacy && contactNation > 0 && contactNation < View.Nations.Count)
        {
            var nation = View.Nations[contactNation];
            font.Wrapped(batch, nation.Name, 550, 240, 40, Ink, 2);
            string status = Campaign.AreAllied(View, 0, nation.Id) ? "ALLIED BANNERS" :
                Campaign.AreHostile(View, 0, nation.Id) ? "HOSTILE FRONTIERS" : "AT PEACE";
            font.Draw(batch, status, 550, 312, Campaign.AreHostile(View, 0, nation.Id) ? Red : Teal);
            var kit = nation.CivilizationId.Length == 0 ? null : CivilizationCatalog.Get(nation.CivilizationId);
            if (kit is not null)
            {
                font.Draw(batch, kit.Name + "  /  " + CivilizationCatalog.Eras[kit.EraId].Name, 550, 355, Ink, 1);
                font.Wrapped(batch, kit.AbilityName + ": " + Campaign.DescribeBonus(kit.Ability), 550, 385, 65, Ink, 3);
            }
            font.Draw(batch, $"HOLDS {View.Settlements.Count(c => c.Owner == nation.Id)}  |  COMPANIES " +
                $"{View.Units.Count(u => u.Owner == nation.Id)}", 550, 465, Ink, 1);
            string standing = nation.OverlordId is int ruler ? $"SUBJECT OF {View.Nations[ruler].Name}" :
                View.Nations[0].OverlordId == nation.Id ? "YOUR OVERLORD" :
                Campaign.HasTrade(View, 0, nation.Id) ? "TRADE ACCORD IN FORCE" : "NO TRADE ACCORD";
            font.Draw(batch, FitText(standing, 580, 1),
                550, 495, Muted, 1);
        }
        if (messageError) font.Wrapped(batch, message, 550, 816, 65, Red, 2);
    }
}
