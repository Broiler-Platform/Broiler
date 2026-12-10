using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Broiler.DependencyGraph.Core.Model;

public static class GraphSerializer
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public static readonly JsonSerializerOptions CompactJsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(DependencyGraphDocument document, bool indented = true)
        => JsonSerializer.Serialize(document, indented ? JsonOptions : CompactJsonOptions);

    public static void WriteToFile(DependencyGraphDocument document, string outputPath, bool indented = true)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var json = Serialize(document, indented);
        File.WriteAllText(outputPath, json, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static DependencyGraphDocument ReadFromFile(string inputPath)
    {
        using var stream = File.OpenRead(inputPath);
        return JsonSerializer.Deserialize<DependencyGraphDocument>(stream, JsonOptions)
            ?? throw new InvalidDataException($"Failed to deserialize dependency graph from '{inputPath}'.");
    }

    public static DependencyGraphDocument Deserialize(string json)
        => JsonSerializer.Deserialize<DependencyGraphDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("Failed to deserialize dependency graph JSON.");
}
