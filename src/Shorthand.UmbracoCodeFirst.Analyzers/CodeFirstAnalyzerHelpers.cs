using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

internal static class CodeFirstAnalyzerHelpers {
    public static bool HasDocumentTypeAttribute(ISymbol symbol) =>
        symbol.GetAttributes().Any(HasDocumentTypeAttribute);

    public static bool HasDocumentTypeAttribute(AttributeData attribute) =>
        attribute.AttributeClass?.Name is
            "UCFDocumentAttribute"
            or "UCFElementTypeAttribute"
            or "UCFMediaAttribute"
            or "UCFMemberAttribute"
            || attribute.AttributeClass?.BaseType?.Name == "UCFTypeAttribute";

    /// <summary>
    /// Gets the content kind of a code-first type: <c>Document</c>, <c>Element</c>, <c>Media</c> or <c>Member</c>,
    /// or <see langword="null"/> when the type has no content type attribute. Attributes derived from
    /// <c>UCFTypeAttribute</c> other than the built-in ones count as document types.
    /// </summary>
    public static string? GetContentKind(INamedTypeSymbol type) {
        string? kind = null;
        foreach(var attribute in type.GetAttributes()) {
            switch(attribute.AttributeClass?.Name) {
                case "UCFElementTypeAttribute":
                    return "Element";
                case "UCFMediaAttribute":
                    return "Media";
                case "UCFMemberAttribute":
                    return "Member";
                default:
                    if(HasDocumentTypeAttribute(attribute)) {
                        kind = "Document";
                    }

                    break;
            }
        }

        return kind;
    }

    // UCFProperty or a derived property attribute such as UCFMemberProperty.
    public static bool IsPropertyAttribute(INamedTypeSymbol? attributeClass) {
        for(var current = attributeClass; current is not null; current = current.BaseType) {
            if(current.Name == "UCFPropertyAttribute") {
                return true;
            }
        }

        return false;
    }

    public static bool HasMemberTypeAttribute(ISymbol symbol) =>
        symbol.GetAttributes().Any(static attribute => attribute.AttributeClass?.Name == "UCFMemberAttribute");

    public static string GetScopeName(AliasOccurrence occurrence) =>
        occurrence.Symbol.ContainingType?.ToDisplayString() ?? string.Empty;

    /// <summary>
    /// Returns which of <paramref name="baseNames"/> the attribute class is or derives from, or <see langword="null"/>.
    /// </summary>
    public static string? FindBaseAttributeName(INamedTypeSymbol? attributeClass, params string[] baseNames) {
        for(var current = attributeClass; current is not null; current = current.BaseType) {
            if(Array.IndexOf(baseNames, current.Name) >= 0) {
                return current.Name;
            }
        }

        return null;
    }

    // A group is identified by the tab it is in, so the same group alias in two tabs is two groups.
    public static string GetLayoutIdentity(AliasOccurrence occurrence, Compilation compilation) {
        if(occurrence.LayoutKind != "group") {
            return occurrence.Alias;
        }

        foreach(var attribute in occurrence.Symbol.GetAttributes()) {
            if(FindBaseAttributeName(attribute.AttributeClass, "UCFTabAttribute") is null) {
                continue;
            }

            // A derived tab that cannot be read (UCF136) still separates its groups from the others.
            return CodeFirstAttributeParser.TryGetLayout(attribute, occurrence.Symbol, compilation, out var tab)
                ? $"{tab.Alias}/{occurrence.Alias}"
                : $"{attribute.AttributeClass!.ToDisplayString()}/{occurrence.Alias}";
        }

        return occurrence.Alias;
    }

    public static bool IsValidAlias(string alias) =>
        alias.All(static character => char.IsLetterOrDigit(character)
                                      || char.IsWhiteSpace(character)
                                      || character is '.' or '-'
                                      || IsCombiningMark(character));

    public static string ToAlias(string value) {
        var words = new List<string>();
        var word = new StringBuilder();

        for(var index = 0; index < value.Length; index++) {
            var character = value[index];
            if(!char.IsLetterOrDigit(character)) {
                AddWord();
                continue;
            }

            var startsNewWord = word.Length > 0
                && char.IsUpper(character)
                && (char.IsLower(value[index - 1])
                    || char.IsDigit(value[index - 1])
                    || (index + 1 < value.Length && char.IsLower(value[index + 1])));
            if(startsNewWord) {
                AddWord();
            }

            word.Append(character);
        }

        AddWord();
        return words.Count == 0
            ? string.Empty
            : string.Join(
                string.Empty,
                new[] { words[0].ToLowerInvariant() }
                    .Concat(words.Skip(1).Select(word =>
                        char.ToUpperInvariant(word[0]) + word.Substring(1).ToLowerInvariant())));

        void AddWord() {
            if(word.Length > 0) {
                words.Add(word.ToString());
                word.Clear();
            }
        }
    }

    private static bool IsCombiningMark(char character) {
        var category = char.GetUnicodeCategory(character);
        return category is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark
            or UnicodeCategory.EnclosingMark;
    }
}
