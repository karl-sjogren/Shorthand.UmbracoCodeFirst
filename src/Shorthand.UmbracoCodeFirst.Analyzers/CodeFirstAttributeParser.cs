using Microsoft.CodeAnalysis;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

internal static class CodeFirstAttributeParser {
    public static bool TryGetAlias(
            AttributeData attribute,
            ISymbol symbol,
            out AliasOccurrence occurrence) {
        occurrence = null!;
        var attributeName = attribute.AttributeClass?.Name ?? string.Empty;
        var isProperty = CodeFirstAnalyzerHelpers.IsPropertyAttribute(attribute.AttributeClass);
        if(!isProperty && attributeName is not (
            "UCFDocumentAttribute"
            or "UCFElementTypeAttribute"
            or "UCFMediaAttribute"
            or "UCFMemberAttribute"
            or "UCFDataTypeAttribute")) {
            return false;
        }

        var alias = GetDefinitionAlias(attribute);
        if(alias.Length == 0) {
            return false;
        }

        occurrence = new AliasOccurrence(
            alias,
            symbol,
            isProperty
                ? AliasScope.ContainingType
                : attributeName == "UCFDataTypeAttribute"
                    ? AliasScope.DataType
                    : AliasScope.Global,
            attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation()
                ?? symbol.Locations.FirstOrDefault(),
            CodeFirstAnalyzerHelpers.IsValidAlias(alias));
        return true;
    }

    public static bool TryGetLayout(
            AttributeData attribute,
            ISymbol symbol,
            Compilation compilation,
            out AliasOccurrence occurrence) {
        occurrence = null!;
        var baseName = CodeFirstAnalyzerHelpers.FindBaseAttributeName(attribute.AttributeClass, "UCFGroupAttribute", "UCFTabAttribute");
        if(baseName is null) {
            return false;
        }

        // UCFGroup/UCFTab(name) or (name, sortOrder), applied directly or passed on by a derived attribute. A value
        // set in a derived constructor body overrides the base arguments, and a named argument overrides both.
        // A derived attribute that cannot be read is left to the generator, which reports UCF136.
        var resolved = CodeFirstDerivedAttributeResolver.Resolve(
            attribute,
            type => type.Name == baseName,
            compilation);
        if(resolved.Failure is not null
            || !resolved.Arguments.TryGetValue("name", out var nameValue)
            || nameValue is not string name) {
            return false;
        }

        var alias = GetNamedString(attribute, "Alias") is { Length: > 0 } namedAlias
            ? namedAlias
            : resolved.Assignments.TryGetValue("Alias", out var assignedAlias) && assignedAlias is string { Length: > 0 } bodyAlias
                ? bodyAlias
                : CodeFirstAnalyzerHelpers.ToAlias(name);
        var sortOrder = attribute.NamedArguments.FirstOrDefault(static argument => argument.Key == "SortOrder").Value.Value is int namedValue
            ? namedValue
            : resolved.Assignments.TryGetValue("SortOrder", out var assignedSortOrder) && assignedSortOrder is int bodyValue
                ? bodyValue
                : resolved.Arguments.TryGetValue("sortOrder", out var sortOrderValue) && sortOrderValue is int value
                    ? value
                    : 0;

        occurrence = new AliasOccurrence(
            alias,
            symbol,
            AliasScope.ContainingType,
            attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation()
                ?? symbol.Locations.FirstOrDefault(),
            CodeFirstAnalyzerHelpers.IsValidAlias(alias),
            baseName == "UCFGroupAttribute" ? "group" : "tab",
            name,
            sortOrder,
            isDerived: attribute.AttributeClass?.Name != baseName);
        return true;
    }

