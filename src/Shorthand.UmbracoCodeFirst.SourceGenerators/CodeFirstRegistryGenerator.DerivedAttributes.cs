using Microsoft.CodeAnalysis;

#pragma warning disable IDE0055

namespace Shorthand.UmbracoCodeFirst.SourceGenerators;

public sealed partial class CodeFirstRegistryGenerator {
    private static readonly DiagnosticDescriptor _unsupportedDerivedAttribute = new(
        "UCF136",
        "Unsupported derived attribute",
        "'{0}' cannot be read as a code-first {1} attribute: {2}",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF136"));

    private static readonly DiagnosticDescriptor _repeatedPropertyLayoutAttribute = new(
        "UCF137",
        "Repeated tab, group or validation attribute",
        "Property '{0}' has more than one {1} attribute; apply one, directly or through a derived attribute",
        "CodeFirst",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: CodeFirstDiagnosticConstants.HelpLinkUri("UCF137"));

    /// <summary>
    /// Returns the first tab, group or validation attribute on the property, base or derived, and reports UCF137 for
    /// any further one: C# only stops the same attribute class from being repeated.
    /// </summary>
    private static AttributeData? FindSingleAttribute(
            IPropertySymbol property,
            string metadataName,
            string kind,
            SourceProductionContext context) {
        var attributes = property.GetAttributes()
            .Where(attribute => IsDerivedAttribute(attribute, metadataName))
            .ToArray();
        foreach (var repeated in attributes.Skip(1)) {
            context.ReportDiagnostic(Diagnostic.Create(
                _repeatedPropertyLayoutAttribute,
                repeated.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation()
                    ?? property.Locations.FirstOrDefault(),
                property.Name,
                kind));
        }

        return attributes.FirstOrDefault();
    }

    private static ResolvedAttributeArguments? ResolveAttribute(
            AttributeData attribute,
            string metadataName,
            string kind,
            Compilation compilation,
            SourceProductionContext context) {
        var resolved = CodeFirstDerivedAttributeResolver.Resolve(
            attribute,
            type => string.Equals(type.ToDisplayString(), metadataName, StringComparison.Ordinal),
            compilation);
        if (resolved.Failure is null) {
            return resolved;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            _unsupportedDerivedAttribute,
            attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation(),
            attribute.AttributeClass?.Name,
            kind,
            resolved.Failure));
        return null;
    }

    private static ValidationMetadata? GetValidationMetadata(
            IPropertySymbol property,
            Compilation compilation,
            SourceProductionContext context) {
        var attribute = FindSingleAttribute(property, _validationAttributeMetadataName, "validation", context);
        if (attribute is null
            || ResolveAttribute(attribute, _validationAttributeMetadataName, "validation", compilation, context) is not { } resolved
            || !resolved.Arguments.TryGetValue("expression", out var expressionValue)
            || expressionValue is not string expression) {
            return null;
        }

        return new ValidationMetadata(
            expression,
            resolved.Arguments.TryGetValue("message", out var message) ? message as string : null);
    }

    private static GroupMetadata? GetLayoutMetadata(
            IPropertySymbol property,
            string metadataName,
            string kind,
            Compilation compilation,
            SourceProductionContext context) {
        var attribute = FindSingleAttribute(property, metadataName, kind, context);
        if (attribute is null
            || ResolveAttribute(attribute, metadataName, kind, compilation, context) is not { } resolved) {
            return null;
        }

        // Constructors are (name) and (name, sortOrder). A value set in a derived attribute's constructor
        // body overrides the base arguments, and a named argument where the attribute is applied
        // overrides both, matching the order C# runs them in.
        var name = resolved.Arguments.TryGetValue("name", out var nameValue) ? nameValue?.ToString() ?? string.Empty : string.Empty;
        var alias = GetNamedStringArgument(attribute, "Alias") is { Length: > 0 } namedAlias
            ? namedAlias
            : resolved.Assignments.TryGetValue("Alias", out var assignedAlias) && assignedAlias is string { Length: > 0 } bodyAlias
                ? bodyAlias
                : ToAlias(name);
        var sortOrder = attribute.NamedArguments.Any(static argument => argument.Key == "SortOrder")
            ? GetNamedIntArgument(attribute, "SortOrder")
            : resolved.Assignments.TryGetValue("SortOrder", out var assignedSortOrder) && assignedSortOrder is int bodySortOrder
                ? bodySortOrder
                : resolved.Arguments.TryGetValue("sortOrder", out var sortOrderValue) && sortOrderValue is int constructorSortOrder
                    ? constructorSortOrder
                    : 0;
        return new GroupMetadata(alias, name, sortOrder);
    }
}
