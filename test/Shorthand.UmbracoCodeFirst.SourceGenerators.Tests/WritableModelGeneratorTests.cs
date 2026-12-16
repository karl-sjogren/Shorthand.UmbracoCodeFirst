using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shorthand.UmbracoCodeFirst.Attributes;

namespace Shorthand.UmbracoCodeFirst.SourceGenerators.Tests;

public class WritableModelGeneratorTests {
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
                public T? Value<T>(IPublishedValueFallback fallback, string alias, string? culture, string? segment, Fallback fallbackMode)
                    => (T?)Read(alias);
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
        namespace Umbraco.Cms.Core.Models.PublishedContent {
            public struct Fallback { }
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

    private const string _udiStubs = """
        namespace Umbraco.Cms.Core {
            public class Udi;
            public class GuidUdi(string entityType, System.Guid guid) : Udi {
                public System.Guid Guid => guid;
                public override string ToString() => $"umb://{entityType}/{guid:N}";
            }
            public static class UdiParser {
                public static bool TryParse<T>(string? s, out T? udi) where T : Udi {
                    udi = null;
                    if(s is null || !s.StartsWith("umb://", System.StringComparison.Ordinal)) {
                        return false;
                    }
                    var parts = s.Substring(6).Split('/');
                    udi = new GuidUdi(parts[0], System.Guid.Parse(parts[1])) as T;
                    return udi is not null;
                }
            }
        }
        """;

    private const string _valuesStub = """
        namespace Probes {
            using System;
            using System.Collections.Generic;
            using Shorthand.UmbracoCodeFirst.Contracts;
            public sealed class DictionaryValues(string contentTypeAlias, bool variesByCulture) : ICodeFirstContentValues {
                public Dictionary<string, object?> Stored { get; } = new();
                public Guid Key { get; } = Guid.NewGuid();
                public string ContentTypeAlias => contentTypeAlias;
                public bool VariesByCulture => variesByCulture;
                public string? GetName(string? culture) => (string?)Get($"name|{culture}");
                public void SetName(string? name, string? culture) => Stored[$"name|{culture}"] = name;
                public T? GetValue<T>(string alias, string? culture, string? segment) => (T?)Get($"{alias}|{culture}|{segment}");
                public void SetValue(string alias, object? value, string? culture, string? segment) => Stored[$"{alias}|{culture}|{segment}"] = value;
                private object? Get(string key) => Stored.TryGetValue(key, out var value) ? value : null;
            }
        }
        """;

