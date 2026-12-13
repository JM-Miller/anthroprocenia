using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private void ClearCountryLabels()
    {
        countryLabelHits.Clear();
        countryLetters.Clear();
    }

    private bool TryCountryLabelAt(Vector2 point, out int owner)
    {
        foreach (var hit in countryLetters)
            if (hit.Owner != 0 && hit.Letter.Contains(point.X, point.Y)) { owner = hit.Owner; return true; }
        foreach (var hit in countryLabelHits)
            if (hit.Key != 0 && hit.Value.Contains(point)) { owner = hit.Key; return true; }
        owner = -1;
        return false;
    }

    private void DrawCountryName(int owner, List<int> plots, int anchorPlot)
    {
        Vector2 anchor = Center(anchorPlot);
        string name = View.Nations[owner].Name;
        if (countryLetterPlans.TryGetValue(owner, out var plan) && plan.Name == name && plan.AnchorPlot == anchorPlot)
        {
            DrawCountryLetters(owner, plan.Letters, anchor);
            return;
        }
        var points = plots.Select(plot => WrapNear(Center(plot), anchor) - anchor)
            .Select(p => ((double)p.X, (double)p.Y)).ToArray();
        var letters = CountryLettering.ProminentLayout(name, text => font.Width(text, 1, modern: true), points,
            plots.Count * 2.598 * Radius * Radius * HorizontalScale, Layer("labelArches"));
        letters = CountryLettering.FitToTerritory(letters, letter => CountryLetterWithinTerritory(owner, anchorPlot, letter));
        countryLetterPlans[owner] = (name, anchorPlot, letters);
        DrawCountryLetters(owner, letters, anchor);
    }

    private bool CountryLetterWithinTerritory(int owner, int anchorPlot, MapLetter letter)
    {
        double x = (anchorPlot % View.Width + .5 * (anchorPlot / View.Width % 2)) * Math.Sqrt(3);
        double y = anchorPlot / View.Width * 1.5;
        var polygon = letter.Corners(4).Select(p =>
            (x + p.X / (Radius * HorizontalScale), y + p.Y / Radius)).ToArray();
        return MapCartography.TerritoryContainsPolygon(View, labelOwnerMask, owner, polygon);
    }

    private void DrawCountryLetters(int owner, MapLetter[] letters, Vector2 anchor)
    {
        foreach (var relative in letters)
        {
            var letter = relative with { X = relative.X + anchor.X, Y = relative.Y + anchor.Y };
            font.Draw(batch, letter.Text, (float)letter.X, (float)letter.Y, Color.White, 1, gradientShadow: true,
                rotation: (float)letter.Angle, scale: new Vector2((float)letter.ScaleX, (float)letter.ScaleY), modern: true);
            countryLetters.Add((owner, letter));
        }
    }
}
