using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.InvalidCollectionConfigurationValueAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class InvalidCollectionConfigurationValueAnalyzerTests {
    // The configuration base classes live in a referenced assembly, as Shorthand.UmbracoCodeFirst.Core does.
    private const string _coreStubs = """
        using System;
        using System.Collections.Generic;
        using System.Linq.Expressions;

        namespace Shorthand.UmbracoCodeFirst.Attributes
        {
            public class UCFPropertyAttribute(string name, string dataTypeAlias) : Attribute
            {
                public string Alias { get; set; }
            }
        }

        namespace Shorthand.UmbracoCodeFirst.Metadata
        {
            public abstract class CodeFirstCollectionConfiguration
            {
                public bool List { get; set; } = true;
                public bool Grid { get; set; } = true;
                public string ListViewAlias { get; set; }
                public int PageSize { get; set; } = 10;
                public string OrderBy { get; set; } = "sortOrder";
                public string OrderDirection { get; set; } = "desc";
                public IReadOnlyList<CodeFirstCollectionColumn> Columns { get; set; } = [];
            }

            public abstract class CodeFirstCollectionConfiguration<T> : CodeFirstCollectionConfiguration
            {
                protected static string Alias<TProperty>(Expression<Func<T, TProperty>> selector) => "";
            }

            public sealed record CodeFirstCollectionColumn(string Alias, string Header, string NameTemplate = null);
        }
        """;

    private const string _model = """
        using Shorthand.UmbracoCodeFirst.Attributes;
        using Shorthand.UmbracoCodeFirst.Metadata;

        public partial class Post
        {
            [UCFProperty("Publish date", "date")]
            public System.DateTime PublishDate { get; }

            [UCFProperty("Summary", "text", Alias = "teaser")]
            public string Summary { get; }
        }
        """;

    [Theory]
    [InlineData("{|#0:List = false|}; Grid = true; {|#1:Grid = false|};", 1, "turns off both the List and the Grid layout; at least one must stay on")]
    [InlineData("{|#0:ListViewAlias = \" \"|};", 0, "sets ListViewAlias to an empty value; leave it null to use the default view")]
    [InlineData("{|#0:PageSize = 0|};", 0, "sets PageSize to 0; it must be positive")]
    [InlineData("{|#0:OrderBy = \"\"|};", 0, "sets OrderBy to an empty value")]
    [InlineData("{|#0:OrderDirection = \"Asc\"|};", 0, "sets OrderDirection to \"Asc\"; it must be \"asc\" or \"desc\" in lower case")]
    [InlineData("{|#0:Columns = []|};", 0, "has no columns")]
    [InlineData("{|#0:Columns = [new(\"name\", \"\")]|};", 0, "has a column with an empty alias or header")]
    [InlineData("{|#0:Columns = [new(\"sortOrder\", \"Sort\"), new(Header: \"Order\", Alias: \"SortOrder\")]|};", 0, "has more than one column with the alias \"sortOrder\"")]
    [InlineData("{|#0:Columns = [new(Alias(post => post.PublishDate), \"Published\")]|};", 0, "orders by \"sortOrder\", which is not one of its columns; add a column for it or order by \"name\"")]
    [InlineData("Columns = new CodeFirstCollectionColumn[] { new(\"sortOrder\", \"Sort\") }; {|#0:OrderBy = Alias(post => post.Summary)|};", 0, "orders by \"teaser\", which is not one of its columns; add a column for it or order by \"name\"")]
    public async Task Configuration_InvalidValue_ReportsDiagnosticAsync(string body, int location, string problem) {
        // Arrange
        var source = $$"""
            {{_model}}

            public sealed class PostList : CodeFirstCollectionConfiguration<Post>
            {
                public PostList()
                {
                    {{body}}
                }
            }
            """;

        // Act & Assert
        await VerifyAsync(source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidCollectionConfigurationValue)
                .WithLocation(location).WithArguments("PostList", problem));
    }

    [Theory]
    [InlineData("")]
    [InlineData("PageSize = 25; OrderDirection = \"asc\"; Grid = false;")]
    [InlineData("Columns = [new(\"name\", \"Name\"), new(Alias(post => post.PublishDate), \"Published\")]; OrderBy = Alias(post => post.PublishDate);")]
    [InlineData("Columns = [new(\"name\", \"Name\")]; OrderBy = \"name\";")]
    [InlineData("Columns = [new(\"sortOrder\", \"Sort\", \"{=value}\")]; this.ListViewAlias = \"My.View\";")]
    public async Task Configuration_ValidValues_DoesNotReportDiagnosticAsync(string body) {
        // Arrange
        var source = $$"""
            {{_model}}

            public sealed class PostList : CodeFirstCollectionConfiguration<Post>
            {
                public PostList()
                {
                    {{body}}
                }
            }
            """;

        // Act & Assert
        await VerifyAsync(source);
    }

    [Theory]
    [InlineData("if(System.DateTime.Now.Year > 2000) { PageSize = 0; }")]
    [InlineData("var size = 0; PageSize = size;")]
    [InlineData("Configure(); PageSize = 0;")]
    [InlineData("Columns = [.. Columns];")]
    public async Task Configuration_CodeThatIsNotStraightLine_DoesNotReportDiagnosticAsync(string body) {
        // Arrange
        var source = $$"""
            {{_model}}

            public sealed class PostList : CodeFirstCollectionConfiguration<Post>
            {
                public PostList()
                {
                    {{body}}
                }

                private void Configure() => PageSize = 10;
            }
            """;

        // Act & Assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Configuration_ValueSetInBaseClass_ReportsDiagnosticOnDerivedClassAssignmentAsync() {
        // Arrange
        var source = $$"""
            {{_model}}

            public abstract class SharedList : CodeFirstCollectionConfiguration<Post>
            {
                protected SharedList()
                {
                    Columns = [new("sortOrder", "Sort")];
                }
            }

            public sealed class PostList : SharedList
            {
                public PostList()
                {
                    {|#0:OrderBy = "updateDate"|};
                }
            }
            """;

        // Act & Assert
        await VerifyAsync(source,
            VerifyCS.Diagnostic(CodeFirstDiagnosticDescriptors.InvalidCollectionConfigurationValue)
                .WithLocation(0)
                .WithArguments("PostList", "orders by \"updateDate\", which is not one of its columns; add a column for it or order by \"name\""));
    }

    [Fact]
    public async Task Configuration_BaseConstructorWithArguments_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = $$"""
            {{_model}}

            public abstract class SharedList : CodeFirstCollectionConfiguration<Post>
            {
                protected SharedList() : this(0) { }
                protected SharedList(int size) { PageSize = size; }
            }

            public sealed class PostList : SharedList
            {
                public PostList() : base(0) { }
            }
            """;

        // Act & Assert
        await VerifyAsync(source);
    }

    private static async Task VerifyAsync(string source, params DiagnosticResult[] expected) {
        var test = new VerifyCS.Test { TestCode = source };
        test.TestState.AdditionalProjects["Core"].Sources.Add(_coreStubs);
        test.TestState.AdditionalProjectReferences.Add("Core");
        test.ExpectedDiagnostics.AddRange(expected);
        await test.RunAsync(TestContext.Current.CancellationToken);
    }
}
