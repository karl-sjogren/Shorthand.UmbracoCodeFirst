using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shorthand.UmbracoCodeFirst.Attributes;

namespace Shorthand.UmbracoCodeFirst.SourceGenerators.Tests;

public class DeclarationShapeGeneratorTests {
    // The published model base classes the generated Document and Element Type models derive from.
    private const string _umbracoStubs = """
        namespace Umbraco.Cms.Core {
            public enum PublishedItemType { Content, Element }
        }
        namespace Umbraco.Cms.Core.Models.PublishedContent {
            public interface IPublishedElement { object? Read(string alias); }
            public interface IPublishedContent : IPublishedElement { }
            public interface IPublishedValueFallback { }
            public interface IPublishedContentType { }
            public interface IPublishedPropertyType { }
            public class PublishedElementModel(IPublishedElement content, IPublishedValueFallback fallback) : IPublishedElement {
                public object? Read(string alias) => content.Read(alias);
                public T? Value<T>(IPublishedValueFallback fallback, string alias) => (T?)Read(alias);
            }
            public class PublishedContentModel(IPublishedContent content, IPublishedValueFallback fallback)
                : PublishedElementModel(content, fallback), IPublishedContent { }
        }
        namespace Umbraco.Extensions {
            using Umbraco.Cms.Core.Models.PublishedContent;
            public static class PublishedExtensions {
                public static T? Value<T>(this IPublishedElement content, IPublishedValueFallback fallback, string alias)
                    => (T?)content.Read(alias);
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

    public static TheoryData<string, string> Kinds => new() {
        { "Document Type", "[UCFDocument(\"Bad thing\")]" },
        { "Element Type", "[UCFElementType(\"Bad thing\")]" },
        { "Media Type", "[UCFMedia(\"Bad thing\")]" },
        { "Member Type", "[UCFMember(\"Bad thing\")]" },
        { "Data Type", "[UCFDataType(\"Bad thing\", \"Umbraco.TextBox\", \"Umb.PropertyEditorUi.TextBox\")]" },
        { "Language", "[UCFLanguage(\"sv-SE\")]" },
        { "Webhook", "[UCFWebhook(\"Bad thing\", Events = [\"MyCompany.OrderPlaced\"])]" },
    };

    public static TheoryData<string, string, string> Shapes {
        get {
            var data = new TheoryData<string, string, string>();
            foreach(var kind in Kinds) {
                var (kindName, attribute) = kind.Data;
                foreach(var (declaration, reason) in new[] {
                    ($"{attribute} internal partial class Bad;", "not public"),
                    ($"{attribute} partial class Bad;", "not public"),
                    ($"{attribute} file partial class Bad;", "file-local"),
                    ($"{attribute} public partial class Bad<T>;", "generic"),
                    ($"public partial class Outer {{ {attribute} public partial class Bad; }}", "nested in another type"),
                    ($"public partial class Outer<T> {{ {attribute} public partial class Bad; }}", "nested in another type"),
                }) {
                    data.Add(kindName, declaration, reason);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Generator_UnsupportedDeclarationClass_ReportsUCF135AndSkipsIt(string kind, string declaration, string reason) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            namespace Example {
                {{declaration}}
                [UCFDocument("Good page")]
                public partial class GoodPage;
            }
            """;

        // Act
        var (result, output) = Generate(source);

        // Assert
        var diagnostic = result.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("UCF135");
        diagnostic.GetMessage().ShouldContain($"code-first {kind} declaration because it is {reason};");
        diagnostic.Properties.ShouldContainKey("Reason");
        result.GeneratedSources.ShouldNotContain(item => item.HintName.Contains("_Bad", StringComparison.Ordinal));
        var registry = result.GeneratedSources.Single(item => item.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
        registry.ShouldNotContain(RegistryMarker(kind));
        registry.ShouldContain("\"goodPage\"");
        output.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(item => item.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Generator_PublicTopLevelDeclarationClass_GeneratesWithoutDiagnostics(string kind, string attribute) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            namespace Example {
                {{attribute}}
                public partial class Bad;
            }
            """;

        // Act
        var (result, output) = Generate(source);

        // Assert
        result.Diagnostics.ShouldBeEmpty(kind);
        result.GeneratedSources.Single(item => item.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString()
            .ShouldContain(RegistryMarker(kind));
        output.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(item => item.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
    }

    [Fact]
    public void Generator_KeywordNamedDataType_EscapesTheClassName() {
        // Arrange
        var source = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            namespace Example {
                [UCFDataType("Event", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox")]
                public partial class @event;
                public static class Probe {
                    public const string Alias = @event.Alias;
                }
            }
            """;

        // Act
        var (result, output) = Generate(source);

        // Assert
        result.Diagnostics.ShouldBeEmpty();
        output.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(item => item.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
    }

    // Languages are registered by ISO code; every other kind by the alias of "Bad thing".
    private static string RegistryMarker(string kind) => kind == "Language" ? "\"sv-SE\"" : "\"badThing\"";

    internal static (GeneratorRunResult Result, Compilation Output) Generate(string source) {
        var compilation = CSharpCompilation.Create(
            "DeclarationShapeTests",
            [
                CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken),
                CSharpSyntaxTree.ParseText(_umbracoStubs, cancellationToken: TestContext.Current.CancellationToken),
            ],
            ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
                .Split(Path.PathSeparator)
                .Append(typeof(UCFDocumentAttribute).Assembly.Location)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => MetadataReference.CreateFromFile(path)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var driver = CSharpGeneratorDriver.Create(new CodeFirstRegistryGenerator().AsSourceGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, TestContext.Current.CancellationToken);
        return (driver.GetRunResult().Results.Single(), output);
    }
}
