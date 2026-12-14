using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private int roadConnectionsDrawn;
    private void DrawConnectedRoad(int plot)
    {
        Vector2 from = Center(plot);
        bool connected = false;
        Span<Vector2> points = stackalloc Vector2[9];
        foreach (int neighbor in View.Neighbors(plot))
        {
            if (!View.Tiles[neighbor].Road || !MapExplored(neighbor)) continue;
            connected = true;
            Vector2 other = Center(neighbor);
            bool wraps = Math.Abs(other.X - from.X) > CurrentMapSpan / 2;
            if (neighbor < plot && Visible(neighbor) && !wraps) continue;
            Vector2 to = WrapNear(other, from), delta = to - from;
            if (delta.LengthSquared() < 1) continue;
            roadConnectionsDrawn++;
            Vector2 Tangent(int endpoint, int joining, Vector2 center, Vector2 fallback)
            {
                int other = -1, count = 0;
                foreach (int candidate in View.Neighbors(endpoint))
                    if (View.Tiles[candidate].Road && MapExplored(candidate))
                    {
                        count++;
                        if (candidate != joining) other = candidate;
                    }
                return count == 2 ?
                    (WrapNear(Center(joining), center) - WrapNear(Center(other), center)) / 2 : fallback;
            }
            Vector2 a = Tangent(plot, neighbor, from, delta);
            Vector2 b = -Tangent(neighbor, plot, to, -delta);
            for (int i = 0; i < points.Length; i++)
                points[i] = Vector2.Hermite(from, a, to, b, i / 8f);
            for (int i = 1; i < points.Length; i++)
                Line(points[i - 1], points[i], new Color(41, 32, 22) * .75f, 3);
            for (int i = 1; i < points.Length; i++)
                Line(points[i - 1], points[i], Gold * .8f, 1.5f);
        }
        if (!connected)
            Fill(new Rectangle((int)from.X - 1, (int)from.Y - 1, 3, 3), Gold * .8f);
    }

    private void DrawSubtileRoads()
    {
        roadConnectionsDrawn = 0;
        if (!Layer("roads")) return;
        for (int plot = 0; plot < View.Tiles.Length; plot++)
            if (View.Tiles[plot].Road && MapExplored(plot) && Visible(plot))
                DrawConnectedRoad(plot);
    }
}
