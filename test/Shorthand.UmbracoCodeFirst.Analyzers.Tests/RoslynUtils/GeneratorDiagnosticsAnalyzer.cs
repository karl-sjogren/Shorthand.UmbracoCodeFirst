using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Shorthand.UmbracoCodeFirst.SourceGenerators;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils;

/// <summary>
/// Runs the code-first source generator on the compilation and re-reports its diagnostics, so code fixes for
/// generator diagnostics can be verified with the regular code-fix test harness. Locations, additional locations
/// and properties are kept, since the code fixes rely on them.
/// </summary>
/// <remarks>
/// Deliberately has no <c>[DiagnosticAnalyzer]</c> attribute: the test harness creates it directly, and the attribute
/// would subject this test assembly to the analyzer-authoring rules (RS1036, RS1038, RS1041). RS1001, which asks for
/// the attribute, is suppressed for that reason; this type is never loaded by a compiler.
/// </remarks>
#pragma warning disable RS1001
public sealed class GeneratorDiagnosticsAnalyzer : DiagnosticAnalyzer {
#pragma warning restore RS1001
    private static readonly ImmutableDictionary<string, DiagnosticDescriptor> _descriptors = new[] {
        CodeFirstDiagnosticIds.InvalidUntypedConfiguration,
        CodeFirstDiagnosticIds.InvalidCollection,
        CodeFirstDiagnosticIds.GeneratedAliasInAttribute,
        CodeFirstDiagnosticIds.PropertyVariesMoreThanType,
        CodeFirstDiagnosticIds.UnsupportedDeclarationClass,
    }.ToImmutableDictionary(
        static id => id,
        static id => new DiagnosticDescriptor(id, id, "{0}", "CodeFirst", DiagnosticSeverity.Error, isEnabledByDefault: true));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [.. _descriptors.Values];

    public override void Initialize(AnalysisContext context) {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationAction(static compilationContext => {
            var parseOptions = compilationContext.Compilation.SyntaxTrees.FirstOrDefault()?.Options as CSharpParseOptions;
            var driver = CSharpGeneratorDriver.Create(
                [new CodeFirstRegistryGenerator().AsSourceGenerator()],
                parseOptions: parseOptions);
            driver.RunGeneratorsAndUpdateCompilation(
                compilationContext.Compilation, out _, out var diagnostics, compilationContext.CancellationToken);
            foreach(var diagnostic in diagnostics) {
                if(_descriptors.TryGetValue(diagnostic.Id, out var descriptor)) {
                    compilationContext.ReportDiagnostic(Diagnostic.Create(
                        descriptor,
                        diagnostic.Location,
                        diagnostic.AdditionalLocations,
                        diagnostic.Properties,
                        diagnostic.GetMessage()));
                }
            }
        });
    }
}
