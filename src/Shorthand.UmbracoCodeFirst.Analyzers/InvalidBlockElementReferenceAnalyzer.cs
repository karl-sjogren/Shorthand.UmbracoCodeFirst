using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>
/// Reports block and block settings references (<c>new CodeFirstBlockType(...)</c> and
/// <c>new CodeFirstElementReference(...)</c>) that synchronization cannot resolve. A reference must identify a
/// code-first Element Type in this project's registry: a type reference must be a <c>UCFElementType</c> class declared
/// in this compilation (UCF141), and an alias must be the alias of one (UCF142).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InvalidBlockElementReferenceAnalyzer : DiagnosticAnalyzer {
    private const string _metadataNamespace = "Shorthand.UmbracoCodeFirst.Metadata";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [CodeFirstDiagnosticDescriptors.InvalidBlockElementType, CodeFirstDiagnosticDescriptors.UnknownBlockElementAlias];

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static compilationContext => {
            var elementAliases = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
            var aliasReferences = new ConcurrentBag<(string Alias, Location Location)>();
            compilationContext.RegisterSymbolAction(symbolContext => {
                foreach(var attribute in symbolContext.Symbol.GetAttributes()) {
                    if(IsElementTypeAttribute(attribute)
                        && CodeFirstAttributeParser.GetDefinitionAlias(attribute) is { Length: > 0 } alias) {
                        elementAliases.TryAdd(alias, 0);
                    }
                }
            }, SymbolKind.NamedType);
            compilationContext.RegisterOperationAction(operationContext => {
                var creation = (IObjectCreationOperation)operationContext.Operation;
                if(creation.Constructor is not { Parameters.Length: 1 } constructor
                    || constructor.ContainingType is not { Name: "CodeFirstBlockType" or "CodeFirstElementReference" } type
                    || type.ContainingNamespace?.ToDisplayString() != _metadataNamespace
                    || creation.Arguments.FirstOrDefault()?.Value is not { } value) {
                    return;
                }

                while(value is IConversionOperation conversion) {
                    value = conversion.Operand;
                }

                if(value is ITypeOfOperation { TypeOperand: INamedTypeSymbol referenced }) {
                    var problem = !referenced.GetAttributes().Any(IsElementTypeAttribute)
                        ? "is not a code-first Element Type (it has no UCFElementType attribute)"
                        : !SymbolEqualityComparer.Default.Equals(referenced.ContainingAssembly, operationContext.Compilation.Assembly)
                            ? "is declared in another assembly, so it is not in this project's registry"
                            : null;
                    if(problem is not null) {
                        operationContext.ReportDiagnostic(Diagnostic.Create(
                            CodeFirstDiagnosticDescriptors.InvalidBlockElementType,
                            value.Syntax.GetLocation(),
                            referenced.ToDisplayString(),
                            problem));
                    }
                } else if(value.ConstantValue is { HasValue: true, Value: string alias }) {
                    aliasReferences.Add((alias, value.Syntax.GetLocation()));
                }
            }, OperationKind.ObjectCreation);
            compilationContext.RegisterCompilationEndAction(endContext => {
                foreach(var (alias, location) in aliasReferences) {
                    if(!elementAliases.ContainsKey(alias)) {
                        endContext.ReportDiagnostic(Diagnostic.Create(
                            CodeFirstDiagnosticDescriptors.UnknownBlockElementAlias,
                            location,
                            alias));
                    }
                }
            });
        });
    }

    private static bool IsElementTypeAttribute(AttributeData attribute) =>
        attribute.AttributeClass is { Name: "UCFElementTypeAttribute" } attributeClass
        && attributeClass.ContainingNamespace?.ToDisplayString() == "Shorthand.UmbracoCodeFirst.Attributes";
}
