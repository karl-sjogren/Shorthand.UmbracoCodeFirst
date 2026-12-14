using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PropertySortOrderAnalyzer : DiagnosticAnalyzer {
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [CodeFirstDiagnosticDescriptors.DuplicatePropertySortOrder, CodeFirstDiagnosticDescriptors.PropertySortOrderMismatch];

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
    }

    private static void AnalyzeType(SymbolAnalysisContext context) {
        var type = (INamedTypeSymbol)context.Symbol;
        if(CodeFirstAnalyzerHelpers.GetContentKind(type) is null) {
            return;
        }

        foreach(var group in PropertySortOrderHelpers.GetCheckedGroups(type, context.Compilation, context.CancellationToken)) {
            ReportDuplicates(context, group);
            ReportMismatch(context, group);
        }
    }

    private static void ReportDuplicates(SymbolAnalysisContext context, PropertySortOrderGroup group) {
        foreach(var duplicates in group.Entries.GroupBy(static entry => entry.SortOrder)) {
            var entries = duplicates.ToArray();
            if(entries.Length < 2) {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                CodeFirstDiagnosticDescriptors.DuplicatePropertySortOrder,
                PropertySortOrderHelpers.GetLocation(entries[1]),
                entries[0].Property.Name,
                entries[1].Property.Name,
                group.Description,
                entries[0].SortOrder));
        }
    }

    // Declaration order across partial files is not defined, so only groups declared in one file are compared.
    private static void ReportMismatch(SymbolAnalysisContext context, PropertySortOrderGroup group) {
        if(!group.IsInSingleFile) {
            return;
        }

        var highest = group.Entries[0];
        foreach(var entry in group.Entries.Skip(1)) {
            if(entry.SortOrder < highest.SortOrder) {
                context.ReportDiagnostic(Diagnostic.Create(
                    CodeFirstDiagnosticDescriptors.PropertySortOrderMismatch,
                    PropertySortOrderHelpers.GetLocation(entry),
                    entry.Property.Name,
                    entry.SortOrder,
                    highest.Property.Name,
                    highest.SortOrder));
                return;
            }

            highest = entry;
        }
    }
}
