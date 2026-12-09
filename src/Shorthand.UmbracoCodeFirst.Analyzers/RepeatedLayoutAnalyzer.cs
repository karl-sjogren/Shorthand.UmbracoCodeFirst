using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RepeatedLayoutAnalyzer : DiagnosticAnalyzer {
    public override System.Collections.Immutable.ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [CodeFirstDiagnosticDescriptors.DuplicateLayout];

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static compilationContext => {
            var layouts = new ConcurrentBag<AliasOccurrence>();
            compilationContext.RegisterSymbolAction(
                symbolContext => Collect(symbolContext.Symbol, symbolContext.Compilation, layouts),
                SymbolKind.NamedType,
                SymbolKind.Property);
            compilationContext.RegisterCompilationEndAction(endContext => {
                foreach(var group in layouts
                            .GroupBy(layout =>
                                $"{CodeFirstAnalyzerHelpers.GetScopeName(layout)}:{layout.LayoutKind}:{CodeFirstAnalyzerHelpers.GetLayoutIdentity(layout, endContext.Compilation)}")) {
                    var entries = group
                        .OrderBy(static layout => layout.Location?.SourceSpan.Start ?? int.MaxValue)
                        .ToArray();
                    if(entries.Length > 1 && entries[0].LayoutKind is not null) {
                        endContext.ReportDiagnostic(Diagnostic.Create(
                            CodeFirstDiagnosticDescriptors.DuplicateLayout,
                            entries[1].Location,
                            entries[0].LayoutKind,
                            entries[0].Alias));
                    }
                }
            });
        });
    }

    // Repeating a derived attribute is what UCF102 asks for, so only direct UCFTab and UCFGroup uses count.
    private static void Collect(ISymbol symbol, Compilation compilation, ConcurrentBag<AliasOccurrence> layouts) {
        foreach(var attribute in symbol.GetAttributes()) {
            if(CodeFirstAttributeParser.TryGetLayout(attribute, symbol, compilation, out var layout) && !layout.IsDerived) {
                layouts.Add(layout);
            }
        }
    }
}
