using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.Services;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class MandatoryMessageIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    public MandatoryMessageIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task SynchronizeAsync_SampleMemberProfile_AppliesMandatoryMessage_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var memberTypeService = scope.ServiceProvider.GetRequiredService<IMemberTypeService>();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);

        // Act
        var memberProfile = memberTypeService.Get("memberProfile").ShouldNotBeNull();

        // Assert
        var displayName = memberProfile.PropertyTypes.Single(property => property.Alias == "displayName");
        displayName.Mandatory.ShouldBeTrue();
        displayName.MandatoryMessage.ShouldBe("Please enter a display name.");
    }

    [Fact]
    public async Task SynchronizeAsync_MandatoryMessage_AppliesAndClearsMessage_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var contentTypeService = services.GetRequiredService<IContentTypeService>();
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var suffix = Guid.NewGuid().ToString("N");
        var dataTypeAlias = "ucfMandatoryText" + suffix;
        var documentAlias = "ucfMandatoryPage" + suffix;
        CodeFirstDefinition[] Definitions(string? message) => [
            new(CodeFirstDefinitionKind.DataType, dataTypeAlias, "Mandatory text " + suffix, "Umbraco.TextBox", [],
                EditorUiAlias: "Umb.PropertyEditorUi.TextBox"),
            new(CodeFirstDefinitionKind.DocumentType, documentAlias, "Mandatory page " + suffix, null,
                [new("heading", "Heading", dataTypeAlias, Mandatory: true, MandatoryMessage: message)]),
        ];
        Task<SynchronizationReport> SynchronizeAsync(string? message) => new CodeFirstSynchronizer(
            new TestRegistry(Definitions(message)), store, new SynchronizationReportStore(),
            TimeProvider.System, NullLogger<CodeFirstSynchronizer>.Instance)
            .SynchronizeAsync(TestContext.Current.CancellationToken);

        // Act
        var created = await SynchronizeAsync("Enter a heading");
        var applied = contentTypeService.Get(documentAlias).ShouldNotBeNull();
        var unchanged = await SynchronizeAsync("Enter a heading");
        var updated = await SynchronizeAsync(null);
        var cleared = contentTypeService.Get(documentAlias).ShouldNotBeNull();

        // Assert
        created.FailedCount.ShouldBe(0);
        applied.PropertyTypes.Single().MandatoryMessage.ShouldBe("Enter a heading");
        unchanged.Items.Single(item => item.Alias == documentAlias).Status.ShouldBe(SynchronizationStatus.Unchanged);
        updated.Items.Single(item => item.Alias == documentAlias).Status.ShouldBe(SynchronizationStatus.Updated);
        cleared.PropertyTypes.Single().MandatoryMessage.ShouldBeNullOrEmpty();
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
