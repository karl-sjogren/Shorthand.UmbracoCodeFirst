using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Shorthand.UmbracoCodeFirst.SourceGenerators.Tests;

public class DerivedAttributeGeneratorTests {
    private const string _attributes = """
        namespace Shorthand.UmbracoCodeFirst.Attributes {
            public class UCFDocumentAttribute(string name) : global::System.Attribute;
            public class UCFPropertyAttribute(string name, string dataType) : global::System.Attribute;
            [global::System.AttributeUsage(global::System.AttributeTargets.Property, AllowMultiple = false)]
            public class UCFTabAttribute : global::System.Attribute {
                public UCFTabAttribute(string name) { }
                public UCFTabAttribute(string name, int sortOrder) { }
                public string? Alias { get; set; }
                public int SortOrder { get; set; }
            }
            [global::System.AttributeUsage(global::System.AttributeTargets.Property, AllowMultiple = false)]
            public class UCFGroupAttribute : global::System.Attribute {
                public UCFGroupAttribute(string name) { }
                public UCFGroupAttribute(string name, int sortOrder) { }
                public string? Alias { get; set; }
                public int SortOrder { get; set; }
            }
            [global::System.AttributeUsage(global::System.AttributeTargets.Property, AllowMultiple = false)]
            public class UCFValidationAttribute(string expression, string? message = null) : global::System.Attribute;
        }
        """;

    [Fact]
    public void GenerateRegistry_DerivedTabWithOwnParameter_PassesItToTheBase() {
        // Arrange
        var source = Source("""
            public sealed class SeoTabAttribute(int sortOrder) : UCFTabAttribute("SEO", sortOrder);
            """, "[SeoTab(3)]");

        // Act
        var result = Generate(source);

        // Assert
        result.Diagnostics.ShouldBeEmpty();
        var registry = Registry(result);
        registry.ShouldContain("TabName: \"SEO\"");
        registry.ShouldContain("TabAlias: \"sEO\"");
        registry.ShouldContain("TabSortOrder: 3");
    }

    [Fact]
    public void GenerateRegistry_DerivedGroupAssigningParameterToAlias_UsesTheAssignedAlias() {
        // Arrange
        var source = Source("""
            public sealed class NamedGroupAttribute : UCFGroupAttribute {
                public NamedGroupAttribute(string name, string alias) : base(name) {
                    Alias = alias;
                }
            }
            """, "[NamedGroup(\"Pricing\", \"pricingDetails\")]");

        // Act
        var result = Generate(source);

        // Assert
        result.Diagnostics.ShouldBeEmpty();
        var registry = Registry(result);
        registry.ShouldContain("GroupName: \"Pricing\"");
        registry.ShouldContain("GroupAlias: \"pricingDetails\"");
    }

    [Fact]
    public void GenerateRegistry_TwoLevelsOfDerivationAndThisChain_ResolvesTheBaseArguments() {
        // Arrange
        var source = Source("""
            public class OrderedTabAttribute(string name, int sortOrder) : UCFTabAttribute(name, sortOrder);
            public sealed class SettingsTabAttribute : OrderedTabAttribute {
                public SettingsTabAttribute() : this(7) { }
                public SettingsTabAttribute(int sortOrder) : base("Settings", sortOrder) { }
            }
            """, "[SettingsTab]");

        // Act
        var result = Generate(source);

        // Assert
        result.Diagnostics.ShouldBeEmpty();
        var registry = Registry(result);
        registry.ShouldContain("TabName: \"Settings\"");
        registry.ShouldContain("TabSortOrder: 7");
    }

    [Fact]
    public void GenerateRegistry_DerivedValidationWithMessageParameter_EmitsExpressionAndMessage() {
        // Arrange
        var source = Source("""
            public sealed class SlugAttribute(string message) : UCFValidationAttribute("^[a-z-]+$", message);
            """, "[Slug(\"Use lowercase letters\")]");

        // Act
        var result = Generate(source);

        // Assert
        result.Diagnostics.ShouldBeEmpty();
        var registry = Registry(result);
        registry.ShouldContain("ValidationExpression: \"^[a-z-]+$\"");
        registry.ShouldContain("ValidationMessage: \"Use lowercase letters\"");
    }

