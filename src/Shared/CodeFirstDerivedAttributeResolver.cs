using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shorthand.UmbracoCodeFirst;

/// <summary>
/// The values a code-first attribute such as <c>UCFTab</c> receives when it is applied directly or through an
/// attribute derived from it.
/// </summary>
/// <remarks>
/// This file is shared between the Analyzers and SourceGenerators projects via linked compilation.
/// </remarks>
internal sealed class ResolvedAttributeArguments {
    private static readonly IReadOnlyDictionary<string, object?> _empty =
        new Dictionary<string, object?>(StringComparer.Ordinal);

    private ResolvedAttributeArguments(
            IReadOnlyDictionary<string, object?> arguments,
            IReadOnlyDictionary<string, object?> assignments,
            string? failure) {
        Arguments = arguments;
        Assignments = assignments;
        Failure = failure;
    }

    /// <summary>The base attribute's constructor arguments, by parameter name.</summary>
    public IReadOnlyDictionary<string, object?> Arguments { get; }

    /// <summary>Constant property assignments in derived constructor bodies, such as <c>Alias = "seo"</c>.</summary>
    public IReadOnlyDictionary<string, object?> Assignments { get; }

    /// <summary>Why the arguments could not be read, or <see langword="null"/> when they were.</summary>
    public string? Failure { get; }

    public static ResolvedAttributeArguments Success(
            IReadOnlyDictionary<string, object?> arguments,
            IReadOnlyDictionary<string, object?> assignments) =>
        new(arguments, assignments, null);

    public static ResolvedAttributeArguments Failed(string failure) => new(_empty, _empty, failure);
}

/// <summary>
/// Reads the arguments a derived code-first attribute passes to its base attribute, for example
/// <c>class SeoTab(int sortOrder) : UCFTabAttribute("SEO", sortOrder)</c> used as <c>[SeoTab(3)]</c>.
/// </summary>
/// <remarks>
/// Follows the constructor chain from the applied constructor to the base attribute's constructor through primary
/// constructors, <c>: base(...)</c> and <c>: this(...)</c>, over any number of derived levels. Each argument along
/// the way must be a constant or a parameter of the constructor it is passed from; parameters take the values the
/// caller passed. The constructors must be declared in the current compilation, since their source is read.
/// </remarks>
internal static class CodeFirstDerivedAttributeResolver {
    private const int _maxDepth = 32;

