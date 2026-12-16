using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Shorthand.UmbracoCodeFirst.Attributes;
using Shorthand.UmbracoCodeFirst.SourceGenerators;
using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.WritableMemberConflictAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class WritableMemberConflictAnalyzerTests : AnalyzerTestBase {
    [Fact]
    public async Task DocumentTypeWithWritableProperty_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    public bool [|Writable|] { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task ElementTypeWithWritableMethod_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFElementType("Card")]
                public partial class Card {
                    public void [|Writable|]() { }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task DocumentTypeWithWritableCodeFirstProperty_ReportsDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    [UCFProperty("Writable", "text")]
                    public string? [|Writable|] { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Theory]
    [InlineData("[UCFMedia(\"Photo\")]")]
    [InlineData("[UCFMember(\"Customer\")]")]
    [InlineData("")]
    public async Task TypeWithoutWritableModel_DoesNotReportDiagnosticAsync(string attribute) {
        // Arrange
        var source = Source($$"""
                using Shorthand.UmbracoCodeFirst.Attributes;
                {{attribute}}
                public partial class Item {
                    public bool Writable { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task SimilarlyNamedMember_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = Source("""
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    public bool Writeable { get; }
                    public bool IsWritable { get; }
                }
                """);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Fact]
    public async Task GeneratedWritableModel_DoesNotReportDiagnosticAsync() {
        // Arrange
        var source = """
            #nullable enable
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Page")]
            public partial class Page {
                [UCFProperty("Heading", "text")]
                public partial string? Heading { get; }
            }
            namespace Umbraco.Cms.Core {
                public enum PublishedItemType { Element, Content }
            }
            namespace Umbraco.Cms.Core.Models.PublishedContent {
                public interface IPublishedContent { }
                public interface IPublishedValueFallback { }
                public interface IPublishedContentType { }
                public interface IPublishedPropertyType { }
                public class PublishedContentModel(IPublishedContent content, IPublishedValueFallback fallback) {
                    public T? Value<T>(IPublishedValueFallback fallback, string alias) => default;
                }
            }
            namespace Umbraco.Cms.Core.PublishedCache {
                public interface IPublishedContentTypeCache { }
            }
            namespace Umbraco.Cms.Infrastructure.ModelsBuilder {
                using System;
                using System.Linq.Expressions;
                using Umbraco.Cms.Core;
                using Umbraco.Cms.Core.Models.PublishedContent;
                using Umbraco.Cms.Core.PublishedCache;
                public class PublishedModelAttribute(string alias) : Attribute;
                public class ImplementPropertyTypeAttribute(string alias) : Attribute;
                public static class PublishedModelUtility {
                    public static IPublishedContentType GetModelContentType(
                        IPublishedContentTypeCache cache, PublishedItemType type, string alias) => null!;
                    public static IPublishedPropertyType GetModelPropertyType<T, TValue>(
                        IPublishedContentType type, Expression<Func<T, TValue>> selector) => null!;
                }
            }
            """;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Append(typeof(UCFDocumentAttribute).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "WritableMemberConflictAnalyzerTests",
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new CodeFirstRegistryGenerator().AsSourceGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, TestContext.Current.CancellationToken);

        // Act
        var diagnostics = await output
            .WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new WritableMemberConflictAnalyzer()))
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);

        // Assert
        driver.GetRunResult().GeneratedTrees.ShouldContain(tree => tree.FilePath.EndsWith(".Writable.g.cs", StringComparison.Ordinal));
        diagnostics.ShouldBeEmpty();
    }
}