    [Fact]
    public void Generator_EmitsWritableModelThatReadsAndWritesStoredValues() {
        // Arrange
        var source = """
            #nullable enable
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Shorthand.UmbracoCodeFirst.Editing;
            namespace Pages {
                [UCFDocument("Seo", Alias = "seo")]
                public partial class Seo {
                    [UCFProperty("SEO title", "text", Alias = "seoTitle")]
                    public partial string? SeoTitle { get; }
                }
                [UCFDocument("Page", Alias = "page", Variations = "Culture")]
                [UCFComposite(typeof(Seo))]
                public partial class Page {
                    [UCFProperty("Heading", "text", Variations = "Culture")]
                    public partial string? Heading { get; }
                    [UCFProperty("Count", "text")]
                    public partial int Count { get; }
                    [UCFProperty("Visible", "text")]
                    public partial bool Visible { get; }
                }
                [UCFElementType("Card", Alias = "card")]
                public partial class Card {
                    [UCFProperty("Caption", "text")]
                    public partial string Caption { get; }
                }
                public static class Probe {
                    public static bool Run() {
                        var values = new Probes.DictionaryValues("page", variesByCulture: true);
                        var page = new Page.Writable(values, "en-US");
                        page.Name = "Hello";
                        page.Heading = "English";
                        page.SetHeading("Svenska", "sv-SE");
                        page.Count = 3;
                        page.Visible = true;
                        page.SeoTitle = "SEO";
                        return values.Stored["name|en-US"] is "Hello"
                            && values.Stored["heading|en-US|"] is "English"
                            && values.Stored["heading|sv-SE|"] is "Svenska"
                            && values.Stored["count||"] is 3
                            && values.Stored["visible||"] is true
                            && values.Stored["seoTitle||"] is "SEO"
                            && page.Heading == "English"
                            && page.GetHeading("sv-SE") == "Svenska"
                            && page.Count == 3
                            && Clear(page, values)
                            && Describe<Page.Writable>() == "page:False"
                            && Describe<Card.Writable>() == "card:True";
                    }

                    // Value types are nullable on writable models, so an unset value reads as null and null clears it.
                    private static bool Clear(Page.Writable page, Probes.DictionaryValues values) {
                        var unset = new Page.Writable(new Probes.DictionaryValues("page", variesByCulture: true), "en-US");
                        page.Count = null;
                        return unset.Count is null && unset.Visible is null
                            && values.Stored["count||"] is null && page.Count is null;
                    }

                    private static string Describe<T>() where T : CodeFirstWritableContent, ICodeFirstWritable<T> =>
                        $"{T.ContentTypeAlias}:{T.IsElement}";
                }
            }
            """ + _valuesStub + _umbracoStubs;

        // Act
        var (driver, output, diagnostics) = Generate(Compilation(source));
        var assembly = EmitAndLoad(output);

        // Assert
        diagnostics.Where(item => item.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        assembly.GetType("Pages.Probe")!.GetMethod("Run")!.Invoke(null, null).ShouldBe(true);
        var card = GetWritableSource(driver, "Pages_Card");
        card.ShouldContain("public global::System.String? Caption {");
        GetWritableSource(driver, "Pages_Page").ShouldContain("public global::System.Int32? Count {");
        card.ShouldNotContain("GetCaption");
    }

    [Fact]
    public void Generator_WhenVariantPropertyIsWrittenWithoutCulture_Throws() {
        // Arrange
        var source = """
            #nullable enable
            using Shorthand.UmbracoCodeFirst.Attributes;
            namespace Pages {
                [UCFDocument("Page", Alias = "page", Variations = "Culture")]
                public partial class Page {
                    [UCFProperty("Heading", "text", Variations = "Culture")]
                    public partial string? Heading { get; }
                }
                public static class Probe {
                    public static void Run() {
                        var page = new Page.Writable(new Probes.DictionaryValues("page", variesByCulture: true), null);
                        page.Heading = "English";
                    }
                }
            }
            """ + _valuesStub + _umbracoStubs;
        var (_, output, _) = Generate(Compilation(source));
        var run = EmitAndLoad(output).GetType("Pages.Probe")!.GetMethod("Run")!;

        // Act
        var exception = Should.Throw<TargetInvocationException>(() => run.Invoke(null, null));

        // Assert
        exception.InnerException.ShouldBeOfType<InvalidOperationException>()
            .Message.ShouldContain("varies by culture", Case.Sensitive);
    }

    [Fact]
    public void Generator_MapsPickerEditorsToUdisAndUnknownTypesToRawValues() {
        // Arrange
        var source = """
            #nullable enable
            using System;
            using System.Collections.Generic;
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Shorthand.UmbracoCodeFirst.PropertyEditors;
            using Umbraco.Cms.Core;
            using Umbraco.Cms.Core.Models.PublishedContent;
            namespace Pages {
                [UCFDataType("Link", typeof(UmbracoEditors.DocumentPicker))]
                public partial class LinkDataType;
                [UCFDataType("Links", typeof(UmbracoEditors.ContentPicker))]
                public partial class LinksDataType;
                [UCFDocument("Page", Alias = "page")]
                public partial class Page {
                    [UCFProperty("Link", LinkDataType.Alias)]
                    public partial IPublishedContent? Link { get; }
                    [UCFProperty("Links", LinksDataType.Alias)]
                    public partial IEnumerable<IPublishedContent>? Links { get; }
                    [UCFProperty("Body", "blocks")]
                    public partial IPublishedElement? Body { get; }
                }
                public static class Probe {
                    public static bool Run() {
                        var first = Guid.NewGuid();
                        var second = Guid.NewGuid();
                        var values = new Probes.DictionaryValues("page", variesByCulture: false);
                        var page = new Page.Writable(values, null);
                        page.Link = new GuidUdi("document", first);
                        page.Links = [new GuidUdi("document", first), new GuidUdi("document", second)];
                        page.Body = "{\"layout\":{}}";
                        return values.Stored["link||"] as string == $"umb://document/{first:N}"
                            && values.Stored["links||"] as string == $"umb://document/{first:N},umb://document/{second:N}"
                            && values.Stored["body||"] as string == "{\"layout\":{}}"
                            && page.Link!.Guid == first
                            && page.Links!.Count == 2 && page.Links[1].Guid == second;
                    }
                }
            }
            """ + _valuesStub + _udiStubs + _umbracoStubs;

        // Act
        var (driver, output, diagnostics) = Generate(Compilation(source));
        var assembly = EmitAndLoad(output);

        // Assert
        diagnostics.Where(item => item.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        assembly.GetType("Pages.Probe")!.GetMethod("Run")!.Invoke(null, null).ShouldBe(true);
        var page = GetWritableSource(driver, "Pages_Page");
        page.ShouldContain("public global::Umbraco.Cms.Core.GuidUdi? Link {");
        page.ShouldContain("public global::System.Collections.Generic.IReadOnlyList<global::Umbraco.Cms.Core.GuidUdi>? Links {");
        page.ShouldContain("public object? Body {");
    }

    [Fact]
    public void Generator_WhenGuidUdiIsMissing_MapsPickersToRawValues() {
        // Arrange
        var source = """
            #nullable enable
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Shorthand.UmbracoCodeFirst.PropertyEditors;
            using Umbraco.Cms.Core.Models.PublishedContent;
            namespace Pages {
                [UCFDataType("Link", typeof(UmbracoEditors.DocumentPicker))]
                public partial class LinkDataType;
                [UCFDocument("Page", Alias = "page")]
                public partial class Page {
                    [UCFProperty("Link", LinkDataType.Alias)]
                    public partial IPublishedContent? Link { get; }
                }
            }
            """ + _valuesStub + _umbracoStubs;

        // Act
        var (driver, output, diagnostics) = Generate(Compilation(source));

        // Assert
        diagnostics.Where(item => item.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        output.GetDiagnostics(TestCancellationToken).Where(item => item.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        GetWritableSource(driver, "Pages_Page").ShouldContain("public object? Link {");
    }

    [Fact]
    public void Generator_WhenPropertyNameMatchesBaseMember_HidesIt() {
        // Arrange
        var source = """
            #nullable enable
            using Shorthand.UmbracoCodeFirst.Attributes;
            namespace Pages {
                [UCFDocument("Page", Alias = "page")]
                public partial class Page {
                    [UCFProperty("Display name", "text")]
                    public partial string? Name { get; }
                }
            }
            """ + _valuesStub + _umbracoStubs;

        // Act
        var (driver, output, _) = Generate(Compilation(source));

        // Assert
        output.GetDiagnostics(TestCancellationToken)
            .Where(item => item.Id is "CS0108" or "CS0114" || item.Severity == DiagnosticSeverity.Error)
            .Select(item => item.ToString())
            .ShouldBeEmpty();
        GetWritableSource(driver, "Pages_Page").ShouldContain("public new global::System.String? Name {");
    }

    [Fact]
    public void Generator_WhenDeclarationHasWritableMember_SkipsWritableModel() {
        // Arrange
        var source = """
            #nullable enable
            using Shorthand.UmbracoCodeFirst.Attributes;
            namespace Pages {
                [UCFDocument("Page", Alias = "page")]
                public partial class Page {
                    [UCFProperty("Heading", "text")]
                    public partial string? Heading { get; }
                    public static bool Writable => true;
                }
            }
            """ + _umbracoStubs;

        // Act
        var (driver, output, diagnostics) = Generate(Compilation(source));

        // Assert
        diagnostics.Where(item => item.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        output.GetDiagnostics(TestCancellationToken).Where(item => item.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        driver.GetRunResult().Results.Single().GeneratedSources
            .ShouldNotContain(item => item.HintName.Contains(".Writable.", StringComparison.Ordinal));
    }

    private static string GetWritableSource(GeneratorDriver driver, string typeName) =>
        driver.GetRunResult().Results.Single().GeneratedSources
            .Single(item => item.HintName.Contains($"{typeName}.Writable", StringComparison.Ordinal))
            .SourceText
            .ToString();

    private static Assembly EmitAndLoad(Compilation output) {
        using var stream = new MemoryStream();
        var emitted = output.Emit(stream, cancellationToken: TestCancellationToken);
        emitted.Diagnostics.Where(item => item.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        return Assembly.Load(stream.ToArray());
    }

    private static CSharpCompilation Compilation(string source) =>
        CSharpCompilation.Create(
            "WritableModelTests",
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestCancellationToken)],
            ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
                .Split(Path.PathSeparator)
                .Append(typeof(UCFDocumentAttribute).Assembly.Location)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => MetadataReference.CreateFromFile(path)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    private static (GeneratorDriver Driver, Compilation Output, ImmutableArray<Diagnostic> Diagnostics) Generate(
            Compilation compilation) {
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new CodeFirstRegistryGenerator().AsSourceGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics, TestCancellationToken);
        return (driver, output, diagnostics);
    }
}
