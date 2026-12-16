using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Shorthand.UmbracoCodeFirst.Analyzers;

/// <summary>
/// Reports UCF155 when a Document Type or Element Type declares a member named <c>Writable</c>, which takes the
/// name of the generated writable model so the generator skips it.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class WritableMemberConflictAnalyzer : DiagnosticAnalyzer {
    private const string _writableName = "Writable";

    private const string _generatorName = "Shorthand.UmbracoCodeFirst.SourceGenerators";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [CodeFirstDiagnosticDescriptors.WritableMemberConflict];

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
    }

    private static void AnalyzeType(SymbolAnalysisContext context) {
        var type = (INamedTypeSymbol)context.Symbol;
        if(CodeFirstAnalyzerHelpers.GetContentKind(type) is not ("Document" or "Element")) {
            return;
        }

        foreach(var member in type.GetMembers(_writableName)) {
            // The generator's own nested Writable class lives in the same partial type.
            if(member.IsImplicitlyDeclared || IsGeneratedWritable(member)) {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                CodeFirstDiagnosticDescriptors.WritableMemberConflict,
                member.Locations.FirstOrDefault(static location => location.IsInSource),
                type.Name));
        }
    }

    private static bool IsGeneratedWritable(ISymbol member) =>
        member.GetAttributes().Any(static attribute =>
            attribute.AttributeClass?.Name == "GeneratedCodeAttribute"
            && attribute.ConstructorArguments.FirstOrDefault().Value is _generatorName);
}
