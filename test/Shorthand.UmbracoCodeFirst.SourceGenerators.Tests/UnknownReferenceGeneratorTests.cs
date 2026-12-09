using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shorthand.UmbracoCodeFirst.Attributes;

namespace Shorthand.UmbracoCodeFirst.SourceGenerators.Tests;

public class UnknownReferenceGeneratorTests {
    private const string _types = """
        using Shorthand.UmbracoCodeFirst;
        using Shorthand.UmbracoCodeFirst.Attributes;

        [UCFDocument("Article")]
        public partial class Article;

        [UCFElementType("Hero")]
        public partial class Hero;

        [UCFMedia("Gallery")]
        public partial class Gallery;

        [UCFMedia("Photo")]
        public partial class Photo;
        """;

    [Theory]
    [InlineData("""[UCFDocument("Blog", AllowedChildAliases = ["article", "articel"])]""", "articel", "Document Type")]
    [InlineData("""[UCFDocument("Blog", AllowedChildAliases = new[] { "photo" })]""", "photo", "Document Type")]
    [InlineData("""[UCFMedia("Folder", AllowedChildAliases = ["photo", "article"])]""", "article", "Media Type")]
    public void Generator_UnknownAllowedChild_ReportsUCF146(string attribute, string alias, string kind) {
        // Arrange
        var source = $$"""
            {{_types}}

            {{attribute}}
            public partial class Container;
            """;

        // Act
        var (diagnostics, text) = Generate(source);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("UCF146");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diagnostic.GetMessage().ShouldBe(
            $"Allowed child alias '{alias}' on 'Container' matches no code-first {kind} in this project; "
            + $"synchronization fails unless Umbraco already has a {kind} with this alias");
        text.ToString(diagnostic.Location.SourceSpan).ShouldBe($"\"{alias}\"");
    }

    [Theory]
    [InlineData("""[UCFDocument("Blog", AllowedChildAliases = ["Article", "hero", Article.ModelTypeAlias])]""")]
    [InlineData("""[UCFMedia("Folder", AllowedChildAliases = ["gallery", "PHOTO"])]""")]
    [InlineData("""[UCFDocument("Blog")]""")]
    public void Generator_KnownAllowedChildren_ReportsNothing(string attribute) {
        // Arrange
        var source = $$"""
            {{_types}}

            {{attribute}}
            public partial class Container;
            """;

        // Act
        var (diagnostics, _) = Generate(source);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("""AllowedTemplateAliases = ["article", "articel"]""", "articel")]
    [InlineData("AllowedTemplateAliases = [\"artcle\"], DefaultTemplateAlias = \"artcle\"", "artcle")]
    [InlineData("AllowedTemplateAliases = [\"article\"], DefaultTemplateAlias = \"other\"", "other")]
    public void Generator_UnknownTemplate_ReportsUCF147(string arguments, string alias) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;

            [UCFDocument("Article", {{arguments}})]
            public partial class Article;
            """;

        // Act
        var (diagnostics, text) = Generate(source, _articleView);

        // Assert
        var diagnostic = diagnostics.Where(item => item.Id != "UCF119").ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("UCF147");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diagnostic.GetMessage().ShouldBe(
            $"Template alias '{alias}' on 'Article' matches no code-first template in this project; "
            + "synchronization fails unless Umbraco already has a template with this alias");
        text.ToString(diagnostic.Location.SourceSpan).ShouldBe($"\"{alias}\"");
    }

    [Theory]
    [InlineData("AllowedTemplateAliases = [\"article\", \"ARTICLE\"], DefaultTemplateAlias = \"article\"")]
    [InlineData("""AllowedTemplateAliases = [UmbracoTemplates.Article], DefaultTemplateAlias = UmbracoTemplates.Article""")]
    [InlineData("")]
    public void Generator_KnownTemplates_ReportsNothing(string arguments) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst;
            using Shorthand.UmbracoCodeFirst.Attributes;

            [UCFDocument("Article"{{(arguments.Length > 0 ? ", " + arguments : "")}})]
            public partial class Article;
            """;

        // Act
        var (diagnostics, _) = Generate(source, _articleView);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void Generator_TemplateAliasWithoutCodeFirstTemplates_ReportsNothing() {
        // Arrange
        const string source = """
            using Shorthand.UmbracoCodeFirst.Attributes;

            [UCFDocument("Article", AllowedTemplateAliases = ["article"], DefaultTemplateAlias = "article")]
            public partial class Article;
            """;

        // Act
        var (diagnostics, _) = Generate(source);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    private static readonly TemplateGeneratorTests.InMemoryAdditionalText _articleView = new(
        Path.Combine("site", "Views", "article.cshtml"),
        """@attribute [UCFTemplate("Article")]""");

    private static (IReadOnlyList<Diagnostic> Diagnostics, Microsoft.CodeAnalysis.Text.SourceText Text) Generate(
            string source,
            params AdditionalText[] views) {
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken);
        var compilation = CSharpCompilation.Create(
            "UnknownReferenceGeneratorTests",
            [tree],
            ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
                .Split(Path.PathSeparator)
                .Append(typeof(UCFDocumentAttribute).Assembly.Location)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => MetadataReference.CreateFromFile(path)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new CodeFirstRegistryGenerator().AsSourceGenerator()],
            additionalTexts: views,
            optionsProvider: new TemplateGeneratorTests.TestOptionsProvider());
        driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out var diagnostics, TestContext.Current.CancellationToken);
        return (diagnostics, tree.GetText(TestContext.Current.CancellationToken));
    }
}
