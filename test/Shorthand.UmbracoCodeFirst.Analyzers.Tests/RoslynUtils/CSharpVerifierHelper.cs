// Code from the Visual Studio analyzer project

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils;

internal static class CSharpVerifierHelper {
    /// <summary>
    /// By default, the compiler reports diagnostics for nullable reference types at
    /// <see cref="DiagnosticSeverity.Warning"/>, and the analyzer test framework defaults to only validating
    /// diagnostics at <see cref="DiagnosticSeverity.Error"/>. This map contains all compiler diagnostic IDs
    /// related to nullability mapped to <see cref="ReportDiagnostic.Error"/>, which is then used to enable all
    /// of these warnings for default validation during analyzer and code fix tests.
    /// </summary>
    internal static ImmutableDictionary<string, ReportDiagnostic> NullableWarnings { get; } = GetNullableWarningsFromCompiler();

    /// <summary>
    /// The running runtime's framework assemblies, used as the test compilation's references. The tests declare
    /// their own attribute stubs, so only the shared framework is referenced, not the test's other dependencies.
    /// </summary>
    /// <remarks>
    /// <c>ReferenceAssemblies.Net.Net80</c> downloads its reference pack into <c>%TEMP%\test-packages</c>, a path
    /// the testing library does not let us change. Temp cleanup (such as Storage Sense) deletes the extracted files
    /// there by age but leaves the <c>.nupkg</c> behind, and the next run fails with "The package is missing the
    /// required nuspec file" until the library has re-extracted it.
    /// </remarks>
    internal static ImmutableArray<MetadataReference> RuntimeReferences { get; } = GetRuntimeReferences();

    /// <summary>
    /// Adds <see cref="RuntimeReferences"/> to every project in the test solution, including additional projects
    /// that <c>TestState.AdditionalReferences</c> would not reach.
    /// </summary>
    internal static Solution AddRuntimeReferences(Solution solution) {
        foreach(var projectId in solution.ProjectIds) {
            solution = solution.AddMetadataReferences(projectId, RuntimeReferences);
        }

        return solution;
    }

    private static ImmutableArray<MetadataReference> GetRuntimeReferences() {
        var frameworkDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        return ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => string.Equals(Path.GetDirectoryName(path), frameworkDirectory, StringComparison.OrdinalIgnoreCase))
            .Select(static path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToImmutableArray();
    }

    private static ImmutableDictionary<string, ReportDiagnostic> GetNullableWarningsFromCompiler() {
        string[] args = { "/warnaserror:nullable" };
        var commandLineArguments = CSharpCommandLineParser.Default.Parse(args, baseDirectory: Environment.CurrentDirectory, sdkDirectory: Environment.CurrentDirectory);
        var nullableWarnings = commandLineArguments.CompilationOptions.SpecificDiagnosticOptions;

        // Workaround for https://github.com/dotnet/roslyn/issues/41610
        return nullableWarnings
            .SetItem("CS8632", ReportDiagnostic.Error)
            .SetItem("CS8669", ReportDiagnostic.Error);
    }
}
