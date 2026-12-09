using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Shorthand.UmbracoCodeFirst.CodeFirstDiagnosticConstants;

#pragma warning disable IDE0055

namespace Shorthand.UmbracoCodeFirst.SourceGenerators;

public sealed partial class CodeFirstRegistryGenerator {
    private static readonly DiagnosticDescriptor _unsupportedDeclarationClass = new(
        "UCF135",
        "Unsupported declaration class",
        "'{0}' cannot be a code-first {1} declaration because it is {2}; declare it as a public, top-level, non-generic partial class",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF135"));

    /// <summary>
    /// Reports UCF135 for every declaration class that is not a public, top-level, non-generic class, and returns
    /// only the supported ones. Umbraco's own models are always that shape, so nothing is generated or synchronized
    /// for the others.
    /// </summary>
    private static ImmutableArray<INamedTypeSymbol> FilterSupportedDeclarations(
            SourceProductionContext context,
            ImmutableArray<INamedTypeSymbol> definitions) {
        var supported = ImmutableArray.CreateBuilder<INamedTypeSymbol>(definitions.Length);
        foreach(var definition in definitions) {
            if(GetUnsupportedDeclarationReason(definition) is not { } reason) {
                supported.Add(definition);
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                _unsupportedDeclarationClass,
                definition.Locations.FirstOrDefault(),
                ImmutableDictionary<string, string?>.Empty.Add(UnsupportedDeclarationReasonProperty, reason),
                definition.ToDisplayString(),
                GetDeclarationKindName(definition),
                reason switch {
                    UnsupportedDeclarationFileLocal => "file-local",
                    UnsupportedDeclarationNested => "nested in another type",
                    UnsupportedDeclarationGeneric => "generic",
                    _ => "not public",
                }));
        }

        return supported.ToImmutable();
    }

    private static string? GetUnsupportedDeclarationReason(INamedTypeSymbol definition) {
        if(definition.DeclaringSyntaxReferences
            .Select(static reference => reference.GetSyntax())
            .OfType<TypeDeclarationSyntax>()
            .Any(static declaration => declaration.Modifiers.Any(SyntaxKind.FileKeyword))) {
            return UnsupportedDeclarationFileLocal;
        }

        if(definition.ContainingType is not null) {
            return UnsupportedDeclarationNested;
        }

        if(definition.IsGenericType) {
            return UnsupportedDeclarationGeneric;
        }

        return definition.DeclaredAccessibility != Accessibility.Public
            ? UnsupportedDeclarationNotPublic
            : null;
    }

    private static string GetDeclarationKindName(INamedTypeSymbol definition) {
        foreach(var attribute in definition.GetAttributes()) {
            if(IsDerivedAttribute(attribute, _documentTypeAttributeMetadataName)) {
                return "Document Type";
            }

            if(IsAttribute(attribute, _elementTypeAttributeMetadataName)) {
                return "Element Type";
            }

            if(IsAttribute(attribute, _mediaTypeAttributeMetadataName)) {
                return "Media Type";
            }

            if(IsAttribute(attribute, _memberTypeAttributeMetadataName)) {
                return "Member Type";
            }

            if(IsAttribute(attribute, _dataTypeAttributeMetadataName)) {
                return "Data Type";
            }

            if(IsAttribute(attribute, _languageAttributeMetadataName)) {
                return "Language";
            }

            if(IsAttribute(attribute, _webhookAttributeMetadataName)) {
                return "Webhook";
            }
        }

        return "definition";
    }
}
