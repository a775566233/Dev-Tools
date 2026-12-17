using System;
using System.Buffers;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using DEV_TOOLS.Enum;
using Tomlyn;
using Tomlyn.Model;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace DEV_TOOLS.Util;

public enum NodeKind
{
    Object,
    Array,
    Value
}

public enum ScalarKind
{
    Null,
    String,
    Boolean,
    Integer,
    Float,
    DateTime
}

public sealed record FormatDiagnostic(int Line, int Column, int Length, string Message);

public sealed class FormatNode
{
    public NodeKind Kind { get; set; }
    public ScalarKind ScalarKind { get; set; } = ScalarKind.String;
    public string? Value { get; set; }
    public Dictionary<string, FormatNode>? Properties { get; set; }
    public List<FormatNode>? Items { get; set; }
    public Dictionary<string, string>? Attributes { get; set; }

    public static FormatNode FromValue(string? val) =>
        val is null ? FromNull() : FromString(val);

    public static FormatNode FromNull() => new()
    {
        Kind = NodeKind.Value,
        ScalarKind = ScalarKind.Null,
        Value = null
    };

    public static FormatNode FromString(string? val) =>
        val is null
            ? FromNull()
            : new FormatNode { Kind = NodeKind.Value, ScalarKind = ScalarKind.String, Value = val };

    public static FormatNode FromBoolean(bool val) => new()
    {
        Kind = NodeKind.Value,
        ScalarKind = ScalarKind.Boolean,
        Value = val ? "true" : "false"
    };

    public static FormatNode FromInteger(long val) => new()
    {
        Kind = NodeKind.Value,
        ScalarKind = ScalarKind.Integer,
        Value = val.ToString(CultureInfo.InvariantCulture)
    };

    public static FormatNode FromFloat(double val) => new()
    {
        Kind = NodeKind.Value,
        ScalarKind = ScalarKind.Float,
        Value = val.ToString("G17", CultureInfo.InvariantCulture)
    };

    public static FormatNode FromFloatRaw(string raw) => new()
    {
        Kind = NodeKind.Value,
        ScalarKind = ScalarKind.Float,
        Value = raw
    };

    public static FormatNode FromDateTime(string raw) => new()
    {
        Kind = NodeKind.Value,
        ScalarKind = ScalarKind.DateTime,
        Value = raw
    };

    public static FormatNode FromObject() => new()
    {
        Kind = NodeKind.Object,
        Properties = new Dictionary<string, FormatNode>(StringComparer.Ordinal)
    };

    public static FormatNode FromArray() => new()
    {
        Kind = NodeKind.Array,
        Items = new List<FormatNode>()
    };

    public Dictionary<string, string> GetOrCreateAttributes() =>
        Attributes ??= new Dictionary<string, string>(StringComparer.Ordinal);

    public FormatNode Clone()
    {
        return Kind switch
        {
            NodeKind.Value => new FormatNode
            {
                Kind = NodeKind.Value,
                ScalarKind = ScalarKind,
                Value = Value
            },
            NodeKind.Array => new FormatNode
            {
                Kind = NodeKind.Array,
                Items = Items is null ? new List<FormatNode>() : Items.Select(i => i.Clone()).ToList()
            },
            NodeKind.Object => new FormatNode
            {
                Kind = NodeKind.Object,
                Properties = Properties is null
                    ? new Dictionary<string, FormatNode>(StringComparer.Ordinal)
                    : Properties.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Clone(), StringComparer.Ordinal),
                Attributes = Attributes is { Count: > 0 }
                    ? new Dictionary<string, string>(Attributes, StringComparer.Ordinal)
                    : null
            },
            _ => FromNull()
        };
    }
}

