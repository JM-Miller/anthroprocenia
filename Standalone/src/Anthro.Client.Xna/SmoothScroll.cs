namespace Anthro.Client;

internal sealed class SmoothScroll
{
    public double Position { get; private set; }
    public double Target { get; private set; }
    public double Maximum { get; private set; }
    public double VisibleFraction { get; private set; } = 1;

    public void Configure(double contentExtent, double viewportExtent)
    {
        contentExtent = Math.Max(0, contentExtent);
        viewportExtent = Math.Max(0, viewportExtent);
        Maximum = Math.Max(0, contentExtent - viewportExtent);
        VisibleFraction = contentExtent == 0 ? 1 : Math.Clamp(viewportExtent / contentExtent, 0, 1);
        Position = Math.Clamp(Position, 0, Maximum);
        Target = Math.Clamp(Target, 0, Maximum);
    }

    public void MoveTo(double position, bool immediate = false)
    {
        Target = Math.Clamp(position, 0, Maximum);
        if (immediate) Position = Target;
    }

    public void Advance(double elapsedSeconds)
    {
        if (elapsedSeconds <= 0) return;
        Position = Target + (Position - Target) * Math.Exp(-14 * elapsedSeconds);
        if (Math.Abs(Target - Position) < .000001) Position = Target;
    }
}
