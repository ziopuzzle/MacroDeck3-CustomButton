using System;
using System.Collections.Frozen;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Ziopuzzle.CustomButton;

/// <summary>A bounded, self-contained SVG document. Bind values through XML nodes, never raw markup.</summary>
public static class SvgTemplate
{
    public const string Prefix = "svg-inline:";
    public const int MaxCharacters = 32768;
    internal const string SvgNamespace = "http://www.w3.org/2000/svg";
    private static readonly FrozenSet<string> Elements = "svg g defs title desc rect circle ellipse line polyline polygon path text tspan linearGradient radialGradient stop clipPath".Split(' ').ToFrozenSet(StringComparer.Ordinal);
    private static readonly FrozenSet<string> Attributes = "id viewBox width height x y x1 y1 x2 y2 cx cy r rx ry d points fill fill-opacity fill-rule stroke stroke-width stroke-opacity stroke-linecap stroke-linejoin stroke-miterlimit stroke-dasharray stroke-dashoffset opacity transform font-family font-size font-weight font-style text-anchor dominant-baseline dx dy offset stop-color stop-opacity gradientUnits gradientTransform spreadMethod fx fy clip-path clip-rule clipPathUnits preserveAspectRatio".Split(' ').ToFrozenSet(StringComparer.Ordinal);
    public static string Source(string template, Func<string, string> expand, int pixels)
    {
        var root = Parse(template);
        foreach (var node in root.DescendantsAndSelf())
        {
            foreach (var attribute in node.Attributes())
            {
                if (attribute.IsNamespaceDeclaration) continue;
                var value = expand(attribute.Value);
                if (attribute.Name.LocalName is "transform" or "gradientTransform") value = NormalizeTransforms(value);
                if (attribute.Name.LocalName == "d") value = ShapePaths.NormalizeSvgArcRotations(value);
                if (value == attribute.Value) continue;
                ValidateAttributeValue(value);
                attribute.Value = value;
            }
            foreach (var text in node.Nodes().OfType<XText>()) text.Value = expand(text.Value);
        }
        // Expansion only changes XML values. Names, nesting and element counts were checked by Parse.
        var xml = root.ToString(SaveOptions.DisableFormatting);
        ValidateLength(xml);
        return Prefix + pixels.ToString(CultureInfo.InvariantCulture) + "\n" + xml;
    }
    private static string NormalizeTransforms(string value) => Regex.Replace(value,
        @"(?<![A-Za-z0-9_-])(?:rotate|skewX|skewY)\s*\(\s*(?<angle>[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?)(?=[\s,)])",
        match =>
        {
            var part = match.Groups["angle"];
            if (!double.TryParse(part.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var angle)
                || !double.IsFinite(angle) || Math.Abs(angle) < 360) return match.Value;
            var offset = part.Index - match.Index;
            return match.Value[..offset] + (angle % 360).ToString("R", CultureInfo.InvariantCulture) + match.Value[(offset + part.Length)..];
        });
    private static void ValidateAttributeValue(string value)
    {
        value = value.Trim();
        if (value.Contains("url", StringComparison.OrdinalIgnoreCase) && !Regex.IsMatch(value, @"^url\(#[A-Za-z_][A-Za-z0-9_.-]*\)$"))
            throw new FormatException("SVG paint references must name a local ID: url(#id).");
        if (value.Contains('\\')) throw new FormatException("Escaped SVG attribute values are not supported.");
    }
    private static void ValidateLength(string xml)
    {
        if (xml.Length > MaxCharacters) throw new FormatException("SVG must not exceed 32,768 characters.");
    }
    public static XElement Parse(string xml)
    {
        ValidateLength(xml);
        XElement root;
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxCharacters });
            root = XElement.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException) { throw new FormatException("Enter a valid SVG document without DTDs."); }
        if (root.Name.LocalName != "svg") throw new FormatException("SVG content must have an svg root element.");
        var nodes = root.DescendantsAndSelf().ToArray();
        if (nodes.Length > 256 || nodes.Any(n => n.Ancestors().Count() >= 16)) throw new FormatException("SVG is limited to 256 elements and 16 levels.");
        foreach (var node in nodes)
        {
            if (node.Name.NamespaceName is not ("" or SvgNamespace) || !Elements.Contains(node.Name.LocalName))
                throw new FormatException("Unsupported SVG element. Use self-contained shapes, text, gradients and clipping paths.");
            foreach (var attribute in node.Attributes())
            {
                if (attribute.IsNamespaceDeclaration) continue;
                if (attribute.Name.Namespace != XNamespace.None || !Attributes.Contains(attribute.Name.LocalName))
                    throw new FormatException("Unsupported SVG attribute. Stylesheets, scripts, external references and embedded images are not supported.");
                ValidateAttributeValue(attribute.Value);
            }
        }
        return root;
    }
}