public static class FormatConverter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonDocumentOptions JsonDocOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly JsonWriterOptions JsonWriteOptions = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly XmlReaderSettings SafeXmlReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null
    };

    private static readonly SearchValues<char> CsvSpecialChars = SearchValues.Create(",\"\r\n");

    private static readonly EmitterSettings YamlEmitterSettings = EmitterSettings.Default
        .WithBestIndent(2)
        .WithBestWidth(int.MaxValue)
        .WithIndentedSequences();

    private const string XamlPresentationNamespace = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private const string XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";

    public static string ConvertString(
        string input,
        SerializationBridgeFormatKind from,
        SerializationBridgeFormatKind to,
        string xmlRootName = "Root")
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        if (from == to)
        {
            return FormatSame(input, from, xmlRootName);
        }

        FormatNode tree = Parse(input, from);
        return Write(tree, to, xmlRootName);
    }

    public static bool TryConvertString(
        string input,
        SerializationBridgeFormatKind from,
        SerializationBridgeFormatKind to,
        out string result,
        out string? error,
        string xmlRootName = "Root")
    {
        bool ok = TryConvertString(input, from, to, out result, out FormatDiagnostic? diagnostic, xmlRootName);
        error = diagnostic?.Message;
        return ok;
    }

    public static bool TryConvertString(
        string input,
        SerializationBridgeFormatKind from,
        SerializationBridgeFormatKind to,
        out string result,
        out FormatDiagnostic? diagnostic,
        string xmlRootName = "Root")
    {
        try
        {
            result = ConvertString(input, from, to, xmlRootName);
            diagnostic = null;
            return true;
        }
        catch (Exception ex)
        {
            result = string.Empty;
            diagnostic = ExtractDiagnostic(ex, input);
            return false;
        }
    }

    private static FormatDiagnostic ExtractDiagnostic(Exception ex, string input)
    {
        switch (ex)
        {
            case JsonException jsonEx:
            {
                int line = jsonEx.LineNumber.HasValue ? (int)jsonEx.LineNumber.Value + 1 : 1;
                int col = jsonEx.BytePositionInLine.HasValue
                    ? ConvertUtf8ByteOffsetToCharColumn(input, line, (int)jsonEx.BytePositionInLine.Value)
                    : 1;
                string message = CleanJsonExceptionMessage(jsonEx.Message);
                return new FormatDiagnostic(Math.Max(1, line), Math.Max(1, col), 0, message);
            }

            case XmlException xmlEx:
                return new FormatDiagnostic(
                    Math.Max(1, xmlEx.LineNumber),
                    Math.Max(1, xmlEx.LinePosition),
                    0,
                    xmlEx.Message);

            case YamlException yamlEx:
            {
                int startLine = (int)Math.Max(1, yamlEx.Start.Line);
                int startCol = (int)Math.Max(1, yamlEx.Start.Column);
                int length = yamlEx.End.Line == yamlEx.Start.Line && yamlEx.End.Column > yamlEx.Start.Column
                    ? (int)(yamlEx.End.Column - yamlEx.Start.Column)
                    : 0;
                return new FormatDiagnostic(startLine, startCol, length, yamlEx.Message);
            }

            case TomlException tomlEx:
            {
                int line = Math.Max(1, tomlEx.Line ?? 1);
                int col = Math.Max(1, tomlEx.Column ?? 1);
                int length = 0;
                if (tomlEx.Span is { } span && span.Start.Line == span.End.Line && span.End.Column >= span.Start.Column)
                {
                    length = Math.Max(0, span.End.Column - span.Start.Column + 1);
                }
                return new FormatDiagnostic(line, col, length, tomlEx.Message);
            }

            default:
                return new FormatDiagnostic(1, 1, 0, ex.Message);
        }
    }

    private static int ConvertUtf8ByteOffsetToCharColumn(string input, int oneBasedLine, int zeroBasedBytePos)
    {
        if (zeroBasedBytePos <= 0 || string.IsNullOrEmpty(input))
        {
            return 1;
        }

        int currentLine = 1;
        int lineStart = 0;
        for (int i = 0; i < input.Length && currentLine < oneBasedLine; i++)
        {
            if (input[i] == '\n')
            {
                currentLine++;
                lineStart = i + 1;
            }
        }

        if (currentLine != oneBasedLine || lineStart >= input.Length)
        {
            return 1;
        }

        int lineEnd = lineStart;
        while (lineEnd < input.Length && input[lineEnd] is not '\r' and not '\n')
        {
            lineEnd++;
        }

        int byteCount = 0;
        int charIndex = 0;
        for (int i = lineStart; i < lineEnd; i++)
        {
            int charBytes = Encoding.UTF8.GetByteCount(input.AsSpan(i, 1));
            if (byteCount + charBytes > zeroBasedBytePos)
            {
                break;
            }
            byteCount += charBytes;
            charIndex++;
        }

        return charIndex + 1;
    }

    private static string CleanJsonExceptionMessage(string message)
    {
        int marker = message.IndexOf(" Path:", StringComparison.Ordinal);
        if (marker < 0)
        {
            marker = message.IndexOf(" LineNumber:", StringComparison.Ordinal);
        }
        return marker > 0 ? message[..marker].Trim() : message;
    }

    public static void ConvertFile(
        string inputPath,
        string outputPath,
        SerializationBridgeFormatKind? from = null,
        SerializationBridgeFormatKind? to = null,
        string xmlRootName = "Root")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        SerializationBridgeFormatKind srcFormat = from ?? InferFormatFromExtension(inputPath);
        SerializationBridgeFormatKind dstFormat = to ?? InferFormatFromExtension(outputPath);

        string content = File.ReadAllText(inputPath, Encoding.UTF8);
        string result = ConvertString(content, srcFormat, dstFormat, xmlRootName);

        string? dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(outputPath, result, Utf8NoBom);
    }

    public static async Task ConvertFileAsync(
        string inputPath,
        string outputPath,
        SerializationBridgeFormatKind? from = null,
        SerializationBridgeFormatKind? to = null,
        string xmlRootName = "Root",
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        SerializationBridgeFormatKind srcFormat = from ?? InferFormatFromExtension(inputPath);
        SerializationBridgeFormatKind dstFormat = to ?? InferFormatFromExtension(outputPath);

        string content = await File.ReadAllTextAsync(inputPath, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
        string result = ConvertString(content, srcFormat, dstFormat, xmlRootName);

        string? dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        await File.WriteAllTextAsync(outputPath, result, Utf8NoBom, cancellationToken).ConfigureAwait(false);
    }

    public static SerializationBridgeFormatKind InferFormatFromExtension(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext switch
        {
            ".json" => SerializationBridgeFormatKind.Json,
            ".xml" => SerializationBridgeFormatKind.Xml,
            ".yml" or ".yaml" => SerializationBridgeFormatKind.Yaml,
            ".xaml" => SerializationBridgeFormatKind.Xaml,
            ".toml" => SerializationBridgeFormatKind.Toml,
            ".csv" => SerializationBridgeFormatKind.Csv,
            _ => throw new NotSupportedException($"Cannot infer format from extension '{ext}'. Specify format explicitly.")
        };
    }

    private static FormatNode Parse(string input, SerializationBridgeFormatKind from) => from switch
    {
        SerializationBridgeFormatKind.Json => ParseJson(input),
        SerializationBridgeFormatKind.Xml or SerializationBridgeFormatKind.Xaml => ParseXmlLike(input),
        SerializationBridgeFormatKind.Yaml => ParseYaml(input),
        SerializationBridgeFormatKind.Toml => ParseToml(input),
        SerializationBridgeFormatKind.Csv => ParseCsv(input),
        _ => throw new NotSupportedException($"Unsupported input format: {from}")
    };

    private static string Write(FormatNode tree, SerializationBridgeFormatKind to, string xmlRootName) => to switch
    {
        SerializationBridgeFormatKind.Json => WriteJson(tree),
        SerializationBridgeFormatKind.Xml => WriteXml(tree, xmlRootName, isXaml: false),
        SerializationBridgeFormatKind.Xaml => WriteXml(tree, xmlRootName, isXaml: true),
        SerializationBridgeFormatKind.Yaml => WriteYaml(tree),
        SerializationBridgeFormatKind.Toml => WriteToml(tree),
        SerializationBridgeFormatKind.Csv => WriteCsv(tree),
        _ => throw new NotSupportedException($"Unsupported output format: {to}")
    };

    private static string FormatSame(string input, SerializationBridgeFormatKind kind, string xmlRootName) => kind switch
    {
        SerializationBridgeFormatKind.Json => FormatJson(input),
        SerializationBridgeFormatKind.Xml or SerializationBridgeFormatKind.Xaml => LoadSafeXDocument(input).ToString(),
        SerializationBridgeFormatKind.Yaml => WriteYaml(ParseYaml(input)),
        SerializationBridgeFormatKind.Toml => WriteToml(ParseToml(input)),
        SerializationBridgeFormatKind.Csv => WriteCsv(ParseCsv(input)),
        _ => input
    };

    // ================= JSON (Zero-Reflection Utf8JsonWriter & JsonDocument) =================

    private static string FormatJson(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json, JsonDocOptions);
        var buffer = new ArrayBufferWriter<byte>(Math.Max(256, json.Length));
        using (var writer = new Utf8JsonWriter(buffer, JsonWriteOptions))
        {
            doc.RootElement.WriteTo(writer);
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static FormatNode ParseJson(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json, JsonDocOptions);
        return FromJsonElement(doc.RootElement);
    }

    private static FormatNode FromJsonElement(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                return FormatNode.FromNull();

            case JsonValueKind.True:
                return FormatNode.FromBoolean(true);

            case JsonValueKind.False:
                return FormatNode.FromBoolean(false);

            case JsonValueKind.Number:
                if (element.TryGetInt64(out long longVal))
                {
                    return FormatNode.FromInteger(longVal);
                }
                return FormatNode.FromFloatRaw(element.GetRawText());

            case JsonValueKind.String:
                return FormatNode.FromString(element.GetString());

            case JsonValueKind.Array:
                var arr = FormatNode.FromArray();
                foreach (JsonElement item in element.EnumerateArray())
                {
                    arr.Items!.Add(FromJsonElement(item));
                }
                return arr;

            case JsonValueKind.Object:
                var obj = FormatNode.FromObject();
                foreach (JsonProperty prop in element.EnumerateObject())
                {
                    obj.Properties![prop.Name] = FromJsonElement(prop.Value);
                }
                return obj;

            default:
                return FormatNode.FromString(element.GetRawText());
        }
    }

    private static string WriteJson(FormatNode node)
    {
        var buffer = new ArrayBufferWriter<byte>(512);
        using (var writer = new Utf8JsonWriter(buffer, JsonWriteOptions))
        {
            WriteJsonNode(writer, node);
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void WriteJsonNode(Utf8JsonWriter writer, FormatNode node)
    {
        switch (node.Kind)
        {
            case NodeKind.Value:
                WriteJsonScalar(writer, node);
                break;

            case NodeKind.Array:
                writer.WriteStartArray();
                if (node.Items is not null)
                {
                    foreach (FormatNode item in node.Items)
                    {
                        WriteJsonNode(writer, item);
                    }
                }
                writer.WriteEndArray();
                break;

            case NodeKind.Object:
                writer.WriteStartObject();
                if (node.Attributes is { Count: > 0 })
                {
                    foreach (KeyValuePair<string, string> attr in node.Attributes)
                    {
                        writer.WriteString("@" + attr.Key, attr.Value);
                    }
                }
                if (node.Properties is not null)
                {
                    foreach (KeyValuePair<string, FormatNode> prop in node.Properties)
                    {
                        writer.WritePropertyName(prop.Key);
                        WriteJsonNode(writer, prop.Value);
                    }
                }
                writer.WriteEndObject();
                break;

            default:
                writer.WriteNullValue();
                break;
        }
    }

    private static void WriteJsonScalar(Utf8JsonWriter writer, FormatNode node)
    {
        if (node.ScalarKind == ScalarKind.Null || node.Value is null)
        {
            writer.WriteNullValue();
            return;
        }

        switch (node.ScalarKind)
        {
            case ScalarKind.Boolean:
                if (bool.TryParse(node.Value, out bool boolVal))
                {
                    writer.WriteBooleanValue(boolVal);
                    return;
                }
                break;

            case ScalarKind.Integer:
                if (long.TryParse(node.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long longVal))
                {
                    writer.WriteNumberValue(longVal);
                    return;
                }
                break;

            case ScalarKind.Float:
                if (double.TryParse(node.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double doubleVal)
                    && double.IsFinite(doubleVal))
                {
                    writer.WriteNumberValue(doubleVal);
                    return;
                }
                break;
        }

        writer.WriteStringValue(node.Value);
    }

    // ================= XML & XAML =================

    private static XDocument LoadSafeXDocument(string xmlOrXaml)
    {
        using var stringReader = new StringReader(xmlOrXaml);
        using var xmlReader = XmlReader.Create(stringReader, SafeXmlReaderSettings);
        return XDocument.Load(xmlReader, LoadOptions.None);
    }

    private static FormatNode ParseXmlLike(string xmlOrXaml)
    {
        XDocument doc = LoadSafeXDocument(xmlOrXaml);
        return doc.Root is null ? FormatNode.FromObject() : FromXElement(doc.Root);
    }

    private static FormatNode FromXElement(XElement element)
    {
        List<XElement> childElements = element.Elements().ToList();
        Dictionary<string, string>? attrs = ExtractXmlAttributes(element);

        if (childElements.Count == 0)
        {
            FormatNode leaf = FormatNode.FromString(element.Value);
            if (attrs is { Count: > 0 })
            {
                FormatNode wrapper = FormatNode.FromObject();
                wrapper.Attributes = attrs;
                if (!string.IsNullOrEmpty(element.Value))
                {
                    wrapper.Properties!["#text"] = leaf;
                }
                return wrapper;
            }
            return leaf;
        }

        FormatNode obj = FormatNode.FromObject();
        obj.Attributes = attrs;

        // Preserve significant mixed-content text if present alongside child elements
        string? mixedText = ExtractMixedText(element);
        if (mixedText is not null)
        {
            obj.Properties!["#text"] = FormatNode.FromString(mixedText);
        }

        foreach (IGrouping<string, XElement> group in childElements.GroupBy(GetXmlElementKey, StringComparer.Ordinal))
        {
            var list = new List<FormatNode>();
            foreach (XElement child in group)
            {
                list.Add(FromXElement(child));
            }

            obj.Properties![group.Key] = list.Count == 1
                ? list[0]
                : new FormatNode { Kind = NodeKind.Array, Items = list };
        }

        return obj;
    }

    private static Dictionary<string, string>? ExtractXmlAttributes(XElement element)
    {
        Dictionary<string, string>? attrs = null;
        foreach (XAttribute attr in element.Attributes())
        {
            if (attr.IsNamespaceDeclaration)
            {
                continue;
            }

            string key = attr.Name.LocalName;
            if (attr.Name.Namespace != XNamespace.None)
            {
                string? prefix = element.GetPrefixOfNamespace(attr.Name.Namespace);
                if (!string.IsNullOrEmpty(prefix))
                {
                    key = $"{prefix}:{attr.Name.LocalName}";
                }
            }

            attrs ??= new Dictionary<string, string>(StringComparer.Ordinal);
            attrs[key] = attr.Value;
        }
        return attrs;
    }

    private static string GetXmlElementKey(XElement element)
    {
        if (element.Name.Namespace != XNamespace.None && element.Parent is not null)
        {
            string? prefix = element.GetPrefixOfNamespace(element.Name.Namespace);
            if (!string.IsNullOrEmpty(prefix))
            {
                return $"{prefix}:{element.Name.LocalName}";
            }
        }
        return element.Name.LocalName;
    }

    private static string? ExtractMixedText(XElement element)
    {
        StringBuilder? sb = null;
        foreach (XNode node in element.Nodes())
        {
            if (node is XText textNode && !string.IsNullOrWhiteSpace(textNode.Value))
            {
                sb ??= new StringBuilder();
                if (sb.Length > 0)
                {
                    sb.Append(' ');
                }
                sb.Append(textNode.Value.Trim());
            }
        }
        return sb?.ToString();
    }

    private static string WriteXml(FormatNode node, string rootName, bool isXaml)
    {
        string safeRoot = EncodeXmlName(string.IsNullOrWhiteSpace(rootName) ? "Root" : rootName);
        XNamespace defaultNs = isXaml ? XNamespace.Get(XamlPresentationNamespace) : XNamespace.None;
        XNamespace? xamlNs = isXaml ? XNamespace.Get(XamlNamespace) : null;

        XElement root = BuildXElement(node, safeRoot, defaultNs, xamlNs);

        if (isXaml)
        {
            if (root.Attribute(XNamespace.Xmlns + "x") is null)
            {
                root.SetAttributeValue(XNamespace.Xmlns + "x", XamlNamespace);
            }
        }

        return new XDocument(root).ToString();
    }

    private static XElement BuildXElement(FormatNode node, string elementName, XNamespace defaultNs, XNamespace? xamlNs)
    {
        string safeName = EncodeXmlName(string.IsNullOrWhiteSpace(elementName) ? "Item" : elementName);
        XName xName = defaultNs + safeName;

        if (node.Kind == NodeKind.Value)
        {
            return new XElement(xName, node.Value ?? string.Empty);
        }

        if (node.Kind == NodeKind.Array)
        {
            var container = new XElement(xName);
            if (node.Items is not null)
            {
                foreach (FormatNode item in node.Items)
                {
                    container.Add(BuildXElement(item, "Item", defaultNs, xamlNs));
                }
            }
            return container;
        }

        var el = new XElement(xName);
        if (node.Attributes is { Count: > 0 })
        {
            foreach (KeyValuePair<string, string> attr in node.Attributes)
            {
                SetSafeXmlAttribute(el, attr.Key, attr.Value, xamlNs);
            }
        }

        if (node.Properties is not null)
        {
            foreach (KeyValuePair<string, FormatNode> prop in node.Properties)
            {
                if (prop.Key == "#text" && prop.Value.Kind == NodeKind.Value)
                {
                    el.Add(prop.Value.Value ?? string.Empty);
                    continue;
                }

                // Treat "@attr" scalar properties from JSON/YAML/TOML as XML attributes for clean round-tripping
                if (prop.Key.Length > 1 && prop.Key[0] == '@' && prop.Value.Kind == NodeKind.Value)
                {
                    SetSafeXmlAttribute(el, prop.Key[1..], prop.Value.Value ?? string.Empty, xamlNs);
                    continue;
                }

                if (prop.Value.Kind == NodeKind.Array)
                {
                    if (prop.Value.Items is not null)
                    {
                        foreach (FormatNode arrItem in prop.Value.Items)
                        {
                            el.Add(BuildXElement(arrItem, prop.Key, defaultNs, xamlNs));
                        }
                    }
                }
                else
                {
                    el.Add(BuildXElement(prop.Value, prop.Key, defaultNs, xamlNs));
                }
            }
        }

        return el;
    }

    private static void SetSafeXmlAttribute(XElement element, string rawName, string value, XNamespace? xamlNs)
    {
        if (xamlNs is not null && rawName.StartsWith("x:", StringComparison.Ordinal) && rawName.Length > 2)
        {
            string local = XmlConvert.EncodeLocalName(rawName[2..]);
            element.SetAttributeValue(xamlNs + local, value);
            return;
        }

        string safeAttr = EncodeXmlName(rawName);
        element.SetAttributeValue(safeAttr, value);
    }

    private static string EncodeXmlName(string name)
    {
        // Strip leading namespace prefix if undeclared to avoid invalid colon in local name
        int colonIdx = name.IndexOf(':');
        if (colonIdx > 0 && colonIdx < name.Length - 1)
        {
            name = name[(colonIdx + 1)..];
        }
        return XmlConvert.EncodeLocalName(name);
    }

    // ================= YAML (Streaming Event Parser - AOT Safe) =================

    private static FormatNode ParseYaml(string yaml)
    {
        using var reader = new StringReader(yaml);
        var parser = new Parser(reader);
        var documents = new List<FormatNode>();

        while (parser.MoveNext())
        {
            if (parser.Current is DocumentStart)
            {
                var anchors = new Dictionary<AnchorName, FormatNode>();
                if (parser.MoveNext() && parser.Current is not DocumentEnd)
                {
                    documents.Add(ReadYamlNode(parser, anchors));
                }
            }
        }

        return documents.Count switch
        {
            0 => FormatNode.FromObject(),
            1 => documents[0],
            _ => new FormatNode { Kind = NodeKind.Array, Items = documents }
        };
    }

    private static FormatNode ReadYamlNode(IParser parser, Dictionary<AnchorName, FormatNode> anchors)
    {
        ParsingEvent? current = parser.Current;
        if (current is null)
        {
            return FormatNode.FromNull();
        }

        if (current is AnchorAlias alias)
        {
            return anchors.TryGetValue(alias.Value, out FormatNode? anchored)
                ? anchored.Clone()
                : FormatNode.FromNull();
        }

        if (current is Scalar scalar)
        {
            FormatNode val = ParseYamlScalar(scalar);
            if (!scalar.Anchor.IsEmpty)
            {
                anchors[scalar.Anchor] = val;
            }
            return val;
        }

        if (current is SequenceStart seqStart)
        {
            FormatNode arr = FormatNode.FromArray();
            if (!seqStart.Anchor.IsEmpty)
            {
                anchors[seqStart.Anchor] = arr;
            }

            while (parser.MoveNext() && parser.Current is not SequenceEnd)
            {
                arr.Items!.Add(ReadYamlNode(parser, anchors));
            }
            return arr;
        }

        if (current is MappingStart mapStart)
        {
            FormatNode obj = FormatNode.FromObject();
            if (!mapStart.Anchor.IsEmpty)
            {
                anchors[mapStart.Anchor] = obj;
            }

            int unnamedIdx = 0;
            while (parser.MoveNext() && parser.Current is not MappingEnd)
            {
                bool isPlainMergeKey = parser.Current is Scalar { Style: ScalarStyle.Plain, Value: "<<" };
                string key = ReadYamlMappingKey(parser, anchors, ref unnamedIdx);

                if (!parser.MoveNext() || parser.Current is MappingEnd)
                {
                    obj.Properties![key] = FormatNode.FromNull();
                    break;
                }

                FormatNode val = ReadYamlNode(parser, anchors);
                if (isPlainMergeKey)
                {
                    MergeYamlMapping(obj, val);
                }
                else
                {
                    obj.Properties![key] = val;
                }
            }
            return obj;
        }

        return FormatNode.FromNull();
    }

    private static string ReadYamlMappingKey(IParser parser, Dictionary<AnchorName, FormatNode> anchors, ref int unnamedIdx)
    {
        if (parser.Current is Scalar keyScalar)
        {
            return keyScalar.Value;
        }

        // Consume full complex key subtree so the parser stream stays synchronized
        FormatNode complexKey = ReadYamlNode(parser, anchors);
        if (complexKey.Kind == NodeKind.Value && !string.IsNullOrEmpty(complexKey.Value))
        {
            return complexKey.Value;
        }

        return $"Key_{++unnamedIdx}";
    }

    private static void MergeYamlMapping(FormatNode target, FormatNode source)
    {
        if (source.Kind == NodeKind.Object && source.Properties is not null)
        {
            foreach (KeyValuePair<string, FormatNode> kvp in source.Properties)
            {
                target.Properties!.TryAdd(kvp.Key, kvp.Value.Clone());
            }
        }
        else if (source.Kind == NodeKind.Array && source.Items is not null)
        {
            foreach (FormatNode item in source.Items)
            {
                if (item.Kind == NodeKind.Object && item.Properties is not null)
                {
                    foreach (KeyValuePair<string, FormatNode> kvp in item.Properties)
                    {
                        target.Properties!.TryAdd(kvp.Key, kvp.Value.Clone());
                    }
                }
            }
        }
    }

    private static FormatNode ParseYamlScalar(Scalar scalar)
    {
        string raw = scalar.Value;

        if (scalar.Style != ScalarStyle.Plain)
        {
            return FormatNode.FromString(raw);
        }

        if (raw.Length == 0 || raw is "null" or "Null" or "NULL" or "~")
        {
            return FormatNode.FromNull();
        }

        if (raw is "true" or "True" or "TRUE")
        {
            return FormatNode.FromBoolean(true);
        }

        if (raw is "false" or "False" or "FALSE")
        {
            return FormatNode.FromBoolean(false);
        }

        if (TryParseYamlInteger(raw, out long intVal))
        {
            return FormatNode.FromInteger(intVal);
        }

        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double floatVal)
            && double.IsFinite(floatVal))
        {
            return FormatNode.FromFloatRaw(raw);
        }

        return FormatNode.FromString(raw);
    }

    private static bool TryParseYamlInteger(string raw, out long value)
    {
        if (raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && raw.Length > 2)
        {
            return long.TryParse(raw.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
        }

        if (raw.StartsWith("0o", StringComparison.OrdinalIgnoreCase) && raw.Length > 2)
        {
            try
            {
                value = Convert.ToInt64(raw[2..], 8);
                return true;
            }
            catch
            {
                value = 0;
                return false;
            }
        }

        // Preserve leading-zero numeric strings like "00123" as strings (YAML 1.2 core schema)
        if (raw.Length > 1 && raw[0] == '0')
        {
            value = 0;
            return false;
        }

        return long.TryParse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    private static string WriteYaml(FormatNode node)
    {
        var sb = new StringBuilder();
        using var writer = new StringWriter(sb, CultureInfo.InvariantCulture);
        var emitter = new Emitter(writer, YamlEmitterSettings);

        emitter.Emit(new StreamStart());
        emitter.Emit(new DocumentStart(null, null, isImplicit: true));
        EmitYamlNode(emitter, node);
        emitter.Emit(new DocumentEnd(isImplicit: true));
        emitter.Emit(new StreamEnd());

        return sb.ToString();
    }

    private static void EmitYamlNode(IEmitter emitter, FormatNode node)
    {
        switch (node.Kind)
        {
            case NodeKind.Value:
                EmitYamlScalar(emitter, node);
                break;

            case NodeKind.Array:
                emitter.Emit(new SequenceStart(AnchorName.Empty, TagName.Empty, isImplicit: true, SequenceStyle.Block));
                if (node.Items is not null)
                {
                    foreach (FormatNode item in node.Items)
                    {
                        EmitYamlNode(emitter, item);
                    }
                }
                emitter.Emit(new SequenceEnd());
                break;

            case NodeKind.Object:
                emitter.Emit(new MappingStart(AnchorName.Empty, TagName.Empty, isImplicit: true, MappingStyle.Block));
                if (node.Attributes is { Count: > 0 })
                {
                    foreach (KeyValuePair<string, string> attr in node.Attributes)
                    {
                        EmitYamlKey(emitter, "@" + attr.Key);
                        EmitYamlString(emitter, attr.Value);
                    }
                }
                if (node.Properties is not null)
                {
                    foreach (KeyValuePair<string, FormatNode> prop in node.Properties)
                    {
                        EmitYamlKey(emitter, prop.Key);
                        EmitYamlNode(emitter, prop.Value);
                    }
                }
                emitter.Emit(new MappingEnd());
                break;
        }
    }

    private static void EmitYamlKey(IEmitter emitter, string key)
    {
        if (key.Length == 0 || LooksLikeYamlNonString(key))
        {
            emitter.Emit(new Scalar(AnchorName.Empty, TagName.Empty, key, ScalarStyle.DoubleQuoted, isPlainImplicit: false, isQuotedImplicit: true));
        }
        else
        {
            emitter.Emit(new Scalar(AnchorName.Empty, TagName.Empty, key, ScalarStyle.Any, isPlainImplicit: true, isQuotedImplicit: true));
        }
    }

    private static void EmitYamlScalar(IEmitter emitter, FormatNode node)
    {
        if (node.ScalarKind == ScalarKind.Null || node.Value is null)
        {
            emitter.Emit(new Scalar(AnchorName.Empty, TagName.Empty, "null", ScalarStyle.Plain, isPlainImplicit: true, isQuotedImplicit: false));
            return;
        }

        if (node.ScalarKind is ScalarKind.Boolean or ScalarKind.Integer or ScalarKind.Float)
        {
            emitter.Emit(new Scalar(AnchorName.Empty, TagName.Empty, node.Value, ScalarStyle.Plain, isPlainImplicit: true, isQuotedImplicit: false));
            return;
        }

        EmitYamlString(emitter, node.Value);
    }

    private static void EmitYamlString(IEmitter emitter, string value)
    {
        if (value.Length == 0 || LooksLikeYamlNonString(value))
        {
            emitter.Emit(new Scalar(AnchorName.Empty, TagName.Empty, value, ScalarStyle.DoubleQuoted, isPlainImplicit: false, isQuotedImplicit: true));
            return;
        }

        ScalarStyle style = value.Contains('\n') && !value.Contains('\r')
            ? ScalarStyle.Literal
            : ScalarStyle.Any;

        emitter.Emit(new Scalar(AnchorName.Empty, TagName.Empty, value, style, isPlainImplicit: true, isQuotedImplicit: true));
    }

    private static bool LooksLikeYamlNonString(string value)
    {
        if (value is "null" or "Null" or "NULL" or "~" or "true" or "True" or "TRUE" or "false" or "False" or "FALSE")
        {
            return true;
        }

        if (long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
        {
            return true;
        }

        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            return true;
        }

        return value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
               || value.StartsWith("0o", StringComparison.OrdinalIgnoreCase);
    }

    // ================= TOML =================

    private static FormatNode ParseToml(string toml)
    {
        TomlTable? table = TomlSerializer.Deserialize<TomlTable>(toml);
        return table is null ? FormatNode.FromObject() : FromTomlObject(table);
    }

    private static FormatNode FromTomlObject(object? obj)
    {
        switch (obj)
        {
            case null:
                return FormatNode.FromNull();

            case TomlTable table:
                FormatNode objNode = FormatNode.FromObject();
                foreach (KeyValuePair<string, object> kvp in table)
                {
                    objNode.Properties![kvp.Key] = FromTomlObject(kvp.Value);
                }
                return objNode;

            case TomlTableArray tableArray:
                FormatNode tableArrNode = FormatNode.FromArray();
                foreach (TomlTable item in tableArray)
                {
                    tableArrNode.Items!.Add(FromTomlObject(item));
                }
                return tableArrNode;

            case TomlArray arr:
                FormatNode arrNode = FormatNode.FromArray();
                foreach (object? item in arr)
                {
                    arrNode.Items!.Add(FromTomlObject(item));
                }
                return arrNode;

            case bool b:
                return FormatNode.FromBoolean(b);

            case long l:
                return FormatNode.FromInteger(l);

            case int i:
                return FormatNode.FromInteger(i);

            case double d:
                return FormatNode.FromFloat(d);

            case float f:
                return FormatNode.FromFloat(f);

            case TomlDateTime dt:
                return FormatNode.FromDateTime(dt.ToString());

            case DateTime dt:
                return FormatNode.FromDateTime(dt.ToString("O", CultureInfo.InvariantCulture));

            case DateTimeOffset dto:
                return FormatNode.FromDateTime(dto.ToString("O", CultureInfo.InvariantCulture));

            case string s:
                return FormatNode.FromString(s);

            case IEnumerable seq:
                FormatNode seqNode = FormatNode.FromArray();
                foreach (object? item in seq)
                {
                    seqNode.Items!.Add(FromTomlObject(item));
                }
                return seqNode;

            default:
                return FormatNode.FromString(Convert.ToString(obj, CultureInfo.InvariantCulture));
        }
    }

    private static string WriteToml(FormatNode node)
    {
        TomlTable table = ToTomlTable(node);
        return TomlSerializer.Serialize(table);
    }

    private static TomlTable ToTomlTable(FormatNode node)
    {
        var table = new TomlTable();

        if (node.Kind == NodeKind.Object)
        {
            if (node.Attributes is { Count: > 0 })
            {
                foreach (KeyValuePair<string, string> attr in node.Attributes)
                {
                    table["@" + attr.Key] = attr.Value;
                }
            }
            if (node.Properties is not null)
            {
                foreach (KeyValuePair<string, FormatNode> prop in node.Properties)
                {
                    object? tomlVal = ToTomlValue(prop.Value);
                    if (tomlVal is not null)
                    {
                        table[prop.Key] = tomlVal;
                    }
                }
            }
        }
        else if (node.Kind == NodeKind.Array)
        {
            object? arrVal = BuildTomlArrayOrTableArray(node);
            if (arrVal is not null)
            {
                table["items"] = arrVal;
            }
        }
        else
        {
            object? scalarVal = ToTomlScalar(node);
            if (scalarVal is not null)
            {
                table["value"] = scalarVal;
            }
        }

        return table;
    }

    private static object? ToTomlValue(FormatNode node) => node.Kind switch
    {
        NodeKind.Value => ToTomlScalar(node),
        NodeKind.Array => BuildTomlArrayOrTableArray(node),
        NodeKind.Object => ToTomlTable(node),
        _ => null
    };

    private static object BuildTomlArrayOrTableArray(FormatNode node)
    {
        if (node.Items is { Count: > 0 } && node.Items.All(i => i.Kind == NodeKind.Object))
        {
            var tableArray = new TomlTableArray();
            foreach (FormatNode item in node.Items)
            {
                tableArray.Add(ToTomlTable(item));
            }
            return tableArray;
        }

        var arr = new TomlArray();
        if (node.Items is not null)
        {
            foreach (FormatNode item in node.Items)
            {
                object? val = ToTomlValue(item);
                if (val is not null)
                {
                    arr.Add(val);
                }
            }
        }
        return arr;
    }

    private static object? ToTomlScalar(FormatNode node)
    {
        if (node.ScalarKind == ScalarKind.Null || node.Value is null)
        {
            return null;
        }

        return node.ScalarKind switch
        {
            ScalarKind.Boolean when bool.TryParse(node.Value, out bool b) => b,
            ScalarKind.Integer when long.TryParse(node.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l) => l,
            ScalarKind.Float when double.TryParse(node.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) => d,
            _ => node.Value
        };
    }

    // ================= CSV (Zero-Reflection RFC 4180) =================

    private static FormatNode ParseCsv(string csv)
    {
        if (csv.Length > 0 && csv[0] == '\uFEFF')
        {
            csv = csv[1..];
        }

        List<List<string>> rows = ParseCsvRows(csv);
        FormatNode arr = FormatNode.FromArray();
        if (rows.Count == 0)
        {
            return arr;
        }

        List<string> headers = BuildUniqueHeaders(rows[0]);
        for (int r = 1; r < rows.Count; r++)
        {
            FormatNode rowObj = FormatNode.FromObject();
            List<string> cells = rows[r];
            for (int c = 0; c < headers.Count; c++)
            {
                string val = c < cells.Count ? cells[c] : string.Empty;
                rowObj.Properties![headers[c]] = FormatNode.FromString(val);
            }
            arr.Items!.Add(rowObj);
        }

        return arr;
    }

    private static List<string> BuildUniqueHeaders(List<string> rawHeaders)
    {
        var headers = new List<string>(rawHeaders.Count);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        for (int c = 0; c < rawHeaders.Count; c++)
        {
            string baseName = string.IsNullOrWhiteSpace(rawHeaders[c])
                ? $"Column_{c + 1}"
                : rawHeaders[c].Trim();

            if (counts.TryGetValue(baseName, out int seen))
            {
                seen++;
                counts[baseName] = seen;
                headers.Add($"{baseName}_{seen}");
            }
            else
            {
                counts[baseName] = 1;
                headers.Add(baseName);
            }
        }

        return headers;
    }

    private static string WriteCsv(FormatNode node)
    {
        List<Dictionary<string, string>> records = ExtractFlatRecords(node);
        if (records.Count == 0)
        {
            return string.Empty;
        }

        var headers = new List<string>();
        var seenHeaders = new HashSet<string>(StringComparer.Ordinal);
        foreach (Dictionary<string, string> rec in records)
        {
            foreach (string key in rec.Keys)
            {
                if (seenHeaders.Add(key))
                {
                    headers.Add(key);
                }
            }
        }

        var sb = new StringBuilder(records.Count * headers.Count * 16);

        for (int i = 0; i < headers.Count; i++)
        {
            if (i > 0) sb.Append(',');
            AppendEscapedCsvField(sb, headers[i]);
        }
        sb.AppendLine();

        foreach (Dictionary<string, string> rec in records)
        {
            for (int i = 0; i < headers.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (rec.TryGetValue(headers[i], out string? val))
                {
                    AppendEscapedCsvField(sb, val);
                }
            }
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static List<Dictionary<string, string>> ExtractFlatRecords(FormatNode node)
    {
        var result = new List<Dictionary<string, string>>();

        if (node.Kind == NodeKind.Array)
        {
            if (node.Items is not null)
            {
                foreach (FormatNode item in node.Items)
                {
                    var dict = new Dictionary<string, string>(StringComparer.Ordinal);
                    FlattenNode(item, prefix: string.Empty, dict);
                    result.Add(dict);
                }
            }
        }
        else if (node.Kind == NodeKind.Object)
        {
            // Only unwrap a child array as rows when the object is a pure single-array wrapper (e.g. XML/TOML root)
            if (node.Attributes is null or { Count: 0 }
                && node.Properties is { Count: 1 })
            {
                KeyValuePair<string, FormatNode> onlyProp = node.Properties.First();
                if (onlyProp.Value.Kind == NodeKind.Array && onlyProp.Value.Items is not null)
                {
                    foreach (FormatNode child in onlyProp.Value.Items)
                    {
                        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
                        FlattenNode(child, prefix: string.Empty, dict);
                        result.Add(dict);
                    }
                    return result;
                }
            }

            var single = new Dictionary<string, string>(StringComparer.Ordinal);
            FlattenNode(node, prefix: string.Empty, single);
            if (single.Count > 0)
            {
                result.Add(single);
            }
        }
        else
        {
            result.Add(new Dictionary<string, string>(StringComparer.Ordinal) { ["Value"] = node.Value ?? string.Empty });
        }

        return result;
    }

    private static void FlattenNode(FormatNode node, string prefix, Dictionary<string, string> target)
    {
        switch (node.Kind)
        {
            case NodeKind.Value:
                string k = string.IsNullOrEmpty(prefix) ? "Value" : prefix;
                target[k] = node.Value ?? string.Empty;
                break;

            case NodeKind.Object:
                if (node.Attributes is { Count: > 0 })
                {
                    foreach (KeyValuePair<string, string> attr in node.Attributes)
                    {
                        string ak = string.IsNullOrEmpty(prefix) ? "@" + attr.Key : $"{prefix}.@{attr.Key}";
                        target[ak] = attr.Value;
                    }
                }
                if (node.Properties is not null)
                {
                    foreach (KeyValuePair<string, FormatNode> prop in node.Properties)
                    {
                        string pk = string.IsNullOrEmpty(prefix) ? prop.Key : $"{prefix}.{prop.Key}";
                        FlattenNode(prop.Value, pk, target);
                    }
                }
                break;

            case NodeKind.Array:
                if (node.Items is not null)
                {
                    for (int i = 0; i < node.Items.Count; i++)
                    {
                        string ik = string.IsNullOrEmpty(prefix) ? $"Item_{i}" : $"{prefix}[{i}]";
                        FlattenNode(node.Items[i], ik, target);
                    }
                }
                break;
        }
    }

    private static List<List<string>> ParseCsvRows(string csv)
    {
        var rows = new List<List<string>>();
        var currentRow = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < csv.Length; i++)
        {
            char c = csv[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < csv.Length && csv[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }
            }
            else
            {
                if (c == '"' && field.Length == 0)
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    currentRow.Add(field.ToString());
                    field.Clear();
                }
                else if (c is '\r' or '\n')
                {
                    if (c == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n')
                    {
                        i++;
                    }
                    currentRow.Add(field.ToString());
                    field.Clear();
                    if (currentRow.Count > 1 || currentRow[0].Length > 0)
                    {
                        rows.Add(currentRow);
                    }
                    currentRow = new List<string>();
                }
                else
                {
                    field.Append(c);
                }
            }
        }

        if (field.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(field.ToString());
            if (currentRow.Count > 1 || currentRow[0].Length > 0)
            {
                rows.Add(currentRow);
            }
        }

        return rows;
    }

    private static void AppendEscapedCsvField(StringBuilder sb, string value)
    {
        if (value.AsSpan().IndexOfAny(CsvSpecialChars) < 0)
        {
            sb.Append(value);
            return;
        }

        sb.Append('"');
        foreach (char c in value)
        {
            if (c == '"')
            {
                sb.Append("\"\"");
            }
            else
            {
                sb.Append(c);
            }
        }
        sb.Append('"');
    }
}
