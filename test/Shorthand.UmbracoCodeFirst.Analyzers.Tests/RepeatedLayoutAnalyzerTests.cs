using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.RepeatedLayoutAnalyzer>;
using VerifyFixCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpCodeFixVerifier<Shorthand.UmbracoCodeFirst.Analyzers.RepeatedLayoutAnalyzer, Shorthand.UmbracoCodeFirst.Analyzers.RepeatedLayoutCodeFixProvider>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class RepeatedLayoutAnalyzerTests : AnalyzerTestBase {
    [Fact]
    public async Task GroupAliasesInDifferentTabs_AreNotRepeatedLayoutsAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Page")]
                public partial class Page {
                    [UCFTab("First")]
                    [UCFGroup("Details", Alias = "details")]
                    public string First { get; } = null!;
                    [UCFTab("Second")]
                    [UCFGroup("Details", Alias = "details")]
                    public string Second { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task GroupAliasesInMatchingDerivedAndDirectTab_AreRepeatedLayoutsAsync() {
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
                    [[|UCFGroup("Details", Alias = "details")|]]
                    public string Second { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task GroupAliasesInDerivedTabWithAssignedAliasAndMatchingDirectTab_AreRepeatedLayoutsAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public sealed class MainTabAttribute : UCFTabAttribute {
                    public MainTabAttribute() : base("Content") => Alias = "main";
                }
                [UCFDocument("Page")]
                public partial class Page {
                    [MainTab]
                    [UCFGroup("Details")]
                    public string First { get; } = null!;
                    [UCFTab("Main content", Alias = "main")]
                    [[|UCFGroup("Details")|]]
                    public string Second { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task RepeatedGroupAlias_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product", Alias = "product")]
                public partial class Product {
                    [UCFProperty("Name", "text", Alias = "name")]
                    [UCFGroup("Details", Alias = "details")]
                    public string Name { get; } = null!;
                    [UCFProperty("SKU", "text", Alias = "sku")]
                    [[|UCFGroup("Details", Alias = "details")|]]
                    public string Sku { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(
            source);
    }

    [Fact]
    public async Task RepeatedGroupAlias_CodeFixCreatesDerivedAttributeAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product", Alias = "product")]
                public partial class Product {
                    [UCFGroup("Details", Alias = "details")]
                    public string Name { get; } = null!;
                    [[|UCFGroup("Details", Alias = "details")|]]
                    public string Sku { get; } = null!;
                }
                """);

        var expectedSource = SourceWithAppended("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product", Alias = "product")]
                public partial class Product {
                    [DetailsGroupAttribute]
                    public string Name { get; } = null!;
                    [DetailsGroupAttribute]
                    public string Sku { get; } = null!;
                }
                """,
            """
                [global::System.AttributeUsage(global::System.AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
                public sealed class DetailsGroupAttribute : UCFGroupAttribute {
                    public DetailsGroupAttribute() : base("Details") {
                        Alias = "details";
                    }
                }
                """);

        // Act & Assert
        await VerifyFixCS.VerifyCodeFixAsync(
            source,
            expectedSource);
    }

    [Fact]
    public async Task RepeatedGroupWithSortOrderAndAlias_CodeFixAssignsAliasInConstructorAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product")]
                public partial class Product {
                    [UCFGroup("Details", 2, Alias = "info")]
                    public string Name { get; } = null!;
                    [[|UCFGroup("Details", 2, Alias = "info")|]]
                    public string Sku { get; } = null!;
                }
                """);

        var expectedSource = SourceWithAppended("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product")]
                public partial class Product {
                    [DetailsGroupAttribute]
                    public string Name { get; } = null!;
                    [DetailsGroupAttribute]
                    public string Sku { get; } = null!;
                }
                """,
            """
                [global::System.AttributeUsage(global::System.AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
                public sealed class DetailsGroupAttribute : UCFGroupAttribute {
                    public DetailsGroupAttribute() : base("Details", 2) {
                        Alias = "info";
                    }
                }
                """);

        // Act & Assert
        await VerifyFixCS.VerifyCodeFixAsync(
            source,
            expectedSource);
    }

    [Fact]
    public async Task RepeatedTabAliasWithSortOrder_CodeFixCreatesDerivedAttributeAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product", Alias = "product")]
                public partial class Product {
                    [UCFTab("Details", 1)]
                    public string Name { get; } = null!;
                    [[|UCFTab("Details", 1)|]]
                    public string Sku { get; } = null!;
                }
                """);

        var expectedSource = SourceWithAppended("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Product", Alias = "product")]
                public partial class Product {
                    [DetailsTabAttribute]
                    public string Name { get; } = null!;
                    [DetailsTabAttribute]
                    public string Sku { get; } = null!;
                }
                """,
            """
                [global::System.AttributeUsage(global::System.AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
                public sealed class DetailsTabAttribute : UCFTabAttribute {
                    public DetailsTabAttribute() : base("Details", 1) {
                    }
                }
                """);

        // Act & Assert
        await VerifyFixCS.VerifyCodeFixAsync(
            source,
            expectedSource);
    }

    [Fact]
    public async Task RepeatedDerivedTabWithOwnParameter_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                public sealed class DetailsTabAttribute(int sortOrder) : UCFTabAttribute("Details", sortOrder);
                [UCFDocument("Product", Alias = "product")]
                public partial class Product {
                    [DetailsTab(1)]
                    public string Name { get; } = null!;
                    [DetailsTab(1)]
                    public string Sku { get; } = null!;
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }
}
