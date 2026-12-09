using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using static Shorthand.UmbracoCodeFirst.SourceGenerators.Tests.TemplateGeneratorTests;

namespace Shorthand.UmbracoCodeFirst.SourceGenerators.Tests;

public class TemplateLayoutGeneratorTests {
    [Theory]
    [InlineData("Layout = \"BaseLayout.cshtml\";", "BaseLayout")]
    [InlineData("Layout = \"Shared/Layout.cshtml\";", "Shared_Layout")]
    public void GenerateRegistry_LayoutIsNotCodeFirstTemplate_ReportsUCF148(string layout, string alias) {
        // Arrange
        var article = View("article.cshtml", "Article", layout);
        var unmarkedLayout = new InMemoryAdditionalText(Path.Combine("site", "Views", "BaseLayout.cshtml"), "<html>@RenderBody()</html>");

        // Act
        var diagnostics = Run(article, unmarkedLayout);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("UCF148");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Warning);
        diagnostic.GetMessage().ShouldBe(
            $"The layout '{alias}' of template 'article' is not a code-first template in this project; "
            + "synchronization fails unless Umbraco already has a template with this alias");
        diagnostic.Location.GetLineSpan().StartLinePosition.Line.ShouldBe(2);
        diagnostic.Location.GetLineSpan().Path.ShouldEndWith("article.cshtml");
    }

    [Theory]
    [InlineData("Layout = \"master.cshtml\";")]
    [InlineData("Layout = \"Master\";")]
    [InlineData("Layout = null;")]
    [InlineData("")]
    public void GenerateRegistry_LayoutIsCodeFirstTemplate_ReportsNothing(string layout) {
        // Arrange
        var article = View("article.cshtml", "Article", layout);
        var master = View("master.cshtml", "Master", "Layout = null;");

        // Act
        var diagnostics = Run(article, master);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void GenerateRegistry_LayoutCycle_ReportsUCF149OnEveryTemplateInCycle() {
        // Arrange
        var first = View("first.cshtml", "First", "Layout = \"second.cshtml\";");
        var second = View("second.cshtml", "Second", "Layout = \"third.cshtml\";");
        var third = View("third.cshtml", "Third", "Layout = \"first.cshtml\";");
        var page = View("page.cshtml", "Page", "Layout = \"first.cshtml\";");

        // Act
        var diagnostics = Run(first, second, third, page);

        // Assert
        diagnostics.ShouldAllBe(diagnostic => diagnostic.Id == "UCF149" && diagnostic.Severity == DiagnosticSeverity.Error);
        diagnostics.Select(diagnostic => diagnostic.GetMessage()).OrderBy(message => message, StringComparer.Ordinal).ShouldBe([
            "Template 'first' is part of a layout cycle (first -> second -> third -> first); Umbraco cannot save templates whose layouts refer back to themselves",
            "Template 'second' is part of a layout cycle (second -> third -> first -> second); Umbraco cannot save templates whose layouts refer back to themselves",
            "Template 'third' is part of a layout cycle (third -> first -> second -> third); Umbraco cannot save templates whose layouts refer back to themselves",
        ]);
    }

    [Fact]
    public void GenerateRegistry_TemplateUsesItselfAsLayout_ReportsUCF149() {
        // Arrange
        var page = View("page.cshtml", "Page", "Layout = \"page.cshtml\";");

        // Act
        var diagnostics = Run(page);

        // Assert
        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldBe(
            "Template 'page' is part of a layout cycle (page -> page); Umbraco cannot save templates whose layouts refer back to themselves");
    }

    private static InMemoryAdditionalText View(string fileName, string name, string layout) =>
        new(Path.Combine("site", "Views", fileName), $$"""
            @attribute [UCFTemplate("{{name}}")]
            @{
                {{layout}}
            }
            <main>@RenderBody()</main>
            """);

    private static IReadOnlyList<Diagnostic> Run(params AdditionalText[] views) {
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new CodeFirstRegistryGenerator().AsSourceGenerator()], additionalTexts: views,
            optionsProvider: new TestOptionsProvider());
        var compilation = CSharpCompilation.Create("Templates",
            [CSharpSyntaxTree.ParseText("public class Example { }", cancellationToken: TestContext.Current.CancellationToken)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        return driver.RunGenerators(compilation, TestContext.Current.CancellationToken).GetRunResult().Results.Single().Diagnostics;
    }
}
