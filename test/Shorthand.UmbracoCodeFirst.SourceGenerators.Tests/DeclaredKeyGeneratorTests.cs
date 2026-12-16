using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Shorthand.UmbracoCodeFirst.SourceGenerators.Tests;

public class DeclaredKeyGeneratorTests {
    private const string _attributes = """
        namespace Shorthand.UmbracoCodeFirst.Attributes
        {
            public sealed class UCFElementTypeAttribute : global::System.Attribute
            {
                public UCFElementTypeAttribute(string name) { }
                public string? Alias { get; set; }
                public string? Key { get; set; }
            }

            public sealed class UCFDataTypeAttribute : global::System.Attribute
            {
                public UCFDataTypeAttribute(string name, string editorAlias, string editorUiAlias) { }
                public string? Alias { get; set; }
                public string? Key { get; set; }
            }
        }
        """;

    [Fact]
    public void GenerateRegistry_TypeAndDataTypeWithKey_EmitsNormalizedKeys() {
        // Arrange
        const string source = """
            namespace Example
            {
                [Shorthand.UmbracoCodeFirst.Attributes.UCFElementType("Card", Key = "{3F1C6A2E-8B4D-4E7A-9C5F-1D2E3A4B5C6D}")]
                public partial class Card;

                [Shorthand.UmbracoCodeFirst.Attributes.UCFDataType("Text", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox", Key = "8a7b6c5d-4e3f-4a1b-9c2d-0e1f2a3b4c5d")]
                public partial class TextDataType;
            }
            """;

        // Act
        var registrySource = GenerateRegistry(source);

        // Assert
        registrySource.ShouldContain("Key: new global::System.Guid(\"3f1c6a2e-8b4d-4e7a-9c5f-1d2e3a4b5c6d\")");
        registrySource.ShouldContain("Key: new global::System.Guid(\"8a7b6c5d-4e3f-4a1b-9c2d-0e1f2a3b4c5d\")");
    }

    [Theory]
    [InlineData("""Key = "not-a-guid", """)]
    [InlineData("""Key = "00000000-0000-0000-0000-000000000000", """)]
    [InlineData("")]
    public void GenerateRegistry_MissingOrInvalidKey_EmitsNoKey(string keyArgument) {
        // Arrange
        var source = $$"""
            namespace Example
            {
                [Shorthand.UmbracoCodeFirst.Attributes.UCFElementType("Card", {{keyArgument}}Alias = "card")]
                public partial class Card;
            }
            """;

        // Act
        var registrySource = GenerateRegistry(source);

        // Assert
        registrySource.ShouldContain("\"card\"");
        registrySource.ShouldNotContain("Key:");
    }

    private static string GenerateRegistry(string source) {
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new CodeFirstRegistryGenerator().AsSourceGenerator());
        var compilation = CSharpCompilation.Create(
            "GeneratorTests",
            [
                CSharpSyntaxTree.ParseText(_attributes, cancellationToken: TestContext.Current.CancellationToken),
                CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)
            ],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        return driver
            .RunGenerators(compilation, TestContext.Current.CancellationToken)
            .GetRunResult()
            .Results
            .Single()
            .GeneratedSources
            .Single(generatedSource => generatedSource.HintName == "CodeFirstRegistry.g.cs")
            .SourceText
            .ToString();
    }
}
