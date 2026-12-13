using Anthro.Client;

internal static class SmoothScrollChecks
{
    public static void Run(Action<bool, string> check)
    {
        var scroll = new SmoothScroll();
        scroll.Configure(1025, 245);
        var track = new ScrollTrack(90, 1060, scroll.VisibleFraction, scroll.Maximum, scroll.Position);
        double drag = track.ContinuousPositionAt(track.ThumbStart + 10 + 13.75, 10);
        scroll.MoveTo(drag, immediate: true);
        check(scroll.Position == drag && drag != Math.Round(drag),
            "Dragging retains fractional content offsets instead of snapping to rows or pages.");
        track = track with { Value = scroll.Position };
        check(Math.Abs(track.ContinuousPositionAt(track.ThumbStart + 10, 10) - scroll.Position) < 1e-9,
            "The thumb and content share exactly the same current offset.");
        var other = new SmoothScroll();
        other.Configure(1025, 245);
        scroll.MoveTo(0, immediate: true);
        scroll.MoveTo(700);
        other.MoveTo(700);
        scroll.Advance(.5);
        for (int i = 0; i < 50; i++) other.Advance(.01);
        check(Math.Abs(scroll.Position - other.Position) < 1e-9 && scroll.Position is > 0 and < 700,
            "Wheel easing is continuous and independent of frame rate.");
        scroll.MoveTo(9000, immediate: true);
        check(scroll.Position == 780 && scroll.Target == 780,
            "The final content edge remains reachable and movement clamps at the far endpoint.");
        scroll.MoveTo(-100, immediate: true);
        check(scroll.Position == 0, "The first content edge is reachable without overscroll.");
        scroll.MoveTo(700, immediate: true);
        scroll.Configure(400, 245);
        check(scroll.Position == 155 && scroll.Target == 155,
            "Content shrinkage clamps both the visible position and pending destination.");
        scroll.Configure(100, 245);
        scroll.MoveTo(50);
        scroll.Advance(1);
        check(scroll.Position == 0 && scroll.Maximum == 0 && scroll.VisibleFraction == 1,
            "Single-viewport panes stay stationary with a full-width thumb.");
        scroll.Configure(0, 245);
        check(scroll.Position == 0 && scroll.Target == 0 && scroll.VisibleFraction == 1,
            "Empty panes have safe extents and no stale position.");
        track = new ScrollTrack(90, 1060, .2, 780, 0);
        check(track.ContinuousPositionAt(-100, 10) == 0 &&
            track.ContinuousPositionAt(2000, 10) == 780,
            "Continuous track dragging reaches both endpoints even beyond track bounds.");
    }
}
