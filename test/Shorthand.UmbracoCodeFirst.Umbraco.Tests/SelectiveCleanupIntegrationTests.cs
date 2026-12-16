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
public class SelectiveCleanupIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private const string _dataTypeAlias = "integrationSelectiveCleanupText";
    private const string _documentAlias = "integrationSelectiveCleanupPage";
    private const string _propertyAlias = "integrationSelectiveCleanupHeading";
    private readonly UmbracoIntegrationFixture _fixture;

    public SelectiveCleanupIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task ApplyAsync_OneOfTwoHandAddedPropertiesSelected_RemovesOnlyThatProperty_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var contentTypeService = services.GetRequiredService<IContentTypeService>();
        var dataTypeService = services.GetRequiredService<IDataTypeService>();
        var shortStringHelper = services.GetRequiredService<IShortStringHelper>();
        var token = TestContext.Current.CancellationToken;

        var dataType = new CodeFirstDefinition(
            CodeFirstDefinitionKind.DataType, _dataTypeAlias, "Integration Selective Cleanup Text", "Umbraco.TextBox", [],
            EditorUiAlias: "Umb.PropertyEditorUi.TextBox");
        var document = new CodeFirstDefinition(
            CodeFirstDefinitionKind.DocumentType, _documentAlias, "Integration Selective Cleanup Page", null,
            [new(_propertyAlias, "Heading", _dataTypeAlias, GroupAlias: "content", GroupName: "Content")]);

        await store.ApplyAsync(dataType, token);
        await store.ApplyAsync(document, token);
        var textDataType = (await dataTypeService.GetAllAsync())
            .Single(candidate => candidate.Name == "Integration Selective Cleanup Text");
        var persistedDocument = contentTypeService.Get(_documentAlias).ShouldNotBeNull();
        persistedDocument.AddPropertyGroup("manual", "Manual");
        foreach(var (alias, name) in new[] { ("removeMe", "Remove me"), ("keepMe", "Keep me") }) {
            persistedDocument.AddPropertyType(
                new PropertyType(shortStringHelper, textDataType, alias) { Name = name },
                "manual",
                "Manual");
        }

        var update = await contentTypeService.UpdateAsync(persistedDocument, Constants.Security.SuperUserKey);
        update.Result.ShouldBe(ContentTypeOperationStatus.Success);
        var cleanup = CreateCleanupService(services, [dataType, document]);
        var preview = await cleanup.PreviewAsync();
        var removeMe = preview.Items.Single(item => item.Alias == "removeMe");
        var group = preview.Items.Single(item => item.Kind == "Group" && item.Alias == "manual");

        // Act
        var result = await cleanup.ApplyAsync([removeMe.Key, group.Key]);
        var cleanedDocument = contentTypeService.Get(_documentAlias);

        // Assert
        preview.Items.Count.ShouldBe(3);
        result.Failed.ShouldBeEmpty();
        result.Removed.ShouldBe([removeMe]);
        result.Skipped.ShouldHaveSingleItem().Item.ShouldBe(group);
        cleanedDocument.ShouldNotBeNull();
        cleanedDocument!.PropertyTypes.Select(property => property.Alias)
            .ShouldBe([_propertyAlias, "keepMe"], ignoreOrder: true);
        cleanedDocument.PropertyGroups.Select(propertyGroup => propertyGroup.Alias)
            .ShouldBe(["content", "manual"], ignoreOrder: true);
    }

    // Real services for the document type, but no other types, data types or webhooks, so applying the cleanup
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
