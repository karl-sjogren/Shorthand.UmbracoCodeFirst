using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.DeclaredKeyAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class DeclaredKeyAnalyzerTests : AnalyzerTestBase {
    [Fact]
    public async Task UniqueKeys_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFElementType("Card", Key = "3f1c6a2e-8b4d-4e7a-9c5f-1d2e3a4b5c6d")]
                public partial class Card;
                [UCFDataType("Text", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox", Key = "{8A7B6C5D-4E3F-4A1B-9C2D-0E1F2A3B4C5D}")]
                public partial class Text;
                [UCFDocument("Page")]
                public partial class Page;
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task InvalidKey_ReportsDiagnosticAsync(string key) {
        // Arrange
        var source = Source($$"""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Page", Key = {|UCF156:"{{key}}"|})]
                public partial class Page;
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task InvalidDataTypeKey_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDataType("Text", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox", Key = {|UCF156:"text"|})]
                public partial class Text;
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task SameKeyOnTypeAndDataType_ReportsDiagnosticOnBothAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFElementType("Card", Key = {|UCF157:"3f1c6a2e-8b4d-4e7a-9c5f-1d2e3a4b5c6d"|})]
                public partial class Card;
                [UCFDataType("Text", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox", Key = {|UCF157:"3F1C6A2E-8B4D-4E7A-9C5F-1D2E3A4B5C6D"|})]
                public partial class Text;
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task SameKeyOnTwoDocumentTypes_NamesTheOtherTypeAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Page", Key = "3f1c6a2e-8b4d-4e7a-9c5f-1d2e3a4b5c6d")]
                public partial class Page;
                [UCFMedia("Photo", Key = "{3f1c6a2e-8b4d-4e7a-9c5f-1d2e3a4b5c6d}")]
                public partial class Photo;
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticIds.DuplicateKey)
                .WithSpan(2, 28, 2, 66)
                .WithArguments("3f1c6a2e-8b4d-4e7a-9c5f-1d2e3a4b5c6d", "Page", "'Photo'"),
            VerifyCS.Diagnostic(CodeFirstDiagnosticIds.DuplicateKey)
                .WithSpan(4, 26, 4, 66)
                .WithArguments("3f1c6a2e-8b4d-4e7a-9c5f-1d2e3a4b5c6d", "Photo", "'Page'"));
    }
}