    public static ResolvedAttributeArguments Resolve(
            AttributeData attribute,
            Func<INamedTypeSymbol, bool> isBaseAttribute,
            Compilation compilation) {
        if(attribute.AttributeConstructor is not IMethodSymbol constructor) {
            return ResolvedAttributeArguments.Failed("its constructor could not be resolved");
        }

        var values = new Dictionary<IParameterSymbol, object?>(SymbolEqualityComparer.Default);
        for(var index = 0; index < constructor.Parameters.Length && index < attribute.ConstructorArguments.Length; index++) {
            values[constructor.Parameters[index]] = GetValue(attribute.ConstructorArguments[index]);
        }

        var assignments = new Dictionary<string, object?>(StringComparer.Ordinal);
        for(var depth = 0; depth < _maxDepth; depth++) {
            if(isBaseAttribute(constructor.ContainingType)) {
                var arguments = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach(var parameter in constructor.Parameters) {
                    arguments[parameter.Name] = values.TryGetValue(parameter, out var value)
                        ? value
                        : parameter.HasExplicitDefaultValue ? parameter.ExplicitDefaultValue : null;
                }

                return ResolvedAttributeArguments.Success(arguments, assignments);
            }

            var syntax = constructor.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax();
            if(syntax is null) {
                return ResolvedAttributeArguments.Failed(constructor.ContainingType.DeclaringSyntaxReferences.Length == 0
                    ? $"'{constructor.ContainingType.Name}' is declared in a referenced assembly, so its constructor cannot be read; declare the attribute in this project"
                    : $"the constructor of '{constructor.ContainingType.Name}' does not pass arguments to its base attribute");
            }

            var semanticModel = compilation.GetSemanticModel(syntax.SyntaxTree);
            ArgumentListSyntax? argumentList;
            SyntaxNode? initializer;
            switch(syntax) {
                case ConstructorDeclarationSyntax declaration when declaration.Initializer is { } constructorInitializer:
                    CollectAssignments(declaration, semanticModel, values, assignments);
                    argumentList = constructorInitializer.ArgumentList;
                    initializer = constructorInitializer;
                    break;
                case TypeDeclarationSyntax type when type.BaseList?.Types
                        .OfType<PrimaryConstructorBaseTypeSyntax>().FirstOrDefault() is { } baseType:
                    argumentList = baseType.ArgumentList;
                    initializer = baseType;
                    break;
                default:
                    return ResolvedAttributeArguments.Failed(
                        $"the constructor of '{constructor.ContainingType.Name}' does not pass arguments to its base attribute");
            }

            if(semanticModel.GetSymbolInfo(initializer).Symbol is not IMethodSymbol next) {
                return ResolvedAttributeArguments.Failed(
                    $"the base constructor called by '{constructor.ContainingType.Name}' could not be resolved");
            }

            var nextValues = new Dictionary<IParameterSymbol, object?>(SymbolEqualityComparer.Default);
            for(var index = 0; index < argumentList.Arguments.Count; index++) {
                var argument = argumentList.Arguments[index];
                var parameter = argument.NameColon is { } nameColon
                    ? next.Parameters.FirstOrDefault(candidate => candidate.Name == nameColon.Name.Identifier.ValueText)
                    : index < next.Parameters.Length ? next.Parameters[index] : null;
                if(parameter is null) {
                    continue;
                }

                if(!TryEvaluate(argument.Expression, semanticModel, values, out var value)) {
                    return ResolvedAttributeArguments.Failed(
                        $"the argument '{argument.Expression}' passed to the base constructor is not a constant or a constructor parameter");
                }

                nextValues[parameter] = value;
            }

            values = nextValues;
            constructor = next;
        }

        return ResolvedAttributeArguments.Failed("its constructor chain is too deep to read");
    }

    private static object? GetValue(TypedConstant constant) =>
        constant.Kind == TypedConstantKind.Array ? null : constant.Value;

    private static bool TryEvaluate(
            ExpressionSyntax expression,
            SemanticModel semanticModel,
            IReadOnlyDictionary<IParameterSymbol, object?> values,
            out object? value) {
        var constant = semanticModel.GetConstantValue(expression);
        if(constant.HasValue) {
            value = constant.Value;
            return true;
        }

        if(semanticModel.GetSymbolInfo(expression).Symbol is IParameterSymbol parameter
            && values.TryGetValue(parameter, out value)) {
            return true;
        }

        value = null;
        return false;
    }

    // Constructor bodies run after the base constructor, so an assignment in a more derived constructor wins. The
    // chain is walked from the most derived constructor, so a property that already has a value keeps it; within one
    // body the last assignment wins.
    private static void CollectAssignments(
            ConstructorDeclarationSyntax constructor,
            SemanticModel semanticModel,
            IReadOnlyDictionary<IParameterSymbol, object?> values,
            Dictionary<string, object?> assignments) {
        var expressions = constructor.ExpressionBody is { } expressionBody
            ? new[] { expressionBody.Expression }
            : constructor.Body?.Statements
                .OfType<ExpressionStatementSyntax>()
                .Select(static statement => statement.Expression)
                .ToArray() ?? Array.Empty<ExpressionSyntax>();
        var body = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach(var expression in expressions) {
            if(expression is not AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment) {
                continue;
            }

            var target = assignment.Left switch {
                IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member => member.Name.Identifier.ValueText,
                _ => null,
            };
            if(target is not null && TryEvaluate(assignment.Right, semanticModel, values, out var value)) {
                body[target] = value;
            }
        }

        foreach(var assignment in body) {
            if(!assignments.ContainsKey(assignment.Key)) {
                assignments[assignment.Key] = assignment.Value;
            }
        }
    }
}
