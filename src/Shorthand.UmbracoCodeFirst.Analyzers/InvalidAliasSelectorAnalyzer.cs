using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>
/// Reports a <c>CodeFirstHelper&lt;T&gt;.Alias</c> or <c>CodeFirstCollectionConfiguration&lt;T&gt;.Alias</c> selector that
/// the helper rejects at runtime: the lambda must select a property of its parameter directly (only widening
/// reference, boxing and nullable conversions are allowed around it), and the property must be marked with
/// <c>UCFProperty</c> or be generated from a composition.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InvalidAliasSelectorAnalyzer : DiagnosticAnalyzer {
    private const string _metadataNamespace = "Shorthand.UmbracoCodeFirst.Metadata";

    private const string _implementPropertyTypeAttribute = "Umbraco.Cms.Infrastructure.ModelsBuilder.ImplementPropertyTypeAttribute";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [CodeFirstDiagnosticDescriptors.InvalidAliasSelector];

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context) {
        var invocation = (IInvocationOperation)context.Operation;
        if(invocation.TargetMethod is not { Name: "Alias", Parameters.Length: 1 } method
            || method.ContainingType is not { Name: "CodeFirstHelper" or "CodeFirstCollectionConfiguration", IsGenericType: true } type
            || type.ContainingNamespace?.ToDisplayString() != _metadataNamespace
            || GetLambda(invocation.Arguments[0].Value) is not { } lambda
            || GetReturnedValue(lambda) is not { } selected) {
            return;
        }

        var problem = GetProblem(selected, lambda.Symbol.Parameters.FirstOrDefault());
        if(problem is null) {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            CodeFirstDiagnosticDescriptors.InvalidAliasSelector,
            selected.Syntax.GetLocation(),
            selected.Syntax.ToString(),
            problem));
    }

    private static string? GetProblem(IOperation selected, IParameterSymbol? parameter) {
        var value = selected;
        while(value is IConversionOperation conversion && IsAcceptedConversion(conversion)) {
            value = conversion.Operand;
        }

        if(value is IConversionOperation) {
            return "converts the property to another type";
        }

        if(value is not IPropertyReferenceOperation { Property: var property } reference
            || reference.Instance is not IParameterReferenceOperation instance
            || !SymbolEqualityComparer.Default.Equals(instance.Parameter, parameter)) {
            return "is not a property of the lambda parameter";
        }

        if(property.IsIndexer) {
            return "is an indexer";
        }

        return property.GetAttributes().Any(static attribute =>
                CodeFirstAnalyzerHelpers.IsPropertyAttribute(attribute.AttributeClass)
                || attribute.AttributeClass?.ToDisplayString() == _implementPropertyTypeAttribute)
            ? null
            : $"selects '{property.Name}', which is not marked with UCFProperty or generated from a composition";
    }

    // Mirrors the runtime: a conversion is skipped only when the target type is assignable from the operand type or is
    // its nullable form, so boxing to object is accepted but (long)count is not.
    private static bool IsAcceptedConversion(IConversionOperation conversion) {
        var kind = conversion.Conversion;
        return kind.IsIdentity
            || (conversion.Operand.Type is { IsValueType: true } && conversion.Type is { IsReferenceType: true } && !kind.IsUserDefined)
            || (kind.IsReference && kind.IsImplicit)
            || (kind.IsNullable && kind.IsImplicit
                && conversion.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
                && SymbolEqualityComparer.Default.Equals(nullable.TypeArguments[0], conversion.Operand.Type));
    }

    private static IAnonymousFunctionOperation? GetLambda(IOperation value) {
        while(true) {
            switch(value) {
                case IAnonymousFunctionOperation lambda:
                    return lambda;
                case IDelegateCreationOperation creation:
                    value = creation.Target;
                    break;
                case IConversionOperation conversion:
                    value = conversion.Operand;
                    break;
                default:
                    return null;
            }
        }
    }

    private static IOperation? GetReturnedValue(IAnonymousFunctionOperation lambda) =>
        lambda.Body.Operations.Length == 1 && lambda.Body.Operations[0] is IReturnOperation { ReturnedValue: { } returned }
            ? returned
            : null;
}
