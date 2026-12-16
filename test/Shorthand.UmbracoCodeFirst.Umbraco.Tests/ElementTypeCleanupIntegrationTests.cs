using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Backoffice.Cleanup;
using Shorthand.UmbracoCodeFirst.Backoffice.Contracts;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Strings;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class ElementTypeCleanupIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private const string _dataTypeAlias = "integrationElementCleanupText";
    private const string _elementAlias = "integrationElementCleanupBlock";
    private const string _propertyAlias = "integrationElementCleanupHeading";
    private readonly UmbracoIntegrationFixture _fixture;

    public ElementTypeCleanupIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task ApplyAsync_PropertyAddedByHandToOwnedElementType_IsPreviewedAndRemoved_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var contentTypeService = services.GetRequiredService<IContentTypeService>();
        var dataTypeService = services.GetRequiredService<IDataTypeService>();
        var token = TestContext.Current.CancellationToken;

        var dataType = new CodeFirstDefinition(
            CodeFirstDefinitionKind.DataType, _dataTypeAlias, "Integration Element Cleanup Text", "Umbraco.TextBox", [],
            EditorUiAlias: "Umb.PropertyEditorUi.TextBox");
        var element = new CodeFirstDefinition(
            CodeFirstDefinitionKind.DocumentType, _elementAlias, "Integration Element Cleanup Block", null,
            [new(_propertyAlias, "Heading", _dataTypeAlias, GroupAlias: "content", GroupName: "Content")],
            new CodeFirstTypeSettings(IsElement: true));

        await store.ApplyAsync(dataType, token);
        await store.ApplyAsync(element, token);
        var textDataType = (await dataTypeService.GetAllAsync())
            .Single(candidate => candidate.Name == "Integration Element Cleanup Text");
        var persistedElement = contentTypeService.Get(_elementAlias).ShouldNotBeNull();
        persistedElement.IsElement.ShouldBeTrue();
        persistedElement.AddPropertyGroup("manual", "Manual");
        persistedElement.AddPropertyType(
            new PropertyType(services.GetRequiredService<IShortStringHelper>(), textDataType, "manualProperty") {
                Name = "Manual property",
            },
            "manual",
            "Manual");
        var update = await contentTypeService.UpdateAsync(persistedElement, Constants.Security.SuperUserKey);
        update.Result.ShouldBe(ContentTypeOperationStatus.Success);
        var cleanup = CreateCleanupService(services, [dataType, element]);

        // Act
        var preview = await cleanup.PreviewAsync();
        var result = await cleanup.ApplyAsync();
        var cleanedElement = contentTypeService.Get(_elementAlias);

        // Assert
        CodeFirstCleanupItem[] expected = [
            new("Property", "manualProperty", "Manual property", _elementAlias),
            new("Group", "manual", "Manual", _elementAlias),
        ];
        preview.Items.ShouldBe(expected);
        result.Failed.ShouldBeEmpty();
        result.Removed.ShouldBe(expected, ignoreOrder: true);
        cleanedElement.ShouldNotBeNull();
        cleanedElement!.PropertyTypes.Select(property => property.Alias).ShouldBe([_propertyAlias]);
        cleanedElement.PropertyGroups.Select(group => group.Alias).ShouldBe(["content"]);
    }

    // Real services for the element type, but no other types, data types or webhooks, so applying the cleanup
    // never touches definitions created by other tests in the shared database.
    private static CodeFirstCleanupService CreateCleanupService(
            IServiceProvider services,
            IReadOnlyList<CodeFirstDefinition> definitions) {
        var dataTypes = A.Fake<IDataTypeService>();
        A.CallTo(() => dataTypes.GetAllAsync()).Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentTypes = A.Fake<IContentTypeService>(options =>
            options.Wrapping(services.GetRequiredService<IContentTypeService>()));
        A.CallTo(() => contentTypes.GetAll()).Returns([]);
        var mediaTypes = A.Fake<IMediaTypeService>();
        A.CallTo(() => mediaTypes.GetAll()).Returns([]);
        var memberTypes = A.Fake<IMemberTypeService>();
        A.CallTo(() => memberTypes.GetAll()).Returns([]);
        var keyValueService = A.Fake<IKeyValueService>();
        A.CallTo(() => keyValueService.FindByKeyPrefix(A<string>._)).Returns(new Dictionary<string, string?>());
        return new CodeFirstCleanupService(
            new TestRegistry(definitions), dataTypes, contentTypes, mediaTypes, memberTypes,
            services.GetRequiredService<ICodeFirstOwnershipStore>(),
            A.Fake<IWebhookService>(), keyValueService);
    }

    private sealed class TestRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; }

        public TestRegistry(IReadOnlyList<CodeFirstDefinition> definitions) {
            Definitions = definitions;
        }
    }
}
