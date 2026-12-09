using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shorthand.UmbracoCodeFirst.Attributes;

namespace Shorthand.UmbracoCodeFirst.SourceGenerators.Tests;

public class DataTypeConfigurationCreationTests {
    [Theory]
    [InlineData("public abstract class Settings : UmbracoEditors.TextBox.Configuration;", "typeof(Settings)", "Settings", "is abstract")]
    [InlineData("public class Settings<T> : UmbracoEditors.TextBox.Configuration;", "typeof(Settings<>)", "Settings<>", "is an open generic type")]
    [InlineData("public class Settings(int maxChars) : UmbracoEditors.TextBox.Configuration { public int Max => maxChars; }", "typeof(Settings)", "Settings", "has no public parameterless constructor")]
    [InlineData("public class Settings : UmbracoEditors.TextBox.Configuration { internal Settings() { } }", "typeof(Settings)", "Settings", "has no public parameterless constructor")]
    [InlineData("public class Settings : UmbracoEditors.TextBox.Configuration { public Settings(int maxChars = 80) { } }", "typeof(Settings)", "Settings", "has no public parameterless constructor")]
    public void Generator_UncreatableTypedConfiguration_ReportsUCF137(string configuration, string typeOf, string displayName, string reason) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Shorthand.UmbracoCodeFirst.PropertyEditors;
            {{configuration}}
            [UCFDataType("Heading", typeof(UmbracoEditors.TextBox), {{typeOf}})]
            public partial class HeadingDataType;
            """;

        // Act
        var (diagnostics, registry) = Generate(source);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("UCF137");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Error);
        diagnostic.GetMessage().ShouldBe(
            $"Configuration type '{displayName}' for Data Type 'Heading' {reason}; "
            + "it must be a concrete, closed class with a public parameterless constructor");
        diagnostic.Location.SourceTree.ShouldNotBeNull().GetText(TestContext.Current.CancellationToken)
            .ToString(diagnostic.Location.SourceSpan).ShouldStartWith("UCFDataType(\"Heading\"");
        registry.ShouldNotContain("CodeFirstEditorConfiguration.FromType");
    }

    [Theory]
    [InlineData("public class Settings : UmbracoEditors.TextBox.Configuration;", "typeof(Settings)")]
    [InlineData("public sealed class Settings : UmbracoEditors.TextBox.Configuration { public Settings() { MaxChars = 80; } }", "typeof(Settings)")]
    [InlineData("public class Settings : UmbracoEditors.TextBox.Configuration { public Settings() { } public Settings(int maxChars) { } }", "typeof(Settings)")]
    [InlineData("internal class Settings : UmbracoEditors.TextBox.Configuration;", "typeof(Settings)")]
    [InlineData("public class Settings<T> : UmbracoEditors.TextBox.Configuration;", "typeof(Settings<int>)")]
    public void Generator_CreatableTypedConfiguration_ReportsNothing(string configuration, string typeOf) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Shorthand.UmbracoCodeFirst.PropertyEditors;
            {{configuration}}
            [UCFDataType("Heading", typeof(UmbracoEditors.TextBox), {{typeOf}})]
            public partial class HeadingDataType;
            """;

        // Act
        var (diagnostics, registry) = Generate(source);

        // Assert
        diagnostics.ShouldBeEmpty();
        registry.ShouldContain("CodeFirstEditorConfiguration.FromType(typeof(global::Settings");
    }

    internal static (IReadOnlyList<Diagnostic> Diagnostics, string Registry) Generate(string source) {
        var compilation = CSharpCompilation.Create(
            "DataTypeConfigurationCreationTests",
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
                .Split(Path.PathSeparator)
                .Append(typeof(UCFDataTypeAttribute).Assembly.Location)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => MetadataReference.CreateFromFile(path)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var driver = CSharpGeneratorDriver.Create(new CodeFirstRegistryGenerator().AsSourceGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics, TestContext.Current.CancellationToken);
        output.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(item => item.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        var registry = driver.GetRunResult().Results.Single().GeneratedSources
            .Single(item => item.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        return (diagnostics, registry);
    }
}
