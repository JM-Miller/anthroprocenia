using System.Text.Json;
using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private sealed class GeographicLinework
    {
        public float[][][] Coasts { get; set; } = [];
        public float[][][] Rivers { get; set; } = [];
    }
    private VertexBuffer? coastlineBuffer, riverBuffer;
    private int coastlineVertices, riverVertices;

    private void LoadGeography(string assets)
    {
        var lines = JsonSerializer.Deserialize<GeographicLinework>(
            File.ReadAllText(Path.Combine(assets, "Maps", "EarthLinework.json")))
            ?? throw new InvalidDataException("Earth linework is missing.");
        (coastlineBuffer, coastlineVertices) = BuildLinework(lines.Coasts, new Color(27, 62, 72));
        (riverBuffer, riverVertices) = BuildLinework(lines.Rivers, new Color(73, 162, 193));
        using (var stream = File.OpenRead(Path.Combine(assets, "Maps", "EarthVisualHexes.bin")))
            projectedEarth = ProjectedHexMap.Read(stream);
        using (var stream = File.OpenRead(Path.Combine(assets, "Maps", "EarthVisualCoverage.png")))
            earthCoverage = Texture2D.FromStream(GraphicsDevice, stream);
        var coverage = new Color[earthCoverage.Width * earthCoverage.Height];
        earthCoverage.GetData(coverage);
        for (int i = 0; i < coverage.Length; i++)
            coverage[i] = Color.FromNonPremultiplied(coverage[i].ToVector4());
        earthCoverage.SetData(coverage);
    }

    private (VertexBuffer Buffer, int Count) BuildLinework(float[][][] paths, Color color)
    {
        if (paths.Length == 0) throw new InvalidDataException("An Earth decoration layer is empty.");
        var vertices = new List<VertexPositionColor>();
        foreach (var path in paths)
        {
            if (path.Length < 2) throw new InvalidDataException("An Earth decoration path is incomplete.");
            foreach (var point in path)
                if (point.Length != 2 || point.Any(v => !float.IsFinite(v) || v < 0 || v > 1))
                    throw new InvalidDataException("An Earth decoration coordinate is invalid.");
            for (int i = 1; i < path.Length; i++)
            {
                if (Math.Abs(path[i][0] - path[i - 1][0]) > .5f)
                    throw new InvalidDataException("An Earth decoration crosses the dateline without splitting.");
                vertices.Add(new VertexPositionColor(new Vector3(path[i - 1][0], path[i - 1][1], 0), color));
                vertices.Add(new VertexPositionColor(new Vector3(path[i][0], path[i][1], 0), color));
            }
        }
        var buffer = new VertexBuffer(GraphicsDevice, VertexPositionColor.VertexDeclaration, vertices.Count, BufferUsage.WriteOnly);
        buffer.SetData(vertices.ToArray());
        return (buffer, vertices.Count);
    }

    private void DrawGeography()
    {
        if (!ProjectedEarth) return;
        if (Layer("fog") && View.SystemsEnabled) return;
        // Gall-Peters: x is linear longitude, y is sine latitude, standard parallels are +/-45 degrees.
        foreach (float offset in VisibleMapCopies())
        {
            effect.World = Matrix.CreateScale(View.Width * MathF.Sqrt(3) * Radius * HorizontalScale,
                View.Height * 1.5f * Radius, 1) * Matrix.CreateTranslation(
                    Origin.X + offset - .5f * MathF.Sqrt(3) * Radius * HorizontalScale, Origin.Y - .75f * Radius, 0);
            if (Layer("naturalFeatures")) DrawLayer(coastlineBuffer!, coastlineVertices);
            if (Layer("rivers") && Radius >= 4) DrawLayer(riverBuffer!, riverVertices);
        }
        effect.World = Matrix.Identity;
    }

    private void DrawLayer(VertexBuffer buffer, int count)
    {
        GraphicsDevice.SetVertexBuffer(buffer);
        foreach (var pass in effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            for (int start = 0; start < count; start += 60000)
                GraphicsDevice.DrawPrimitives(PrimitiveType.LineList, start, Math.Min(60000, count - start) / 2);
        }
    }
}
