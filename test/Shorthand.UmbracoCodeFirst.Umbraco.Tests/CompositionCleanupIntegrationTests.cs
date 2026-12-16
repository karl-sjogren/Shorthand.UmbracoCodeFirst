using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Backoffice.Cleanup;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.Services;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class CompositionCleanupIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private const string _dataTypeAlias = "integrationCompositionCleanupText";
    private const string _compositionAlias = "integrationCompositionCleanupSeo";
    private const string _pageAlias = "integrationCompositionCleanupPage";
    private const string _propertyAlias = "integrationCompositionCleanupSeoTitle";
    private readonly UmbracoIntegrationFixture _fixture;

    public CompositionCleanupIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task ApplyAsync_CompositionNoLongerDeclared_KeepsCompositionAndContentUntilCleanup_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var contentTypeService = services.GetRequiredService<IContentTypeService>();
        var contentService = services.GetRequiredService<IContentService>();
        var token = TestContext.Current.CancellationToken;

        var dataType = new CodeFirstDefinition(
            CodeFirstDefinitionKind.DataType, _dataTypeAlias, "Integration Composition Cleanup Text", "Umbraco.TextBox", [],
            EditorUiAlias: "Umb.PropertyEditorUi.TextBox");
        var composition = new CodeFirstDefinition(
            CodeFirstDefinitionKind.DocumentType, _compositionAlias, "Integration Composition Cleanup SEO", null,
            [new(_propertyAlias, "SEO title", _dataTypeAlias)]);
        var page = new CodeFirstDefinition(
            CodeFirstDefinitionKind.DocumentType, _pageAlias, "Integration Composition Cleanup Page", null, [],
            new CodeFirstTypeSettings(AllowAsRoot: true),
            CompositionAliases: [_compositionAlias]);
        var pageWithoutComposition = page with { CompositionAliases = [] };

        await store.ApplyAsync(dataType, token);
        await store.ApplyAsync(composition, token);
        await store.ApplyAsync(page, token);
        var content = contentService.Create("Composition cleanup page", -1, _pageAlias);
        content.SetValue(_propertyAlias, "Stored SEO title");
        contentService.Save(content).Success.ShouldBeTrue();

        // Act
        var status = await store.ApplyAsync(pageWithoutComposition, token);
        var repeatedStatus = await store.ApplyAsync(pageWithoutComposition, token);
        var synchronizedPage = contentTypeService.Get(_pageAlias);
        var reloadedContent = contentService.GetById(content.Key);
        var cleanup = ActivatorUtilities.CreateInstance<CodeFirstCleanupService>(
            services,
            new TestRegistry([dataType, composition, pageWithoutComposition]));
        var preview = await cleanup.PreviewAsync();

        // Assert
        status.Status.ShouldBe(SynchronizationStatus.Unchanged);
        repeatedStatus.Status.ShouldBe(SynchronizationStatus.Unchanged);
        synchronizedPage.ShouldNotBeNull();
        synchronizedPage!.CompositionAliases().ShouldContain(_compositionAlias);
        reloadedContent.ShouldNotBeNull();
        reloadedContent!.GetValue<string>(_propertyAlias).ShouldBe("Stored SEO title");
        preview.Items.Where(item => item.ParentAlias == _pageAlias).ShouldBe([
            new CodeFirstCleanupItem("Composition", _compositionAlias, "Integration Composition Cleanup SEO", _pageAlias),
        ]);
    }

    private sealed class TestRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; }

        public TestRegistry(IReadOnlyList<CodeFirstDefinition> definitions) {
            Definitions = definitions;
        }
    }
}
