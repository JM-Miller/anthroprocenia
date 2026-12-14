using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Anthro.Core;

public sealed class HistoricalExtent
{
    public string Id { get; set; } = "";
    public int EraStart { get; set; }
    public int EraEnd { get; set; }
    public string Kind { get; set; } = "";
    public string Note { get; set; } = "";
    public string Source { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string License { get; set; } = "";
    public string[] SourceNames { get; set; } = [];
    public int? FromYear { get; set; }
    public int? ToYear { get; set; }
    public int? PeakYear { get; set; }
    public double AreaKm2 { get; set; }
    public string Mask { get; set; } = "";
    public string MaskSha256 { get; set; } = "";
    public double[] Label { get; set; } = [];

    public string Caption => Kind == "Unavailable" ? "No dated extent available" :
        PeakYear is not int year ? "Undated cultural range" :
        $"{(Kind == "Culture" ? "Cultural range" : "Mapped territory")} c. {Math.Abs(year)} {(year < 0 ? "BCE" : "CE")}";
}

public sealed class HistoricalExtentCatalog
{
    private sealed class Manifest
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public HistoricalExtent[] Civilizations { get; set; } = [];
    }

    private readonly string root;
    private readonly Dictionary<string, HistoricalExtent> entries = [];
    public const int Width = 512, Height = 326;
    public IReadOnlyDictionary<string, HistoricalExtent> Entries => entries;

    public HistoricalExtentCatalog(string directory)
    {
        root = Path.GetFullPath(directory);
        var manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(Path.Combine(root, "catalog.json"))) ??
            throw new InvalidDataException("Historical extent manifest is empty.");
        if (manifest.Width != Width || manifest.Height != Height)
            throw new InvalidDataException("Historical extent masks have an unsupported projection raster.");
        foreach (var entry in manifest.Civilizations)
        {
            var civilization = CivilizationCatalog.Get(entry.Id);
            var era = CivilizationCatalog.Eras[civilization.EraId];
            if (!entries.TryAdd(entry.Id, entry) || entry.EraStart != era.StartYear || entry.EraEnd != era.EndYear ||
                entry.Kind is not ("State" or "Culture" or "Unavailable") || entry.Note.Length == 0)
                throw new InvalidDataException($"Invalid historical extent metadata for '{entry.Id}'.");
            if (entry.Kind == "Unavailable")
            {
                if (entry.Mask.Length != 0 || entry.PeakYear is not null)
                    throw new InvalidDataException($"Unavailable historical extent '{entry.Id}' contains invented geography.");
                continue;
            }
            if (entry.Mask != entry.Id + ".mask.gz" || entry.MaskSha256.Length != 64 ||
                entry.Label.Length != 2 || entry.Label.Any(p => !double.IsFinite(p) || p < 0 || p >= 1) ||
                entry.Source.Length == 0 || !Uri.TryCreate(entry.SourceUrl, UriKind.Absolute, out _) ||
                entry.License.Length == 0 || entry.SourceNames.Length == 0)
                throw new InvalidDataException($"Missing historical extent provenance for '{entry.Id}'.");
            if (entry.PeakYear is int year)
            {
                if (entry.FromYear is not int from || entry.ToYear is not int to ||
                    year < era.StartYear || year > era.EndYear || year < from || year > to ||
                    !double.IsFinite(entry.AreaKm2) || entry.AreaKm2 <= 0)
                    throw new InvalidDataException($"Historical extent '{entry.Id}' is outside its era.");
            }
            else if (entry.Kind != "Culture" || entry.FromYear is not null || entry.ToYear is not null)
                throw new InvalidDataException($"Undated historical extent '{entry.Id}' is not a cultural distribution.");
        }
        if (!entries.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(
                CivilizationCatalog.Eras.SelectMany(e => e.Civilizations).Select(c => c.Id)))
            throw new InvalidDataException("Historical extents do not match the civilization roster.");
    }

    public byte[] ReadMask(string id)
    {
        var entry = entries[id];
        if (entry.Kind == "Unavailable") return [];
        using var stream = File.OpenRead(Path.Combine(root, entry.Mask));
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        byte[] mask = new byte[Width * Height];
        gzip.ReadExactly(mask);
        if (gzip.ReadByte() != -1 || !Convert.ToHexString(SHA256.HashData(mask)).Equals(
                entry.MaskSha256, StringComparison.OrdinalIgnoreCase) ||
            !mask.Any(value => value != 0) ||
            mask[(int)(entry.Label[1] * Height) * Width + (int)(entry.Label[0] * Width)] == 0)
            throw new InvalidDataException($"Historical extent mask '{id}' is corrupt.");
        return mask;
    }
}
