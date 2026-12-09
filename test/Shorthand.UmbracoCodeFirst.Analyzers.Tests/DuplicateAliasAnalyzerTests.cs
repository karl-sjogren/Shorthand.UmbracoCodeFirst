using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.DuplicateAliasAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class DuplicateAliasAnalyzerTests : AnalyzerTestBase {
    [Fact]
    public async Task SameGroupAliasInDifferentTabs_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Page")]
                public partial class Page {
                    [UCFTab("First")]
                    [UCFGroup("First details", Alias = "details")]
                    public string First { get; } = null!;
                    [UCFTab("Second")]
                    [UCFGroup("Second details", Alias = "details")]
                    public string Second { get; } = null!;
                    [UCFGroup("Root details", Alias = "details")]
                    public string Root { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task ConflictingGroupMetadataInSameTab_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Page")]
                public partial class Page {
                    [UCFTab("Content")]
                    [UCFGroup("Details", Alias = "details")]
                    public string First { get; } = null!;
                    [UCFTab("Content")]
                    [[|UCFGroup("Other details", Alias = "details")|]]
                    public string Second { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task DerivedAndDirectTabAliases_ScopeConflictsTogetherAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public sealed class ContentTabAttribute() : UCFTabAttribute("Content");
                [UCFDocument("Page")]
                public partial class Page {
                    [ContentTab]
                    [UCFGroup("Details", Alias = "details")]
                    public string First { get; } = null!;
                    [UCFTab("Content", Alias = "content")]
                    [[|UCFGroup("Other details", Alias = "details")|]]
                    public string Second { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Theory]
    [InlineData("""
        public partial class First {
            [UCFDocument("Page")]
            public partial class Page;
        }
        public partial class Second {
            [[|UCFElementType("Page")|]]
            public partial class Page;
        }
        """)]
    [InlineData("""
        [UCFDocument("Page")]
        public partial class Page;
        public partial class Container {
            [[|UCFMedia("Page")|]]
            public partial class Page;
        }
        """)]
    [InlineData("""
        [UCFDataType("Text", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox")]
        public partial class Text;
        public partial class Container {
            [[|UCFDataType("Text", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox")|]]
            public partial class Text;
        }
        """)]
    public async Task DuplicateDefinitionAliasInDifferentContainingTypes_ReportsDiagnosticAsync(string declarations) {
        // Arrange
        var source = Source("using Shorthand.UmbracoCodeFirst.Attributes;\n" + declarations);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task DerivedGroupWithDifferentSortOrderThanInlineGroup_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public sealed class DetailsGroupAttribute() : UCFGroupAttribute("Details", 2);
                [UCFDocument("Page")]
                public partial class Page {
                    [DetailsGroup]
                    public string First { get; } = null!;
                    [[|UCFGroup("Details")|]]
                    public string Second { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task TwoDerivedGroupsWithSameAliasAndDifferentNames_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public sealed class DetailsGroupAttribute : UCFGroupAttribute {
                    public DetailsGroupAttribute() : base("Details") => Alias = "info";
                }
                public sealed class InfoGroupAttribute() : UCFGroupAttribute("Info");
                [UCFDocument("Page")]
                public partial class Page {
                    [DetailsGroup]
                    public string First { get; } = null!;
                    [[|InfoGroup|]]
                    public string Second { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task GroupWithoutTabSharingAliasWithTab_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public sealed class ContentTabAttribute() : UCFTabAttribute("Content");
                [UCFDocument("Page")]
                public partial class Page {
                    [ContentTab]
                    public string First { get; } = null!;
                    [[|UCFGroup("Content")|]]
                    public string Second { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task DerivedGroupMatchingInlineGroup_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public sealed class DetailsGroupAttribute : UCFGroupAttribute {
                    public DetailsGroupAttribute() : base("Details") {
                        SortOrder = 2;
                    }
                }
                [UCFDocument("Page")]
                public partial class Page {
                    [DetailsGroup]
                    public string First { get; } = null!;
                    [UCFGroup("Details", 2)]
                    public string Second { get; } = null!;
                    [DetailsGroup]
                    public string Third { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task DocumentAndDataTypeWithSameAlias_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product", Alias = "product")]
                public partial class Product;
                [UCFDataType("Product editor", "text", Alias = "product")]
                public partial class ProductEditor;
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Fact]
    public async Task DocumentAndDataTypeWithSameDerivedAlias_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product Page")]
                public partial class Product;
                [UCFDataType("Product Page", "text")]
                public partial class ProductEditor;
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Fact]
    public async Task DocumentAndMediaTypeWithSameAlias_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product", Alias = "product")]
                public partial class Product;
                [[|UCFMedia("Product image", Alias = "product")|]]
                public partial class ProductImage;
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Theory]
    [InlineData("UCFDataType(\"Code Editor\", typeof(Editor), typeof(Configuration))")]
    [InlineData("UCFDataType(\"Different\", \"schema\", \"ui\", Alias = \"codeEditor\")")]
    public async Task DuplicateDataTypeAliases_WithCurrentConstructors_ReportsDiagnosticAsync(string secondAttribute) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDataType("Code Editor", typeof(Editor), typeof(Configuration))]
            public partial class First;
            [[|{{secondAttribute}}|]]
            public partial class Second;
            public class Editor;
            public class Configuration;
            namespace Shorthand.UmbracoCodeFirst.Attributes {
                public sealed class UCFDataTypeAttribute : global::System.Attribute {
                    public UCFDataTypeAttribute(string name, global::System.Type editor, global::System.Type configuration) { }
                    public UCFDataTypeAttribute(string name, string editor, string ui) { }
                    public string? Alias { get; set; }
                }
            }
            """;

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task DataTypeAliases_WithDistinctNamedAliases_DoNotReportDiagnosticAsync() {
        // Arrange
        var source = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDataType("Code Editor", typeof(Editor), typeof(Configuration), Alias = "first")]
            public partial class First;
            [UCFDataType("Code Editor", typeof(Editor), typeof(Configuration), Alias = "second")]
            public partial class Second;
            public class Editor;
            public class Configuration;
            namespace Shorthand.UmbracoCodeFirst.Attributes {
                public sealed class UCFDataTypeAttribute : global::System.Attribute {
                    public UCFDataTypeAttribute(string name, global::System.Type editor, global::System.Type configuration) { }
                    public string? Alias { get; set; }
                }
            }
            """;

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task DuplicateDerivedPropertyAliases_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    [UCFProperty("Product Page", "text")]
                    public string First { get; } = null!;
                    [[|UCFProperty("ProductPage", "text")|]]
                    public string Second { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Fact]
    public async Task DuplicateMemberPropertyAliases_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFMember("Profile")]
                public partial class Profile {
                    [UCFProperty("Date of birth", "text")]
                    public string First { get; } = null!;
                    [[|UCFMemberProperty("DateOfBirth", "text", IsSensitive = true)|]]
                    public string Second { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Fact]
    public async Task SharedDataTypeAcrossComposedTypes_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Base", Alias = "base")]
                public partial class Base {
                    [UCFProperty("Title", "text", Alias = "title")]
                    public string Title { get; } = null!;
                }
                [UCFDocument("Article", Alias = "article")]
                [UCFComposite(typeof(Base))]
                public partial class Article {
                    [UCFProperty("Summary", "text", Alias = "summary")]
                    public string Summary { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Fact]
    public async Task SameCompositionReusedByMultipleDocumentTypes_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("SEO", Alias = "seo")]
                public partial class Seo {
                    [UCFProperty("Description", "text", Alias = "description")]
                    public string Description { get; } = null!;
                }
                [UCFDocument("Article", Alias = "article")]
                [UCFComposite(typeof(Seo))]
                public partial class Article;
                [UCFDocument("Product", Alias = "product")]
                [UCFComposite(typeof(Seo))]
                public partial class Product;
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Fact]
    public async Task PropertyAliasConflictingWithComposition_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("SEO", Alias = "seo")]
                public partial class Seo {
                    [UCFProperty("Description", "text", Alias = "description")]
                    public string Description { get; } = null!;
                }
                [UCFDocument("Article", Alias = "article")]
                [UCFComposite(typeof(Seo))]
                public partial class Article {
                    [[|UCFProperty("Other description", "text", Alias = "description")|]]
                    public string OtherDescription { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Fact]
    public async Task DuplicatePropertyAliasesWithinDocumentType_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article", Alias = "article")]
                public partial class Article {
                    [UCFProperty("Title", "text", Alias = "title")]
                    public string Title { get; } = null!;
                    [[|UCFProperty("Other title", "text", Alias = "title")|]]
                    public string OtherTitle { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Fact]
    public async Task DerivedTabWithOwnParameterAndConflictingSortOrders_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public sealed class SeoTabAttribute(int sortOrder) : UCFTabAttribute("SEO", sortOrder);
                [UCFDocument("Page")]
                public partial class Page {
                    [SeoTab(1)]
                    public string First { get; } = null!;
                    [[|SeoTab(2)|]]
                    public string Second { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task GroupInDerivedTabWithOwnParameter_ScopesConflictsToThatTabAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public sealed class NamedTabAttribute(string name) : UCFTabAttribute(name);
                [UCFDocument("Page")]
                public partial class Page {
                    [NamedTab("First")]
                    [UCFGroup("Details", Alias = "details")]
                    public string First { get; } = null!;
                    [NamedTab("Second")]
                    [UCFGroup("Other details", Alias = "details")]
                    public string Second { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }
}
