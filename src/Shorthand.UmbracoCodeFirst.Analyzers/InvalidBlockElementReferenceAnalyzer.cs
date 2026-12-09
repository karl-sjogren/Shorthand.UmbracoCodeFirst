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
/// in this compilation (UCF143), and an alias must be the alias of one (UCF144). The aliases in an element picker's
/// <c>Filter</c> must identify one too; entries that are keys (GUIDs) are not checked.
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
            compilationContext.RegisterOperationAction(operationContext => {
                var assignment = (ISimpleAssignmentOperation)operationContext.Operation;
                if(assignment.Target is not IPropertyReferenceOperation { Property: { Name: "Filter" } property }
                    || !IsElementPickerConfiguration(property.ContainingType)) {
                    return;
                }

                foreach(var (alias, location) in GetFilterAliases(assignment.Value)) {
                    aliasReferences.Add((alias, location));
                }
            }, OperationKind.SimpleAssignment);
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

    private static bool IsElementPickerConfiguration(INamedTypeSymbol? type) =>
        type is { Name: "Configuration", ContainingType.Name: "ElementPicker" }
        && type.ContainingNamespace?.ToDisplayString() == "Shorthand.UmbracoCodeFirst.PropertyEditors";

    /// <summary>
    /// Returns the constant aliases of an element picker filter: the elements of a collection, or the comma-separated
    /// entries of a string, trimmed, without empty entries and keys (GUIDs), the way synchronization reads it.
    /// </summary>
    private static IEnumerable<(string Alias, Location Location)> GetFilterAliases(IOperation value) {
        var values = ConfigurationConstructorReader.GetElements(value)
            ?? [ConfigurationConstructorReader.SkipConversions(value)];
        foreach(var item in values) {
            if(item.ConstantValue is not { HasValue: true, Value: string text }) {
                continue;
            }

            foreach(var entry in text.Split(',')) {
                var alias = entry.Trim();
                if(alias.Length > 0 && !Guid.TryParse(alias, out _)) {
                    yield return (alias, item.Syntax.GetLocation());
                }
            }
        }
    }

    private static bool IsElementTypeAttribute(AttributeData attribute) =>
        attribute.AttributeClass is { Name: "UCFElementTypeAttribute" } attributeClass
        && attributeClass.ContainingNamespace?.ToDisplayString() == "Shorthand.UmbracoCodeFirst.Attributes";
}
