namespace Anthro.Client;

internal readonly record struct UiPose(double Opacity, double Scale, double OffsetY)
{
    internal static readonly UiPose Rest = new(1, 1, 0);
    internal static readonly UiPose Entering = new(0, .988, 7);
    internal static readonly UiPose Leaving = new(0, 1.006, -4);

    internal (double X, double Y) ToLocal(double x, double y) =>
        ((x - 640) / Scale + 640, (y - 450 - OffsetY) / Scale + 450);
}

internal sealed class UiMotion
{
    private UiPose start = UiPose.Rest, end = UiPose.Rest;
    private double elapsed, duration;

    internal UiPose Pose
    {
        get
        {
            double t = duration == 0 ? 1 : Math.Clamp(elapsed / duration, 0, 1);
            double ease = 1 - Math.Pow(1 - t, 3);
            return new(start.Opacity + (end.Opacity - start.Opacity) * ease,
                start.Scale + (end.Scale - start.Scale) * ease,
                start.OffsetY + (end.OffsetY - start.OffsetY) * ease);
        }
    }

    internal void Reset(UiPose pose) { start = end = pose; elapsed = duration = 0; }
    internal void Show() => Begin(UiPose.Rest, .16);
    internal void Hide() => Begin(UiPose.Leaving, .12);

    private void Begin(UiPose target, double seconds)
    {
        start = Pose;
        end = target;
        elapsed = 0;
        duration = seconds;
    }

    internal void Advance(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        elapsed = Math.Min(duration, elapsed + seconds);
    }
}