    [Fact]
    public void GenerateRegistry_DerivedTabWithNonConstantArgument_ReportsUcf136() {
        // Arrange
        var source = Source("""
            public sealed class ComputedTabAttribute() : UCFTabAttribute(Names.Computed);
            public static class Names {
                public static readonly string Computed = "Computed";
            }
            """, "[ComputedTab]");

        // Act
        var result = Generate(source);

        // Assert
        var diagnostic = result.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("UCF136");
        diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)
            .ShouldBe("'ComputedTabAttribute' cannot be read as a code-first tab attribute: the argument 'Names.Computed' passed to the base constructor is not a constant or a constructor parameter");
        Registry(result).ShouldNotContain("TabName");
    }

    [Fact]
    public void GenerateRegistry_DerivedTabFromReferencedAssembly_ReportsUcf136() {
        // Arrange
        var library = Compilation(_attributes + """
            namespace Shared {
                public sealed class SharedTabAttribute() : Shorthand.UmbracoCodeFirst.Attributes.UCFTabAttribute("Shared", 2);
            }
            """).WithAssemblyName("SharedAttributes");
        using var assembly = new MemoryStream();
        library.Emit(assembly, cancellationToken: TestContext.Current.CancellationToken).Success.ShouldBeTrue();
        var consumer = Compilation("""
            namespace Example {
                using Shorthand.UmbracoCodeFirst.Attributes;
                [UCFDocument("Article")]
                public partial class Article {
                    [UCFProperty("Title", "textstring")]
                    [Shared.SharedTab]
                    public string Title { get; set; } = "";
                }
            }
            """).WithAssemblyName("Consumer").AddReferences(MetadataReference.CreateFromImage(assembly.ToArray()));

        // Act
        var result = Generate(consumer);

        // Assert
        var diagnostic = result.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("UCF136");
        diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture).ShouldContain("referenced assembly");
    }

    [Theory]
    [InlineData("[UCFTab(\"Content\")][ContentTab]")]
    [InlineData("[ContentTab][OtherTab]")]
    public void GenerateRegistry_MoreThanOneTabOnAProperty_ReportsUcf137AndUsesTheFirst(string attributes) {
        // Arrange
        var source = Source("""
            public sealed class ContentTabAttribute() : UCFTabAttribute("Content", 1);
            public sealed class OtherTabAttribute() : UCFTabAttribute("Other", 2);
            """, attributes);

        // Act
        var result = Generate(source);

        // Assert
        var diagnostic = result.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("UCF137");
        diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)
            .ShouldBe("Property 'Title' has more than one tab attribute; apply one, directly or through a derived attribute");
        Registry(result).ShouldContain("TabName: \"Content\"");
    }

    private static string Source(string derivedAttributes, string propertyAttributes) => _attributes + $$"""

        namespace Example {
            using Shorthand.UmbracoCodeFirst.Attributes;
            {{derivedAttributes}}
            [UCFDocument("Article")]
            public partial class Article {
                [UCFProperty("Title", "textstring")]
                {{propertyAttributes}}
                public string Title { get; set; } = "";
            }
        }
        """;

    private static GeneratorRunResult Generate(string source) => Generate(Compilation(source));

    private static GeneratorRunResult Generate(Compilation compilation) =>
        CSharpGeneratorDriver.Create(new CodeFirstRegistryGenerator().AsSourceGenerator())
            .RunGenerators(compilation, TestContext.Current.CancellationToken).GetRunResult().Results.Single();

    private static CSharpCompilation Compilation(string source) =>
        CSharpCompilation.Create(
            "DerivedAttributeTests",
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    private static string Registry(GeneratorRunResult result) =>
        result.GeneratedSources.Single(item => item.HintName == "CodeFirstRegistry.g.cs").SourceText.ToString();
}
