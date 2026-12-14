using Anthro.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project = Anthro.Core.Project;

namespace Anthro.Client;

public sealed partial class AnthroGame
{

    private void LoadIcons(string assets)
    {
        foreach (string path in Directory.GetFiles(Path.Combine(assets, "Icons"), "*.png").Order())
            LoadIcon(path, Path.GetFileNameWithoutExtension(path));
    }

    private void LoadIcon(string path, string key)
    {
            using var stream = File.OpenRead(path);
            var texture = Texture2D.FromStream(GraphicsDevice, stream);
            var pixels = new Color[texture.Width * texture.Height];
            texture.GetData(pixels);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Color.FromNonPremultiplied(pixels[i].ToVector4());
            texture.SetData(pixels);
            int left = texture.Width, top = texture.Height, right = -1, bottom = -1;
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i].A > 8)
                {
                    left = Math.Min(left, i % texture.Width);
                    right = Math.Max(right, i % texture.Width);
                    top = Math.Min(top, i / texture.Width);
                    bottom = Math.Max(bottom, i / texture.Width);
                }

            if (right < left)
                throw new InvalidDataException($"Icon '{key}' has no visible artwork.");
            iconSources.Add(key, new(left, top, right - left + 1, bottom - top + 1));
            icons.Add(key, texture);
            var monochrome = new Texture2D(GraphicsDevice, texture.Width, texture.Height);
            monochrome.SetData(pixels.Select(color =>
            {
                byte gray = (byte)Math.Round(color.R * .2126 + color.G * .7152 + color.B * .0722);
                return new Color(gray, gray, gray, color.A);
            }).ToArray());
            monochromeIcons.Add(key, monochrome);
    }

    private readonly Dictionary<string, Texture2D> icons = [];

    private readonly Dictionary<string, Rectangle> iconSources = [];

    private readonly Dictionary<string, Texture2D> monochromeIcons = [];
}
