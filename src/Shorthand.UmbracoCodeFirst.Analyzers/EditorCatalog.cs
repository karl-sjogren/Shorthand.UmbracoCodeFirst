using System.Collections.Immutable;
using System.Text.Json;
using Microsoft.CodeAnalysis;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

internal sealed class EditorCatalog {
    private readonly ImmutableDictionary<string, EditorMetadata> _editors;

    private EditorCatalog(ImmutableDictionary<string, EditorMetadata> editors) {
        _editors = editors;
    }

    public bool IsEmpty => _editors.IsEmpty;

    public bool TryGet(string alias, out EditorMetadata metadata) =>
        _editors.TryGetValue(alias, out metadata!);

    /// <summary>
    /// Finds the catalog aliases closest to an unknown alias: case-insensitive edit distance of at most
    /// <paramref name="maxDistance"/>, nearest first.
    /// </summary>
    public IReadOnlyList<string> FindClosest(string alias, int maxCount = 3, int maxDistance = 3) {
        return _editors.Keys
            .Select(candidate => (Alias: candidate, Distance: GetDistance(alias, candidate, maxDistance)))
            .Where(candidate => candidate.Distance <= maxDistance)
            .OrderBy(static candidate => candidate.Distance)
            .ThenBy(static candidate => candidate.Alias, StringComparer.Ordinal)
            .Take(maxCount)
            .Select(static candidate => candidate.Alias)
            .ToArray();
    }

    /// <summary>Case-insensitive Levenshtein distance, returning a value above the limit early when it is exceeded.</summary>
    private static int GetDistance(string source, string target, int limit) {
        if(Math.Abs(source.Length - target.Length) > limit) {
            return limit + 1;
        }

        var previous = new int[target.Length + 1];
        var current = new int[target.Length + 1];
        for(var column = 0; column <= target.Length; column++) {
            previous[column] = column;
        }

        for(var row = 1; row <= source.Length; row++) {
            current[0] = row;
            var rowMinimum = row;
            for(var column = 1; column <= target.Length; column++) {
                var cost = char.ToUpperInvariant(source[row - 1]) == char.ToUpperInvariant(target[column - 1]) ? 0 : 1;
                current[column] = Math.Min(
                    Math.Min(previous[column] + 1, current[column - 1] + 1),
                    previous[column - 1] + cost);
                rowMinimum = Math.Min(rowMinimum, current[column]);
            }

            if(rowMinimum > limit) {
                return limit + 1;
            }

            (previous, current) = (current, previous);
        }

        return previous[target.Length];
    }

    public static EditorCatalog Load(ImmutableArray<AdditionalText> additionalFiles) {
        var metadataFile = additionalFiles.FirstOrDefault(static file =>
            file.Path.EndsWith("umbraco-property-editors.json", StringComparison.OrdinalIgnoreCase));
        var content = metadataFile?.GetText()?.ToString() ?? ReadEmbeddedCatalog();
        if(content.Length == 0) {
            return Empty();
        }

        try {
            using var document = JsonDocument.Parse(content);
            if(!document.RootElement.TryGetProperty("editors", out var editors)
                || editors.ValueKind != JsonValueKind.Array) {
                return Empty();
            }

            var builder = ImmutableDictionary.CreateBuilder<string, EditorMetadata>(
                StringComparer.Ordinal);
            foreach(var editor in editors.EnumerateArray()) {
                var alias = GetJsonString(editor, "alias");
                var returnType = GetJsonString(editor, "returnType");
                if(!string.IsNullOrWhiteSpace(alias) && !string.IsNullOrWhiteSpace(returnType)) {
                    builder[alias!] = new EditorMetadata(alias!, returnType!);
                }
            }

            return new EditorCatalog(builder.ToImmutable());
        } catch(JsonException) {
            return Empty();
        }
    }

    private static EditorCatalog Empty() =>
        new(ImmutableDictionary<string, EditorMetadata>.Empty);

    private static string ReadEmbeddedCatalog() {
        using var stream = typeof(EditorCatalog).Assembly.GetManifestResourceStream("umbraco-property-editors.json");
        if(stream is null) {
            return string.Empty;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string? GetJsonString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
}

internal sealed class EditorMetadata {
    public string Alias { get; }
    public string ReturnType { get; }

    public EditorMetadata(string alias, string returnType) {
        Alias = alias;
        ReturnType = returnType;
    }
}
