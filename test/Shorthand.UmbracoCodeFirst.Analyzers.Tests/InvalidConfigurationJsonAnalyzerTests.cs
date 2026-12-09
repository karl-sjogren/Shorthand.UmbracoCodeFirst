using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.InvalidConfigurationJsonAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class InvalidConfigurationJsonAnalyzerTests : AnalyzerTestBase {
    [Theory]
    [InlineData("{maxChars: 50}")]
    [InlineData("{\"maxChars\": 50,}")]
    [InlineData("{\"maxChars\": 50 /* chars */}")]
    [InlineData("{\"maxChars\": 50")]
    public void GetProblem_MalformedJson_ReportsInvalidJson(string json) {
        // Act
        var problem = InvalidConfigurationJsonAnalyzer.GetProblem(json);

        // Assert
        problem.ShouldNotBeNull().ShouldStartWith("is not valid JSON: ");
    }

    [Theory]
    [InlineData("[]", "array")]
    [InlineData("null", "null")]
    [InlineData("\"text\"", "string")]
    [InlineData("42", "number")]
    public void GetProblem_NonObjectRoot_ReportsRootKind(string json, string kind) {
        // Act
        var problem = InvalidConfigurationJsonAnalyzer.GetProblem(json);

        // Assert
        problem.ShouldBe($"has a JSON {kind} as its root instead of an object");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{}")]
    [InlineData("{\"maxChars\": 50, \"nested\": {\"items\": [1, 2]}}")]
    public void GetProblem_ObjectOrBlank_ReturnsNull(string json) {
        // Act
        var problem = InvalidConfigurationJsonAnalyzer.GetProblem(json);

        // Assert
        problem.ShouldBeNull();
    }

    [Fact]
    public async Task UCFDataType_InvalidConfigurationJson_ReportsDiagnosticOnArgumentAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDataType("Heading", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox", ConfigurationJson = {|#0:"[1, 2]"|})]
                public partial class HeadingDataType;
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidConfigurationJson).WithLocation(0)
                .WithArguments("ConfigurationJson", "has a JSON array as its root instead of an object"));
    }

    [Fact]
    public async Task UCFDataType_MalformedConfigurationJsonConstant_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDataType("Heading", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox", ConfigurationJson = {|#0:Settings.Heading|})]
                public partial class HeadingDataType;
                public static class Settings {
                    public const string Heading = "{maxChars: 50}";
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidConfigurationJson).WithLocation(0)
                .WithArguments("ConfigurationJson", InvalidConfigurationJsonAnalyzer.GetProblem("{maxChars: 50}")!));
    }

    [Theory]
    [InlineData("typeof(EditorType), {|#0:typeof(HeadingSettings)|}")]
    [InlineData("typeof(EditorType), ConfigurationType = {|#0:typeof(HeadingSettings)|}")]
    [InlineData("\"Umbraco.TextBox\", \"Umb.PropertyEditorUi.TextBox\", ConfigurationType = {|#0:typeof(HeadingSettings)|}")]
    public async Task UCFDataType_ConfigurationTypeWithInvalidJsonConstant_ReportsDiagnosticOnTypeArgumentAsync(string arguments) {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDataType("Heading", ARGUMENTS)]
                public partial class HeadingDataType;
                public static class EditorType {
                    public const string Alias = "Umbraco.TextBox";
                    public const string UiAlias = "Umb.PropertyEditorUi.TextBox";
                }
                public class HeadingSettings {
                    public const string Json = "null";
                }
                """.Replace("ARGUMENTS", arguments, StringComparison.Ordinal));

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidConfigurationJson).WithLocation(0)
                .WithArguments("The 'Json' constant of 'HeadingSettings'", "has a JSON null as its root instead of an object"));
    }

    [Fact]
    public async Task UCFDataType_InvalidConfigurationJsonWithConfigurationType_DoesNotReportIgnoredJsonAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDataType("Heading", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox",
                    ConfigurationType = typeof(HeadingSettings), ConfigurationJson = "[]")]
                public partial class HeadingDataType;
                public class HeadingSettings {
                    public const int MaxChars = 50;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task UCFDataType_ValidConfigurationJson_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDataType("Heading", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox", ConfigurationJson = "{\"maxChars\": 50}")]
                public partial class HeadingDataType;
                [UCFDataType("Title", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox", ConfigurationType = typeof(TitleSettings))]
                public partial class TitleDataType;
                public class TitleSettings {
                    public const string Json = "{\"maxChars\": 80}";
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }
}
