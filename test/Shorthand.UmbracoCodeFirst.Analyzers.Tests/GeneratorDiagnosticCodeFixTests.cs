using Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public class GeneratorDiagnosticCodeFixTests {
    [Theory]
    [InlineData("", "Variations = \"Culture\"")]
    [InlineData(", Variations = \"Segment\"", "Variations = \"CultureAndSegment\"")]
    public async Task PropertyVariesMoreThanType_WidenType_SetsCoveringVariationsAsync(string typeArguments, string fixedArgument) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Page"{{typeArguments}})]
            public partial class Page {
                [{|UCF127:UCFProperty("Heading", "text", Variations = "Culture")|}]
                public partial string? Heading { get; }
            }
            """;
        var fixedSource = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Page", {{fixedArgument}})]
            public partial class Page {
                [UCFProperty("Heading", "text", Variations = "Culture")]
                public partial string? Heading { get; }
            }
            """;

        // Act & Assert
        await GeneratorCodeFixVerifier<PropertyVariesMoreThanTypeCodeFixProvider>.VerifyCodeFixAsync(
            source, fixedSource, PropertyVariesMoreThanTypeCodeFixProvider.WidenTypeKey);
    }

    [Fact]
    public async Task PropertyVariesMoreThanType_RemovePropertyVariations_DropsArgumentAsync() {
        // Arrange
        var source = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Page")]
            public partial class Page {
                [{|UCF127:UCFProperty("Heading", "text", Variations = "Culture")|}]
                public partial string? Heading { get; }
            }
            """;
        var fixedSource = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDocument("Page")]
            public partial class Page {
                [UCFProperty("Heading", "text")]
                public partial string? Heading { get; }
            }
            """;

        // Act & Assert
        await GeneratorCodeFixVerifier<PropertyVariesMoreThanTypeCodeFixProvider>.VerifyCodeFixAsync(
            source, fixedSource, PropertyVariesMoreThanTypeCodeFixProvider.RemovePropertyVariationsKey);
    }

    [Theory]
    [InlineData("internal sealed partial class", "public sealed partial class")]
    [InlineData("file partial class", "public partial class")]
    [InlineData("partial class", "public partial class")]
    public async Task UnsupportedDeclarationClass_MakePublic_ReplacesAccessibilityAsync(string modifiers, string fixedModifiers) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            namespace Models {
                [UCFMedia("Image")]
                {{modifiers}} {|UCF135:Image|} {
                    [UCFProperty("Caption", "textstring")]
                    public string? Caption { get; set; }
                }
            }
            """;
        var fixedSource = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            namespace Models {
                [UCFMedia("Image")]
                {{fixedModifiers}} Image {
                    [UCFProperty("Caption", "textstring")]
                    public string? Caption { get; set; }
                }
            }
            """;

        // Act & Assert
        await GeneratorCodeFixVerifier<UnsupportedDeclarationClassCodeFixProvider>.VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task UnsupportedDeclarationClass_InternalPartialParts_MakesEveryStatedPartPublicAsync() {
        // Arrange
        var source = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDataType("Title", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox")]
            internal partial class {|UCF135:TitleDataType|};
            internal partial class TitleDataType {
                public int Other => 1;
            }
            partial class TitleDataType;
            """;
        var fixedSource = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDataType("Title", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox")]
            public partial class TitleDataType;
            public partial class TitleDataType {
                public int Other => 1;
            }
            partial class TitleDataType;
            """;

        // Act & Assert
        await GeneratorCodeFixVerifier<UnsupportedDeclarationClassCodeFixProvider>.VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task UnsupportedDeclarationClass_Nested_OffersNoFixAsync() {
        // Arrange
        var source = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            public partial class Container {
                [UCFMedia("Image")]
                public partial class {|UCF135:Image|};
            }
            """;

        // Act & Assert
        await GeneratorCodeFixVerifier<UnsupportedDeclarationClassCodeFixProvider>.VerifyCodeFixAsync(source, source);
    }

    [Fact]
    public async Task GeneratedAliasInAttribute_UseAlias_InlinesGeneratedAliasAsync() {
        // Arrange
        var source = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFMedia("Image")]
            public partial class Image {
                [UCFProperty("Caption", "textstring", Alias = "imageCaption")]
                public string? Caption { get; set; }
            }
            [UCFMedia({|UCF117:Image.PropertyAliases.Caption|})]
            public partial class Other;
            """;
        var fixedSource = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFMedia("Image")]
            public partial class Image {
                [UCFProperty("Caption", "textstring", Alias = "imageCaption")]
                public string? Caption { get; set; }
            }
            [UCFMedia("imageCaption")]
            public partial class Other;
            """;

        // Act & Assert
        await GeneratorCodeFixVerifier<GeneratedAliasInAttributeCodeFixProvider>.VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task InvalidUntypedConfiguration_AddJson_AddsConstantToEmptyClassAsync() {
        // Arrange
        var source = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Shorthand.UmbracoCodeFirst.PropertyEditors;
            public class Settings {
            }
            [{|UCF111:UCFDataType("Title", typeof(UmbracoEditors.TextBox), typeof(Settings))|}]
            public partial class TitleDataType;
            """;
        var fixedSource = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Shorthand.UmbracoCodeFirst.PropertyEditors;
            public class Settings {
                public const string Json = "{}";
            }
            [UCFDataType("Title", typeof(UmbracoEditors.TextBox), typeof(Settings))]
            public partial class TitleDataType;
            """;

        // Act & Assert
        await GeneratorCodeFixVerifier<InvalidUntypedConfigurationCodeFixProvider>.VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task InvalidCollection_Inherit_AddsConfigurationBaseAsync() {
        // Arrange
        var source = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            public class Settings { }
            [UCFDocument("Index"), {|UCF114:UCFCollection(typeof(Settings))|}]
            public partial class Index;
            """;
        var fixedSource = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Shorthand.UmbracoCodeFirst.Metadata;
            public class Settings : CodeFirstCollectionConfiguration { }
            [UCFDocument("Index"), UCFCollection(typeof(Settings))]
            public partial class Index;
            """;

        // Act & Assert
        await GeneratorCodeFixVerifier<InvalidCollectionConfigurationTypeCodeFixProvider>.VerifyCodeFixAsync(source, fixedSource);
    }
}
