using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>A property of a referenced configuration base class set in a configuration constructor.</summary>
internal sealed class ConfigurationAssignment {
    public IPropertySymbol Property { get; }

    public IOperation Value { get; }

    public Location Location { get; }

    public ConfigurationAssignment(IPropertySymbol property, IOperation value, Location location) {
        Property = property;
        Value = value;
        Location = location;
    }
}

/// <summary>
/// Reads the values a configuration class (such as a <c>CodeFirstCollectionConfiguration</c> or a typed block editor
/// configuration) gives the properties of its referenced base class in its parameterless constructor, so analyzers
/// can check them the way the runtime does after creating the instance.
/// </summary>
/// <remarks>
/// Only straight-line code is understood: constructor bodies made of assignments to properties declared in a
/// referenced assembly (<c>Columns = [...]</c> or <c>this.PageSize = 20</c>), run from the base-most class in this
/// compilation to the class itself. Anything else, such as a call, a condition, a local variable, an assignment to
/// one of the class's own members, or a base constructor with arguments, makes the reader give up and return
/// <see langword="null"/>, so a rule never reports a value it did not resolve.
/// </remarks>
internal static class ConfigurationConstructorReader {
    public static IReadOnlyList<ConfigurationAssignment>? Read(
            INamedTypeSymbol type,
            Compilation compilation,
            CancellationToken cancellationToken) {
        var chain = new List<INamedTypeSymbol>();
        for(var current = type; current is not null
            && SymbolEqualityComparer.Default.Equals(current.ContainingAssembly, compilation.Assembly); current = current.BaseType) {
            chain.Add(current);
        }

        chain.Reverse();
        var assignments = new List<ConfigurationAssignment>();
        foreach(var current in chain) {
            var constructor = current.InstanceConstructors.FirstOrDefault(static candidate => candidate.Parameters.Length == 0);
            if(constructor is null) {
                return null;
            }

            if(constructor.IsImplicitlyDeclared) {
                continue;
            }

            foreach(var reference in constructor.DeclaringSyntaxReferences) {
                var syntax = reference.GetSyntax(cancellationToken);
                if(syntax is TypeDeclarationSyntax) {
                    // A primary constructor without parameters has no body; base arguments are checked below.
                    if(syntax is TypeDeclarationSyntax { BaseList.Types: var baseTypes }
                        && baseTypes.Any(static baseType => baseType is PrimaryConstructorBaseTypeSyntax { ArgumentList.Arguments.Count: > 0 })) {
                        return null;
                    }

                    continue;
                }

                if(syntax is not ConstructorDeclarationSyntax declaration) {
                    return null;
                }

                var model = compilation.GetSemanticModel(declaration.SyntaxTree);
                if(model.GetOperation(declaration, cancellationToken) is not IConstructorBodyOperation body
                    || !IsPlainBaseCall(body.Initializer, current)) {
                    return null;
                }

                var statements = body.BlockBody?.Operations
                    ?? (body.ExpressionBody is { } expressionBody ? expressionBody.Operations : []);
                foreach(var statement in statements) {
                    if(statement is not IExpressionStatementOperation {
                        Operation: ISimpleAssignmentOperation {
                            Target: IPropertyReferenceOperation { Instance: IInstanceReferenceOperation, Property: var property },
                        } assignment,
                    }
                        || SymbolEqualityComparer.Default.Equals(property.ContainingAssembly, compilation.Assembly)) {
                        return null;
                    }

                    assignments.Add(new ConfigurationAssignment(property.OriginalDefinition, assignment.Value, assignment.Syntax.GetLocation()));
                }
            }
        }

        return assignments;
    }

    /// <summary>Returns the last value assigned to the property with this name, or <see langword="null"/>.</summary>
    public static ConfigurationAssignment? Last(IReadOnlyList<ConfigurationAssignment> assignments, string propertyName) =>
        assignments.LastOrDefault(assignment => assignment.Property.Name == propertyName);

    /// <summary>
    /// Returns the elements of a collection expression or array creation, or <see langword="null"/> for anything else,
    /// including a spread element.
    /// </summary>
    public static IReadOnlyList<IOperation>? GetElements(IOperation value) {
        value = SkipConversions(value);
        IEnumerable<IOperation>? elements = value switch {
            ICollectionExpressionOperation collection => collection.Elements,
            IArrayCreationOperation { Initializer: { } initializer } => initializer.ElementValues,
            _ => null,
        };
        if(elements is null) {
            return null;
        }

        var result = elements.Select(SkipConversions).ToArray();
        return result.Any(static element => element is ISpreadOperation) ? null : result;
    }

    /// <summary>Returns the argument passed for the named constructor parameter of an object creation.</summary>
    public static IOperation? GetArgument(IObjectCreationOperation creation, string parameterName) =>
        creation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == parameterName) is { } argument
            && argument.ArgumentKind != ArgumentKind.DefaultValue
                ? argument.Value
                : null;

    /// <summary>Returns the value given to the named property in an object initializer.</summary>
    public static IOperation? GetInitializedProperty(IObjectCreationOperation creation, string propertyName) =>
        creation.Initializer?.Initializers
            .OfType<ISimpleAssignmentOperation>()
            .LastOrDefault(assignment => assignment.Target is IPropertyReferenceOperation { Property.Name: var name } && name == propertyName)
            ?.Value;

    /// <summary>Returns <see langword="true"/> when the object initializer assigns only plain properties.</summary>
    public static bool HasOnlyPropertyInitializers(IObjectCreationOperation creation) =>
        creation.Initializer is null
        || creation.Initializer.Initializers.All(static initializer =>
            initializer is ISimpleAssignmentOperation { Target: IPropertyReferenceOperation });

    public static IOperation SkipConversions(IOperation value) {
        while(value is IConversionOperation { Conversion.IsUserDefined: false } conversion) {
            value = conversion.Operand;
        }

        return value;
    }

    // An implicit or explicit base() call without arguments; this(...) and base calls with arguments are not followed.
    private static bool IsPlainBaseCall(IOperation? initializer, INamedTypeSymbol type) =>
        initializer switch {
            null => true,
            IExpressionStatementOperation { Operation: IInvocationOperation invocation } =>
                invocation.TargetMethod.MethodKind == MethodKind.Constructor
                && invocation.Arguments.All(static argument => argument.ArgumentKind == ArgumentKind.DefaultValue)
                && !SymbolEqualityComparer.Default.Equals(invocation.TargetMethod.ContainingType, type),
            _ => false,
        };
}
