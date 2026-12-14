using VerifyFixCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpCodeFixVerifier<Shorthand.UmbracoCodeFirst.Analyzers.PropertySortOrderAnalyzer, Shorthand.UmbracoCodeFirst.Analyzers.DuplicatePropertySortOrderCodeFixProvider>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class DuplicatePropertySortOrderCodeFixTests : AnalyzerTestBase {
    [Fact]
    public async Task Renumber_DuplicateSortOrder_NumbersGroupInDeclarationOrderAsync() {
        // Arrange
        var source = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Article")]
            public partial class Article {
                [UCFProperty("Body", "text")]
                public string? Body { get; }

                [UCFProperty("Title", "text", SortOrder = 5)]
                public string? Title { get; }

                [UCFProperty("Summary", "text", {|UCF153:SortOrder = 5|})]
                public string? Summary { get; }

                [UCFProperty("Seo Title", "text", SortOrder = 1)]
                [UCFGroup("Seo")]
                public string? SeoTitle { get; }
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

                [UCFProperty("Seo Title", "text", SortOrder = 1)]
                [UCFGroup("Seo")]
                public string? SeoTitle { get; }
            }
            """);

        // Act & Assert
        await VerifyFixCS.VerifyCodeFixAsync(source, fixedSource, DuplicatePropertySortOrderCodeFixProvider.RenumberKey);
    }

    [Fact]
    public async Task Renumber_GroupInTwoFiles_DoesNotOfferFixAsync() {
        // Arrange
        var first = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Article")]
            public partial class Article {
                [UCFProperty("Title", "text", SortOrder = 1)]
                public string? Title { get; }
            }
            """);
        var second = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            public partial class Article {
                [UCFProperty("Summary", "text", {|UCF153:SortOrder = 1|})]
                public string? Summary { get; }
            }
            """;
        var test = new VerifyFixCS.Test {
            TestState = { Sources = { first, second } },
            FixedState = { Sources = { first, second } },
            CodeActionEquivalenceKey = DuplicatePropertySortOrderCodeFixProvider.RenumberKey
        };

        // Act & Assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }
}
