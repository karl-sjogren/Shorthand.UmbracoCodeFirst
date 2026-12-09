using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

#pragma warning disable IDE0055

namespace Shorthand.UmbracoCodeFirst.SourceGenerators;

public sealed partial class CodeFirstRegistryGenerator {
    private const string _publishedElementMetadataName = "Umbraco.Cms.Core.Models.PublishedContent.IPublishedElement";

    private const string _publishedContentMetadataName = "Umbraco.Cms.Core.Models.PublishedContent.IPublishedContent";

    private const string _publishedValueFallbackMetadataName = "Umbraco.Cms.Core.Models.PublishedContent.IPublishedValueFallback";

    private static readonly DiagnosticDescriptor _unsupportedPublishedModelConstructor = new(
        "UCF136",
        "Unsupported published model constructor",
        "'{0}' {1}; the source generator declares the published model constructor '{2}', so any other constructor must chain to it with ': this(content, publishedValueFallback)'",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF136"));

    /// <summary>
    /// Reports UCF136 for constructors on Document and Element Types that break the generated published model.
    /// The generator owns the <c>(IPublishedContent or IPublishedElement, IPublishedValueFallback)</c> constructor,
    /// which assigns the fallback every generated property reads, and Umbraco's published model factory throws at
    /// startup when a model has more than one public constructor of that shape.
    /// </summary>
    /// <remarks>
    /// The generated constructor is not part of the compilation the generator sees, so every instance constructor
    /// found here was written by hand.
    /// </remarks>
    private static void ReportPublishedModelConstructorProblems(
            SourceProductionContext context,
            ImmutableArray<INamedTypeSymbol> definitions,
            Compilation compilation) {
        var publishedElement = compilation.GetTypeByMetadataName(_publishedElementMetadataName);
        var publishedContent = compilation.GetTypeByMetadataName(_publishedContentMetadataName);
        var publishedValueFallback = compilation.GetTypeByMetadataName(_publishedValueFallbackMetadataName);
        foreach(var definition in definitions) {
            if(FindDocumentTypeAttribute(definition) is not { } documentTypeAttribute) {
                continue;
            }

            var isElement = IsAttribute(documentTypeAttribute, _elementTypeAttributeMetadataName);
            var generatedSignature = definition.Name
                + (isElement ? "(IPublishedElement, IPublishedValueFallback)" : "(IPublishedContent, IPublishedValueFallback)");
            var generatedContentParameter = isElement ? publishedElement : publishedContent;
            foreach(var constructor in definition.InstanceConstructors) {
                if(constructor.IsImplicitlyDeclared) {
                    continue;
                }

                foreach(var syntax in constructor.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(context.CancellationToken))) {
                    var (problem, location) = syntax switch {
                        TypeDeclarationSyntax { ParameterList: { } parameterList } =>
                            ("declares a primary constructor", parameterList.GetLocation()),
                        ConstructorDeclarationSyntax declaration =>
                            (GetConstructorProblem(constructor, declaration, generatedContentParameter, publishedElement, publishedValueFallback),
                                declaration.Identifier.GetLocation()),
                        _ => (null, null),
                    };
                    if(problem is null) {
                        continue;
                    }

                    context.ReportDiagnostic(Diagnostic.Create(
                        _unsupportedPublishedModelConstructor,
                        location,
                        definition.ToDisplayString(),
                        problem,
                        generatedSignature));
                }
            }
        }
    }

    private static string? GetConstructorProblem(
            IMethodSymbol constructor,
            ConstructorDeclarationSyntax declaration,
            INamedTypeSymbol? generatedContentParameter,
            INamedTypeSymbol? publishedElement,
            INamedTypeSymbol? publishedValueFallback) {
        if(constructor.Parameters.Length == 2
            && SymbolEqualityComparer.Default.Equals(constructor.Parameters[0].Type, generatedContentParameter)
            && SymbolEqualityComparer.Default.Equals(constructor.Parameters[1].Type, publishedValueFallback)) {
            return "declares a constructor with the same parameters as the generated one";
        }

        if(constructor.DeclaredAccessibility == Accessibility.Public
            && constructor.Parameters.Length == 2
            && Implements(constructor.Parameters[0].Type, publishedElement)
            && Implements(constructor.Parameters[1].Type, publishedValueFallback)) {
            return "declares a second public constructor that takes an IPublishedElement and an IPublishedValueFallback, "
                + "which makes Umbraco's published model factory throw at startup";
        }

        return declaration.Initializer?.IsKind(SyntaxKind.ThisConstructorInitializer) == true
            ? null
            : "declares a constructor that does not chain to the generated one, so the value fallback the generated properties read is never set";
    }

    private static bool Implements(ITypeSymbol type, INamedTypeSymbol? candidate) =>
        candidate is not null
        && (SymbolEqualityComparer.Default.Equals(type, candidate)
            || type.AllInterfaces.Contains(candidate, SymbolEqualityComparer.Default));
}
