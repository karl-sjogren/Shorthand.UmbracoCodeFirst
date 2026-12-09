using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.InvalidAliasSelectorAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class InvalidAliasSelectorAnalyzerTests : AnalyzerTestBase {
    private const string _helperStubs = """
        namespace Shorthand.UmbracoCodeFirst.Metadata
        {
            using System;
            using System.Linq.Expressions;
            public static class CodeFirstHelper<T> {
                public static string Alias<TProperty>(Expression<Func<T, TProperty>> selector) => "";
            }
            public abstract class CodeFirstCollectionConfiguration<T> : CodeFirstCollectionConfiguration {
                protected static string Alias<TProperty>(Expression<Func<T, TProperty>> selector) => "";
            }
        }
        namespace Umbraco.Cms.Infrastructure.ModelsBuilder
        {
            public sealed class ImplementPropertyTypeAttribute(string alias) : global::System.Attribute;
        }
        """;

    private const string _model = """
        [UCFDocument("Article")]
        public partial class Article {
            [UCFProperty("Title", "text")]
            public partial string? Title { get; }
            public partial string? Title => null;

            [UCFProperty("Count", "number")]
            public partial int Count { get; }
            public partial int Count => 0;

            [global::Umbraco.Cms.Infrastructure.ModelsBuilder.ImplementPropertyType("seoTitle")]
            public string? SeoTitle => null;

            public string Name => "";
            public Article Parent => this;
            public string this[int index] => "";
        }
        """;

    [Theory]
    [InlineData("article => article.Name", "article.Name", "selects 'Name', which is not marked with UCFProperty or generated from a composition")]
    [InlineData("article => article.Parent.Title", "article.Parent.Title", "is not a property of the lambda parameter")]
    [InlineData("article => article.Title!.Trim()", "article.Title!.Trim()", "is not a property of the lambda parameter")]
    [InlineData("article => (long)article.Count", "(long)article.Count", "converts the property to another type")]
    [InlineData("article => article[0]", "article[0]", "is an indexer")]
    public async Task CodeFirstHelperAlias_InvalidSelector_ReportsDiagnosticAsync(string selector, string selected, string problem) {
        // Arrange
        var source = SourceWithAppended($$"""
                using Shorthand.UmbracoCodeFirst.Attributes;
                using Shorthand.UmbracoCodeFirst.Metadata;
                {{_model}}
                public static class Usage {
                    public static string Value => CodeFirstHelper<Article>.Alias({{selector.Replace("=> ", "=> {|#0:", StringComparison.Ordinal)}}|});
                }
                """, _helperStubs);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidAliasSelector).WithLocation(0).WithArguments(selected, problem));
    }

    [Fact]
    public async Task CollectionConfigurationAlias_UnmarkedProperty_ReportsDiagnosticAsync() {
        // Arrange
        var source = SourceWithAppended($$"""
                using Shorthand.UmbracoCodeFirst.Attributes;
                using Shorthand.UmbracoCodeFirst.Metadata;
                {{_model}}
                public sealed class ArticleList : CodeFirstCollectionConfiguration<Article> {
                    public static readonly string Column = Alias(article => {|#0:article.Name|});
                }
                """, _helperStubs);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidAliasSelector).WithLocation(0)
                .WithArguments("article.Name", "selects 'Name', which is not marked with UCFProperty or generated from a composition"));
    }

    [Fact]
    public async Task CodeFirstHelperAlias_CodeFirstOrComposedProperty_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = SourceWithAppended($$"""
                using System;
                using System.Linq.Expressions;
                using Shorthand.UmbracoCodeFirst.Attributes;
                using Shorthand.UmbracoCodeFirst.Metadata;
                {{_model}}
                public static class Usage {
                    public static readonly Expression<Func<Article, object>> Boxed = article => article.Count;
                    public static readonly Expression<Func<Article, int?>> Nullable = article => article.Count;
                    public static string Title => CodeFirstHelper<Article>.Alias(article => article.Title);
                    public static string Seo => CodeFirstHelper<Article>.Alias(article => article.SeoTitle);
                    public static string Count => CodeFirstHelper<Article>.Alias<object>(article => article.Count);
                    public static string NullableCount => CodeFirstHelper<Article>.Alias<int?>(article => article.Count);
                    public static string FromVariable => CodeFirstHelper<Article>.Alias(Boxed);
                }
                """, _helperStubs);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }
}
