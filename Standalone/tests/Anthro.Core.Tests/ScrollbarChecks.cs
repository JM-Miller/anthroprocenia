using Anthro.Client;

internal static class ScrollbarChecks
{
    public static void Run(Action<bool, string> check)
    {
        var track = new ScrollTrack(100, 300, .25, 9, 3);
        check(track.PositionAt(track.ThumbStart + 12, 12) == 3,
            "Grabbing an existing scrollbar thumb preserves its position instead of jumping.");
        check(track.PositionAt(100, track.ThumbLength / 2) == 0 &&
            track.PositionAt(400, track.ThumbLength / 2) == 9,
            "Clicking either track endpoint reaches the first or last semantic step.");
        check(track.PositionAt(track.ThumbStart + 12 + (track.Length - track.ThumbLength) / 3, 12) == 6 &&
            track.PositionAt(-1000, 12) == 0 && track.PositionAt(1000, 12) == 9,
            "Dragging a scrollbar advances proportionally and safely clamps outside the track.");
        var full = new ScrollTrack(40, 100, 1, 0, 0);
        check(full.ThumbLength == 100 && full.PositionAt(900, 0) == 0 &&
            new ScrollTrack(0, 16, .01, 50, 0).PositionAt(8, 0) == 0,
            "Empty or single-page lists and short scrollbar tracks never divide by zero.");
    }
}
