using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.InvalidValidationExpressionAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class InvalidValidationExpressionAnalyzerTests : AnalyzerTestBase {
    [Theory]
    [InlineData("[a-z")]
    [InlineData("(abc")]
    [InlineData("a{2,1}")]
    [InlineData("*abc")]
    public void GetProblem_InvalidExpression_ReturnsParserMessage(string expression) {
        // Act
        var problem = InvalidValidationExpressionAnalyzer.GetProblem(expression);

        // Assert
        problem.ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("")]
    [InlineData("^[a-z-]+$")]
    [InlineData(@"^\d{4}-\d{2}-\d{2}$")]
    [InlineData("^(?<user>[^@]+)@example\\.com$")]
    public void GetProblem_ValidExpression_ReturnsNull(string expression) {
        // Act
        var problem = InvalidValidationExpressionAnalyzer.GetProblem(expression);

        // Assert
        problem.ShouldBeNull();
    }

    [Fact]
    public async Task UCFValidation_InvalidExpression_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product", Alias = "product")]
                public partial class Product {
                    private const string Code = "(abc";
                    [UCFProperty("Name", "text", Alias = "name")]
                    [UCFValidation({|#0:"[a-z"|}, "Lowercase only")]
                    public string Name { get; } = null!;
                    [UCFProperty("Code", "text", Alias = "code")]
                    [UCFValidation(message: "Code", expression: {|#1:Code|})]
                    public string ProductCode { get; } = null!;
                    [UCFProperty("SKU", "text", Alias = "sku")]
                    [UCFValidation("^[A-Z]+$")]
                    public string Sku { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            Expected(0, "[a-z", "Name"),
            Expected(1, "(abc", "ProductCode"));
    }

    [Fact]
    public async Task DerivedValidationAttribute_InvalidExpression_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public sealed class SlugAttribute(string message) : UCFValidationAttribute("^[a-z-+$", message);
                public sealed class PatternAttribute(string pattern) : UCFValidationAttribute(pattern);
                [UCFDocument("Product", Alias = "product")]
                public partial class Product {
                    [UCFProperty("Slug", "text", Alias = "slug")]
                    [{|#0:Slug("Slug only")|}]
                    public string Slug { get; } = null!;
                    [UCFProperty("Code", "text", Alias = "code")]
                    [{|#1:Pattern("a{2,1}")|}]
                    public string Code { get; } = null!;
                    [UCFProperty("SKU", "text", Alias = "sku")]
                    [Pattern("^[A-Z]+$")]
                    public string Sku { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            Expected(0, "^[a-z-+$", "Slug"),
            Expected(1, "a{2,1}", "Code"));
    }

    private static Microsoft.CodeAnalysis.Testing.DiagnosticResult Expected(int location, string expression, string property) =>
        VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidValidationExpression)
            .WithLocation(location)
            .WithArguments(expression, property, InvalidValidationExpressionAnalyzer.GetProblem(expression)!);
}
