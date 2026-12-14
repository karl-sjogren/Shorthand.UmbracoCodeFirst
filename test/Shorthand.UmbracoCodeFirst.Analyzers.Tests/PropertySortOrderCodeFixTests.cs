using VerifyFixCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpCodeFixVerifier<Shorthand.UmbracoCodeFirst.Analyzers.PropertySortOrderAnalyzer, Shorthand.UmbracoCodeFirst.Analyzers.PropertySortOrderCodeFixProvider>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class PropertySortOrderCodeFixTests : AnalyzerTestBase {
    [Fact]
    public async Task Reorder_PropertiesOutOfOrder_MovesPropertiesWithAttributesAndCommentsAsync() {
        // Arrange
        var source = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Article")]
            public partial class Article {
                /// <summary>The body.</summary>
                [UCFProperty("Body", "text", SortOrder = 3)]
                public string? Body { get; }

                // The title is shown first.
                [UCFProperty("Title", "text", {|UCF154:SortOrder = 1|})]
                public string? Title { get; }

                [UCFProperty("Summary", "text", SortOrder = 2)]
                public string? Summary { get; }
            }
            """);
        var fixedSource = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Article")]
            public partial class Article {
                // The title is shown first.
                [UCFProperty("Title", "text", SortOrder = 1)]
                public string? Title { get; }

                [UCFProperty("Summary", "text", SortOrder = 2)]
                public string? Summary { get; }

                /// <summary>The body.</summary>
                [UCFProperty("Body", "text", SortOrder = 3)]
                public string? Body { get; }
            }
            """);

        // Act & Assert
        await VerifyFixCS.VerifyCodeFixAsync(source, fixedSource, PropertySortOrderCodeFixProvider.ReorderKey);
    }

    [Fact]
    public async Task Reorder_InterleavedMembers_LeavesOtherMembersInPlaceAsync() {
        // Arrange
        var source = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Article")]
            public partial class Article {
                [UCFProperty("Body", "text", SortOrder = 2)]
                public string? Body { get; }

                [UCFProperty("Seo Title", "text", SortOrder = 1)]
                [UCFGroup("Seo")]
                public string? SeoTitle { get; }

                public string Describe() => "Article";

                [UCFProperty("Title", "text", {|UCF154:SortOrder = 1|})]
                public string? Title { get; }
            }
            """);
        var fixedSource = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Article")]
            public partial class Article {
                [UCFProperty("Title", "text", SortOrder = 1)]
                public string? Title { get; }

                [UCFProperty("Seo Title", "text", SortOrder = 1)]
                [UCFGroup("Seo")]
                public string? SeoTitle { get; }

                public string Describe() => "Article";

                [UCFProperty("Body", "text", SortOrder = 2)]
                public string? Body { get; }
            }
            """);

        // Act & Assert
        await VerifyFixCS.VerifyCodeFixAsync(source, fixedSource, PropertySortOrderCodeFixProvider.ReorderKey);
    }

    [Fact]
    public async Task Reorder_CrlfLineEndings_KeepsLineEndingsAsync() {
        // Arrange
        var source = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Article")]
            public partial class Article {
                [UCFProperty("Body", "text", SortOrder = 2)]
                public string? Body { get; }

                [UCFProperty("Title", "text", {|UCF154:SortOrder = 1|})]
                public string? Title { get; }
            }
            """).ReplaceLineEndings("\r\n");
        var fixedSource = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Article")]
            public partial class Article {
                [UCFProperty("Title", "text", SortOrder = 1)]
                public string? Title { get; }

                [UCFProperty("Body", "text", SortOrder = 2)]
                public string? Body { get; }
            }
            """).ReplaceLineEndings("\r\n");

        // Act & Assert
        await VerifyFixCS.VerifyCodeFixAsync(source, fixedSource, PropertySortOrderCodeFixProvider.ReorderKey);
    }

    [Fact]
    public async Task Renumber_PropertiesOutOfOrder_SetsSortOrderToDeclarationOrderAsync() {
        // Arrange
        var source = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Article")]
            public partial class Article {
                [UCFProperty("Body", "text", SortOrder = 3)]
                public string? Body { get; }

                [UCFProperty("Title", "text", {|UCF154:SortOrder = 1|})]
                public string? Title { get; }

                [UCFProperty("Summary", "text")]
                public string? Summary { get; }
            }
            """);
        var fixedSource = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Article")]
            public partial class Article {
                [UCFProperty("Body", "text", SortOrder = 1)]
                public string? Body { get; }

                [UCFProperty("Title", "text", SortOrder = 2)]
                public string? Title { get; }

                [UCFProperty("Summary", "text", SortOrder = 3)]
                public string? Summary { get; }
            }
            """);

        // Act & Assert
        await VerifyFixCS.VerifyCodeFixAsync(source, fixedSource, PropertySortOrderCodeFixProvider.RenumberKey);
    }
}
