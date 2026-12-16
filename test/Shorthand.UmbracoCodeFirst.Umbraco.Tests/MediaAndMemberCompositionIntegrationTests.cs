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
public class MediaAndMemberCompositionIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    public MediaAndMemberCompositionIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task SynchronizeAsync_SampleImageAsset_ComposesMediaMetadata_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var mediaTypeService = scope.ServiceProvider.GetRequiredService<IMediaTypeService>();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);

        // Act
        var imageAsset = mediaTypeService.Get("imageAsset").ShouldNotBeNull();

        // Assert
        imageAsset.ContentTypeCompositionExists("mediaMetadata").ShouldBeTrue();
        imageAsset.CompositionPropertyTypes.Select(property => property.Alias).ShouldContain("credit");
        imageAsset.CompositionPropertyTypes.Select(property => property.Alias).ShouldContain("copyright");
        imageAsset.PropertyTypes.Select(property => property.Alias).ShouldNotContain("credit");
    }

    [Theory]
    [InlineData(CodeFirstDefinitionKind.MediaType)]
    [InlineData(CodeFirstDefinitionKind.MemberType)]
    public async Task SynchronizeAsync_Composition_AddsCompositionAndKeepsItWhenDropped_Async(CodeFirstDefinitionKind kind) {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var suffix = Guid.NewGuid().ToString("N");
        var dataTypeAlias = "ucfCompositionText" + suffix;
        var baseAlias = "ucfCompositionBase" + suffix;
        var composedAlias = "ucfComposed" + suffix;
        CodeFirstDefinition[] Definitions(bool composed) => [
            new(CodeFirstDefinitionKind.DataType, dataTypeAlias, "Composition text " + suffix, "Umbraco.TextBox", [],
                EditorUiAlias: "Umb.PropertyEditorUi.TextBox"),
            new(kind, baseAlias, "Composition base " + suffix, null,
                [new("credit", "Credit", dataTypeAlias)]),
            new(kind, composedAlias, "Composed " + suffix, null,
                [new("title", "Title", dataTypeAlias)],
                CompositionAliases: composed ? [baseAlias] : []),
        ];
        Task<SynchronizationReport> SynchronizeAsync(bool composed) => new CodeFirstSynchronizer(
            new TestRegistry(Definitions(composed)), store, new SynchronizationReportStore(),
            TimeProvider.System, NullLogger<CodeFirstSynchronizer>.Instance)
            .SynchronizeAsync(TestContext.Current.CancellationToken);
        IContentTypeComposition Get(string alias) => (kind == CodeFirstDefinitionKind.MediaType
            ? services.GetRequiredService<IMediaTypeService>().Get(alias)
            : (IContentTypeComposition?)services.GetRequiredService<IMemberTypeService>().Get(alias)).ShouldNotBeNull();

        // Act
        var created = await SynchronizeAsync(composed: true);
        var composedType = Get(composedAlias);
        var unchanged = await SynchronizeAsync(composed: true);
        var dropped = await SynchronizeAsync(composed: false);
        var afterDrop = Get(composedAlias);

        // Assert
        created.Items.Where(item => item.Status == SynchronizationStatus.Failed)
            .Select(item => $"{item.Alias}: {item.Message}").ShouldBeEmpty();
        composedType.ContentTypeCompositionExists(baseAlias).ShouldBeTrue();
        composedType.CompositionPropertyTypes.Select(property => property.Alias).ShouldContain("credit");
        composedType.PropertyTypes.Select(property => property.Alias).ShouldBe(["title"]);
        unchanged.Items.Single(item => item.Alias == composedAlias).Status.ShouldBe(SynchronizationStatus.Unchanged);
        dropped.Items.Single(item => item.Alias == composedAlias).Status.ShouldNotBe(SynchronizationStatus.Failed);
        afterDrop.ContentTypeCompositionExists(baseAlias).ShouldBeTrue();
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