    public static bool TryGetValidation(
            AttributeData attribute,
            ISymbol symbol,
            Compilation compilation,
            out ValidationOccurrence occurrence) {
        occurrence = null!;
        if(CodeFirstAnalyzerHelpers.FindBaseAttributeName(attribute.AttributeClass, "UCFValidationAttribute") is null
            || symbol.ContainingType is not INamedTypeSymbol containingType) {
            return false;
        }

        var resolved = CodeFirstDerivedAttributeResolver.Resolve(
            attribute,
            static type => type.Name == "UCFValidationAttribute",
            compilation);
        if(resolved.Failure is not null
            || !resolved.Arguments.TryGetValue("expression", out var expressionValue)
            || expressionValue is not string expression) {
            return false;
        }

        var message = resolved.Arguments.TryGetValue("message", out var messageValue)
            ? messageValue?.ToString() ?? string.Empty
            : string.Empty;
        occurrence = new ValidationOccurrence(
            expression,
            message,
            containingType,
            attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation(),
            isDerived: attribute.AttributeClass?.Name != "UCFValidationAttribute");
        return true;
    }

    public static bool TryGetComposition(
            AttributeData attribute,
            INamedTypeSymbol source,
            out CompositionOccurrence occurrence) {
        occurrence = null!;
        if(attribute.AttributeClass?.Name != "UCFCompositeAttribute"
            || attribute.ConstructorArguments.Length == 0
            || attribute.ConstructorArguments[0].Value is not INamedTypeSymbol target) {
            return false;
        }

        occurrence = new CompositionOccurrence(
            source,
            target,
            attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation(),
            CodeFirstAnalyzerHelpers.GetContentKind(source),
            CodeFirstAnalyzerHelpers.GetContentKind(target));
        return true;
    }

    public static bool TryGetDataType(
            AttributeData attribute,
            ISymbol symbol,
            out DataTypeOccurrence occurrence) {
        occurrence = null!;
        if(attribute.AttributeClass?.Name != "UCFDataTypeAttribute") {
            return false;
        }

        // UCFDataType(name, editorAlias, editorUiAlias) or UCFDataType(name, editor[, configurationType]).
        if(attribute.ConstructorArguments.Length < 2) {
            return false;
        }

        var editorArgument = attribute.ConstructorArguments[1];
        var editorAlias = editorArgument.Value as string
            ?? (editorArgument.Value as INamedTypeSymbol)?.GetMembers("Alias")
                .OfType<IFieldSymbol>()
                .FirstOrDefault(static field => field.IsConst)?.ConstantValue as string;
        if(editorAlias is not { Length: > 0 }) {
            return false;
        }

        var alias = GetDefinitionAlias(attribute);
        if(alias.Length == 0) {
            return false;
        }

        occurrence = new DataTypeOccurrence(alias, editorAlias, symbol, attribute);
        return true;
    }

    public static bool TryGetEditorProperty(
            AttributeData attribute,
            IPropertySymbol property,
            out EditorPropertyOccurrence occurrence) {
        occurrence = null!;
        if(!CodeFirstAnalyzerHelpers.IsPropertyAttribute(attribute.AttributeClass)) {
            return false;
        }

        // UCFProperty(name) or UCFProperty(name, dataTypeAlias).
        var dataTypeAlias = attribute.ConstructorArguments.Length > 1
            ? attribute.ConstructorArguments[1].Value as string ?? string.Empty
            : string.Empty;
        var key = attribute.NamedArguments.FirstOrDefault(static argument => argument.Key == "DataTypeKey").Value.Value as string;
        occurrence = new EditorPropertyOccurrence(property, dataTypeAlias, key, attribute);
        return true;
    }

    // Every code-first definition attribute takes its name first; an explicit alias is only ever the named Alias property.
    public static string GetDefinitionAlias(AttributeData attribute) {
        if(attribute.ConstructorArguments.Length == 0
            || attribute.ConstructorArguments[0].Value is not string name) {
            return string.Empty;
        }

        return GetNamedString(attribute, "Alias") is { Length: > 0 } namedAlias
            ? namedAlias
            : CodeFirstAnalyzerHelpers.ToAlias(name);
    }

    private static string? GetNamedString(AttributeData attribute, string name) =>
        attribute.NamedArguments.FirstOrDefault(argument => argument.Key == name).Value.Value as string;
}
