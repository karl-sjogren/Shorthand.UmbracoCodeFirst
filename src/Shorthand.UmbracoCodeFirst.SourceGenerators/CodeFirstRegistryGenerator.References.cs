using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst.SourceGenerators;

public sealed partial class CodeFirstRegistryGenerator {
    private static readonly DiagnosticDescriptor _unknownAllowedChild = new(
        "UCF146",
        "Unknown allowed child alias",
        "Allowed child alias '{0}' on '{1}' matches no code-first {2} in this project; synchronization fails unless Umbraco already has a {2} with this alias",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF146"));

    private static readonly DiagnosticDescriptor _unknownTemplate = new(
        "UCF147",
        "Unknown template alias",
        "Template alias '{0}' on '{1}' matches no code-first template in this project; synchronization fails unless Umbraco already has a template with this alias",
        "CodeFirst",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF147"));

    /// <summary>
    /// Reports allowed child and template aliases that match no code-first definition. Synchronization looks the
    /// aliases up in Umbraco and fails the content type when one is missing, but a type or template created in the
    /// backoffice can satisfy them, so these are warnings. Template aliases are only checked when this project
    /// declares code-first templates; otherwise the templates live somewhere the generator cannot see.
    /// </summary>
    private static void ReportUnknownReferences(
            SourceProductionContext context,
            ImmutableArray<INamedTypeSymbol> definitions,
            Compilation compilation,
            Compilation templateCompilation,
            IReadOnlyList<TemplateDefinition> templates) {
        var documentAliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var mediaAliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var definition in definitions) {
            if(FindDocumentTypeAttribute(definition) is { } documentAttribute) {
                documentAliases.Add(GetAliasArgument(documentAttribute, GetNameArgument(documentAttribute)));
            } else if(FindAttribute(definition, _mediaTypeAttributeMetadataName) is { } mediaAttribute) {
                mediaAliases.Add(GetAliasArgument(mediaAttribute, GetNameArgument(mediaAttribute)));
            }
        }

        var templateAliases = new HashSet<string>(templates.Select(static template => template.Alias), StringComparer.OrdinalIgnoreCase);
        foreach(var definition in definitions) {
            var isMedia = false;
            var attribute = definition.GetAttributes().FirstOrDefault(static candidate =>
                IsDerivedAttribute(candidate, _documentTypeAttributeMetadataName));
            if(attribute is null) {
                attribute = FindAttribute(definition, _mediaTypeAttributeMetadataName);
                isMedia = attribute is not null;
            }

            if(attribute is null) {
                continue;
            }

            foreach(var (alias, location) in GetConstantStrings(attribute, "AllowedChildAliases")) {
                if(!(isMedia ? mediaAliases : documentAliases).Contains(alias)) {
                    context.ReportDiagnostic(Diagnostic.Create(
                        _unknownAllowedChild, location ?? definition.Locations.FirstOrDefault(), alias, definition.Name,
                        isMedia ? "Media Type" : "Document Type"));
                }
            }

            if(isMedia || templates.Count == 0) {
                continue;
            }

            var templateAttribute = ReferenceEquals(compilation, templateCompilation)
                ? attribute
                : GetReboundAttribute(attribute, templateCompilation);
            var allowedTemplates = GetConstantStrings(templateAttribute, "AllowedTemplateAliases");
            foreach(var (alias, location) in allowedTemplates) {
                if(!templateAliases.Contains(alias)) {
                    context.ReportDiagnostic(Diagnostic.Create(
                        _unknownTemplate, location ?? definition.Locations.FirstOrDefault(), alias, definition.Name));
                }
            }

            // A default template that is also listed as allowed was reported above.
            var defaultTemplate = templateAttribute.NamedArguments.FirstOrDefault(static argument => argument.Key == "DefaultTemplateAlias").Value;
            if(defaultTemplate.Kind != TypedConstantKind.Error
                && defaultTemplate.Value is string defaultAlias
                && !templateAliases.Contains(defaultAlias)
                && !allowedTemplates.Any(item => string.Equals(item.Alias, defaultAlias, StringComparison.OrdinalIgnoreCase))) {
                context.ReportDiagnostic(Diagnostic.Create(
                    _unknownTemplate,
                    GetNamedArgumentSyntax(templateAttribute, "DefaultTemplateAlias")?.Expression.GetLocation()
                        ?? definition.Locations.FirstOrDefault(),
                    defaultAlias,
                    definition.Name));
            }
        }
    }

    /// <summary>
    /// Returns the resolved strings of a named string array argument with the location of each element. Elements
    /// that are not constants in this compilation (such as a generated <c>ModelTypeAlias</c>) are skipped; they
    /// refer to code-first definitions or are reported elsewhere.
    /// </summary>
    private static IReadOnlyList<(string Alias, Location? Location)> GetConstantStrings(AttributeData attribute, string name) {
        var value = attribute.NamedArguments.FirstOrDefault(argument => argument.Key == name).Value;
        if(value.Kind != TypedConstantKind.Array || value.IsNull) {
            return [];
        }

        var elements = GetNamedArgumentSyntax(attribute, name)?.Expression is { } expression
            ? GetArrayElements(expression)
            : null;
        var result = new List<(string, Location?)>();
        for(var index = 0; index < value.Values.Length; index++) {
            var item = value.Values[index];
            if(item.Kind == TypedConstantKind.Error || item.Value is not string alias) {
                continue;
            }

            var location = elements is not null && elements.Count == value.Values.Length
                ? elements[index].GetLocation()
                : GetNamedArgumentSyntax(attribute, name)?.Expression.GetLocation();
            result.Add((alias, location));
        }

        return result;
    }

    private static AttributeArgumentSyntax? GetNamedArgumentSyntax(AttributeData attribute, string name) =>
        (attribute.ApplicationSyntaxReference?.GetSyntax() as AttributeSyntax)?.ArgumentList?.Arguments
            .FirstOrDefault(argument => argument.NameEquals?.Name.Identifier.ValueText == name);

    private static IReadOnlyList<SyntaxNode>? GetArrayElements(ExpressionSyntax expression) {
        while(expression is ParenthesizedExpressionSyntax parenthesized) {
            expression = parenthesized.Expression;
        }

        return expression switch {
            ArrayCreationExpressionSyntax { Initializer: { } initializer } => initializer.Expressions.ToArray<SyntaxNode>(),
            ImplicitArrayCreationExpressionSyntax array => array.Initializer.Expressions.ToArray<SyntaxNode>(),
            CollectionExpressionSyntax collection => collection.Elements.ToArray<SyntaxNode>(),
            _ => null,
        };
    }
}
