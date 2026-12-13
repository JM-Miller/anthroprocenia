namespace Anthro.Client;

internal readonly record struct ScrollTrack(double Start, double Length, double VisibleFraction, double Maximum, double Value)
{
    public double ThumbLength => Math.Clamp(Math.Max(0, Length) * VisibleFraction,
        Math.Min(24, Math.Max(0, Length)), Math.Max(0, Length));
    public double ThumbStart => Start + (Maximum <= 0 ? 0 :
        (Math.Max(0, Length) - ThumbLength) * Math.Clamp(Value / Maximum, 0, 1));

    public int PositionAt(double pointer, double grabOffset) =>
        (int)Math.Round(ContinuousPositionAt(pointer, grabOffset));

    public double ContinuousPositionAt(double pointer, double grabOffset)
    {
        double travel = Length - ThumbLength;
        if (Maximum <= 0 || travel <= 0) return 0;
        return Math.Clamp((pointer - Start - grabOffset) / travel, 0, 1) * Maximum;
    }
}
