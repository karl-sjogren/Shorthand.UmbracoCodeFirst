using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.RepeatedValidationAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class RepeatedValidationAnalyzerTests : AnalyzerTestBase {
    [Fact]
    public async Task RepeatedValidationConfiguration_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product", Alias = "product")]
                public partial class Product {
                    [UCFProperty("Name", "text", Alias = "name")]
                    [UCFValidation("^[A-Z]+$", "Uppercase only")]
                    public string Name { get; } = null!;
                    [UCFProperty("SKU", "text", Alias = "sku")]
                    [[|UCFValidation("^[A-Z]+$", "Uppercase only")|]]
                    public string Sku { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Fact]
    public async Task RepeatedDerivedValidationWithOwnParameter_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public sealed class UppercaseAttribute(string message) : UCFValidationAttribute("^[A-Z]+$", message);
                [UCFDocument("Product", Alias = "product")]
                public partial class Product {
                    [UCFProperty("Name", "text", Alias = "name")]
                    [Uppercase("Uppercase only")]
                    public string Name { get; } = null!;
                    [UCFProperty("SKU", "text", Alias = "sku")]
                    [Uppercase("Uppercase only")]
                    public string Sku { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }
}
