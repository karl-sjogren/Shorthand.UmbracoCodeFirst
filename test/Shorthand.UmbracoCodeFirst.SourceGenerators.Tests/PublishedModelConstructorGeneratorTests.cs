using Microsoft.CodeAnalysis;

namespace Shorthand.UmbracoCodeFirst.SourceGenerators.Tests;

public class PublishedModelConstructorGeneratorTests {
    public static TheoryData<string, string, string> InvalidConstructors => new() {
        {
            "[UCFDocument(\"Bad thing\")]",
            "public Bad(IPublishedContent content, IPublishedValueFallback publishedValueFallback) : base(content, publishedValueFallback) { }",
            "declares a constructor with the same parameters as the generated one"
        },
        {
            "[UCFElementType(\"Bad thing\")]",
            "public Bad(IPublishedElement content, IPublishedValueFallback publishedValueFallback) : base(content, publishedValueFallback) { }",
            "declares a constructor with the same parameters as the generated one"
        },
        {
            "[UCFDocument(\"Bad thing\")]",
            "public Bad(IPublishedElement content, IPublishedValueFallback publishedValueFallback) : this((IPublishedContent)content, publishedValueFallback) { }",
            "declares a second public constructor that takes an IPublishedElement and an IPublishedValueFallback"
        },
        {
            "[UCFElementType(\"Bad thing\")]",
            "public Bad(IPublishedContent content, IPublishedValueFallback publishedValueFallback) : this((IPublishedElement)content, publishedValueFallback) { }",
            "declares a second public constructor that takes an IPublishedElement and an IPublishedValueFallback"
        },
        {
            "[UCFDocument(\"Bad thing\")]",
            "public Bad() { }",
            "declares a constructor that does not chain to the generated one"
        },
        {
            "[UCFElementType(\"Bad thing\")]",
            "public Bad(IPublishedElement content, IPublishedValueFallback publishedValueFallback, string extra) : base(content, publishedValueFallback) { }",
            "declares a constructor that does not chain to the generated one"
        },
    };

    [Theory]
    [MemberData(nameof(InvalidConstructors))]
    public void Generator_UnsupportedPublishedModelConstructor_ReportsUCF136(string attribute, string constructor, string reason) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Umbraco.Cms.Core.Models.PublishedContent;
            namespace Example {
                {{attribute}}
                public partial class Bad {
                    {{constructor}}
                }
            }
            """;

        // Act
        var (result, _) = DeclarationShapeGeneratorTests.Generate(source);

        // Assert
        var diagnostic = result.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("UCF136");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Error);
        diagnostic.GetMessage().ShouldStartWith($"'Example.Bad' {reason}");
        diagnostic.Location.SourceTree!.GetText(TestContext.Current.CancellationToken)
            .ToString(diagnostic.Location.SourceSpan).ShouldBe("Bad");
        result.GeneratedSources.ShouldContain(item => item.HintName.EndsWith("Bad.PublishedModel.g.cs", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("[UCFDocument(\"Bad thing\")]", "Bad(IPublishedContent, IPublishedValueFallback)")]
    [InlineData("[UCFElementType(\"Bad thing\")]", "Bad(IPublishedElement, IPublishedValueFallback)")]
    public void Generator_PrimaryConstructorOnPublishedModel_ReportsUCF136OnParameterList(string attribute, string generatedSignature) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            namespace Example {
                {{attribute}}
                public partial class Bad(string name);
            }
            """;

        // Act
        var (result, _) = DeclarationShapeGeneratorTests.Generate(source);

        // Assert
        var diagnostic = result.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("UCF136");
        diagnostic.GetMessage().ShouldBe(
            $"'Example.Bad' declares a primary constructor; the source generator declares the published model constructor '{generatedSignature}', "
            + "so any other constructor must chain to it with ': this(content, publishedValueFallback)'");
        diagnostic.Location.SourceTree!.GetText(TestContext.Current.CancellationToken)
            .ToString(diagnostic.Location.SourceSpan).ShouldBe("(string name)");
    }

    [Theory]
    [InlineData("[UCFDocument(\"Good thing\")]", "public Good(IPublishedContent content, IPublishedValueFallback publishedValueFallback, string extra) : this(content, publishedValueFallback) { }")]
    [InlineData("[UCFElementType(\"Good thing\")]", "public Good(IPublishedElement content, IPublishedValueFallback publishedValueFallback, string extra) : this(content, publishedValueFallback) { }")]
    [InlineData("[UCFDocument(\"Good thing\")]", "internal Good(IPublishedElement content, IPublishedValueFallback publishedValueFallback) : this((IPublishedContent)content, publishedValueFallback) { }")]
    [InlineData("[UCFDocument(\"Good thing\")]", "static Good() { }")]
    [InlineData("[UCFMedia(\"Good thing\")]", "public Good(string name) { }")]
    [InlineData("[UCFMember(\"Good thing\")]", "public Good(string name) { }")]
    [InlineData("[UCFDataType(\"Good thing\", \"Umbraco.TextBox\", \"Umb.PropertyEditorUi.TextBox\")]", "public Good(string name) { }")]
    public void Generator_SupportedConstructor_ReportsNothing(string attribute, string constructor) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Umbraco.Cms.Core.Models.PublishedContent;
            namespace Example {
                {{attribute}}
                public partial class Good {
                    {{constructor}}
                }
            }
            """;

        // Act
        var (result, output) = DeclarationShapeGeneratorTests.Generate(source);

        // Assert
        result.Diagnostics.ShouldBeEmpty();
        output.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(item => item.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
    }
}
