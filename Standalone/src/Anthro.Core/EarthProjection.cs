namespace Anthro.Core;

public static class EarthProjection
{
    public const double StandardParallel = 45;
    public static double AspectRatio => Math.PI / 2;

    public static (double X, double Y) Project(double longitude, double latitude)
    {
        if (!double.IsFinite(longitude) || !double.IsFinite(latitude) ||
            longitude is < -180 or > 180 || latitude is < -90 or > 90)
            throw new ArgumentOutOfRangeException(nameof(longitude), "Use longitude -180..180 and latitude -90..90.");
        return ((longitude + 180) / 360, (1 - Math.Sin(latitude * Math.PI / 180)) / 2);
    }

    public static (double Longitude, double Latitude) Unproject(double x, double y)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || x is < 0 or > 1 || y is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(x), "Use normalized coordinates within 0..1.");
        return (x * 360 - 180, Math.Asin(1 - 2 * y) * 180 / Math.PI);
    }
}
