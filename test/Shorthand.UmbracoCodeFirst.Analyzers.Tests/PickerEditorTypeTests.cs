using VerifyCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpAnalyzerVerifier<Shorthand.UmbracoCodeFirst.Analyzers.IncompatibleEditorTypeAnalyzer>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

// These tests use the embedded editor catalog, so they also check the catalog's Media Picker and Multi Node Tree
// Picker types.
public class PickerEditorTypeTests {
    private const string _publishedContent = "Umbraco.Cms.Core.Models.PublishedContent.IPublishedContent";
    private const string _publishedContentList = "System.Collections.Generic.IEnumerable<Umbraco.Cms.Core.Models.PublishedContent.IPublishedContent>";
    private const string _media = "Umbraco.Cms.Core.Models.MediaWithCrops";
    private const string _mediaList = "System.Collections.Generic.IEnumerable<Umbraco.Cms.Core.Models.MediaWithCrops>";

    private const string _stubs = """

        namespace Umbraco.Cms.Core.Models {
            public class MediaWithCrops { }
        }
        namespace Umbraco.Cms.Core.Models.PublishedContent {
            public interface IPublishedContent { }
        }
        namespace Shorthand.UmbracoCodeFirst.Attributes {
            public sealed class UCFDataTypeAttribute : System.Attribute {
                public UCFDataTypeAttribute(string name, System.Type editor) { }
                public UCFDataTypeAttribute(string name, System.Type editor, System.Type configurationType) { }
                public string Alias { get; set; }
                public string ConfigurationJson { get; set; }
                public System.Type ConfigurationType { get; set; }
            }
            public sealed class UCFPropertyAttribute : System.Attribute {
                public UCFPropertyAttribute(string name) { }
                public UCFPropertyAttribute(string name, string dataTypeAlias) { }
                public string DataTypeKey { get; set; }
            }
        }
        namespace Shorthand.UmbracoCodeFirst.PropertyEditors {
            public static class UmbracoEditors {
                public static class MediaPicker {
                    public const string Alias = "Umbraco.MediaPicker3";
                    public class Configuration { public bool? Multiple { get; set; } }
                }
                public static class ContentPicker {
                    public const string Alias = "Umbraco.MultiNodeTreePicker";
                    public class Configuration {
                        public int? MaxNumber { get; set; }
                        public string Filter { get; set; }
                    }
                }
            }
        }
        public class ArticleModel : Umbraco.Cms.Core.Models.PublishedContent.IPublishedContent { }
        """;

