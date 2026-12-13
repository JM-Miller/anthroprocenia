namespace Anthro.Client;

internal sealed class StartupTimeline
{
    private const double Fade = .8, Hold = 1.6, Duration = Fade * 2 + Hold;
    private double seconds;
    public int Scene { get; private set; }
    public bool Complete => Scene == 2;
    public float Opacity
    {
        get
        {
            float value = (float)Math.Clamp(Math.Min(seconds / Fade, (Duration - seconds) / Fade), 0, 1);
            return value * value * (3 - 2 * value);
        }
    }

    public void Update(double elapsedSeconds, bool skip)
    {
        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds < 0) throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        if (Complete) return;
        seconds += elapsedSeconds;
        if (skip && seconds < Fade + Hold) seconds = Duration - Math.Min(1, seconds / Fade) * Fade;
        if (seconds < Duration) return;
        seconds = 0;
        Scene++;
    }
}
