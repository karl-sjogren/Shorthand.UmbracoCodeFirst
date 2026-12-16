using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Shorthand.UmbracoCodeFirst.SourceGenerators.Tests;

public class TemplateGeneratorTests {
    [Fact]
    public void GenerateRegistry_MarkedViewWithoutModels_EmitsTemplate() {
        // Arrange
        var view = new InMemoryAdditionalText(
            Path.Combine("site", "Views", "landingPage.cshtml"),
            """@attribute [Shorthand.UmbracoCodeFirst.Attributes.UCFTemplate("Landing \"Page\"")]""");

        // Act
        var result = RunGenerator(view);

        // Assert
        var registry = result.GeneratedSources.Single(source => source.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        registry.ShouldContainCode("""
            Kind: global::Shorthand.UmbracoCodeFirst.Metadata.CodeFirstDefinitionKind.Template,
            Alias: "landingPage",
            Name: "Landing \"Page\"",
            """);
        var aliases = result.GeneratedSources.Single(source => source.HintName == "UmbracoTemplates.g.cs").SourceText.ToString();
        aliases.ShouldContain("public static class UmbracoTemplates");
        aliases.ShouldContain("/// <summary>Template alias generated from <c>Views\\landingPage.cshtml</c>.</summary>");
        aliases.ShouldContain("public const string LandingPage = \"landingPage\";");
        result.Diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Layout = \"BaseLayout.cshtml\";", "BaseLayout")]
    [InlineData("Layout = \"BaseLayout\";", "BaseLayout")]
    [InlineData("Layout=\"Shared.Master.CSHTML\";", "Shared.Master")]
    public void GenerateRegistry_ViewWithLayout_EmitsTemplateLayoutAlias(string layout, string expected) {
        // Arrange
        var view = new InMemoryAdditionalText(
            Path.Combine("site", "Views", "article.cshtml"),
            $$"""
            @attribute [UCFTemplate("Article")]
            @{
                {{layout}}
            }
            """);

        // Act
        var result = RunGenerator(view);

        // Assert
        var registry = result.GeneratedSources.Single(source => source.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        registry.ShouldContain($"TemplateLayoutAlias: \"{expected}\"");
        // The layout is not a code-first template here.
        result.Diagnostics.ShouldAllBe(static diagnostic => diagnostic.Id == "UCF148");
    }

    [Theory]
    [InlineData("article.cshtml", "Layout = \"Shared/Layout.cshtml\";", "Shared_Layout")]
    [InlineData("article.cshtml", "Layout = \"~/Views/Shared/Layout.cshtml\";", "Shared_Layout")]
    [InlineData("article.cshtml", "Layout = \"/Views/Shared/Layout.CSHTML\";", "Shared_Layout")]
    [InlineData("article.cshtml", "Layout = \"./Shared/../Shared/Layout.cshtml\";", "Shared_Layout")]
    [InlineData("Features/Blog/Post.cshtml", "Layout = \"../Shared/Layout.cshtml\";", "Features_Shared_Layout")]
    [InlineData("Features/Blog/Post.cshtml", "Layout = \"../../Shared/Layout.cshtml\";", "Shared_Layout")]
    [InlineData("Features/Blog/Post.cshtml", "Layout = \"Parts/Layout.cshtml\";", "Features_Blog_Parts_Layout")]
    [InlineData("Features/Blog/Post.cshtml", "Layout = \"~/Views/Shared/Layout.cshtml\";", "Shared_Layout")]
    public void GenerateRegistry_ViewWithLayoutPath_EmitsFlattenedTemplateLayoutAlias(
            string viewPath,
            string layout,
            string expected) {
        // Arrange
        var view = new InMemoryAdditionalText(
            Path.Combine(["site", "Views", .. viewPath.Split('/')]),
            $$"""
            @attribute [UCFTemplate("Article")]
            @{
                {{layout}}
            }
            """);

        // Act
        var result = RunGenerator(view);

        // Assert
        var registry = result.GeneratedSources.Single(source => source.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        registry.ShouldContain($"TemplateLayoutAlias: \"{expected}\"");
        // The layout is not a code-first template here.
        result.Diagnostics.ShouldAllBe(static diagnostic => diagnostic.Id == "UCF148");
    }

    [Fact]
    public void GenerateRegistry_ViewWithLayoutPathInCustomViewsDirectory_EmitsFlattenedTemplateLayoutAlias() {
        // Arrange
        var view = new InMemoryAdditionalText(
            Path.Combine("site", "Templates", "article.cshtml"),
            """
            @attribute [UCFTemplate("Article")]
            @{ Layout = "~/Templates/Shared/Layout.cshtml"; }
            """);

        // Act
        var result = RunGenerator(new TestOptionsProvider(Path.GetFullPath(Path.Combine("site", "Templates"))), view);

        // Assert
        var registry = result.GeneratedSources.Single(source => source.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        registry.ShouldContain("TemplateLayoutAlias: \"Shared_Layout\"");
        // The layout is not a code-first template here.
        result.Diagnostics.ShouldAllBe(static diagnostic => diagnostic.Id == "UCF148");
    }

    [Theory]
    [InlineData("Layout = \"../Shared/Layout.cshtml\";")]
    [InlineData("Layout = \"~/Pages/Shared/Layout.cshtml\";")]
    [InlineData("Layout = \"/Areas/Shop/Views/Layout.cshtml\";")]
    [InlineData("@* Layout = \"Shared/Layout.cshtml\"; *@")]
    public void GenerateRegistry_ViewWithLayoutPathOutsideViews_OmitsTemplateLayoutAlias(string layout) {
        // Arrange
        var view = new InMemoryAdditionalText(
            Path.Combine("site", "Views", "article.cshtml"),
            $$"""
            @attribute [UCFTemplate("Article")]
            @{
                {{layout}}
            }
            """);

        // Act
        var result = RunGenerator(view);

        // Assert
        var registry = result.GeneratedSources.Single(source => source.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        registry.ShouldContain("Alias: \"article\"");
        registry.ShouldNotContain("TemplateLayoutAlias");
        result.Diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Layout = null;")]
    [InlineData("@* Layout = \"BaseLayout.cshtml\"; *@")]
    [InlineData("<!-- Layout = \"BaseLayout.cshtml\"; -->")]
    public void GenerateRegistry_ViewWithoutEffectiveLayout_OmitsTemplateLayoutAlias(string layout) {
        // Arrange
        var view = new InMemoryAdditionalText(
            Path.Combine("site", "Views", "article.cshtml"),
            $$"""
            @attribute [UCFTemplate("Article")]
            {{layout}}
            """);

        // Act
        var result = RunGenerator(view);

        // Assert
        var registry = result.GeneratedSources.Single(source => source.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        registry.ShouldContain("Alias: \"article\"");
        registry.ShouldNotContain("TemplateLayoutAlias");
        result.Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void GenerateRegistry_NestedMarkedView_EmitsHierarchicalAlias() {
        // Arrange
        var view = new InMemoryAdditionalText(
            Path.Combine("site", "Views", "Features", "Blog", "Default.cshtml"),
            """@attribute [Shorthand.UmbracoCodeFirst.Attributes.UCFTemplate("Blog default")]""");

        // Act
        var result = RunGenerator(view);

        // Assert
        var registry = result.GeneratedSources.Single(source => source.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        registry.ShouldContainCode("""
            CodeFirstDefinitionKind.Template,
            Alias: "Features_Blog_Default",
            """);
        registry.ShouldContain("TemplateViewPath: \"Features/Blog/Default.cshtml\"");
        var aliases = result.GeneratedSources.Single(source => source.HintName == "UmbracoTemplates.g.cs").SourceText.ToString();
        aliases.ShouldContain("public static class Features");
        aliases.ShouldContain("public static class Blog");
        aliases.ShouldContain("public const string Default = \"Features_Blog_Default\";");
        result.Diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("StartPage/StartPage.cshtml", "StartPage.TemplateStartPage", "StartPage_StartPage")]
    [InlineData("startPage/StartPage.cshtml", "StartPage.TemplateStartPage", "startPage_StartPage")]
    [InlineData("Page/Page/Default.cshtml", "Page.TemplatePage.Default", "Page_Page_Default")]
    [InlineData("Page/Page/TemplatePage.cshtml", "Page.TemplatePage.TemplateTemplatePage", "Page_Page_TemplatePage")]
    public void GenerateRegistry_MemberMatchingEnclosingClass_EmitsCompilableAlias(string path, string member, string alias) {
        // Arrange
        var view = new InMemoryAdditionalText(
            Path.Combine("site", "Views", path.Replace('/', Path.DirectorySeparatorChar)),
            """@attribute [UCFTemplate("Page")]""");

        // Act
        var result = RunGenerator(view);
        var source = result.GeneratedSources.Single(item => item.HintName == "UmbracoTemplates.g.cs").SourceText.ToString();
        var compilation = CSharpCompilation.Create("Aliases",
            [
                CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken),
                CSharpSyntaxTree.ParseText($"public class Consumer {{ public const string Alias = global::Shorthand.UmbracoCodeFirst.UmbracoTemplates.{member}; }}",
                    cancellationToken: TestContext.Current.CancellationToken),
            ],
            new[] { typeof(object).Assembly.Location, typeof(System.CodeDom.Compiler.GeneratedCodeAttribute).Assembly.Location }
                .Distinct(StringComparer.Ordinal)
                .Select(path => MetadataReference.CreateFromFile(path)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        // Assert
        result.Diagnostics.ShouldBeEmpty();
        source.ShouldContain($"= \"{alias}\";");
        compilation.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        compilation.GetTypeByMetadataName("Consumer")!.GetMembers("Alias").OfType<IFieldSymbol>()
            .Single().ConstantValue.ShouldBe(alias);
    }

    [Fact]
    public void GenerateRegistry_ExternalNestedView_UsesConfiguredDirectoryInXmlDocs() {
        // Arrange
        var root = Path.GetFullPath(Path.Combine("site", "..", "web", "Features"));
        var view = new InMemoryAdditionalText(
            Path.Combine(root, "Elements", "ImageBlock", "Default.cshtml"),
            """@attribute [Shorthand.UmbracoCodeFirst.Attributes.UCFTemplate("Image block")]""");

        // Act
        var result = RunGenerator(new TestOptionsProvider(Path.Combine("..", "web", "Features")), view);

        // Assert
        var aliases = result.GeneratedSources.Single(source => source.HintName == "UmbracoTemplates.g.cs").SourceText.ToString();
        aliases.ShouldContain("<c>Features\\Elements\\ImageBlock\\Default.cshtml</c>");
        var registry = result.GeneratedSources.Single(source => source.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        registry.ShouldContain("TemplateViewPath: \"Elements/ImageBlock/Default.cshtml\"");
        result.Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void GenerateRegistry_DiscoveryCopy_UsesOriginalPathForAliasesAndDiagnostics() {
        // Arrange
        var root = Path.GetFullPath(Path.Combine("site", "..", "web", "Features"));
        var original = Path.Combine(root, "Blog", "Page.cshtml");
        var copy = new InMemoryAdditionalText(
            Path.Combine("site", "obj", "Blog", "Page.cshtml.ucftemplate"),
            """@attribute [UCFTemplate("Page")]""");
        var options = new TestOptionsProvider(Path.Combine("..", "web", "Features"), originalPath: original);

        // Act
        var result = RunGenerator(options, copy);
        var invalid = RunGenerator(options, new InMemoryAdditionalText(copy.Path, """@attribute [UCFTemplate("")]"""));

        // Assert
        var registry = result.GeneratedSources.Single(source => source.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        registry.ShouldContainCode("""
            CodeFirstDefinitionKind.Template,
            Alias: "Blog_Page",
            """);
        registry.ShouldContain("TemplateViewPath: \"Blog/Page.cshtml\"");
        invalid.Diagnostics.Single().Location.GetLineSpan().Path.ShouldBe(original);
    }

    [Fact]
    public void GenerateRegistry_UnmarkedAndCommentedViews_AreIgnored_NestedMarkedViews_AreIncluded() {
        // Arrange
        var files = new[] {
            new InMemoryAdditionalText(Path.Combine("site", "Views", "Plain.cshtml"), "<h1>Plain</h1>"),
            new InMemoryAdditionalText(Path.Combine("site", "Views", "Nested", "Page.cshtml"), """@attribute [UCFTemplate("Page")]"""),
            new InMemoryAdditionalText(Path.Combine("other", "Views", "External.cshtml"), """@attribute [UCFTemplate("External")]"""),
            new InMemoryAdditionalText(Path.Combine("site", "Views", "Comment.cshtml"), """
                @*
                @attribute [UCFTemplate("Comment")]
                *@
                <!--
                @attribute [UCFTemplate("HTML")]
                -->
                """),
        };

        // Act
        var result = RunGenerator(files);

        // Assert
        var aliases = result.GeneratedSources.Single(source => source.HintName == "UmbracoTemplates.g.cs").SourceText.ToString();
        aliases.ShouldContain("public static class Nested");
        aliases.ShouldContain("public const string Page = \"Nested_Page\";");
        aliases.ShouldNotContain("Plain");
        aliases.ShouldNotContain("Comment");
        result.Diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GenerateRegistry_ConfiguredExternalViews_UsesRecursiveViews(bool absolutePath) {
        // Arrange
        var root = Path.GetFullPath(Path.Combine("site", "..", "web", "Views"));
        var directory = absolutePath ? root : Path.Combine("..", "web", "Views");
        var files = new[] {
            new InMemoryAdditionalText(Path.Combine(root, "page.cshtml"), """@attribute [UCFTemplate("Page")]"""),
            new InMemoryAdditionalText(Path.Combine(root, "Nested", "nested.cshtml"), """@attribute [UCFTemplate("Nested")]"""),
            new InMemoryAdditionalText(Path.Combine("site", "Views", "local.cshtml"), """@attribute [UCFTemplate("Local")]"""),
        };

        // Act
        var result = RunGenerator(new TestOptionsProvider(directory), files);

        // Assert
        var aliases = result.GeneratedSources.Single(source => source.HintName == "UmbracoTemplates.g.cs").SourceText.ToString();
        aliases.ShouldContain("public const string Page = \"page\";");
        aliases.ShouldContain("public static class Nested");
        aliases.ShouldContain("public const string TemplateNested = \"Nested_nested\";");
        aliases.ShouldNotContain("Local");
        var registry = result.GeneratedSources.Single(source => source.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        registry.ShouldContainCode("""
            CodeFirstDefinitionKind.Template,
            Alias: "page",
            Name: "Page",
            """);
        result.Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void GenerateRegistry_DisabledTemplates_IgnoresManuallySuppliedView() {
        // Arrange
        var view = new InMemoryAdditionalText(Path.Combine("site", "Views", "page.cshtml"), """@attribute [UCFTemplate("Page")]""");

        // Act
        var result = RunGenerator(new TestOptionsProvider(enabled: false), view);

        // Assert
        result.GeneratedSources.ShouldBeEmpty();
        result.Diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GenerateRegistry_ReferencedTemplateRegistryAndLocalRegistry_ReportsDiagnostic(bool templatesEnabled) {
        // Arrange
        var source = templatesEnabled ? "public class Example { }" : _localDocumentSource;
        var view = new InMemoryAdditionalText(Path.Combine("site", "Views", "page.cshtml"), """@attribute [UCFTemplate("Page")]""");

        // Act
        var result = RunGeneratorWithReference(_referencedTemplatesAndRegistrySource, source, templatesEnabled, view);

        // Assert
        result.Diagnostics.Single().Id.ShouldBe("UCF124");
        result.GeneratedSources.ShouldBeEmpty();
    }

    [Fact]
    public void GenerateRegistry_ReferencedRegistryWithoutTemplatesAndLocalDefinitions_ReportsDiagnostic() {
        // Arrange
        var source = _localDocumentSource;

        // Act
        var result = RunGeneratorWithReference(_referencedRegistrySource, source, templatesEnabled: true);

        // Assert
        result.Diagnostics.Single().Id.ShouldBe("UCF124");
        result.GeneratedSources.ShouldBeEmpty();
    }

    [Fact]
    public void GenerateRegistry_ReferencedRegistryAndNothingLocal_GeneratesNothing() {
        // Arrange
        var source = "public class Example { }";

        // Act
        var result = RunGeneratorWithReference(_referencedRegistrySource, source, templatesEnabled: true);

        // Assert
        result.Diagnostics.ShouldBeEmpty();
        result.GeneratedSources.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("@attribute [UCFTemplate(Names.Page)]", "non-empty string literal")]
    [InlineData("@attribute [UCFTemplate(\"\")]", "non-empty string literal")]
    [InlineData("@attribute [UCFTemplate(\"Page\")", "non-empty string literal")]
    [InlineData("@attribute [UCFTemplate(\"Page\"), UCFTemplate(\"Other\")]", "non-empty string literal")]
    public void GenerateRegistry_InvalidDeclaration_ReportsDiagnostic(string directive, string message) {
        // Arrange
        var view = new InMemoryAdditionalText(Path.Combine("site", "Views", "Page.cshtml"), directive);

        // Act
        var result = RunGenerator(view);

        // Assert
        result.Diagnostics.Single().Id.ShouldBe("UCF120");
        result.Diagnostics.Single().GetMessage().ShouldContain(message);
        result.GeneratedSources.ShouldBeEmpty();
    }

    [Fact]
    public void GenerateRegistry_DuplicateAliases_ReportsBoth() {
        // Arrange
        var files = new[] {
            new InMemoryAdditionalText(Path.Combine("site", "Views", "Page.cshtml"), """@attribute [UCFTemplate("Page")]"""),
            new InMemoryAdditionalText(Path.Combine("site", "Views", "page.cshtml"), """@attribute [UCFTemplate("Page")]"""),
        };

        // Act
        var result = RunGenerator(files);

        // Assert
        result.Diagnostics.Count(diagnostic => diagnostic.Id == "UCF121").ShouldBe(2);
        result.GeneratedSources.ShouldBeEmpty();
    }

    [Fact]
    public void GenerateRegistry_FlattenedNestedAliasCollidesWithRoot_ReportsBoth() {
        // Arrange
        var files = new[] {
            new InMemoryAdditionalText(Path.Combine("site", "Views", "Stuff", "MoreStuff", "SomePage2.cshtml"),
                """@attribute [UCFTemplate("Nested")]"""),
            new InMemoryAdditionalText(Path.Combine("site", "Views", "Stuff_MoreStuff_SomePage2.cshtml"),
                """@attribute [UCFTemplate("Root")]"""),
        };

        // Act
        var result = RunGenerator(files);

        // Assert
        result.Diagnostics.Count(diagnostic => diagnostic.Id == "UCF121").ShouldBe(2);
        result.GeneratedSources.ShouldBeEmpty();
    }

    [Fact]
    public void GenerateRegistry_UnsafeFilename_ReportsDiagnostic() {
        // Arrange
        var view = new InMemoryAdditionalText(Path.Combine("site", "Views", "Bad-name.cshtml"), """@attribute [UCFTemplate("Page")]""");

        // Act
        var result = RunGenerator(view);

        // Assert
        result.Diagnostics.Single().Id.ShouldBe("UCF120");
        result.GeneratedSources.ShouldBeEmpty();
    }

    [Fact]
    public void GenerateRegistry_ChangedAndRemovedView_UpdatesOutput() {
        // Arrange
        var oldView = new InMemoryAdditionalText(Path.Combine("site", "Views", "Page.cshtml"), """@attribute [UCFTemplate("Old")]""");
        var newView = new InMemoryAdditionalText(oldView.Path, """@attribute [UCFTemplate("New")]""");
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new CodeFirstRegistryGenerator().AsSourceGenerator()], additionalTexts: [oldView],
            optionsProvider: new TestOptionsProvider());
        var compilation = CSharpCompilation.Create("Templates",
            [CSharpSyntaxTree.ParseText("public class Example { }", cancellationToken: TestContext.Current.CancellationToken)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        driver = driver.RunGenerators(compilation, TestContext.Current.CancellationToken);

        // Act
        driver = driver.ReplaceAdditionalText(oldView, newView).RunGenerators(compilation, TestContext.Current.CancellationToken);
        var updated = driver.GetRunResult().Results.Single().GeneratedSources.Single(source => source.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        var contentOnly = new InMemoryAdditionalText(oldView.Path, """@attribute [UCFTemplate("New")]""" + "\n<p>Changed</p>");
        driver = driver.ReplaceAdditionalText(newView, contentOnly).RunGenerators(compilation, TestContext.Current.CancellationToken);
        var contentUpdated = driver.GetRunResult().Results.Single().GeneratedSources.Single(source => source.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        driver = driver.RemoveAdditionalTexts([contentOnly]).RunGenerators(compilation, TestContext.Current.CancellationToken);

        // Assert
        updated.ShouldContainCode("""
            Alias: "Page",
            Name: "New",
            """);
        updated.ShouldNotContain("\"Old\"");
        contentUpdated.ShouldNotBe(updated);
        driver.GetRunResult().Results.Single().GeneratedSources.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GenerateRegistry_TemplateConstantsInSameCompilation_ResolveAttributeSettings(bool externalViews) {
        // Arrange
        const string source = """
            using Shorthand.UmbracoCodeFirst;
            using Shorthand.UmbracoCodeFirst.Attributes;
            namespace Shorthand.UmbracoCodeFirst.Attributes {
                public sealed class UCFDocumentAttribute(string name) : global::System.Attribute {
                    public string DefaultTemplateAlias { get; set; }
                    public string[] AllowedTemplateAliases { get; set; }
                }
            }
            [UCFDocument("Page", DefaultTemplateAlias = (UmbracoTemplates.Page),
                AllowedTemplateAliases = new[] { "other", global::Shorthand.UmbracoCodeFirst.UmbracoTemplates.Page })]
            public partial class Page;
            """;
        var directory = externalViews ? Path.Combine("..", "web", "Views") : "Views";
        var view = new InMemoryAdditionalText(Path.Combine("site", directory, "page.cshtml"), """@attribute [UCFTemplate("Page")]""");
        var compilation = CSharpCompilation.Create("Templates",
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new CodeFirstRegistryGenerator().AsSourceGenerator()], additionalTexts: [view],
            optionsProvider: new TestOptionsProvider(directory));

        // Act
        var result = driver.RunGenerators(compilation, TestContext.Current.CancellationToken).GetRunResult().Results.Single();
        var registry = result.GeneratedSources.Single(item => item.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();

        // Assert
        // "other" is not a code-first template, so it gets UCF147.
        result.Diagnostics.Where(static diagnostic => diagnostic.Id != "UCF147").ShouldBeEmpty();
        registry.ShouldContainCode("""
            DefaultTemplateAlias: "page",
            AllowedTemplateAliases: ["other", "page"],
            """);
    }

    [Fact]
    public void GenerateRegistry_RenamedNestedConstant_ResolvesAttributeSetting() {
        // Arrange
        const string source = """
            using Shorthand.UmbracoCodeFirst;
            using Shorthand.UmbracoCodeFirst.Attributes;
            namespace Shorthand.UmbracoCodeFirst.Attributes {
                public sealed class UCFDocumentAttribute(string name) : global::System.Attribute {
                    public string DefaultTemplateAlias { get; set; }
                    public string[] AllowedTemplateAliases { get; set; }
                }
            }
            [UCFDocument("Page", DefaultTemplateAlias = UmbracoTemplates.StartPage.TemplateStartPage,
                AllowedTemplateAliases = new[] { UmbracoTemplates.StartPage.TemplateStartPage })]
            public partial class Page;
            """;
        var view = new InMemoryAdditionalText(Path.Combine("site", "Views", "StartPage", "StartPage.cshtml"), """@attribute [UCFTemplate("Page")]""");
        var compilation = CSharpCompilation.Create("Templates",
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new CodeFirstRegistryGenerator().AsSourceGenerator()], additionalTexts: [view],
            optionsProvider: new TestOptionsProvider());

        // Act
        var result = driver.RunGenerators(compilation, TestContext.Current.CancellationToken).GetRunResult().Results.Single();
        var registry = result.GeneratedSources.Single(item => item.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();

        // Assert
        result.Diagnostics.ShouldBeEmpty();
        registry.ShouldContainCode("""
            DefaultTemplateAlias: "StartPage_StartPage",
            AllowedTemplateAliases: ["StartPage_StartPage"],
            """);
    }

    [Fact]
    public void GenerateRegistry_TemplateConstantNameCollision_ReportsDiagnostic() {
        // Arrange
        var files = new[] {
            new InMemoryAdditionalText(Path.Combine("site", "Views", "umbracoTemplates.cshtml"), """@attribute [UCFTemplate("One")]"""),
            new InMemoryAdditionalText(Path.Combine("site", "Views", "templateUmbracoTemplates.cshtml"), """@attribute [UCFTemplate("Two")]"""),
        };

        // Act
        var result = RunGenerator(files);

        // Assert
        result.Diagnostics.Count(diagnostic => diagnostic.Id == "UCF122").ShouldBe(2);
        result.GeneratedSources.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("StartPage/StartPage.cshtml", "StartPage/TemplateStartPage.cshtml")]
    [InlineData("StartPage/StartPage/Default.cshtml", "StartPage/TemplateStartPage/Default.cshtml")]
    [InlineData("Page.cshtml", "Page/Default.cshtml")]
    public void GenerateRegistry_HierarchyIdentifierCollision_ReportsDiagnostic(string first, string second) {
        // Arrange
        var files = new[] {
            new InMemoryAdditionalText(Path.Combine("site", "Views", first.Replace('/', Path.DirectorySeparatorChar)), """@attribute [UCFTemplate("One")]"""),
            new InMemoryAdditionalText(Path.Combine("site", "Views", second.Replace('/', Path.DirectorySeparatorChar)), """@attribute [UCFTemplate("Two")]"""),
        };

        // Act
        var result = RunGenerator(files);

        // Assert
        result.Diagnostics.Count(diagnostic => diagnostic.Id == "UCF122").ShouldBe(2);
        result.GeneratedSources.ShouldBeEmpty();
    }

    private static GeneratorRunResult RunGenerator(params AdditionalText[] files) {
        return RunGenerator(new TestOptionsProvider(), files);
    }

    private static GeneratorRunResult RunGenerator(TestOptionsProvider options, params AdditionalText[] files) {
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new CodeFirstRegistryGenerator().AsSourceGenerator()], additionalTexts: files,
            optionsProvider: options);
        var compilation = CSharpCompilation.Create("Templates",
            [CSharpSyntaxTree.ParseText("public class Example { }")],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        return driver.RunGenerators(compilation, TestContext.Current.CancellationToken).GetRunResult().Results.Single();
    }

    private const string _referencedRegistrySource = """
        namespace Shorthand.UmbracoCodeFirst.Generated { public sealed class GeneratedCodeFirstDefinitionRegistry { } }
        """;

    private const string _referencedTemplatesAndRegistrySource = """
        namespace Shorthand.UmbracoCodeFirst { public static class UmbracoTemplates { } }
        namespace Shorthand.UmbracoCodeFirst.Generated { public sealed class GeneratedCodeFirstDefinitionRegistry { } }
        """;

    private const string _localDocumentSource = """
        namespace Shorthand.UmbracoCodeFirst.Attributes {
            public sealed class UCFDocumentAttribute(string name) : global::System.Attribute { }
        }
        [Shorthand.UmbracoCodeFirst.Attributes.UCFDocument("Page")]
        public partial class Page { }
        """;

    private static GeneratorRunResult RunGeneratorWithReference(string referenceSource, string source, bool templatesEnabled, params AdditionalText[] files) {
        var referenceCompilation = CSharpCompilation.Create("Models",
            [CSharpSyntaxTree.ParseText(referenceSource, cancellationToken: TestContext.Current.CancellationToken)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        referenceCompilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken).Success.ShouldBeTrue();
        var compilation = CSharpCompilation.Create("Site",
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location), MetadataReference.CreateFromImage(stream.ToArray())],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new CodeFirstRegistryGenerator().AsSourceGenerator()], additionalTexts: files,
            optionsProvider: new TestOptionsProvider(enabled: templatesEnabled));
        return driver.RunGenerators(compilation, TestContext.Current.CancellationToken).GetRunResult().Results.Single();
    }

    internal sealed class InMemoryAdditionalText : AdditionalText {
        private readonly string _content;

        public override string Path { get; }

        public InMemoryAdditionalText(string path, string content) {
            _content = content;
            Path = System.IO.Path.GetFullPath(path);
        }

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(_content);
    }

    internal sealed class TestOptionsProvider : AnalyzerConfigOptionsProvider {
        private readonly AnalyzerConfigOptions _options;

        public override AnalyzerConfigOptions GlobalOptions => _options;

        public TestOptionsProvider(string? viewsDirectory = null, bool enabled = true, string? originalPath = null) {
            _options = new TestOptions(viewsDirectory, enabled, originalPath);
        }

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _options;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _options;
    }

    private sealed class TestOptions : AnalyzerConfigOptions {
        private string? _viewsDirectory;
        private readonly bool _enabled;
        private string? _originalPath;

        public TestOptions(string? viewsDirectory, bool enabled, string? originalPath) {
            _viewsDirectory = viewsDirectory;
            _enabled = enabled;
            _originalPath = originalPath;
        }

        public override bool TryGetValue(string key, out string value) {
            value = key switch {
                "build_property.MSBuildProjectDirectory" => Path.GetFullPath("site"),
                "build_property.UmbracoCodeFirstViewsDirectory" => _viewsDirectory!,
                "build_property.UmbracoCodeFirstGenerateTemplates" => _enabled ? "true" : "false",
                "build_metadata.AdditionalFiles.CodeFirstOriginalPath" => _originalPath!,
                _ => null!,
            };
            return value is not null;
        }
    }
}
