using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{

    private void BuildButtons()
    {
        buttons.Clear();
        scrollbars.Clear();
        BuildNegotiationMapReturn();
        void Seal(int x, int y, string caption, string icon, Action action, bool enabled = true, bool active = false) => buttons.Add(new Button(new Rectangle(x, y, 48, 48), caption, action, enabled, true, icon, Description: caption switch
        {
            "RESTORE MAP CONTROLS [TAB]" => "Restore the council seals and atlas controls.",
            "PAUSE [ESC]" => "Open the council to preserve your chronicle, consult archives and preferences, or leave the atlas.",
            "RESEARCH" => "Examine branches of knowledge, customs, armaments and heritage, and choose research for your people.",
            "GOVERNMENT / POLICIES" => "Review forms of government and customs, draft reforms, and ratify your chosen reforms.",
            "DIPLOMACY" => "Meet other peoples, review relations, and consider treaties and declarations.",
            "HISTORY" => "Survey recorded turns. Return to the present before issuing new orders.",
            "MAP LAYERS" => "Choose which realms, landmarks, routes and other details the atlas displays.",
            "FOCUS CAPITAL" => "Center the atlas on your people's capital.",
            "END TURN [SPACE]" => "Conclude the month, or visit the first company, settlement or research council awaiting orders. " + campaign.CanEndTurn().Message,
            "RETURN TO THE PRESENT" => "Leave the recorded past and return to the latest turn, where your people await orders.",
            "AUTOPLAY" => "Entrust your people's companies, research and settlements to the council; advance one month each second. Menus and succession return command to you.",
            "STOP AUTOPLAY" => "Reclaim command from your council and stop the passing months.",
            _ => throw new InvalidOperationException($"Missing council-seal explanation: {caption}")}, Active: active));
        if (!mapChrome)
        {
            Seal(616, 830, "RESTORE MAP CONTROLS [TAB]", "world", () => mapChrome = true);
            return;
        }

        Seal(20, 20, "PAUSE [ESC]", "council", () => OpenScreen(Screen.Pause));
        Seal(80, 20, "RESEARCH", "writing", () => OpenProgression(false), Live);
        Seal(140, 20, "GOVERNMENT / POLICIES", "council", () => OpenProgression(true), Live);
        Seal(200, 20, "DIPLOMACY", "diplomacy", () => OpenScreen(Screen.Diplomacy));
        Seal(260, 20, "HISTORY", "chronicle", () => OpenScreen(Screen.Chronicle));
        Seal(320, 20, "MAP LAYERS", "world", () => OpenScreen(Screen.Layers));
        Seal(380, 20, "FOCUS CAPITAL", "stonework", FocusCapital, View.Settlements.Any(c => c.Owner == 0));
        Seal(1150, 830, aiAutoplay ? "STOP AUTOPLAY" : "AUTOPLAY", "council", ToggleAutoplay, Live && campaign.State.Winner is null && !campaign.State.AwaitingCivilization, aiAutoplay);
        Seal(1210, 830, Live ? "END TURN [SPACE]" : "RETURN TO THE PRESENT", "chronicle", Live ? EndTurn : Present);
    }

    private void DrawInterface()
    {
        var nation = View.Nations[0];
        if (mapChrome)
        {
            GlassPanel(new Rectangle(455, 20, 800, 46), radius: 14);
            Icon(CivilizationIconKey(nation), new Rectangle(465, 26, 32, 32), Light);
            font.Draw(batch, $"{nation.Name}  |  {View.Date}  |  TURN {View.Turn}", 505, 29, Ink, 1);
            string resources = $"GOLD {nation.Gold}   KNOWLEDGE {nation.Science}   CULTURE {nation.Culture}   PERSONS {Campaign.EstimatedPopulation(View, 0):N0}" +
                (Live ? "" : "   / RECORDED HISTORY");
            font.Draw(batch, resources, 505, 49, Ink, 1, scale: new Vector2(Math.Min(1, 738 / Math.Max(1, font.Width(resources, 1)))));
        }

        BuildButtons();
        DrawButtons();
        if (subtileView && mapChrome)
            DrawSubtileLegend();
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
                foreach (var button in group)
                    DrawGlassButton(button);
            }

            if (group.Key is Rectangle clip)
                DrawUiClipped(clip, DrawGroup);
            else
                DrawGroup();
        }

        DrawScrollbars();
        DrawButtonTooltip(buttons.FirstOrDefault(b => b.Contains(mouse)) ?? BranchNodeTooltip());
        DrawTileTooltip();
    }

    private void DrawGlassButton(Button button)
    {
        if (button.Caption == "X")
        {
            bool hovered = button.Contains(mouse);
            RoundedFill(button.Bounds, new Color(32, 20, 23) * (hovered ? .9f : .65f), 7);
            RoundedStroke(button.Bounds, Red * (hovered ? .8f : .38f), 7);
            Vector2 center = button.Bounds.Center.ToVector2();
            float half = Math.Min(button.Bounds.Width, button.Bounds.Height) * .21f;
            void Stroke(Vector2 from, Vector2 to)
            {
                Vector2 delta = to - from;
                batch.Draw(pixel, from, null, Red, MathF.Atan2(delta.Y, delta.X),
                    new Vector2(0, .5f), new Vector2(delta.Length(), 2), SpriteEffects.None, 0);
            }
            Stroke(center - new Vector2(half), center + new Vector2(half));
            Stroke(center + new Vector2(half, -half), center + new Vector2(-half, half));
            return;
        }

        bool hot = button.Contains(mouse) && button.Enabled;
        float glow = ButtonGlow(button, hot);
        GlassPanel(button.Bounds, hot || button.Active, button.Enabled, button.Circular ? button.Bounds.Width / 2 : 10, glow: glow);
        if (button.Active && !button.Circular && !button.Section && screen is Screen.Setup or Screen.Civilizations or Screen.EraChoice)
        {
            var corner = new Vector2(button.Bounds.Right - 12, button.Bounds.Top + 12);
            Hex(corner, 8, Gold, 1.5f);
            Line(corner + new Vector2(-4, 0), corner + new Vector2(-1, 3), Gold, 2);
            Line(corner + new Vector2(-1, 3), corner + new Vector2(4, -3), Gold, 2);
        }
        if (button.Section)
        {
            RoundedFill(button.Bounds, Color.Black * .25f, 10);
            Icon("council", new Rectangle(button.Bounds.X + 5, button.Bounds.Center.Y - 12, 24, 24), Gold);
            font.Draw(batch, FitText(button.Caption, button.Bounds.Width - 65, 1), button.Bounds.X + 36,
                button.Bounds.Center.Y - 6, Gold, 1);
            DrawButtonMark(button.Bounds.Right - 16, button.Bounds.Center.Y, button.Expanded ? ButtonMark.Down : ButtonMark.Right, Gold);
            return;
        }
        if (button.Mark != ButtonMark.None)
        {
            DrawButtonMark(button.Bounds.Center.X, button.Bounds.Center.Y, button.Mark,
                !button.Enabled ? Muted : button.Mark == ButtonMark.Cross ? Red : Light);
            return;
        }
        if (button.Circular || button.IconOnly)
        {
            int iconSize = Math.Max(1, Math.Min(button.Bounds.Width, button.Bounds.Height) * 2 / 3);
            Icon(button.IconName, new Rectangle(button.Bounds.Center.X - iconSize / 2, button.Bounds.Center.Y - iconSize / 2, iconSize, iconSize), button.Enabled ? Light : Muted);
            return;
        }

        string glyph = button.Caption switch
        {
            "GUARD" => "guard",
            "FOUNDER" => "founder",
            "GRANARY" => "granary",
            "MARKET" => "market",
            "SAVE" or "LOAD" or "PRESENT" => "chronicle",
            "COMMISSION WITH GOLD" => "gold",
            "NEW GAME" or "START GAME" => "world",
            _ when button.Caption.StartsWith("RECRUIT", StringComparison.Ordinal) => "guard",
            _ => "writing"
        };
        Color buttonInk = button.Enabled ? Light : Muted;
        if (screen == Screen.Title)
        {
            string text = FitText(button.Caption, button.Bounds.Width - 70, 2);
            float left = button.Bounds.X + 16;
            Icon(button.IconName.Length > 0 ? button.IconName : glyph,
                new Rectangle((int)left, button.Bounds.Center.Y - 13, 26, 26), buttonInk);
            font.Draw(batch, text, left + 36, button.Bounds.Center.Y - 6, buttonInk, 2);
            Line(new Vector2(button.Bounds.X + 14, button.Bounds.Y + 2),
                new Vector2(button.Bounds.Right - 14, button.Bounds.Y + 2), Gold * .25f);
            return;
        }
        Icon(button.IconName.Length > 0 ? button.IconName : glyph, new Rectangle(button.Bounds.X + 5, button.Bounds.Center.Y - 13, 26, 26), buttonInk);
        int size = button.Translucent || font.Width(button.Caption) + 40 > button.Bounds.Width ? 1 : 2;
        int forecast = button.Caption.LastIndexOf(" ~", StringComparison.Ordinal);
        if (forecast >= 0 && button.Caption.EndsWith(" TURNS", StringComparison.Ordinal))
        {
            string estimate = button.Caption[(forecast + 1)..];
            float estimateWidth = font.Width(estimate, 1);
            font.Draw(batch, FitText(button.Caption[..forecast], Math.Max(0, button.Bounds.Width - 49 - (int)Math.Ceiling(estimateWidth)), 1),
                button.Bounds.X + 36, button.Bounds.Center.Y - 6, buttonInk, 1);
            font.Draw(batch, estimate, button.Bounds.Right - 8 - estimateWidth, button.Bounds.Center.Y - 6,
                button.Enabled ? Gold : Muted, 1);
            return;
        }
        font.Draw(batch, FitText(button.Caption, button.Bounds.Width - 39, size), button.Bounds.X + 36, button.Bounds.Center.Y - 6, buttonInk, size);
    }

    private enum ButtonMark { None, Up, Down, Right, Cross }
    private void DrawButtonMark(int x, int y, ButtonMark mark, Color color)
    {
        Vector2 center = new(x, y);
        if (mark == ButtonMark.Cross)
        {
            Line(center - new Vector2(5), center + new Vector2(5), color, 2);
            Line(center + new Vector2(-5, 5), center + new Vector2(5, -5), color, 2);
        }
        else if (mark == ButtonMark.Right)
        {
            Line(center + new Vector2(-3, -5), center + new Vector2(3, 0), color, 2);
            Line(center + new Vector2(3, 0), center + new Vector2(-3, 5), color, 2);
        }
        else
        {
            float direction = mark == ButtonMark.Up ? -1 : 1;
            Line(center + new Vector2(-5, -3 * direction), center + new Vector2(0, 3 * direction), color, 2);
            Line(center + new Vector2(0, 3 * direction), center + new Vector2(5, -3 * direction), color, 2);
        }
    }

    private void DrawModal()
    {
        PanelBox(new Rectangle(150, 135, 980, 620), help ? "HELP" : "CONFIRM");
        string[] lines = help ? ["YOU COMMAND THE GOLD BANNERS AMONG 2500 PEOPLES.", "LEFT CLICK: SELECT A COMPANY OR SETTLEMENT.", "ORDER SCROLLS LIST AVAILABLE ACTIONS AND STACKED COMPANIES.", "HOLD RIGHT BUTTON: PREVIEW. RELEASE: MARCH. SHIFT: APPEND WAYPOINT.", "ROUGH LAND COSTS 2 MOVEMENT. BOATS AND AIRCRAFT HAVE THEIR OWN DOMAINS.", "SPACE: END TURN OR VISIT AWAITING ORDERS. F: FOUND A SETTLEMENT.", "SELECT A HOLD TO QUEUE WORK OR COMMISSION WITH GOLD.", "GRANARIES ADD FOOD. MARKETS ADD GOLD. CITIES HEAL.", "F5 SAVES. F9 LOADS. EACH END TURN ALSO AUTOSAVES.", "ROUND SEALS OPEN KNOWLEDGE, DIPLOMACY, HISTORY AND MAP LAYERS.", "ARROWS / MIDDLE DRAG: PAN. WHEEL: ZOOM DOWN TO FIVE-FOOT HEXES.", "N: NEW WORLD. ESC: COUNCIL MENU.", "CAPTURE EVERY ENEMY HOLD TO PREVAIL.", "CHOOSE A SUCCESSOR AT THE DAWN OF EACH NEW ERA.", "TAB: HIDE / RESTORE CONTROLS. FOG FOLLOWS YOUR SCOUTS.", "F1, ESC OR CLICK TO CLOSE."] : ["SAVE WITH F5 BEFORE LEAVING IF YOU WANT TO KEEP", "MOVES MADE SINCE THE LAST END TURN.", "", confirmation == "QUIT" ? "QUIT THIS CHRONICLE?" : confirmation == "MENU" ? "RETURN TO THE MAIN MENU? YOUR CURRENT CHRONICLE REMAINS IN MEMORY." : confirmation == "DIPLOMACY" ? diplomaticConfirmation!.Value.Prompt : confirmation == "FILE" ? fileConfirmation!.Value.Prompt : "BEGIN A NEW WORLD AND DISCARD UNSAVED PLAY?"];
        int y = 204;
        foreach (string line in lines)
        {
            font.Draw(batch, line, 178, y, line.Contains("PROTOTYPE") ? Red : Parchment);
            y += 31;
        }
        if (!help)
        {
            BuildConfirmationButtons();
            DrawButtons();
        }
    }

    private void BuildConfirmationButtons()
    {
        buttons.Clear();
        scrollbars.Clear();
        buttons.Add(new Button(new Rectangle(360, 660, 260, 54), "CONFIRM", ConfirmChoice,
            IconName: "council", Description: "Ratify the choice shown above."));
        buttons.Add(new Button(new Rectangle(660, 660, 260, 54), "CANCEL", CancelChoice,
            IconName: "chronicle", Description: "Dismiss this choice without carrying it out."));
    }

    private sealed record Button(Rectangle Bounds, string Caption, Action Activate, bool Enabled = true, bool Circular = false, string IconName = "", bool Translucent = false, Rectangle? Clip = null, string Description = "", bool Active = false, bool IconOnly = false, bool Section = false, bool Expanded = false, ButtonMark Mark = ButtonMark.None)
    {
        public bool Contains(Vector2 point) => (Clip is not Rectangle clip || clip.Contains(point)) && (Circular ? Vector2.DistanceSquared(point, new Vector2(Bounds.Center.X, Bounds.Center.Y)) <= Bounds.Width * Bounds.Width / 4f : Bounds.Contains(point));
    }

    private readonly List<Button> buttons = [];

    private bool help;

    private string? confirmation;

    private (string Prompt, Action Execute)? diplomaticConfirmation;
}
