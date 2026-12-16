using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class VariationIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    public VariationIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task SynchronizeAsync_SampleBlogPost_VariesByCulture_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var contentTypeService = scope.ServiceProvider.GetRequiredService<IContentTypeService>();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);

        // Act
        var blogPost = contentTypeService.Get("blogPost").ShouldNotBeNull();

        // Assert
        blogPost.Variations.ShouldBe(ContentVariation.Culture);
        blogPost.PropertyTypes.Single(property => property.Alias == "mainHeading").Variations.ShouldBe(ContentVariation.Culture);
        blogPost.PropertyTypes.Single(property => property.Alias == "mainContent").Variations.ShouldBe(ContentVariation.Culture);
        blogPost.PropertyTypes.Single(property => property.Alias == "publishDate").Variations.ShouldBe(ContentVariation.Nothing);
    }

    [Fact]
    public async Task SynchronizeAsync_PropertyVariations_AppliesAndUpdatesVariation_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var contentTypeService = services.GetRequiredService<IContentTypeService>();
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var suffix = Guid.NewGuid().ToString("N");
        var dataTypeAlias = "ucfVariationText" + suffix;
        var documentAlias = "ucfVariationPage" + suffix;
        CodeFirstDefinition[] Definitions(string headingVariations) => [
            new(CodeFirstDefinitionKind.DataType, dataTypeAlias, "Variation text " + suffix, "Umbraco.TextBox", [],
                EditorUiAlias: "Umb.PropertyEditorUi.TextBox"),
            new(CodeFirstDefinitionKind.DocumentType, documentAlias, "Variation page " + suffix, null,
                [
                    new("heading", "Heading", dataTypeAlias, Variations: headingVariations),
                    new("code", "Code", dataTypeAlias, SortOrder: 1),
                ],
                new CodeFirstTypeSettings(Variations: "Culture")),
        ];
        Task<SynchronizationReport> SynchronizeAsync(string headingVariations) => new CodeFirstSynchronizer(
            new TestRegistry(Definitions(headingVariations)), store, new SynchronizationReportStore(),
            TimeProvider.System, NullLogger<CodeFirstSynchronizer>.Instance)
            .SynchronizeAsync(TestContext.Current.CancellationToken);

        // Act
        var created = await SynchronizeAsync("Culture");
        var variant = contentTypeService.Get(documentAlias).ShouldNotBeNull();
        var unchanged = await SynchronizeAsync("Culture");
        var updated = await SynchronizeAsync("Invariant");
        var invariant = contentTypeService.Get(documentAlias).ShouldNotBeNull();

        // Assert
        created.FailedCount.ShouldBe(0);
        variant.Variations.ShouldBe(ContentVariation.Culture);
        variant.PropertyTypes.Single(property => property.Alias == "heading").Variations.ShouldBe(ContentVariation.Culture);
        variant.PropertyTypes.Single(property => property.Alias == "code").Variations.ShouldBe(ContentVariation.Nothing);
        unchanged.Items.Single(item => item.Alias == documentAlias).Status.ShouldBe(SynchronizationStatus.Unchanged);
        updated.Items.Single(item => item.Alias == documentAlias).Status.ShouldBe(SynchronizationStatus.Updated);
        invariant.PropertyTypes.Single(property => property.Alias == "heading").Variations.ShouldBe(ContentVariation.Nothing);
    }

    private void EnsureEnabled() {
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }
    }

    private sealed class TestRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; }

        public TestRegistry(IReadOnlyList<CodeFirstDefinition> definitions) {
            Definitions = definitions;
        }
    }
}
