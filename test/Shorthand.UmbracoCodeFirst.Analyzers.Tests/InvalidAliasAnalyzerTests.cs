using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.InvalidAliasAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class InvalidAliasAnalyzerTests : AnalyzerTestBase {
    [Theory]
    [InlineData("UCFDocument")]
    [InlineData("UCFMedia")]
    [InlineData("UCFMember")]
    public async Task InvalidAlias_ReportsDiagnosticAsync(string attributeName) {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [[|ATTRIBUTE("Product", Alias = "invalid_alias")|]]
                public partial class Product;
                """.Replace("ATTRIBUTE", attributeName, StringComparison.Ordinal));

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Fact]
    public async Task ValidAliasCharacters_DoNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product", Alias = "product-page.é")]
                public partial class Product;
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Fact]
    public async Task DerivedTabAssigningInvalidAliasInConstructor_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public sealed class SeoTabAttribute : UCFTabAttribute {
                    public SeoTabAttribute() : base("SEO") => Alias = "invalid_alias";
                }
                [UCFDocument("Page")]
                public partial class Page {
                    [[|SeoTab|]]
                    public string Title { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }
}
