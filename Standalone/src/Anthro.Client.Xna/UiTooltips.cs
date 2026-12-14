using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private sealed class ButtonTooltipState
    {
        public readonly UiMotion Motion = new();
        public string? Key;
        public string Title = "", Explanation = "";
        public string[] TitleLines = [], ExplanationLines = [];
        public Rectangle Anchor;
        public bool Beside;
        public double LastTime;

        public ButtonTooltipState() => Motion.Reset(UiPose.Entering);
    }

    private readonly Dictionary<string, ButtonTooltipState> buttonTooltips = [];
    private World? tileTooltipWorld;
    private int tileTooltipPlot = -1, tileTooltipTurn;
    private string[] tileTooltipLines = [];
    private double tileTooltipTime;
    private int tileTooltipOffset;
    private const int TileTooltipRows = 23;
    private const float TooltipScale = .8f;
    private bool tileTooltipOverflowChecked;

    private void DrawTileTooltip()
    {
        if (smokeTest && smokeView is "tiles" or "tile-overflow")
        {
            hover = View.Settlements.First(c => c.Owner == 0).Plot;
            mouse = Center(hover);
        }
        if (screen != Screen.World || help || confirmation is not null || !MapArea.Contains(mouse) ||
            buttons.Any(b => b.Contains(mouse)) || selectionPopup && SelectionContains(mouse)) return;
        int plot = hover;
        if (!View.ValidPlot(plot)) return;
        if (tileTooltipWorld != View || tileTooltipPlot != plot) tileTooltipOffset = 0;
        if (tileTooltipWorld != View || tileTooltipPlot != plot || tileTooltipTurn != View.Turn || mapSeconds - tileTooltipTime > .25)
        {
            tileTooltipWorld = View;
            tileTooltipPlot = plot;
            tileTooltipTurn = View.Turn;
            tileTooltipTime = mapSeconds;
            tileTooltipLines = Campaign.DescribeTile(View, plot).SelectMany(line => TooltipLines(line, 400, null)).ToArray();
        }
        string[] text = tileTooltipLines;
        if (smokeTest && smokeView == "tile-overflow" && !tileTooltipOverflowChecked)
        {
            if (text.Length <= 28) throw new InvalidOperationException("Tile inspection truncates stacked occupants.");
            float initialZoom = zoom;
            var recordScroll = new MouseState(0, 0, previousMouse.ScrollWheelValue - 12000,
                ButtonState.Released, ButtonState.Released, ButtonState.Released,
                ButtonState.Released, ButtonState.Released);
            UpdateMapCamera(new KeyboardState(Keys.LeftControl), recordScroll, new GameTime());
            if (tileTooltipOffset != text.Length - TileTooltipRows || zoom != initialZoom)
                throw new InvalidOperationException("Tile record scrolling cannot reach the final occupant without zooming the map.");
            tileTooltipOffset = 0;
            bool wasGamepad = gamepadActive;
            gamepadActive = true;
            UpdateMapCamera(new KeyboardState(), recordScroll, new GameTime());
            gamepadActive = wasGamepad;
            if (tileTooltipOffset != text.Length - TileTooltipRows || zoom != initialZoom)
                throw new InvalidOperationException("Controller tile scrolling cannot reach the final occupant without zooming the map.");
            tileTooltipOffset = 0;
            tileTooltipOverflowChecked = true;
        }
        tileTooltipOffset = Math.Clamp(tileTooltipOffset, 0, Math.Max(0, text.Length - TileTooltipRows));
        int rows = Math.Min(text.Length, TileTooltipRows);
        bool overflow = text.Length > rows;
        int width = 20 + (int)Math.Ceiling(text.Select(line => font.Width(line, 1, modern: true) * TooltipScale).DefaultIfEmpty().Max());
        int height = 20 + rows * 16 + (overflow ? 16 : 0);
        int x = Math.Clamp((int)mouse.X + 18, 12, 1268 - width);
        int y = Math.Clamp((int)mouse.Y + 20, 12, 880 - height);
        GlassPanel(new Rectangle(x, y, width, height));
        for (int i = 0; i < rows; i++)
            font.Draw(batch, text[tileTooltipOffset + i], x + 10, y + 10 + i * 16, tileTooltipOffset + i == 0 ? Gold : Light, 1, scale: new Vector2(TooltipScale), modern: true);
        if (overflow)
            font.Draw(batch, gamepadActive ? "LB / RB: more records" : "Ctrl + wheel: more records", x + 10, y + 10 + rows * 16, Gold, 1, scale: new Vector2(TooltipScale), modern: true);
    }

    private void DrawButtonTooltip(Button? hovered)
    {
        string layer = ReferenceEquals(activeUiSurface, hudSurface) ? "hud" : "menu";
        if (!buttonTooltips.TryGetValue(layer, out var state))
            buttonTooltips.Add(layer, state = new ButtonTooltipState { LastTime = mapSeconds });
        if (help || confirmation is not null ||
            layer == "hud" && (screen != Screen.World || selectionPopup))
        {
            state.Key = null;
            state.Motion.Reset(UiPose.Entering);
            state.LastTime = mapSeconds;
            return;
        }
        state.Motion.Advance(Math.Max(0, mapSeconds - state.LastTime) * 1.4);
        state.LastTime = mapSeconds;
        hovered ??= ScrollbarTooltip();
        string explanation = hovered is null ? "" : hovered.Caption == "X" ? "Close this council and return to the previous view." : ExplainButton(hovered);
        string? key = hovered is null || explanation.Length == 0 ? null :
            $"{screen}:{hovered.Caption}:{hovered.Enabled}:{explanation}";
        if (key != state.Key)
        {
            state.Key = key;
            if (key is null) state.Motion.Hide();
            else
            {
                state.Title = hovered!.Caption.TrimStart('>', ' ');
                state.Explanation = explanation;
                state.TitleLines = TooltipLines(state.Title, 400, 4, paragraphs: false);
                state.ExplanationLines = TooltipLines(state.Explanation, 400, 30);
                state.Motion.Reset(UiPose.Entering);
                state.Motion.Show();
            }
        }
        if (hovered is not null && key is not null)
        {
            state.Anchor = hovered.Clip is Rectangle clip ?
                Rectangle.Intersect(hovered.Bounds, clip) : hovered.Bounds;
            state.Beside = selectionPopup && !SettlementSelection && state.Anchor.Right <= SelectionBounds.Right;
        }
        var pose = state.Motion.Pose;
        float opacity = (float)pose.Opacity;
        if (opacity <= .001f || state.Explanation.Length == 0) return;
        const int inset = 10, spacing = 16;
        string[] title = state.TitleLines, lines = state.ExplanationLines;
        int width = inset * 2 + (int)Math.Ceiling(title.Concat(lines).Select(line => font.Width(line, 1, modern: true) * TooltipScale).DefaultIfEmpty().Max());
        int height = 20 + (title.Length + lines.Length) * spacing + 8;
        int x = state.Beside ? SelectionBounds.Right + 12 : state.Anchor.Center.X - width / 2;
        int y = state.Beside ? state.Anchor.Top : state.Anchor.Bottom + 10;
        if (!state.Beside && y + height > 880) y = state.Anchor.Top - height - 10;
        x = Math.Clamp(x, 12, 1268 - width);
        y = Math.Clamp(y, 12, 880 - height) + (int)Math.Round(pose.OffsetY);
        var panel = new Rectangle(x, y, width, height);
        GlassPanel(panel, radius: 12, opacity: opacity);
        int lineY = y + 10;
        foreach (string line in title)
        {
            font.Draw(batch, line, x + inset, lineY, Light * opacity, 1, scale: new Vector2(TooltipScale), modern: true);
            lineY += spacing;
        }
        lineY += 8;
        foreach (string line in lines)
        {
            font.Draw(batch, line, x + inset, lineY, Parchment * opacity, 1, scale: new Vector2(TooltipScale), modern: true);
            lineY += spacing;
        }
    }

    private string[] TooltipLines(string text, int width, int? maximumLines, bool paragraphs = true)
    {
        IEnumerable<string> Format()
        {
            bool earlierParagraph = false;
            string[] parts = paragraphs ? text.Replace('\r', '\n').Split('\n', StringSplitOptions.RemoveEmptyEntries) : [text];
            foreach (string part in parts)
            {
                string paragraph = string.Join(" ", part.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
                if (paragraph.Length == 0) continue;
                if (earlierParagraph) yield return "";
                earlierParagraph = true;
                foreach (string wrapped in WrapText(paragraph, width, 1, modern: true))
                {
                    string remaining = wrapped;
                    while (remaining.Length > 0)
                    {
                        if (font.Width(remaining, 1, modern: true) <= width) { yield return remaining; break; }
                        int low = 1, high = remaining.Length;
                        while (low < high)
                        {
                            int middle = (low + high + 1) / 2;
                            if (font.Width(remaining[..middle], 1, modern: true) <= width) low = middle;
                            else high = middle - 1;
                        }
                        yield return remaining[..low];
                        remaining = remaining[low..].TrimStart();
                    }
                }
            }
        }
        if (maximumLines is not int limit) return Format().ToArray();
        string[] lines = Format().Take(limit + 1).ToArray();
        if (lines.Length <= limit) return lines;
        lines = lines[..limit];
        lines[^1] = FitText(lines[^1].TrimEnd() + " …", width, 1, modern: true);
        return lines;
    }

    private Button? ScrollbarTooltip()
    {
        var bar = scrollbars.LastOrDefault(b => b.Bounds.Contains(mouse));
        if (bar is null) return null;
        string title = bar.Id switch
        {
            "research-era" => "ERA OF KNOWLEDGE", "chronicle-time" => "RECORDED TURN",
            "lineage-parents" => "EARLIER PEOPLES", "lineage-successors" => "SUCCESSOR PEOPLES",
            "orders" => "AVAILABLE ORDERS", "saved-chronicles" => "PRESERVED CHRONICLES",
            "civilizations" => "PEOPLES OF THIS ERA", "government-forms" => "FORMS OF GOVERNMENT",
            "government-policies" => "COUNCIL POLICIES", "research-branches" => "BRANCHES OF KNOWLEDGE",
            "research-description" => "REQUIREMENTS AND EFFECTS", "chronicle-entries" => "CHRONICLE ENTRIES",
            "diplomatic-contacts" => "DIPLOMATIC CONTACTS", "setup-players" => "PLAYER COUNT", _ => ""
        };
        if (title.Length == 0) return null;
        string explanation = bar.Id switch
        {
            "research-era" => "Drag left or right to inspect another era's knowledge. This does not advance the world's date or change your research order.",
            "chronicle-time" => "Drag left or right to choose a recorded turn. Browsing pauses playback; return to the present before issuing orders.",
            "setup-players" => "Drag left or right to choose between 2 and 2500 players, including yourself. Numbered presets and the plus/minus buttons allow exact choices.",
            "lineage-parents" or "lineage-successors" =>
                "Drag left or right, or use the wheel over this rank, to follow every connected people's seal without changing the chosen successor.",
            _ => "Drag up or down, click farther along the track, or use the wheel over this pane to read all its contents. Scrolling does not select an item or issue an order."
        };
        if (bar.Motion.Maximum == 0) explanation += " Everything in this pane is already visible.";
        return new Button(bar.Bounds, title, () => { }, Description: explanation);
    }

    private string ExplainButton(Button button)
    {
        string caption = button.Caption.TrimStart('>', ' ');
        string explanation = button.Description.Length > 0 ? button.Description : caption switch
        {
            "RESUME" => hasCampaign ? "Return to the open chronicle with your current orders intact." :
                "Restore the latest saved chronicle and return to its world.",
            "NEW GAME" => "Choose a world, starting era and people for a new chronicle. Your existing saves remain available.",
            "LOAD GAME" => "Browse preserved chronicles and choose which saved world to restore.",
            "TUTORIAL / HELP" or "HELP" => "Read the field controls, settlement rules and company orders, or begin a guided opening.",
            "STATISTICS" => "Read the current people's achievements and see how many separate chronicles have been preserved.",
            "OPTIONS" => "Change display, lettering, autosave and field-guide preferences. Changes are remembered immediately.",
            "ADDITIONAL CONTENT" => "Read about the collection's maps, peoples, eras, symbols and inherited traditions.",
            "CREDITS" => "Read the names and sources behind the handwriting, geography and engraved symbols.",
            "EXIT TO DESKTOP" => "Ask to leave the chronicle and return to your desktop. Preserve any orders you wish to keep before confirming.",
            "RANDOMIZED" => "Choose a world whose continents, coasts and highlands are shaped by the seed. Its size can be changed below.",
            "1:2 SCALE EARTH" => "Choose the fixed 128 by 128 chart of Earth's continents. The seed does not alter this geography.",
            "1:1 SCALE EARTH" => "Choose the fixed 249 by 249 chart of Earth's continents, with finer geographic detail.",
            "RANDOM SEED" => "Write a new random seed for the opening conditions. Copy a seed to revisit the same opening later.",
            "START GAME" => "Begin a new world with the map, era, seed and people shown here. If another chronicle is open, you will be asked to confirm.",
            "START TUTORIAL" => "Begin the fixed Randomized opening with a Founder and companies, and show the field guide.",
            "RETURN TO THE CHRONICLE" or "PAUSE MENU" or "PAUSE [ESC]" =>
                caption == "PAUSE [ESC]" ? "Open the council to save, restore, change preferences or leave the chronicle." :
                caption == "PAUSE MENU" ? "Open the council while the succession awaits your choice." :
                "Close the council and return to the world without discarding your orders.",
            "SAVE GAME" => "Preserve the present turn and its orders as the latest chronicle. The earlier latest save is retained as a backup.",
            "ARCHIVE A SEPARATE COPY" => "Preserve a separately named copy of the present chronicle without replacing the latest save.",
            "MAIN MENU" => "Ask to leave this world's council for the opening menu. Save your latest orders before confirming.",
            "HISTORY" => "Browse earlier recorded turns, play the passage of time and read the events of each season.",
            "DIPLOMACY" => "Inspect other peoples and approach them with peace, alliance, trade or war.",
            "RESEARCH" or "VIEW BRANCHING TREES" =>
                "Inspect research, successor peoples, company designs and governments by era. Inspecting a branch does not issue a research order.",
            "GOVERNMENT / POLICIES" => "Draft a researched government and civic policies, then ratify the complete arrangement. Only one reform may be enacted per turn.",
            "CHOOSE CIVILIZATION" => "Use the highlighted people's abilities, unique company, heritage building and tradition for the new chronicle.",
            "CONFIRM CIVILIZATION" => "Adopt the highlighted successor for this era. Settlements, earlier buildings and inherited traditions endure.",
            "APPLY GOVERNMENT + POLICIES" => "Ratify the entire draft, replacing the government and equipped policies together. The draft must fit its policy capacity; only one reform is allowed per turn.",
            "RESET DRAFT" => "Discard the unratified government and policy choices and restore the arrangement currently in force.",
            "QUEUE THIS RESEARCH" => "Queue this art and the required predecessors. Knowledge and culture accrue with each passing month.",
            "STUDY NOW / REPLACE QUEUE" => "Replace the current research orders with this art and its required predecessors.",
            "CHOOSE THIS SUCCESSOR" => "Adopt this eligible successor people while preserving your settlements and earlier inheritance.",
            "QUEUE AT SELECTED HOLD" => "Set the selected friendly hold's work to recruit the inspected company design. The design must already be researched.",
            "OFFER PEACE" => "Ask the selected people to end hostilities. They may refuse; another audience must wait until the diplomatic cooldown ends.",
            "PROPOSE ALLIANCE" => "Ask the selected people to unite their banners with yours. Acceptance depends on the balance of strength and the current audience.",
            "OFFER TRADE ACCORD" => "Ask for a trade agreement. Both peoples need a capital and an available trade route; the proposal may be refused.",
            "DECLARE WAR" => "Break peaceful relations with the selected people and begin hostilities. This declaration does not require their agreement.",
            "LOCATE THEIR BANNERS" => "Return to the world and center the chart on this people's first known hold or company.",
            "MAP LAYERS" => "Choose which boundaries, names, routes, companies and townscape details appear on the chart.",
            "RESTORE LAYER DEFAULTS" => "Restore the original map-layer visibility choices, turn off the atlas hex grid and turn on the close-detail grid.",
            "ZOOM +" => "Move closer to the center of the chart. As you approach the ground, the streets and hearths emerge.",
            "ZOOM -" => "Move farther from the center of the chart, up to the view that fits its northern and southern edges.",
            "HIDE MAP CONTROLS [TAB]" => "Hide the council seals and notices to enjoy the chart. Press Tab or use the remaining restore seal to bring them back.",
            "RESTORE MAP CONTROLS [TAB]" => "Restore the council seals, notices and map controls. Tab also toggles them.",
            "FOCUS CAPITAL" => "Center the chart on your people's capital.",
            "END TURN [SPACE]" => "Resolve the current orders. Holds gather resources and work, companies recover their movement, and the other peoples take their turns.",
            "RETURN TO THE PRESENT" or "PRESENT >|" => "Leave recorded history and return to the current world, where new orders can be issued.",
            "|< FIRST" => "Open the earliest retained turn and scroll its event record back to the beginning.",
            "PLAY" => "Play the retained turns in order at the selected speed. From the present, playback begins with the earliest retained turn.",
            "PAUSE" => "Pause the passage of recorded turns at the season currently on view.",
            "CLOSE" => "Close these contextual orders without changing the selected company or hold.",
            "BACK" => screen == Screen.Lineage ? "Return to the knowledge branches without adopting a successor." :
                screen == Screen.Civilizations ? "Return to world preparation with the highlighted people." :
                "Return to the council or world that opened this page without issuing a new order.",
            _ when caption.StartsWith("SPEED ", StringComparison.Ordinal) =>
                "Cycle the chronicle's playback speed through one, two and four times the usual pace. This does not advance the living world.",
            _ => ""
        };
        if (!button.Enabled)
        {
            string reason = DisabledButtonReason(caption);
            if (reason.Length > 0) explanation += " " + reason;
        }
        return explanation;
    }

    private string DisabledButtonReason(string caption)
    {
        if (caption is "RESUME" or "LOAD GAME") return "No saved chronicle is available yet.";
        if (caption == "START GAME") return "Enter a whole-number seed between -2147483648 and 2147483647.";
        if (caption.StartsWith("FIXED SIZE:", StringComparison.Ordinal))
            return "This chart has a fixed extent; choose Randomized to change the world's size.";
        if (caption == "FOCUS CAPITAL") return "Your people have not yet established a capital.";
        if (!Live) return "Return to the present before issuing this order.";
        if (caption == "APPLY GOVERNMENT + POLICIES")
        {
            if (draftGovernment.Length == 0) return "First draft a researched form of government.";
            if (draftPolicies.Count > ProgressionCatalog.PolicyCapacity(draftGovernment))
                return "Remove policies until the draft fits this government's available slots.";
            return "A reform has already been enacted this turn. Wait until the next turn to ratify another.";
        }
        if (caption == "QUEUE AT SELECTED HOLD")
            return selectedCity is null ? "Select one of your holds on the chart first." :
                "This company design must be researched, and the selected hold must belong to your people.";
        if (caption == "CHOOSE THIS SUCCESSOR")
            return campaign.State.AwaitingCivilization ?
                "Choose a people of the present era whose recorded predecessors lead from your people's inheritance." :
                "Your people are not awaiting succession. A successor can be adopted when the chronicle calls for a new era.";
        if (caption is "QUEUE THIS RESEARCH" or "STUDY NOW / REPLACE QUEUE" && progressionSelection.Length > 0)
            return campaign.ProgressionStatus(0, progressionSelection) switch
            {
                "COMPLETED" => "Your people already know this art; choose an unfinished branch to study.",
                "FUTURE ERA" => "Reach this discovery's era before ordering its research.",
                "OUT OF SCOPE" => "This branch does not belong to your active people's inheritance.",
                "LEGACY CAMPAIGN" => "The branches of knowledge are not recorded for this chronicle.",
                _ => "Learn the required predecessors shown in the inspected record before studying this art."
            };
        if (caption is "OFFER PEACE" or "PROPOSE ALLIANCE" or "OFFER TRADE ACCORD" or "DECLARE WAR")
            return campaign.State.AwaitingCivilization ? "Choose your people's successor before holding another audience." :
                "This chronicle's struggle has ended; no new diplomatic orders can be issued.";
        return "";
    }

    private static string DescribeTree(ProgressionTree tree) => tree switch
    {
        ProgressionTree.Technology => "Inspect discoveries, their knowledge costs and the branches that lead to them. Choose a node before ordering research.",
        ProgressionTree.Civic => "Inspect civic ideas, their culture costs and the governments and policies they unlock.",
        ProgressionTree.Civilization => "Trace successor peoples and the predecessors that make each succession possible. Opening a lineage does not adopt its people.",
        ProgressionTree.Unit => "Inspect company designs and recruitment requirements, then queue an unlocked design at a selected friendly hold.",
        ProgressionTree.Government => "Inspect forms of government and policy capacity. A researched form can later be drafted and ratified in the council.",
        _ => ""
    };

    private static string DescribeProgressionStanding(string status) => status switch
    {
        "COMPLETED" => "already known", "RESEARCHING" => "being studied", "QUEUED" => "awaiting its place in the research queue",
        "AVAILABLE" => "ready to choose", "FUTURE ERA" => "belongs to a later era",
        "OUT OF SCOPE" => "outside this people's inheritance",
        "LEGACY CAMPAIGN" => "not recorded for this chronicle",
        _ => "required predecessors not yet known"
    };

    private string DescribeRecruitment(UnitDefinition type, string hold)
    {
        string traits = type.Role == UnitRole.Settler ? " Can establish new holds at suitable sites." : "";
        if (type.CanBuild) traits += " Can lay roads and repair nearby friendly companies.";
        if (type.CargoCapacity > 0 || type.SupplyCapacity > 0)
            traits += $" Carries up to {type.CargoCapacity} military and {type.SupplyCapacity} civilian companies.";
        if (type.Role == UnitRole.SupplyLine)
            traits += " Projects packed support to friendly companies within one hex while deployed; may travel aboard a naval transport.";
        if (type.Role == UnitRole.FoodShipment)
            traits += " Provides finite provisions within one hex, loose or aboard a carrier. Outside friendly territory, its own provisions diminish each month.";
        if (type.Role == UnitRole.WeaponShipment)
            traits += " Is consumed when delivering weapons to strengthen a nearby friendly fighting company.";
        else if (type.SupplyValue > 0)
            traits += $" Is consumed when delivering {type.SupplyValue} work to a nearby peaceful friendly hold.";
        return $"Queue {type.Name} at {hold} for {campaign.UnitWorkCost(0, type.Id)} work. " +
            $"Base attack {type.Attack}, defense {type.Defense}, movement {type.Movement}, range {type.Range}.{traits} " +
            "Its research and local recruitment requirements are already met; the hold completes recruitment through its work.";
    }

    private static string DescribeRosterOrder(string caption) => caption switch
    {
        "UNIT DETAILS" => "Read this company's combat values, movement, equipment, cargo, recruitment requirements and special abilities in the chronicle notice.",
        _ when caption.StartsWith("FIRE:", StringComparison.Ordinal) =>
            "Make a ranged attack against the named hostile company. The target must be within this company's range and an attack must still be available.",
        _ when caption.StartsWith("BOARD:", StringComparison.Ordinal) =>
            "Load this company aboard the named friendly transport. The transport must be nearby and have space for this kind of cargo.",
        _ when caption.StartsWith("EQUIP:", StringComparison.Ordinal) =>
            "Consume this weapon shipment to equip the named nearby friendly fighting company. Equipment attack bonuses cannot exceed +12.",
        _ when caption.StartsWith("REPAIR", StringComparison.Ordinal) =>
            "Spend two gold and this builder's remaining movement to restore up to twenty health to the indicated friendly company.",
        _ when caption.StartsWith("SUPPLY:", StringComparison.Ordinal) =>
            "Consume this supply company or shipment to add its supplies to the named nearby peaceful hold's work. Tool shipments also lay a road there.",
        _ when caption.StartsWith("PILLAGE ", StringComparison.Ordinal) =>
            "Pillage the road at the indicated tile and steal up to five gold. This raiding order is limited to once per turn.",
        _ when caption.StartsWith("LAND ", StringComparison.Ordinal) =>
            "Unload the named passenger from this transport onto the indicated nearby tile, if that company can enter it.",
        _ => ""
    };

    private static string DescribeLayer(string key) => key switch
    {
        "territory" => "Tint held land with the colours of the people who control it.",
        "borders" => "Trace each realm's frontier in a dark shade of its own banner, fading gently into its lands.",
        "allianceColors" => "Use related banner colours for allied peoples so shared allegiances are easier to read.",
        "treaties" => "Show diplomatic agreements between peoples on the chart.",
        "occupationStripes" => "Mark occupied holds with stripes while unrest prevents commissioning purchases.",
        "regionBorders" => "Show the broad boundaries separating continents.",
        "regionBoundaries" => "Show the boundaries of geographic regions within the continents.",
        "fog" => "Shade unseen lands with the veil of exploration.",
        "fogFootprint" => "Subtly shade lands your people have not explored when the veil of exploration is lifted.",
        "countryLabels" => "Show each people's name across its lands.",
        "civIcons" => "Show the engraved seals identifying peoples on the chart.",
        "settlements" => "Show holds and their settlement markers. Hiding them also clears the selected hold.",
        "naturalFeatures" => "Show the chart's forests, highlands and other natural terrain details.",
        "labelArches" => "Curve geographic and country names along their label arches.",
        "buildingDots" => "Show the small markers for buildings and improvements.",
        "units" => "Show companies on the chart. Hiding them also clears the selected company.",
        "unitDots" => "Show the compact dots and triangles used to mark companies at a distance.",
        "previousMovement" => "Show arrows tracing companies' earlier movements.",
        "wonders" => "Show the markers identifying wonders.",
        "resources" => "Show the land's resource marks.",
        "tradeRoutes" => "Show the routes followed by trade between holds.",
        "regionNames" => "Show the names of the world's broad regions.",
        "regionLabels" => "Show the names of smaller geographic subregions.",
        "islandNames" => "Show the names of islands and island groups.",
        "waterNames" => "Show the names of seas, lakes and other bodies of water.",
        "mountainNames" => "Show the names of mountain ranges.",
        "riverNames" => "Show the names of rivers.",
        "warNames" => "Show the names of recorded conflicts on the chart.",
        "rivers" => "Show the courses of rivers.",
        "roads" => "Show the roads connecting and crossing the land.",
        "buildingLabels" => "Show the names attached to buildings and improvements.",
        "townLabels" => "Show settlement names on the atlas and in close-up views.",
        "disasters" => "Show the visible marks of disasters.",
        "townRoofs" => "Show the roofs and buildings of close-up holds.",
        "townDecorations" => "Show small decorations throughout close-up holds.",
        "townGround" => "Show close-up parks, fields and open ground.",
        "townWalls" => "Show the walls enclosing close-up holds.",
        "townWaterfront" => "Show quays and waterfront structures in close-up holds.",
        "townRoads" => "Show streets and lanes through close-up holds.",
        "townCreeks" => "Show small creeks and pools in close-up holds.",
        "townAccents" => "Show fires and other small accents in close-up holds.",
        "walkerDots" => "Show the people and crowds moving through close-up streets.",
        "walkerHats" => "Show the small hats distinguishing close-up walkers.",
        _ => ""
    };
}