    [Fact]
    public async Task PartialPropertyWithGeneratedImplementation_ReportsIncompatibleTypeAsync() {
        // Arrange
        var source = """
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Shorthand.UmbracoCodeFirst.PropertyEditors;
            [UCFDataType("Picker", typeof(UmbracoEditors.MediaPicker))]
            public partial class Picker;
            public partial class Page {
                [UCFProperty("Image", "picker")]
                public partial string [|Image|] { get; }
            }
            public partial class Page {
                [System.CodeDom.Compiler.GeneratedCode("generator", "1")]
                public partial string Image => "";
            }
            """ + _stubs;

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Theory]
    [InlineData("", _media, true)]
    [InlineData("", _mediaList, false)]
    [InlineData(", ConfigurationJson = \"{\\\"multiple\\\":false}\"", _media, true)]
    [InlineData(", ConfigurationJson = \"{\\\"multiple\\\":false}\"", _mediaList, false)]
    [InlineData(", ConfigurationJson = \"{\\\"validationLimit\\\":{\\\"max\\\":1}}\"", _media, true)]
    [InlineData(", ConfigurationJson = \"{\\\"validationLimit\\\":{\\\"max\\\":1}}\"", _mediaList, false)]
    [InlineData(", typeof(SingleMediaConfiguration)", _media, true)]
    [InlineData(", typeof(SingleMediaConfiguration)", _mediaList, false)]
    [InlineData(", typeof(SingleMediaConfiguration)", "string", true)]
    public async Task MediaPicker_AnyConfiguration_RequiresMediaEnumerableAsync(string configuration, string type, bool reports) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Shorthand.UmbracoCodeFirst.PropertyEditors;
            public class SingleMediaConfiguration : UmbracoEditors.MediaPicker.Configuration {
                public SingleMediaConfiguration() { Multiple = false; }
            }
            [UCFDataType("Picker", typeof(UmbracoEditors.MediaPicker){{configuration}})]
            public class Picker { }
            public class Page {
                [UCFProperty("Image", "picker")]
                public {{type}} {{(reports ? "[|Image|]" : "Image")}} { get; } = default!;
            }
            """ + _stubs;

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Theory]
    // Media Picker and Image Media Picker allow one item.
    [InlineData("4309A3EA-0D78-4329-A06C-C80B036AF19A", _media, false)]
    [InlineData("AD9F0CF2-BDA2-45D5-9EA1-A63CFC873FD3", _media, false)]
    [InlineData("ad9f0cf2-bda2-45d5-9ea1-a63cfc873fd3", _media, false)]
    [InlineData("AD9F0CF2-BDA2-45D5-9EA1-A63CFC873FD3", _mediaList, true)]
    [InlineData("AD9F0CF2-BDA2-45D5-9EA1-A63CFC873FD3", "string", true)]
    // Multiple Media Picker and Multiple Image Media Picker allow several.
    [InlineData("1B661F40-2242-4B44-B9CB-3990EE2B13C0", _mediaList, false)]
    [InlineData("0E63D883-B62B-4799-88C3-157F82E83ECC", _mediaList, false)]
    [InlineData("0E63D883-B62B-4799-88C3-157F82E83ECC", _media, true)]
    public async Task BuiltInMediaPicker_DataTypeKey_RequiresTypeOfItsEditorAsync(string key, string type, bool reports) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            public class Page {
                [UCFProperty("Image", DataTypeKey = "{{key}}")]
                public {{type}} {{(reports ? "[|Image|]" : "Image")}} { get; } = default!;
            }
            """ + _stubs;

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Theory]
    [InlineData("MaxNumber = 1;", _publishedContent, false)]
    [InlineData("MaxNumber = 1;", "ArticleModel", false)]
    [InlineData("MaxNumber = 1;", _publishedContentList, true)]
    [InlineData("this.MaxNumber = 1; Filter = \"article\";", _publishedContent, false)]
    [InlineData("MaxNumber = 2;", _publishedContentList, false)]
    [InlineData("MaxNumber = 2;", "System.Collections.Generic.IEnumerable<ArticleModel>", false)]
    [InlineData("MaxNumber = 2;", _publishedContent, true)]
    [InlineData("MaxNumber = 1; MaxNumber = null;", _publishedContent, true)]
    [InlineData("Filter = \"article\";", _publishedContentList, false)]
    [InlineData("Filter = \"article\";", _publishedContent, true)]
    public async Task MultiNodeTreePicker_TypedMaxNumber_RequiresMatchingShapeAsync(string constructorBody, string type, bool reports) {
        // Arrange
        var source = TreePickerSource($$"""
            public class TreeConfiguration : UmbracoEditors.ContentPicker.Configuration {
                public TreeConfiguration() { {{constructorBody}} }
            }
            """, ", typeof(TreeConfiguration)", type, reports);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Theory]
    [InlineData("MaxNumber = Limit;", _publishedContent, false)]
    [InlineData("MaxNumber = Limit;", _publishedContentList, false)]
    [InlineData("MaxNumber = Limit;", "string", true)]
    [InlineData("if(Limit > 0) { MaxNumber = 1; }", _publishedContent, false)]
    [InlineData("if(Limit > 0) { MaxNumber = 1; }", _publishedContentList, false)]
    [InlineData("MaxNumber += 1;", _publishedContentList, false)]
    [InlineData("MaxNumber += 1;", _publishedContent, false)]
    public async Task MultiNodeTreePicker_UnknownMaxNumber_AcceptsEitherShapeAsync(string constructorBody, string type, bool reports) {
        // Arrange
        var source = TreePickerSource($$"""
            public class TreeConfiguration : UmbracoEditors.ContentPicker.Configuration {
                private const int Limit = 1;
                public TreeConfiguration() { {{constructorBody}} }
            }
            """, ", typeof(TreeConfiguration)", type, reports);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Theory]
    [InlineData("", _publishedContent, false)]
    [InlineData("", _publishedContentList, true)]
    [InlineData("MaxNumber = 3;", _publishedContentList, false)]
    [InlineData("MaxNumber = 3;", _publishedContent, true)]
    public async Task MultiNodeTreePicker_DerivedConfiguration_UsesMostDerivedAssignmentAsync(string derivedBody, string type, bool reports) {
        // Arrange
        var source = TreePickerSource($$"""
            public class BaseTreeConfiguration : UmbracoEditors.ContentPicker.Configuration {
                public BaseTreeConfiguration() { MaxNumber = 1; }
            }
            public class TreeConfiguration : BaseTreeConfiguration {
                public TreeConfiguration() { {{derivedBody}} }
            }
            """, ", typeof(TreeConfiguration)", type, reports);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Theory]
    [InlineData("""{"validationLimit":{"max":1}}""", _publishedContent, false)]
    [InlineData("""{"validationLimit":{"max":1}}""", _publishedContentList, true)]
    [InlineData("""{"validationLimit":{"max":5}}""", _publishedContentList, false)]
    [InlineData("""{"validationLimit":{"max":5}}""", _publishedContent, true)]
    [InlineData("""{"validationLimit":{"min":1}}""", _publishedContent, true)]
    [InlineData("{}", _publishedContentList, false)]
    [InlineData("{}", _publishedContent, true)]
    [InlineData("{not json", _publishedContent, false)]
    [InlineData("{not json", _publishedContentList, false)]
    [InlineData("{not json", "string", true)]
    public async Task MultiNodeTreePicker_ConfigurationJson_UsesValidationLimitMaxAsync(string json, string type, bool reports) {
        // Arrange
        var source = TreePickerSource(
            string.Empty,
            $", ConfigurationJson = \"{json.Replace("\"", "\\\"", StringComparison.Ordinal)}\"",
            type,
            reports);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    [Theory]
    [InlineData(_publishedContentList, false)]
    [InlineData(_publishedContent, true)]
    public async Task MultiNodeTreePicker_NoConfiguration_RequiresEnumerableAsync(string type, bool reports) {
        // Arrange
        var source = TreePickerSource(string.Empty, string.Empty, type, reports);

        // Act & Assert
        await VerifyCS.VerifyAnalyzerAsync(source);
    }

    private static string TreePickerSource(string declarations, string configuration, string type, bool reports) => $$"""
        using Shorthand.UmbracoCodeFirst.Attributes;
        using Shorthand.UmbracoCodeFirst.PropertyEditors;
        {{declarations}}
        [UCFDataType("Picker", typeof(UmbracoEditors.ContentPicker){{configuration}})]
        public class Picker { }
        public class Page {
            [UCFProperty("Related", "picker")]
            public {{type}} {{(reports ? "[|Related|]" : "Related")}} { get; } = default!;
        }
        """ + _stubs;
}
