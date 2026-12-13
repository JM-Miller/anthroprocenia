using Anthro.Client;
using Anthro.Core;

internal static class CartographyChecks
{
    internal static void Run(Action<bool, string> check)
    {
        var world = Campaign.Create(7241).State;
        int At(int x, int y) => y * world.Width + x;
        int[] crescent = [At(4, 3), At(5, 3), At(6, 3), At(4, 4), At(4, 5), At(5, 5), At(6, 5)];
        check(crescent.Contains(MapCartography.TerritoryAnchor(world, crescent)),
            "A concave country's label anchors on its own territory, not an empty centroid.");
        int[] mainland = [At(4, 3), At(5, 3), At(6, 3)];
        int[] islands = [.. mainland, At(12, 8), At(13, 8)];
        check(mainland.Contains(MapCartography.TerritoryAnchor(world, islands)),
            "Country names stay over the largest connected territory rather than the sea between islands.");
        int[] seam = [At(world.Width - 1, 5), At(0, 5), At(1, 5)];
        check(MapCartography.TerritoryAnchor(world, seam) == At(0, 5),
            "A realm crossing the date line centers its label at the seam, not across the world.");
        check(MapCartography.TerritoryAnchor(world, islands) ==
            MapCartography.TerritoryAnchor(world, islands.Reverse().ToArray()),
            "Territory label placement is stable regardless of enumeration order.");
        check(MapCartography.TerritoryAnchor(world, [At(2, 2)]) == At(2, 2),
            "A one-plot territory retains its own label anchor.");
        float minimum = MapCartography.FitHeightZoom(2.25f, 100, 900);
        float zoom = 4;
        for (int i = 0; i < 100; i++) zoom = MapCartography.ZoomBy(zoom, 1 / 1.2, minimum);
        check(Math.Abs(2.25 * zoom * 150.5 - 900) < .001 &&
            MapCartography.ZoomBy(4, .001, minimum) == minimum,
            "Repeated and large zoom-out gestures stop exactly where the map fills the viewport height.");
        check(Math.Abs(MapCartography.ZoomBy(4, 1.2, minimum) - 4.8) < 1e-6 &&
            MapCartography.ZoomBy(zoom, 1.2, minimum) > zoom,
            "Normal zoom preserves its scale factor and can leave the height-fit limit.");
        check(Math.Abs(MapCartography.ClampVerticalPan(100, 2.25f * minimum, 100, 900)) < .001 &&
            Math.Abs(MapCartography.ClampVerticalPan(-100, 2.25f * minimum, 100, 900)) < .001,
            "At full-height scale neither pole can be panned away from its viewport edge.");
        check(MapCartography.ClampVerticalPan(10000, 10, 100, 900) == 302.5f &&
            MapCartography.ClampVerticalPan(-10000, 10, 100, 900) == -302.5f &&
            MapCartography.ClampVerticalPan(123, 10, 100, 900) == 123,
            "Closer map panning preserves available travel but never exposes space beyond the poles.");
        check(MapCartography.WrapOffset(1234.5, 100) == 34.5 &&
            MapCartography.WrapOffset(-1265.5, 100) == 34.5 &&
            MapCartography.WrapOffset(-50, 100) == MapCartography.WrapOffset(50, 100),
            "Horizontal panning crosses both date-line directions continuously across repeated world copies.");
        check(MapCartography.ClampDetailY(-10000, 100, 8, 2, 900) - 225 == -100 &&
            MapCartography.ClampDetailY(10000, 100, 8, 2, 900) + 225 == 1150,
            "Street-level polar clamping accounts for the complete viewport, not just its center.");

        int[] owners = Enumerable.Repeat(-1, world.Tiles.Length).ToArray();
        foreach (int plot in crescent) owners[plot] = 7;
        double root3 = Math.Sqrt(3);
        (double X, double Y)[] Box(double x, double y, double halfWidth, double halfHeight) =>
            [(x - halfWidth, y - halfHeight), (x + halfWidth, y - halfHeight),
                (x + halfWidth, y + halfHeight), (x - halfWidth, y + halfHeight)];
        check(MapCartography.TerritoryContainsPolygon(world, owners, 7, Box(4.5 * root3, 4.5, .2, .2)),
            "A complete label glyph inside an owned hex is accepted.");
        Array.Fill(owners, -1);
        owners[At(4, 4)] = 7;
        check(!MapCartography.TerritoryContainsPolygon(world, owners, 7,
            Box(4 * root3 + .7, 6 + .8, .1, .1)),
            "A glyph inside a hex's rectangular bounds but outside its diagonal corner is rejected.");
        foreach (int plot in crescent) owners[plot] = 7;
        check(!MapCartography.TerritoryContainsPolygon(world, owners, 7,
            Box(5 * root3, 6, root3 - .2, 1.3)),
            "Lettering containment detects an unowned concave gap even when its outer corners lie on owned land.");
        Array.Fill(owners, -1);
        foreach (int plot in seam) owners[plot] = 7;
        check(MapCartography.TerritoryContainsPolygon(world, owners, 7, Box(0, 7.5, .3, .2)) &&
            MapCartography.TerritoryContainsPolygon(world, owners, 7, Box(world.Width * root3, 7.5, .3, .2)),
            "Country lettering containment wraps ownership across either copy of the date line.");
        Array.Fill(owners, 7);
        check(!MapCartography.TerritoryContainsPolygon(world, owners, 7, Box(root3, -1, .1, .1)),
            "Label glyphs cannot extend beyond the polar edge even when every map tile is owned.");

        double Measure(string text) => text.Length * 8;
        var narrow = CountryLettering.Layout(["Bretons"], Measure, 7 * 8 * .65, 1, 0, 0);
        var broad = CountryLettering.Layout(["Bretons"], Measure, 7 * 8 * 3.2, 1, 0, 0);
        double Span(MapLetter[] letters) => letters[^1].X + letters[^1].Advance * letters[^1].ScaleX - letters[0].X;
        check(Math.Abs(Span(broad) / Span(narrow) - 3.2 / .65) < 1e-9 &&
            broad.All(letter => letter.ScaleX == 1) && narrow.All(letter => Math.Abs(letter.ScaleX - .65) < 1e-9),
            "Country names support nearly fivefold width variation while wide lettering preserves glyph proportions.");
        var turned = CountryLettering.Layout(["Bretons"], Measure, 180, 1, Math.PI / 3, 0);
        var straight = CountryLettering.Layout(["Bretons"], Measure, 180, 1, 0, 0);
        check(turned.Zip(straight).All(pair =>
            Math.Abs(pair.First.X - (pair.Second.X * .5 - pair.Second.Y * Math.Sqrt(3) / 2)) < 1e-9 &&
            Math.Abs(pair.First.Y - (pair.Second.X * Math.Sqrt(3) / 2 + pair.Second.Y * .5)) < 1e-9 &&
            Math.Abs(pair.First.Angle - Math.PI / 3) < 1e-9),
            "Rotated country lettering transforms both glyph positions and their drawing angles.");
        var doubleLine = CountryLettering.Layout(["Northern", "Bretons"], Measure, 180, 1, 0, 0);
        check(doubleLine.Take(8).All(letter => letter.Y == -14.5) &&
            doubleLine.Skip(8).All(letter => letter.Y == 14.5) &&
            string.Concat(doubleLine.Select(letter => letter.Text)) == "NorthernBretons",
            "Two-line lettering preserves every glyph on two separately centered baselines.");
        var curved = CountryLettering.Layout(["Bretons"], Measure, 180, 1, 0, 12);
        check(curved[0].Angle < 0 && curved[^1].Angle > 0 && curved[3].Y < curved[0].Y,
            "Arched lettering rotates individual glyphs along the curve instead of simply offsetting upright characters.");
        var hit = turned[0];
        double hx = hit.X + 4 * Math.Cos(hit.Angle) - 10 * Math.Sin(hit.Angle);
        double hy = hit.Y + 4 * Math.Sin(hit.Angle) + 10 * Math.Cos(hit.Angle);
        check(hit.Contains(hx, hy) && !hit.Contains(hx + 100, hy + 100),
            "Country-label pointer targeting follows rotated glyphs rather than a large unrotated label rectangle.");
        (double X, double Y)[] thinRealm = [(0, 0), (15, 0), (30, 0), (45, 0), (60, 0)];
        var prominent = CountryLettering.ProminentLayout("Northern Bretons", Measure, thinRealm, 800, true);
        check(prominent.Length > 0 && prominent.All(letter => letter.ScaleY >= 2.2) &&
            string.Concat(prominent.Select(letter => letter.Text)) == "NorthernBretons",
            "Preferred country layouts start large and preserve complete names before territory fitting.");
        check(CountryLettering.ProminentLayout("Bretons", Measure, thinRealm.Take(3).ToArray(), 800, true).Length == 0 &&
            CountryLettering.ProminentLayout("Bretons", Measure, thinRealm, 159, true).Length == 0 &&
            CountryLettering.ProminentLayout("Bretons", Measure, thinRealm, 160, true).Length > 0,
            "Only very small territories suppress country names: fewer than four plots or 160 square screen pixels.");
        check(prominent[0].Angle != prominent[^1].Angle &&
            CountryLettering.ProminentLayout("Northern Bretons", Measure, thinRealm, 800, false)
                .All(letter => Math.Abs(letter.Angle) < 1e-9),
            "Prominent labels preserve curved glyphs and respect the arching toggle.");
        check(MapCartography.UseWhiteInk(0, 0, 0) && !MapCartography.UseWhiteInk(255, 255, 255) &&
            MapCartography.UseWhiteInk(65, 70, 80) && !MapCartography.UseWhiteInk(195, 142, 43) &&
            MapCartography.UseWhiteInk(117, 117, 117) && !MapCartography.UseWhiteInk(118, 118, 118),
            "Civilization seals choose pure white or black at the measured sRGB contrast crossover.");

        bool Fits(MapLetter letter, int anchor, double radius = 24) =>
            MapCartography.TerritoryContainsPolygon(world, owners, 7, letter.Corners(4).Select(p =>
                ((anchor % world.Width + .5 * (anchor / world.Width % 2)) * root3 + p.X / radius,
                    anchor / world.Width * 1.5 + p.Y / radius)).ToArray());
        var preferred = CountryLettering.Layout(["Northern", "Bretons"], Measure, 240, 3, .3, 20);
        Array.Fill(owners, -1);
        foreach (int row in Enumerable.Range(4, 5))
            foreach (int column in Enumerable.Range(4, 7)) owners[At(column, row)] = 7;
        var fitted = CountryLettering.FitToTerritory(preferred, letter => Fits(letter, At(7, 6)));
        check(fitted.Length == preferred.Length && fitted.All(letter => Fits(letter, At(7, 6))) &&
            fitted[0].ScaleY < preferred[0].ScaleY &&
            string.Concat(fitted.Select(letter => letter.Text)) == "NorthernBretons",
            "A complete rotated, arched two-line name shrinks until every glyph and shadow fits owned land.");
        owners[At(7, 5)] = -1;
        var concave = CountryLettering.FitToTerritory(preferred, letter => Fits(letter, At(7, 6)));
        check(concave.Length == preferred.Length && concave.All(letter => Fits(letter, At(7, 6))),
            "Label fitting keeps all lettering and its gradient shadow out of an internal coast or foreign enclave.");
        Array.Fill(owners, -1);
        foreach (int column in Enumerable.Range(4, 8)) owners[At(column, 6)] = 7;
        var thin = CountryLettering.FitToTerritory(prominent, letter => Fits(letter, At(7, 6)));
        check(thin.Length == prominent.Length && thin.All(letter => Fits(letter, At(7, 6))) &&
            thin.All(letter => letter.ScaleY >= .35),
            "Thin realms retain their complete readable arch without spilling into neighboring territory.");
        Array.Fill(owners, -1);
        foreach (int row in Enumerable.Range(4, 5))
            foreach (int column in new[] { world.Width - 2, world.Width - 1, 0, 1, 2 })
                owners[At(column, row)] = 7;
        var wrapped = CountryLettering.FitToTerritory(preferred, letter => Fits(letter, At(0, 6)));
        check(wrapped.Length == preferred.Length && wrapped.All(letter => Fits(letter, At(0, 6))),
            "Fitted name glyphs remain on owned land across the world's wrapping seam.");
        check(CountryLettering.FitToTerritory(preferred, letter => Fits(letter, At(0, 6), 1)).Length == 0,
            "A realm with no room for readable glyphs and their full shadow omits the name rather than overflowing.");
    }
}
