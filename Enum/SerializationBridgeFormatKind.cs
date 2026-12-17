using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Platform.Storage;

namespace DEV_TOOLS.Enum;

public enum SerializationBridgeFormatKind
{
    Json,
    Xml,
    Yaml,
    Xaml,
    Toml,
    Csv
}

public record SerializationBridgeFormatKindFileType(SerializationBridgeFormatKind SerializationBridgeFormatKind, string ExtensionName, string MimeType);

public static class SerializationBridgeFormatKindExtension
{
    private static readonly Dictionary<SerializationBridgeFormatKind, SerializationBridgeFormatKindFileType> FormatKindFileTypes = new ();

    public static SerializationBridgeFormatKindFileType ToFormatKindFileTypeRecord(this SerializationBridgeFormatKind kind)
    {
        if (FormatKindFileTypes.Count == 0)
        {
            foreach (var formatKind in System.Enum.GetValues<SerializationBridgeFormatKind>())
            {
                var formatKindFileType = new SerializationBridgeFormatKindFileType(formatKind, ToExtensionName(formatKind), ToMime(formatKind));
                FormatKindFileTypes.Add(formatKind, formatKindFileType);
            }
        }
        return FormatKindFileTypes[kind];
    }
    
    public static FilePickerFileType ToFilePickerFileType(SerializationBridgeFormatKind serializationBridgeFormatKind)
    {
        var formatKindFileType = ToFormatKindFileTypeRecord(serializationBridgeFormatKind);
        return new FilePickerFileType(formatKindFileType.SerializationBridgeFormatKind.ToString())
        {
            MimeTypes = [formatKindFileType.MimeType],
            Patterns = ToPatterns(serializationBridgeFormatKind)
        };
    }

    private static IReadOnlyList<string> ToPatterns(SerializationBridgeFormatKind kind) => kind switch
    {
        SerializationBridgeFormatKind.Yaml => ["*.yaml", "*.yml"],
        _ => ["*" + ToExtensionName(kind)]
    };
    
    public static IReadOnlyList<FilePickerFileType> GetAllFilePickerFileTypes(bool allowAllFileTypes)
    {
        var filePickerFileTypes = System.Enum.GetValues<SerializationBridgeFormatKind>()
            .Select(ToFilePickerFileType)
            .ToList();
        if (allowAllFileTypes)
        {
            filePickerFileTypes.Add(FilePickerFileTypes.All);
        }
        return filePickerFileTypes.AsReadOnly();
    }
    
    private static string ToExtensionName(this SerializationBridgeFormatKind kind)
    {
        switch (kind)
        {
            default:
                return "." + kind.ToString().ToLowerInvariant();
        }
    }

    private static string ToMime(this SerializationBridgeFormatKind kind)
    {
        switch (kind)
        {
            case SerializationBridgeFormatKind.Json:
                return "application/json";
            case SerializationBridgeFormatKind.Csv:
                return "text/csv";
            case SerializationBridgeFormatKind.Toml:
                return "application/toml";
            case SerializationBridgeFormatKind.Xaml:
                return "application/xaml+xml";
            case SerializationBridgeFormatKind.Xml:
                return "application/xml";
            case SerializationBridgeFormatKind.Yaml:
                return "application/yaml";
        }
        throw new Exception("wrong format kind");
    }
}