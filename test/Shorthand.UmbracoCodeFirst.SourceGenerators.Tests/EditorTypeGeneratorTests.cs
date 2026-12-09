using Microsoft.CodeAnalysis;

namespace Shorthand.UmbracoCodeFirst.SourceGenerators.Tests;

public class EditorTypeGeneratorTests {
    [Theory]
    [InlineData("typeof(UmbracoEditors.TextBox.Configuration)", "", "Shorthand.UmbracoCodeFirst.PropertyEditors.UmbracoEditors.TextBox.Configuration", "'Alias' and 'UiAlias'")]
    [InlineData("typeof(MyEditor)", "public static class MyEditor { public const string Alias = \"My.Editor\"; }", "MyEditor", "'UiAlias'")]
    [InlineData("typeof(MyEditor)", "public static class MyEditor { public const string Alias = \"\"; public const string UiAlias = \"My.Editor.Ui\"; }", "MyEditor", "'Alias'")]
    [InlineData("typeof(MyEditor)", "public static class MyEditor { internal const string Alias = \"My.Editor\"; public const string UiAlias = \"My.Editor.Ui\"; }", "MyEditor", "'Alias'")]
    [InlineData("typeof(MyEditor)", "public static class MyEditor { public static readonly string Alias = \"My.Editor\"; public const string UiAlias = \"My.Editor.Ui\"; }", "MyEditor", "'Alias'")]
    public void Generator_EditorTypeWithoutAliasConstants_ReportsUCF138(string editor, string declarations, string displayName, string missing) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Shorthand.UmbracoCodeFirst.PropertyEditors;
            {{declarations}}
            [UCFDataType("Heading", {{editor}})]
            public partial class HeadingDataType;
            """;

        // Act
        var (diagnostics, _) = DataTypeConfigurationCreationTests.Generate(source);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("UCF138");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Error);
        diagnostic.GetMessage().ShouldBe(
            $"'{displayName}' is not a property editor type: Data Type 'Heading' needs it to declare a non-empty public constant string {missing}; "
            + "pass an editor type such as UmbracoEditors.TextBox, or the editor and UI aliases as strings");
        diagnostic.Location.SourceTree.ShouldNotBeNull().GetText(TestContext.Current.CancellationToken)
            .ToString(diagnostic.Location.SourceSpan).ShouldStartWith("UCFDataType(\"Heading\"");
    }

    [Theory]
    [InlineData("typeof(UmbracoEditors.TextBox)", "")]
    [InlineData("typeof(MyEditor)", "public static class MyEditor { public const string Alias = \"My.Editor\"; public const string UiAlias = \"My.Editor.Ui\"; }")]
    [InlineData("\"My.Editor\", \"My.Editor.Ui\"", "")]
    public void Generator_ValidEditor_ReportsNothing(string editor, string declarations) {
        // Arrange
        var source = $$"""
            using Shorthand.UmbracoCodeFirst.Attributes;
            using Shorthand.UmbracoCodeFirst.PropertyEditors;
            {{declarations}}
            [UCFDataType("Heading", {{editor}})]
            public partial class HeadingDataType;
            """;

        // Act
        var (diagnostics, registry) = DataTypeConfigurationCreationTests.Generate(source);

        // Assert
        diagnostics.ShouldBeEmpty();
        registry.ShouldNotContain("EditorAlias: \"\"");
    }
}
