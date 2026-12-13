using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Anthro.Core;

/// <summary>Strict, file-backed content reader. Explicit directories are isolated from runtime catalogs.</summary>
internal static class XmlContent
{
    internal static XDocument LoadDocument(string fileName, string? directory = null)
    {
        if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName ||
            fileName.Contains('/') || fileName.Contains('\\') || Path.IsPathRooted(fileName))
            throw new ArgumentException("Content file names must be bare file names.", nameof(fileName));
        string path = Path.Combine(directory ?? Path.Combine(AppContext.BaseDirectory, "Data"), fileName);
        try
        {
            using var reader = XmlReader.Create(path, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                MaxCharactersInDocument = 16_000_000, IgnoreComments = true
            });
            return XDocument.Load(reader, LoadOptions.SetLineInfo | LoadOptions.SetBaseUri);
        }
        catch (XmlException e)
        {
            throw new InvalidDataException($"{path}({e.LineNumber},{e.LinePosition}): {e.Message}", e);
        }
        catch (IOException e)
        {
            throw new InvalidDataException($"{path}(1,1): Cannot read required content file: {e.Message}", e);
        }
    }

    internal static InvalidDataException Error(XObject source, string message)
    {
        var line = source as IXmlLineInfo;
        return new InvalidDataException($"{source.BaseUri}({line?.LineNumber ?? 1},{line?.LinePosition ?? 1}): {message}");
    }

    internal static string Required(XElement element, string attribute)
    {
        string? value = (string?)element.Attribute(attribute);
        if (string.IsNullOrWhiteSpace(value)) throw Error(element, $"Missing or empty required attribute '{attribute}'.");
        return value;
    }

    internal static int Int(XElement element, string attribute, int min = int.MinValue, int max = int.MaxValue)
    {
        if (!int.TryParse(Required(element, attribute), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ||
            value < min || value > max) throw Error(element, $"'{attribute}' must be an integer in {min}..{max}.");
        return value;
    }

    internal static double Double(XElement element, string attribute, double min, double max)
    {
        if (!double.TryParse(Required(element, attribute), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ||
            !double.IsFinite(value) || value < min || value > max)
            throw Error(element, $"'{attribute}' must be finite and in {min}..{max}.");
        return value;
    }

    internal static bool Bool(XElement element, string attribute)
    {
        if (!bool.TryParse(Required(element, attribute), out bool value))
            throw Error(element, $"'{attribute}' must be true or false.");
        return value;
    }

    internal static T Enum<T>(XElement element, string attribute) where T : struct, System.Enum
    {
        string text = Required(element, attribute);
        if (!System.Enum.TryParse<T>(text, false, out var value) || !System.Enum.IsDefined(value) ||
            !System.Enum.GetNames<T>().Contains(text, StringComparer.Ordinal))
            throw Error(element, $"Unknown {typeof(T).Name} '{text}' in '{attribute}'.");
        return value;
    }

    internal static KitBonus Bonus(XElement element) => new(
        Int(element, "Gold", 0), Int(element, "Food", 0), Int(element, "Science", 0),
        Int(element, "Production", 0), Int(element, "Attack", 0), Int(element, "Healing", 0),
        Int(element, "FounderDiscount", 0), Int(element, "GuardDiscount", 0), Int(element, "RoadDiscount", 0));

    internal static XElement Child(XElement element, string name)
    {
        var children = element.Elements(name).ToArray();
        if (children.Length != 1) throw Error(element, $"Exactly one '{name}' element is required.");
        return children[0];
    }

    internal static XElement Root(string file, string name, string? directory)
    {
        var doc = LoadDocument(file, directory);
        if (doc.Root?.Name != name) throw Error(doc, $"Expected root '{name}'.");
        return doc.Root;
    }

    internal static void Schema(XElement element, string attributes, params string[] children)
    {
        var allowed = attributes.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        foreach (var attribute in element.Attributes())
            if (!allowed.Contains(attribute.Name.ToString())) throw Error(attribute, $"Unknown attribute '{attribute.Name}'.");
        foreach (var child in element.Elements())
            if (!children.Contains(child.Name.ToString(), StringComparer.Ordinal)) throw Error(child, $"Unknown element '{child.Name}'.");
    }

    internal static void Schema(XElement element, string[] attributes, string[] children) =>
        Schema(element, string.Join(" ", attributes), children);
}
