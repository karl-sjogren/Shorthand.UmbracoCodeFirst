using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.PropertySortOrderAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class PropertySortOrderAnalyzerTests : AnalyzerTestBase {
    [Fact]
    public async Task DuplicateSortOrder_SameGroup_ReportsDiagnosticOnSecondPropertyAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    [UCFProperty("Title", "text", SortOrder = 1)]
                    public string? Title { get; }

                    [UCFProperty("Summary", "text", {|UCF153:SortOrder = 1|})]
                    public string? Summary { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task DuplicateSortOrder_MessageNamesPropertiesAndGroup_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    [UCFProperty("Title", "text", SortOrder = 1)]
                    [UCFGroup("Content")]
                    public string? Title { get; }

                    [UCFProperty("Summary", "text", {|#0:SortOrder = 1|})]
                    [UCFGroup("Content")]
                    public string? Summary { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic("UCF153").WithLocation(0).WithArguments("Title", "Summary", "group 'Content'", 1));
    }

    [Fact]
    public async Task DuplicateSortOrder_DifferentGroups_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Venue")]
                public partial class Venue {
                    [UCFProperty("Name", "text", SortOrder = 1)]
                    [UCFGroup("Location")]
                    public string? Name { get; }

                    [UCFProperty("Street", "text", SortOrder = 1)]
                    [ContactGroup]
                    public string? Street { get; }
                }

                public sealed class ContactGroupAttribute() : UCFGroupAttribute("Contact", 2);
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task DuplicateSortOrder_SameGroupAliasOnDifferentTabs_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    [UCFProperty("Title", "text", SortOrder = 1)]
                    [UCFTab("Content")]
                    [UCFGroup("General")]
                    public string? Title { get; }

                    [UCFProperty("Seo Title", "text", SortOrder = 1)]
                    [UCFTab("Seo")]
                    [UCFGroup("General")]
                    public string? SeoTitle { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task DuplicateSortOrder_SameGroupThroughDerivedAttribute_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Venue")]
                public partial class Venue {
                    [UCFProperty("Street", "text", SortOrder = 1)]
                    [ContactGroup]
                    public string? Street { get; }

                    [UCFProperty("Phone", "text", {|UCF153:SortOrder = 1|})]
                    [UCFGroup("Contact")]
                    public string? Phone { get; }
                }

                public sealed class ContactGroupAttribute() : UCFGroupAttribute("Contact", 2);
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task DuplicateSortOrder_MemberProperty_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFMember("Profile")]
                public partial class Profile {
                    [UCFMemberProperty("First Name", "text", SortOrder = 1)]
                    public string? FirstName { get; }

                    [UCFMemberProperty("Last Name", "text", {|UCF153:SortOrder = 1|})]
                    public string? LastName { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task SortOrder_NoPropertySetsSortOrder_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    [UCFProperty("Title", "text")]
                    public string? Title { get; }

                    [UCFProperty("Summary", "text")]
                    public string? Summary { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task SortOrder_UnsetPropertyAfterExplicitOne_ReportsMismatchOnAttributeAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    [UCFProperty("Title", "text", SortOrder = 1)]
                    public string? Title { get; }

                    [{|#0:UCFProperty("Summary", "text")|}]
                    public string? Summary { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source,
            VerifyCS.Diagnostic("UCF154").WithLocation(0).WithArguments("Summary", 0, "Title", 1));
    }

    [Fact]
    public async Task SortOrder_DeclaredInSortOrder_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    [UCFProperty("Title", "text", SortOrder = 1)]
                    public string? Title { get; }

                    [UCFProperty("Summary", "text", SortOrder = 5)]
                    public string? Summary { get; }

                    [UCFProperty("Body", "text", SortOrder = 10)]
                    public string? Body { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task SortOrder_SeveralPropertiesOutOfOrder_ReportsOncePerGroupAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    [UCFProperty("Body", "text", SortOrder = 3)]
                    public string? Body { get; }

                    [UCFProperty("Summary", "text", {|UCF154:SortOrder = 2|})]
                    public string? Summary { get; }

                    [UCFProperty("Title", "text", SortOrder = 1)]
                    public string? Title { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task SortOrder_OutOfOrderAcrossGroups_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    [UCFProperty("Body", "text", SortOrder = 2)]
                    [UCFGroup("Content")]
                    public string? Body { get; }

                    [UCFProperty("Seo Title", "text", SortOrder = 1)]
                    [UCFGroup("Seo")]
                    public string? SeoTitle { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task SortOrder_PartialClassInTwoFiles_ReportsOnlyDuplicatesAsync() {
        // Arrange
        var test = new VerifyCS.Test {
            TestState = {
                Sources = {
                    Source("""
                        using Shorthand.UmbracoCodeFirst.Attributes;
                        [UCFDocument("Article")]
                        public partial class Article {
                            [UCFProperty("Title", "text", SortOrder = 2)]
                            public string? Title { get; }
                        }
                        """),
                    """
                    using Shorthand.UmbracoCodeFirst.Attributes;
                    public partial class Article {
                        [UCFProperty("Summary", "text", SortOrder = 1)]
                        public string? Summary { get; }

                        [UCFProperty("Body", "text", {|UCF153:SortOrder = 1|})]
                        public string? Body { get; }
                    }
                    """
                }
            }
        };

        // Act & Assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SortOrder_ClassWithoutContentTypeAttribute_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public partial class Article {
                    [UCFProperty("Title", "text", SortOrder = 2)]
                    public string? Title { get; }

                    [UCFProperty("Summary", "text", SortOrder = 1)]
                    public string? Summary { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }
}
