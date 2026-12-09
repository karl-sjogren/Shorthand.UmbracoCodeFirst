using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.UnknownDataTypeAliasAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class UnknownDataTypeAliasAnalyzerTests : AnalyzerTestBase {
    [Fact]
    public async Task UCFProperty_AliasOfNoDataType_ReportsDiagnosticOnAliasAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDataType("Heading", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox")]
                public partial class HeadingDataType;
                [UCFDocument("Page")]
                public partial class Page {
                    [UCFProperty("Title", {|#0:"textstring"|})]
                    public partial string? Title { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.UnknownDataTypeAlias).WithLocation(0).WithArguments("Title", "textstring"));
    }

    [Fact]
    public async Task UCFProperty_AliasPassedByParameterName_ReportsDiagnosticOnAliasAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Page")]
                public partial class Page {
                    [UCFProperty(dataTypeAlias: {|#0:"headng"|}, name: "Title")]
                    public partial string? Title { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.UnknownDataTypeAlias).WithLocation(0).WithArguments("Title", "headng"));
    }

    [Fact]
    public async Task UCFProperty_AliasDiffersOnlyInCase_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDataType("Heading", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox")]
                public partial class HeadingDataType;
                [UCFDocument("Page")]
                public partial class Page {
                    [UCFProperty("Title", {|#0:"Heading"|})]
                    public partial string? Title { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.UnknownDataTypeAlias).WithLocation(0).WithArguments("Title", "Heading"));
    }

    [Fact]
    public async Task UCFProperty_AliasOfDeclaredDataType_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDataType("Heading", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox")]
                public partial class HeadingDataType;
                [UCFDataType("Body text", "Umbraco.TextArea", "Umb.PropertyEditorUi.TextArea", Alias = "bodyCopy")]
                public partial class BodyDataType;
                [UCFDocument("Page")]
                public partial class Page {
                    [UCFProperty("Title", "heading")]
                    public partial string? Title { get; }

                    [UCFProperty("Body", Aliases.Body)]
                    public partial string? Body { get; }
                }
                public static class Aliases {
                    public const string Body = "bodyCopy";
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task UCFProperty_DataTypeKeyOrNoAlias_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Page")]
                public partial class Page {
                    [UCFProperty("Title", DataTypeKey = "0cc0eba1-9960-42c9-bf9b-60e150b429ae")]
                    public partial string? Title { get; }

                    [UCFProperty("Subtitle")]
                    public partial string? Subtitle { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }
}
