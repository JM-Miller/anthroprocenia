using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private sealed record Scrollbar(string Id, Rectangle Bounds, Rectangle Body, SmoothScroll Motion,
        Action<int>? SelectStep = null, double WheelStep = 72)
    {
        public bool Vertical => Bounds.Height > Bounds.Width;
        public double Pointer(Vector2 point) => Vertical ? point.Y : point.X;
        public ScrollTrack Track => new(Vertical ? Bounds.Y : Bounds.X, Vertical ? Bounds.Height : Bounds.Width,
            Motion.VisibleFraction, Motion.Maximum, Motion.Position);
        public Rectangle Thumb => Vertical ?
            new(Bounds.X + 2, (int)Math.Round(Track.ThumbStart), Bounds.Width - 4, (int)Math.Round(Track.ThumbLength)) :
            new((int)Math.Round(Track.ThumbStart), Bounds.Y + 2, (int)Math.Round(Track.ThumbLength), Bounds.Height - 4);
    }

    private readonly List<Scrollbar> scrollbars = [];
    private readonly Dictionary<string, SmoothScroll> scrollMotions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> scrollbarSteps = new(StringComparer.Ordinal);
    private string? draggingScrollbar;
    private double scrollbarGrab;

    private SmoothScroll ScrollMotion(string id)
    {
        if (!scrollMotions.TryGetValue(id, out var motion))
            scrollMotions.Add(id, motion = new SmoothScroll());
        return motion;
    }

    private void ResetScroll(string id) => ScrollMotion(id).MoveTo(0, immediate: true);

    private double PaneScrollbar(string id, Rectangle bounds, Rectangle body, double contentExtent,
        bool horizontal = false)
    {
        var motion = ScrollMotion(id);
        motion.Configure(contentExtent, horizontal ? body.Width : body.Height);
        scrollbars.Add(new(id, bounds, body, motion));
        return motion.Position;
    }

    private void StepScrollbar(string id, Rectangle bounds, int value, int maximum, Action<int> change)
    {
        var motion = ScrollMotion(id);
        motion.Configure(maximum + 1, 1);
        if (!scrollbarSteps.TryGetValue(id, out int previous) || previous != value)
        {
            motion.MoveTo(value, immediate: !scrollbarSteps.ContainsKey(id));
            scrollbarSteps[id] = value;
        }
        scrollbars.Add(new(id, bounds, bounds, motion, change, 1));
    }

    private void AdvanceScrollbars(double elapsedSeconds)
    {
        if (draggingScrollbar is not null &&
            (screen == Screen.World && !selectionPopup || help || confirmation is not null))
            EndScrollbarDrag();
        foreach (var motion in scrollMotions.Values) motion.Advance(elapsedSeconds);
    }

    private static bool InScrollViewport(Rectangle bounds, Rectangle viewport) => bounds.Intersects(viewport);
    private static int ScrollPixels(double offset) => (int)Math.Round(offset);
    private static Rectangle VerticalScrollTrack(Rectangle viewport) =>
        new(viewport.Right + 4, viewport.Y, 22, viewport.Height);

    private bool MoveScrollbar(Scrollbar bar, double position, bool immediate = false)
    {
        double previousPosition = bar.Motion.Position, previousTarget = bar.Motion.Target;
        if (bar.SelectStep is { } change)
        {
            int step = (int)Math.Round(Math.Clamp(position, 0, bar.Motion.Maximum));
            if (!scrollbarSteps.TryGetValue(bar.Id, out int previous) || previous != step)
            {
                scrollbarSteps[bar.Id] = step;
                change(step);
                // optionalAudio.PlayEffect(AudioCue.Select);
            }
            bar.Motion.MoveTo(step);
        }
        else bar.Motion.MoveTo(position, immediate);
        return previousPosition != bar.Motion.Position || previousTarget != bar.Motion.Target;
    }

    private void EndScrollbarDrag()
    {
        if (draggingScrollbar is null) return;
        var bar = scrollbars.FirstOrDefault(b => b.Id == draggingScrollbar);
        if (bar?.SelectStep is not null && scrollbarSteps.TryGetValue(bar.Id, out int step))
            bar.Motion.MoveTo(step);
        draggingScrollbar = null;
        // optionalAudio.PlayEffect(AudioCue.DragEnd);
    }

    private bool UpdateScrollbars(MouseState current, bool pressed)
    {
        int wheel = current.ScrollWheelValue - previousMouse.ScrollWheelValue;
        var hovered = scrollbars.LastOrDefault(b => b.Bounds.Contains(mouse) || b.Body.Contains(mouse));
        bool consumed = false;
        if (wheel != 0 && hovered is not null)
        {
            if (MoveScrollbar(hovered, hovered.Motion.Target - wheel / 120d * hovered.WheelStep))
            {
                // optionalAudio.PlayEffect(AudioCue.Scroll);
            }
            consumed = true;
        }
        if (current.LeftButton != ButtonState.Pressed)
        {
            EndScrollbarDrag();
            return consumed;
        }
        if (pressed)
        {
            var clicked = scrollbars.LastOrDefault(b => b.Bounds.Contains(mouse));
            EndScrollbarDrag();
            if (clicked is null) return consumed;
            if (clicked.Thumb.Contains(mouse) && clicked.Motion.Maximum > 0)
            {
                draggingScrollbar = clicked.Id;
                scrollbarGrab = clicked.Pointer(mouse) - clicked.Track.ThumbStart;
                clicked.Motion.MoveTo(clicked.Motion.Position, immediate: true);
                // optionalAudio.PlayEffect(AudioCue.DragStart);
            }
            else if (MoveScrollbar(clicked, clicked.Track.ContinuousPositionAt(clicked.Pointer(mouse), clicked.Track.ThumbLength / 2)))
            {
                // optionalAudio.PlayEffect(AudioCue.Scroll);
            }
            return true;
        }
        if (draggingScrollbar is null) return consumed;
        var bar = scrollbars.FirstOrDefault(b => b.Id == draggingScrollbar);
        if (bar is null) { EndScrollbarDrag(); return true; }
        double position = bar.Track.ContinuousPositionAt(bar.Pointer(mouse), scrollbarGrab);
        if (position != bar.Motion.Position && MoveScrollbar(bar, position, immediate: true))
        {
            // optionalAudio.PlayEffect(AudioCue.Scroll);
        }
        return true;
    }

    private void DrawScrollbars()
    {
        foreach (var bar in scrollbars)
        {
            GlassPanel(bar.Bounds, radius: 11);
            var thumb = bar.Thumb;
            bool hot = bar.Motion.Maximum > 0 && (bar.Bounds.Contains(mouse) || draggingScrollbar == bar.Id);
            GlassPanel(thumb, hot, bar.Motion.Maximum > 0, radius: 9);
            for (int i = -1; i <= 1; i++)
                if (bar.Vertical)
                    Line(new Vector2(thumb.X + 4, thumb.Center.Y + i * 3),
                        new Vector2(thumb.Right - 4, thumb.Center.Y + i * 3), Light * (hot ? .9f : .45f));
                else
                    Line(new Vector2(thumb.Center.X + i * 3, thumb.Y + 4),
                        new Vector2(thumb.Center.X + i * 3, thumb.Bottom - 4), Light * (hot ? .9f : .45f));
        }
    }
}
