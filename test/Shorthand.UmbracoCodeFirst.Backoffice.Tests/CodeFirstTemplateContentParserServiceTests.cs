using Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;
using Shorthand.UmbracoCodeFirst.Metadata;
using Umbraco.Cms.Core.Services;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Tests;

public class CodeFirstTemplateContentParserServiceTests {
    [Fact]
    public void LayoutTemplateAlias_InnerParserFindsLayout_ReturnsInnerAlias() {
        // Arrange
        const string content = "@{ Layout = \"Master.cshtml\"; }";
        var inner = A.Fake<ITemplateContentParserService>();
        A.CallTo(() => inner.LayoutTemplateAlias(content)).Returns("Master");
        var parser = CreateParser(inner, []);

        // Act
        var result = parser.LayoutTemplateAlias(content);

        // Assert
        result.ShouldBe("Master");
    }

    [Fact]
    public void LayoutTemplateAlias_ContentMatchesRegistryHash_ReturnsRegistryLayoutAlias() {
        // Arrange
        const string content = "@{ Layout = \"../Shared/Layout.cshtml\"; }";
        var parser = CreateParser(NullParser(), [
            Template("Features_Blog_Post", CodeFirstTemplateLayouts.Hash(content), "Features_Shared_Layout"),
        ]);

        // Act
        var result = parser.LayoutTemplateAlias(content);

        // Assert
        result.ShouldBe("Features_Shared_Layout");
    }

    [Fact]
    public void LayoutTemplateAlias_ContentRegisteredByStore_ReturnsRegisteredLayoutAlias() {
        // Arrange
        const string content = "@{ Layout = \"Parts/Layout.cshtml\"; }";
        var layouts = new CodeFirstTemplateLayouts(new TestRegistry([]));
        layouts.Register(CodeFirstTemplateLayouts.Hash(content), "Features_Parts_Layout");
        var parser = new CodeFirstTemplateContentParserService(
            NullParser(), layouts, NoKeyValues(), "Views");

        // Act
        var result = parser.LayoutTemplateAlias(content);

        // Assert
        result.ShouldBe("Features_Parts_Layout");
    }

    [Fact]
    public void LayoutTemplateAlias_ContentMatchesRegistryHashWithoutLayout_ReturnsNull() {
        // Arrange
        const string content = "@{ Layout = \"~/Shared/Layout.cshtml\"; }";
        var parser = CreateParser(NullParser(), [
            Template("article", CodeFirstTemplateLayouts.Hash(content), null),
            Template("Shared_Layout", "other", null),
        ]);

        // Act
        var result = parser.LayoutTemplateAlias(content);

        // Assert
        result.ShouldBeNull();
    }

    [Theory]
    [InlineData("@{ Layout = \"~/Views/Shared/Layout.cshtml\"; }")]
    [InlineData("@{ Layout = \"/Views/Shared/Layout.CSHTML\"; }")]
    [InlineData("@{ Layout = \"Shared/Layout.cshtml\"; }")]
    [InlineData("@{ Layout = \"./Shared/../Shared/Layout.cshtml\"; }")]
    public void LayoutTemplateAlias_EditedContentWithRegistryLayoutPath_ReturnsFlattenedAlias(string content) {
        // Arrange
        var parser = CreateParser(NullParser(), [Template("Shared_Layout", "hash", null)]);

        // Act
        var result = parser.LayoutTemplateAlias(content);

        // Assert
        result.ShouldBe("Shared_Layout");
    }

    [Fact]
    public void LayoutTemplateAlias_EditedContentWithOwnedLayoutPath_ReturnsFlattenedAlias() {
        // Arrange
        var keyValues = NoKeyValues();
        A.CallTo(() => keyValues.GetValue(CodeFirstTemplatePaths.OwnershipKey("Shared_Layout")))
            .Returns(Guid.NewGuid().ToString("D"));
        var parser = new CodeFirstTemplateContentParserService(NullParser(),
            new CodeFirstTemplateLayouts(new TestRegistry([])), keyValues, "Views");

        // Act
        var result = parser.LayoutTemplateAlias("@{ Layout = \"~/Views/Shared/Layout.cshtml\"; }");

        // Assert
        result.ShouldBe("Shared_Layout");
    }

    [Fact]
    public void LayoutTemplateAlias_CustomViewsRoot_ResolvesAppRelativePathFromThatRoot() {
        // Arrange
        var parser = new CodeFirstTemplateContentParserService(NullParser(),
            new CodeFirstTemplateLayouts(new TestRegistry([Template("Shared_Layout", "hash", null)])),
            NoKeyValues(), "Site/Templates");

        // Act
        var inRoot = parser.LayoutTemplateAlias("@{ Layout = \"~/Site/Templates/Shared/Layout.cshtml\"; }");
        var outsideRoot = parser.LayoutTemplateAlias("@{ Layout = \"~/Views/Shared/Layout.cshtml\"; }");

        // Assert
        inRoot.ShouldBe("Shared_Layout");
        outsideRoot.ShouldBeNull();
    }

    [Theory]
    [InlineData("@{ Layout = \"~/Views/Shared/Other.cshtml\"; }")]
    [InlineData("@{ Layout = \"~/Pages/Shared/Layout.cshtml\"; }")]
    [InlineData("@{ Layout = \"../Shared/Layout.cshtml\"; }")]
    [InlineData("@* @{ Layout = \"Shared/Layout.cshtml\"; } *@")]
    [InlineData("<!-- @{ Layout = \"Shared/Layout.cshtml\"; } -->")]
    [InlineData("@{ Layout = null; }")]
    [InlineData("")]
    public void LayoutTemplateAlias_PathIsNotACodeFirstTemplate_ReturnsNull(string content) {
        // Arrange
        var parser = CreateParser(NullParser(), [Template("Shared_Layout", "hash", null)]);

        // Act
        var result = parser.LayoutTemplateAlias(content);

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public void MasterTemplateAlias_PathLayout_ReturnsSameAsLayoutTemplateAlias() {
        // Arrange
        ITemplateContentParserService parser = CreateParser(NullParser(),
            [Template("Shared_Layout", "hash", null)]);

        // Act
#pragma warning disable CS0618 // The obsolete member is still part of the interface.
        var result = parser.MasterTemplateAlias("@{ Layout = \"Shared/Layout.cshtml\"; }");
#pragma warning restore CS0618

        // Assert
        result.ShouldBe("Shared_Layout");
    }

    private static CodeFirstTemplateContentParserService CreateParser(
            ITemplateContentParserService inner,
            IReadOnlyList<CodeFirstDefinition> definitions) =>
        new(inner, new CodeFirstTemplateLayouts(new TestRegistry(definitions)), NoKeyValues(), "Views");

    private static ITemplateContentParserService NullParser() {
        var parser = A.Fake<ITemplateContentParserService>();
        A.CallTo(() => parser.LayoutTemplateAlias(A<string?>._)).Returns(null);
        return parser;
    }

    private static IKeyValueService NoKeyValues() {
        var keyValues = A.Fake<IKeyValueService>();
        A.CallTo(() => keyValues.GetValue(A<string>._)).Returns(null);
        return keyValues;
    }

    private static CodeFirstDefinition Template(string alias, string contentHash, string? layoutAlias) =>
        new(CodeFirstDefinitionKind.Template, alias, alias, null, [], TemplateContentHash: contentHash,
            TemplateLayoutAlias: layoutAlias);

    private sealed class TestRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; }

        public TestRegistry(IReadOnlyList<CodeFirstDefinition> definitions) {
            Definitions = definitions;
        }
    }
}
