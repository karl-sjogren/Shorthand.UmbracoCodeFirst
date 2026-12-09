using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst;

/// <summary>
/// Resolves the name, alias and sort order of a <c>UCFGroup</c> or <c>UCFTab</c> attribute, including attributes
/// derived from them, the same way the source generator writes them to the registry.
/// </summary>
/// <remarks>
/// This file is shared between the Analyzers and SourceGenerators projects via linked compilation, so the analyzers
/// see exactly the layout values synchronization will see.
/// </remarks>
internal static class CodeFirstLayoutAttributes {
    internal const string GroupAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFGroupAttribute";

    internal const string TabAttributeMetadataName = "Shorthand.UmbracoCodeFirst.Attributes.UCFTabAttribute";

    private static readonly IReadOnlyDictionary<string, object?> _noAssignments =
        new Dictionary<string, object?>(StringComparer.Ordinal);

    /// <summary>
    /// Returns <c>"group"</c> or <c>"tab"</c> when the attribute is <c>UCFGroup</c>, <c>UCFTab</c> or derives from one of
    /// them, otherwise <see langword="null"/>.
    /// </summary>
    internal static string? GetLayoutKind(AttributeData attribute) {
        for(var type = attribute.AttributeClass; type is not null; type = type.BaseType) {
            switch(type.ToDisplayString()) {
                case GroupAttributeMetadataName:
                    return "group";
                case TabAttributeMetadataName:
                    return "tab";
            }
        }

        return null;
    }

    /// <summary>
    /// Resolves the layout values of a layout attribute, or returns <see langword="null"/> when its name cannot be
    /// read. Constructors are <c>(name)</c> and <c>(name, sortOrder)</c>. A value set in a derived attribute's
    /// constructor body overrides the base arguments, and a named argument where the attribute is applied overrides
    /// both, matching the order C# runs them in.
    /// </summary>
    internal static LayoutValues? Resolve(AttributeData attribute, Compilation compilation, Func<string, string> toAlias) {
        IReadOnlyList<object?> constructorArguments = attribute.ConstructorArguments
            .Select(static argument => argument.Value)
            .ToArray();
        var assignments = _noAssignments;
        if(constructorArguments.Count == 0) {
            (constructorArguments, assignments) = GetBaseConstructorValues(attribute, compilation);
        }

        if(constructorArguments.Count == 0 || constructorArguments[0] is not string name) {
            return null;
        }

        var namedAlias = attribute.NamedArguments.FirstOrDefault(static argument => argument.Key == "Alias").Value.Value as string;
        var alias = namedAlias is { Length: > 0 }
            ? namedAlias
            : assignments.TryGetValue("Alias", out var assignedAlias) && assignedAlias is string { Length: > 0 } bodyAlias
                ? bodyAlias
                : toAlias(name);
        var namedSortOrder = attribute.NamedArguments.FirstOrDefault(static argument => argument.Key == "SortOrder");
        var sortOrder = namedSortOrder.Key is not null
            ? namedSortOrder.Value.Value as int? ?? 0
            : assignments.TryGetValue("SortOrder", out var assignedSortOrder) && assignedSortOrder is int bodySortOrder
                ? bodySortOrder
                : constructorArguments.Count > 1 && constructorArguments[1] is int constructorSortOrder
                    ? constructorSortOrder
                    : 0;
        return new LayoutValues(alias, name, sortOrder);
    }

    /// <summary>
    /// Reads what a derived attribute passes to its base constructor, plus constant property assignments in its
    /// constructor body, e.g. <c>public PricingGroupAttribute() : base("Pricing", 1) => Alias = "pricing";</c>.
    /// </summary>
    internal static (IReadOnlyList<object?> Arguments, IReadOnlyDictionary<string, object?> Assignments) GetBaseConstructorValues(
            AttributeData attribute,
            Compilation compilation) {
        if(attribute.AttributeClass is null) {
            return (Array.Empty<object?>(), _noAssignments);
        }

        foreach(var syntaxReference in attribute.AttributeClass.DeclaringSyntaxReferences) {
            if(syntaxReference.GetSyntax() is not ClassDeclarationSyntax classDeclaration) {
                continue;
            }

            var semanticModel = compilation.GetSemanticModel(classDeclaration.SyntaxTree);
            var primaryConstructorArguments = classDeclaration.BaseList?
                .Types
                .SelectMany(static baseType => baseType.ChildNodes().OfType<ArgumentListSyntax>())
                .FirstOrDefault();
            if(primaryConstructorArguments is not null) {
                return (GetConstantArguments(primaryConstructorArguments, semanticModel), _noAssignments);
            }

            var constructor = classDeclaration.Members
                .OfType<ConstructorDeclarationSyntax>()
                .FirstOrDefault(static candidate => candidate.Initializer?.Kind() == SyntaxKind.BaseConstructorInitializer);
            if(constructor?.Initializer is not ConstructorInitializerSyntax initializer) {
                continue;
            }

            return (
                GetConstantArguments(initializer.ArgumentList, semanticModel),
                GetConstantAssignments(constructor, semanticModel));
        }

        return (Array.Empty<object?>(), _noAssignments);
    }

    private static IReadOnlyList<object?> GetConstantArguments(ArgumentListSyntax arguments, SemanticModel semanticModel) =>
        arguments.Arguments
            .Select(argument => semanticModel.GetConstantValue(argument.Expression))
            .Where(static value => value.HasValue)
            .Select(static value => value.Value)
            .ToArray();

    private static IReadOnlyDictionary<string, object?> GetConstantAssignments(
            ConstructorDeclarationSyntax constructor,
            SemanticModel semanticModel) {
        var expressions = constructor.ExpressionBody is { } expressionBody
            ? new[] { expressionBody.Expression }
            : constructor.Body?.Statements
                .OfType<ExpressionStatementSyntax>()
                .Select(static statement => statement.Expression)
                .ToArray() ?? Array.Empty<ExpressionSyntax>();
        var assignments = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach(var expression in expressions) {
            if(expression is not AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment) {
                continue;
            }

            var target = assignment.Left switch {
                IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member => member.Name.Identifier.ValueText,
                _ => null,
            };
            var value = semanticModel.GetConstantValue(assignment.Right);
            if(target is not null && value.HasValue) {
                assignments[target] = value.Value;
            }
        }

        return assignments;
    }

    internal sealed class LayoutValues(string alias, string name, int sortOrder) {
        public string Alias { get; } = alias;

        public string Name { get; } = name;

        public int SortOrder { get; } = sortOrder;
    }
}
