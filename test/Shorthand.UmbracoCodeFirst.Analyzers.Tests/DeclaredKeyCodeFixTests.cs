using VerifyFixCS = Shorthand.UmbracoCodeFirst.Analyzers.Tests.RoslynUtils.CSharpCodeFixVerifier<Shorthand.UmbracoCodeFirst.Analyzers.DeclaredKeyAnalyzer, Shorthand.UmbracoCodeFirst.Analyzers.DeclaredKeyCodeFixProvider>;

namespace Shorthand.UmbracoCodeFirst.Analyzers.Tests;

public sealed class DeclaredKeyCodeFixTests : AnalyzerTestBase, IDisposable {
    private const string _generatedKey = "9b2e7d41-0c6a-4f38-a5d2-7e1b3c8f6a90";

    public DeclaredKeyCodeFixTests() {
        DeclaredKeyCodeFixProvider.CreateKey = static () => Guid.Parse(_generatedKey);
    }

    public void Dispose() {
        DeclaredKeyCodeFixProvider.CreateKey = Guid.NewGuid;
    }

    [Fact]
    public async Task GenerateKey_InvalidKey_ReplacesItWithNewGuidAsync() {
        // Arrange
        var source = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFElementType("Hero", Key = {|UCF156:"hero"|}, Alias = "hero")]
            public partial class Hero;
            """);
        var fixedSource = Source($$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFElementType("Hero", Key = "{{_generatedKey}}", Alias = "hero")]
            public partial class Hero;
            """);

        // Act & Assert
        await VerifyFixCS.VerifyCodeFixAsync(source, fixedSource, DeclaredKeyCodeFixProvider.GenerateKeyKey);
    }

    [Fact]
    public async Task GenerateKey_InvalidDataTypeKey_ReplacesItWithNewGuidAsync() {
        // Arrange
        var source = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDataType("Text", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox", Key = {|UCF156:"00000000-0000-0000-0000-000000000000"|})]
            public partial class Text;
            """);
        var fixedSource = Source($$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFDataType("Text", "Umbraco.TextBox", "Umb.PropertyEditorUi.TextBox", Key = "{{_generatedKey}}")]
            public partial class Text;
            """);

        // Act & Assert
        await VerifyFixCS.VerifyCodeFixAsync(source, fixedSource, DeclaredKeyCodeFixProvider.GenerateKeyKey);
    }

    [Fact]
    public async Task GenerateKey_DuplicateKey_ReplacesOnlyTheFixedDeclarationAsync() {
        // Arrange
        var source = Source("""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFElementType("Hero", Key = {|UCF157:"3f1c6a2e-8b4d-4e7a-9c5f-1d2e3a4b5c6d"|})]
            public partial class Hero;
            [UCFElementType("Banner", Key = {|UCF157:"3f1c6a2e-8b4d-4e7a-9c5f-1d2e3a4b5c6d"|})]
            public partial class Banner;
            """);
        var fixedSource = Source($$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            [UCFElementType("Hero", Key = "{{_generatedKey}}")]
            public partial class Hero;
            [UCFElementType("Banner", Key = "3f1c6a2e-8b4d-4e7a-9c5f-1d2e3a4b5c6d")]
            public partial class Banner;
            """);

        // Act & Assert
        await VerifyFixCS.VerifyCodeFixAsync(source, fixedSource, DeclaredKeyCodeFixProvider.GenerateKeyKey);
    }
}
