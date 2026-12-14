using Anthro.Core;
using Microsoft.Xna.Framework;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private int fineCoastalEdges, fineInlandEdges;
    private int FineTerritoryOwner(ProjectedHexCell cell) =>
        cell.ParentPlot < 0 || cell.Terrain is Terrain.Ocean or Terrain.Coast ? -1 : territoryOwners[cell.ParentPlot];

    private void DrawFineTerritoryBorder(long column, long row, Vector2 center, float radius)
    {
        var cell = projectedEarth!.Cell(View, column, row);
        int owner = FineTerritoryOwner(cell);
        if (owner < 0 || !MapSeen(cell.ParentPlot)) return;
        for (int direction = 0; direction < 6; direction++)
        {
            var neighbor = ProjectedHexMap.Neighbor(column, row, direction);
            var otherCell = projectedEarth.Cell(View, neighbor.Column, neighbor.Row);
            int otherOwner = FineTerritoryOwner(otherCell);
            if (otherOwner == owner) continue;
            if (otherCell.Terrain is Terrain.Ocean or Terrain.Coast) fineCoastalEdges++;
            else if (otherOwner >= 0) fineInlandEdges++;
            Vector2 other = SubtileScreen(otherCell.XFeet, otherCell.YFeet);
            Vector2 delta = new((other.X - center.X) / HorizontalScale,
                (other.Y - center.Y) / ProjectedVerticalScale);
            Vector2 tangent = Vector2.Normalize(new Vector2(-delta.Y, delta.X)) * radius * .5f;
            tangent *= new Vector2(HorizontalScale, ProjectedVerticalScale);
            Vector2 midpoint = (center + other) / 2;
            DrawTerritoryOutline(midpoint - tangent, midpoint + tangent, center, owner,
                Math.Clamp(radius * .22f, 1.5f, 6));
        }
    }

    private void DrawProjectedPoliticalBorders()
    {
        if (!ProjectedEarth || !Layer("borders") && !Layer("territory")) return;
        EnsureProjectedRaster();
        batch.Draw(earthPolitical!, MapArea, Color.White);
    }
}
