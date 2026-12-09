using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>
/// Reports a <c>UCFProperty</c> whose Data Type alias matches no <c>UCFDataType</c> in the compilation. Synchronization
/// only resolves an alias to a Data Type that Code First created, so the content type fails to synchronize. Every
/// code-first Data Type is declared in this compilation, because a project that references another registry cannot
/// declare definitions (UCF124).
/// </summary>
/// <remarks>
/// A warning rather than an error: a Data Type Code First created earlier and whose declaration was since removed is
/// still in the database and still resolves.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnknownDataTypeAliasAnalyzer : DiagnosticAnalyzer {
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [CodeFirstDiagnosticDescriptors.UnknownDataTypeAlias];

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static compilationContext => {
            var dataTypeAliases = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
            var properties = new ConcurrentBag<EditorPropertyOccurrence>();
            compilationContext.RegisterSymbolAction(symbolContext => {
                foreach(var attribute in symbolContext.Symbol.GetAttributes()) {
                    if(attribute.AttributeClass?.Name == "UCFDataTypeAttribute"
                        && CodeFirstAttributeParser.GetDefinitionAlias(attribute) is { Length: > 0 } alias) {
                        dataTypeAliases.TryAdd(alias, 0);
                    }
                }
            }, SymbolKind.NamedType);
            compilationContext.RegisterSymbolAction(symbolContext => {
                var property = (IPropertySymbol)symbolContext.Symbol;
                foreach(var attribute in property.GetAttributes()) {
                    if(CodeFirstAttributeParser.TryGetEditorProperty(attribute, property, out var occurrence)) {
                        properties.Add(occurrence);
                    }
                }
            }, SymbolKind.Property);
            compilationContext.RegisterCompilationEndAction(endContext => {
                foreach(var property in properties) {
                    if(property.DataTypeKey is not null
                        || property.DataTypeAlias.Length == 0
                        || dataTypeAliases.ContainsKey(property.DataTypeAlias)) {
                        continue;
                    }

                    endContext.ReportDiagnostic(Diagnostic.Create(
                        CodeFirstDiagnosticDescriptors.UnknownDataTypeAlias,
                        GetDataTypeArgumentLocation(property.Attribute, endContext.CancellationToken)
                            ?? property.Property.Locations.FirstOrDefault(),
                        property.Property.Name,
                        property.DataTypeAlias));
                }
            });
        });
    }

    // UCFProperty(name, dataTypeAlias): the second positional argument, or the one passed as dataTypeAlias:.
    private static Location? GetDataTypeArgumentLocation(AttributeData attribute, CancellationToken cancellationToken) {
        if(attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken) is not AttributeSyntax { ArgumentList: { } argumentList }) {
            return null;
        }

        var argument = argumentList.Arguments.FirstOrDefault(static candidate =>
                candidate.NameColon?.Name.Identifier.ValueText == "dataTypeAlias")
            ?? argumentList.Arguments
                .Where(static candidate => candidate.NameColon is null && candidate.NameEquals is null)
                .ElementAtOrDefault(1);
        return argument?.Expression.GetLocation();
    }
}
