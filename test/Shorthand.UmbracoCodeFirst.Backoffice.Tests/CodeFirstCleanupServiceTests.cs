using Shorthand.UmbracoCodeFirst.Backoffice.Cleanup;
using Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;
using Shorthand.UmbracoCodeFirst.Metadata;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Strings;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Tests;

public class CodeFirstCleanupServiceTests {
    private static readonly Guid _imageAssetKey = new("5b0f9a52-2c55-4d8e-9a7e-3f0a5f8a1c11");

    [Fact]
    public async Task PreviewAsync_OwnedWebhookNoLongerDeclared_ListsItAndCleanupDeletesIt_Async() {
        // Arrange
        var dataTypes = A.Fake<IDataTypeService>();
        A.CallTo(() => dataTypes.GetAllAsync()).Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentTypes = A.Fake<IContentTypeService>();
        A.CallTo(() => contentTypes.GetAll()).Returns([]);
        var obsoleteKey = Guid.NewGuid();
        var declaredKey = Guid.NewGuid();
        var deletedKey = Guid.NewGuid();
        var values = new Dictionary<string, string?> {
            [CodeFirstWebhookDefinitionStore.OwnershipKey("oldHook")] = obsoleteKey.ToString(),
            [CodeFirstWebhookDefinitionStore.OwnershipKey("search")] = declaredKey.ToString(),
            [CodeFirstWebhookDefinitionStore.OwnershipKey("alreadyDeleted")] = deletedKey.ToString(),
        };
        var keyValueService = A.Fake<IKeyValueService>();
        A.CallTo(() => keyValueService.GetValue(A<string>._)).ReturnsLazily((string key) => values.GetValueOrDefault(key));
        A.CallTo(() => keyValueService.FindByKeyPrefix(CodeFirstWebhookDefinitionStore.OwnershipKeyPrefix)).Returns(values);
        var webhookService = A.Fake<IWebhookService>();
        var obsolete = new Webhook("https://example.com/") { Name = "Old hook" };
        A.CallTo(() => webhookService.GetAsync(obsoleteKey)).Returns(obsolete);
        A.CallTo(() => webhookService.GetAsync(declaredKey)).Returns(new Webhook("https://example.com/") { Name = "Search" });
        A.CallTo(() => webhookService.GetAsync(deletedKey)).Returns((IWebhook?)null);
        A.CallTo(() => webhookService.DeleteAsync(obsoleteKey))
            .Returns(Attempt.SucceedWithStatus<IWebhook?, WebhookOperationStatus>(WebhookOperationStatus.Success, obsolete));
        var service = CreateService(dataTypes, contentTypes, [
            new(CodeFirstDefinitionKind.Webhook, "search", "Search", null, []),
        ], keyValueService, webhookService: webhookService);

        // Act
        var preview = await service.PreviewAsync();
        var result = await service.ApplyAsync();

        // Assert
        var item = preview.Items.ShouldHaveSingleItem();
        item.Kind.ShouldBe("Webhook");
        item.Alias.ShouldBe("oldhook");
        item.Name.ShouldBe("Old hook");
        result.RemovedCount.ShouldBe(1);
        A.CallTo(() => webhookService.DeleteAsync(obsoleteKey)).MustHaveHappenedOnceExactly();
        A.CallTo(() => webhookService.DeleteAsync(declaredKey)).MustNotHaveHappened();
    }

    [Fact]
    public async Task PreviewAsync_PreservesTabWithNestedGroup_Async() {
        // Arrange
        var dataTypes = A.Fake<IDataTypeService>();
        var contentTypes = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypes.GetAllAsync()).Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType("page", "Page", "shorthand.umbraco-codefirst:page");
        contentType.AddPropertyGroup("manualTab", "Manual tab");
        contentType.PropertyGroups.Single(group => group.Alias == "manualTab").Type = PropertyGroupType.Tab;
        contentType.AddPropertyGroup("manualTab/manualGroup", "Manual group");
        A.CallTo(() => contentTypes.GetAll()).Returns([AsContentType(contentType)]);
        var service = CreateService(dataTypes, contentTypes, [
            new(CodeFirstDefinitionKind.DocumentType, "page", "Page", null, []),
        ]);

        // Act
        var preview = await service.PreviewAsync();

        // Assert
        preview.Items.ShouldNotContain(item => item.Alias == "manualTab");
        preview.Items.ShouldContain(item => item.Alias == "manualTab/manualGroup");
    }

    [Fact]
    public async Task PreviewAsync_PreservesConfiguredCollectionDataType_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        var dataType = A.Fake<IDataType>();
        A.CallTo(() => dataType.ConfigurationData).Returns(new Dictionary<string, object> {
            ["shorthand.umbraco-codefirst"] = "collection:DocumentType:articles",
        });
        A.CallTo(() => dataTypeService.GetAllAsync()).Returns(Task.FromResult<IEnumerable<IDataType>>([dataType]));
        A.CallTo(() => contentTypeService.GetAll()).Returns([]);
        var service = CreateService(dataTypeService, contentTypeService, [
            new(CodeFirstDefinitionKind.DocumentType, "articles", "Articles", null, [],
                new CodeFirstTypeSettings(Collection: new CodeFirstCollectionSettings("{}", true, true, 10))),
        ]);

        // Act
        var preview = await service.PreviewAsync();

        // Assert
        preview.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task PreviewAsync_WhenNoOwnedItemsAreObsolete_ReturnsEmptyCleanupList_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        A.CallTo(() => contentTypeService.GetAll()).Returns([]);
        var service = CreateService(dataTypeService, contentTypeService, []);

        // Act
        var result = await service.PreviewAsync();

        // Assert
        result.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task PreviewAsync_WhenOwnedDocumentTypeHasObsoleteMembers_ReturnsPropertiesAndGroups_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "productPage",
            "Product Page",
            "shorthand.umbraco-codefirst:productPage");
        AddProperty(contentType, "current", "Current", "currentGroup");
        AddProperty(contentType, "obsolete", "Obsolete", "obsoleteGroup");
        contentType.AddPropertyGroup("obsoleteEmpty", "Obsolete empty");
        A.CallTo(() => contentTypeService.GetAll())
            .Returns([AsContentType(contentType)]);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(
                CodeFirstDefinitionKind.DocumentType,
                "productPage",
                "Product Page",
                null,
                [new("current", "Current", "text", GroupAlias: "currentGroup")])]);

        // Act
        var result = await service.PreviewAsync();

        // Assert
        result.Items.ShouldBe([
            new("Property", "obsolete", "Obsolete", "productPage"),
            new("Group", "obsoleteGroup", "obsoleteGroup", "productPage"),
            new("Group", "obsoleteEmpty", "Obsolete empty", "productPage"),
        ]);
    }

    [Fact]
    public async Task PreviewAsync_IgnoresUnownedDocumentTypesAndReportsObsoleteDataTypes_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        var dataType = A.Fake<IDataType>();
        A.CallTo(() => dataType.ConfigurationData)
            .Returns(new Dictionary<string, object> {
                ["shorthand.umbraco-codefirst"] = "obsoleteText",
            });
        A.CallTo(() => dataType.Name).Returns("Obsolete text");
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([dataType]));
        var manualContentType = CreateContentType("manual", "Manual", null);
        A.CallTo(() => contentTypeService.GetAll())
            .Returns([AsContentType(manualContentType)]);
        var service = CreateService(dataTypeService, contentTypeService, []);

        // Act
        var result = await service.PreviewAsync();

        // Assert
        result.Items.ShouldBe([
            new("DataType", "obsoleteText", "Obsolete text"),
        ]);
    }

    [Fact]
    public async Task PreviewAsync_ReportsOwnedDocumentTypeMissingFromRegistry_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "obsoletePage",
            "Obsolete Page",
            "shorthand.umbraco-codefirst:obsoletePage");
        A.CallTo(() => contentTypeService.GetAll())
            .Returns([AsContentType(contentType)]);
        var service = CreateService(dataTypeService, contentTypeService, []);

        // Act
        var result = await service.PreviewAsync();

        // Assert
        result.Items.ShouldBe([
            new("DocumentType", "obsoletePage", "Obsolete Page"),
        ]);
    }

    [Fact]
    public async Task ApplyAsync_WhenOwnedDocumentTypeIsObsolete_DeletesIt_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "obsoletePage",
            "Obsolete Page",
            "shorthand.umbraco-codefirst:obsoletePage");
        var persistedContentType = AsContentType(contentType);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        A.CallTo(() => contentTypeService.Get("obsoletePage")).Returns(persistedContentType);
        A.CallTo(() => contentTypeService.DeleteAsync(
                persistedContentType.Key,
                A<Guid>._))
            .Returns(Umbraco.Cms.Core.Services.OperationStatus.ContentTypeOperationStatus.Success);
        var service = CreateService(dataTypeService, contentTypeService, []);

        // Act
        var result = await service.ApplyAsync();

        // Assert
        result.Removed.ShouldBe([
            new("DocumentType", "obsoletePage", "Obsolete Page"),
        ]);
        result.Failed.ShouldBeEmpty();
        A.CallTo(() => contentTypeService.DeleteAsync(
                persistedContentType.Key,
                A<Guid>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task PreviewAsync_PreservesCompositionPropertiesAndGroups_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "productPage",
            "Product Page",
            "shorthand.umbraco-codefirst:productPage");
        contentType.AddPropertyGroup("shared", "Shared");
        AddProperty(contentType, "obsolete", "Obsolete", "obsolete");
        var composition = CreateContentType("seo", "SEO", null);
        AddProperty(composition, "composed", "Composed", "shared");
        var persistedContentType = AsContentType(contentType, [composition]);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(
                CodeFirstDefinitionKind.DocumentType,
                "productPage",
                "Product Page",
                null,
                [new("composed", "Composed", "text")])]);

        // Act
        var result = await service.PreviewAsync();

        // Assert
        result.Items.ShouldBe([
            new("Property", "obsolete", "Obsolete", "productPage"),
            new("Group", "obsolete", "obsolete", "productPage"),
        ]);
    }

    [Fact]
    public async Task ApplyAsync_WhenOwnedElementTypeHasUndeclaredProperty_ListsAndRemovesIt_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "heroBlock",
            "Hero Block",
            "shorthand.umbraco-codefirst:heroBlock");
        contentType.IsElement = true;
        AddProperty(contentType, "heading", "Heading", "content");
        AddProperty(contentType, "manualProperty", "Manual property", "content");
        var persistedContentType = AsContentType(contentType);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        A.CallTo(() => contentTypeService.Get("heroBlock")).Returns(persistedContentType);
        SucceedUpdates(contentTypeService);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(
                CodeFirstDefinitionKind.DocumentType,
                "heroBlock",
                "Hero Block",
                null,
                [new("heading", "Heading", "text", GroupAlias: "content")])]);

        // Act
        var preview = await service.PreviewAsync();
        var result = await service.ApplyAsync();

        // Assert
        CodeFirstCleanupItem expected = new("Property", "manualProperty", "Manual property", "heroBlock");
        preview.Items.ShouldBe([expected]);
        result.Failed.ShouldBeEmpty();
        result.Removed.ShouldBe([expected]);
        A.CallTo(() => persistedContentType.RemovePropertyType("manualProperty"))
            .MustHaveHappenedOnceExactly();
        A.CallTo(() => contentTypeService.UpdateAsync(persistedContentType, A<Guid>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task ApplyAsync_WhenObsoletePropertyAndGroupExist_RemovesPropertyBeforeItsGroup_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "productPage",
            "Product Page",
            "shorthand.umbraco-codefirst:productPage");
        AddProperty(contentType, "obsolete", "Obsolete", "obsoletePropertyGroup");
        contentType.AddPropertyGroup("obsoleteGroup", "Obsolete group");
        var persistedContentType = AsContentType(contentType);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        A.CallTo(() => contentTypeService.Get("productPage")).Returns(persistedContentType);
        SucceedUpdates(contentTypeService);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(CodeFirstDefinitionKind.DocumentType, "productPage", "Product Page", null, [])]);

        // Act
        var result = await service.ApplyAsync();

        // Assert
        result.Failed.ShouldBeEmpty();
        result.Removed.ShouldBe([
            new("Property", "obsolete", "Obsolete", "productPage"),
            new("Group", "obsoleteGroup", "Obsolete group", "productPage"),
            new("Group", "obsoletePropertyGroup", "obsoletePropertyGroup", "productPage"),
        ]);
        result.RemovedCount.ShouldBe(3);
        A.CallTo(() => persistedContentType.RemovePropertyType("obsolete"))
            .MustHaveHappenedOnceExactly()
            .Then(A.CallTo(() => persistedContentType.RemovePropertyGroup("obsoletePropertyGroup"))
                .MustHaveHappenedOnceExactly());
        A.CallTo(() => persistedContentType.RemovePropertyGroup("obsoleteGroup"))
            .MustHaveHappenedOnceExactly();
        A.CallTo(() => contentTypeService.UpdateAsync(persistedContentType, A<Guid>._))
            .MustHaveHappened(3, Times.Exactly);
    }

    [Fact]
    public async Task ApplyAsync_WhenPropertyAliasOnlyDiffersByCase_RemovesTheStaleProperty_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "compositeElement",
            "Composite Element",
            "shorthand.umbraco-codefirst:compositeElement");
        AddProperty(contentType, "CopyrightYear", "Copyright year", "content");
        AddProperty(contentType, "copyrightYear", "Copyright year", "content");
        var persistedContentType = AsContentType(contentType);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        A.CallTo(() => contentTypeService.Get("compositeElement")).Returns(persistedContentType);
        SucceedUpdates(contentTypeService);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(
                CodeFirstDefinitionKind.DocumentType,
                "compositeElement",
                "Composite Element",
                null,
                [new("copyrightYear", "Copyright year", "integer")])]);

        // Act
        var result = await service.ApplyAsync();

        // Assert
        result.Removed.ShouldBe([
            new("Property", "CopyrightYear", "Copyright year", "compositeElement"),
        ]);
        result.Failed.ShouldBeEmpty();
        A.CallTo(() => persistedContentType.RemovePropertyType("CopyrightYear"))
            .MustHaveHappenedOnceExactly();
        A.CallTo(() => contentTypeService.UpdateAsync(persistedContentType, A<Guid>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task PreviewAsync_WhenPersistedTypeAliasHasDifferentCase_FindsObsoleteProperties_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "CompositeElement",
            "Composite Element",
            "shorthand.umbraco-codefirst:CompositeElement");
        AddProperty(contentType, "CopyrightYear", "Copyright year", "content");
        AddProperty(contentType, "copyrightYear", "Copyright year", "content");
        A.CallTo(() => contentTypeService.GetAll())
            .Returns([AsContentType(contentType)]);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(
                CodeFirstDefinitionKind.DocumentType,
                "compositeElement",
                "Composite Element",
                null,
                [new("copyrightYear", "Copyright year", "integer")])]);

        // Act
        var result = await service.PreviewAsync();

        // Assert
        result.Items.ShouldBe([
            new("Property", "CopyrightYear", "Copyright year", "compositeElement"),
        ]);
    }

    [Fact]
    public async Task PreviewAsync_WhenElementTypeIsOnlyReturnedByDirectLookup_FindsObsoleteProperties_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "compositeElement",
            "Composite Element",
            "shorthand.umbraco-codefirst:compositeElement");
        AddProperty(contentType, "CopyrightYear", "Copyright year", "content");
        AddProperty(contentType, "copyrightYear", "Copyright year", "content");
        var persistedContentType = AsContentType(contentType);
        A.CallTo(() => contentTypeService.GetAll()).Returns([]);
        A.CallTo(() => contentTypeService.Get("compositeElement")).Returns(persistedContentType);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(
                CodeFirstDefinitionKind.DocumentType,
                "compositeElement",
                "Composite Element",
                null,
                [new("copyrightYear", "Copyright year", "integer")])]);

        // Act
        var result = await service.PreviewAsync();

        // Assert
        result.Items.ShouldBe([
            new("Property", "CopyrightYear", "Copyright year", "compositeElement"),
        ]);
    }

    [Fact]
    public async Task ApplyAsync_WhenUpdateFails_ReportsEachFailure_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "productPage",
            "Product Page",
            "shorthand.umbraco-codefirst:productPage");
        AddProperty(contentType, "obsolete", "Obsolete", "obsoleteProperty");
        contentType.AddPropertyGroup("obsoleteGroup", "Obsolete group");
        var persistedContentType = AsContentType(contentType);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        A.CallTo(() => contentTypeService.Get("productPage")).Returns(persistedContentType);
        A.CallTo(() => contentTypeService.UpdateAsync(persistedContentType, A<Guid>._))
            .Throws(new InvalidOperationException("update failed"));
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(CodeFirstDefinitionKind.DocumentType, "productPage", "Product Page", null, [])]);

        // Act
        var result = await service.ApplyAsync();

        // Assert
        result.RemovedCount.ShouldBe(0);
        result.Failed.Select(failure => failure.Item.Alias)
            .ShouldBe(["obsolete", "obsoleteGroup", "obsoleteProperty"]);
        result.Failed.Select(failure => failure.Message)
            .ShouldAllBe(message => message == "update failed");
    }

    [Fact]
    public async Task ApplyAsync_WhenUpdateReturnsFailedAttempt_ReportsEachItemAsFailed_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "productPage",
            "Product Page",
            "shorthand.umbraco-codefirst:productPage");
        AddProperty(contentType, "obsolete", "Obsolete", "obsoleteGroup");
        var persistedContentType = AsContentType(contentType);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        A.CallTo(() => contentTypeService.Get("productPage")).Returns(persistedContentType);
        A.CallTo(() => contentTypeService.UpdateAsync(persistedContentType, A<Guid>._))
            .Returns(Task.FromResult(Attempt.Fail(ContentTypeOperationStatus.CancelledByNotification)));
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(CodeFirstDefinitionKind.DocumentType, "productPage", "Product Page", null, [])]);

        // Act
        var result = await service.ApplyAsync();

        // Assert
        result.RemovedCount.ShouldBe(0);
        result.Removed.ShouldBeEmpty();
        result.Failed.Select(failure => failure.Item.Alias).ShouldBe(["obsolete", "obsoleteGroup"]);
        result.Failed.Select(failure => failure.Message).ShouldBe([
            "Could not remove the property 'obsolete' from 'productPage': CancelledByNotification.",
            "Could not remove the group 'obsoleteGroup' from 'productPage': CancelledByNotification.",
        ]);
    }

    [Fact]
    public async Task ApplyAsync_WhenMediaTypeUpdateReturnsFailedAttempt_ReportsTheItemAsFailed_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        var mediaTypeService = A.Fake<IMediaTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        A.CallTo(() => contentTypeService.GetAll()).Returns([]);
        var mediaType = new MediaType(CreateShortStringHelper(), -1) {
            Alias = "imageAsset",
            Name = "Image Asset",
            Key = _imageAssetKey,
        };
        mediaType.AddPropertyType(
            new PropertyType(CreateShortStringHelper(), A.Fake<IDataType>(), "obsolete") { Name = "Obsolete" },
            "content",
            "Content");
        A.CallTo(() => mediaTypeService.GetAll()).Returns([mediaType]);
        A.CallTo(() => mediaTypeService.Get("imageAsset")).Returns(mediaType);
        A.CallTo(() => mediaTypeService.UpdateAsync(mediaType, A<Guid>._))
            .Returns(Task.FromResult(Attempt.Fail(ContentTypeOperationStatus.CancelledByNotification)));
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(CodeFirstDefinitionKind.MediaType, "imageAsset", "Image Asset", null, [])],
            CreateOwnershipKeyValueService("imageAsset", [], _imageAssetKey),
            mediaTypeService);

        // Act
        var preview = await service.PreviewAsync();
        var result = await service.ApplyAsync();

        // Assert
        preview.Items.Select(item => item.Key).ShouldContain("Property:MediaType:imageAsset:obsolete");
        result.Removed.ShouldBeEmpty();
        result.Failed.Select(failure => failure.Message)
            .ShouldContain("Could not remove the property 'obsolete' from 'imageAsset': CancelledByNotification.");
        A.CallTo(() => contentTypeService.UpdateAsync(A<IContentType>._, A<Guid>._)).MustNotHaveHappened();
    }

    [Fact]
    public async Task PreviewAsync_OwnedCompositionNoLongerDeclared_ReportsOnlyThatComposition_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var persistedContentType = AsContentType(CreateContentType("productPage", "Product Page", null));
        A.CallTo(() => persistedContentType.ContentTypeComposition).Returns([
            CreateComposition("seo", "SEO"),
            CreateComposition("declared", "Declared"),
            CreateComposition("manual", "Manual"),
        ]);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        var keyValueService = CreateOwnershipKeyValueService("productPage", ["seo", "declared"]);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(
                CodeFirstDefinitionKind.DocumentType,
                "productPage",
                "Product Page",
                null,
                [],
                CompositionAliases: ["declared"])],
            keyValueService);

        // Act
        var result = await service.PreviewAsync();

        // Assert
        result.Items.ShouldBe([new("Composition", "seo", "SEO", "productPage")]);
    }

    [Fact]
    public async Task ApplyAsync_ObsoleteComposition_RemovesItAndForgetsOwnership_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var persistedContentType = AsContentType(CreateContentType("productPage", "Product Page", null));
        A.CallTo(() => persistedContentType.ContentTypeComposition).Returns([CreateComposition("seo", "SEO")]);
        A.CallTo(() => persistedContentType.ContentTypeCompositionExists("seo")).Returns(true);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        A.CallTo(() => contentTypeService.Get("productPage")).Returns(persistedContentType);
        A.CallTo(() => contentTypeService.UpdateAsync(persistedContentType, A<Guid>._))
            .Returns(Task.FromResult(Attempt.Succeed(ContentTypeOperationStatus.Success)));
        var keyValueService = CreateOwnershipKeyValueService("productPage", ["seo", "kept"]);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(CodeFirstDefinitionKind.DocumentType, "productPage", "Product Page", null, [])],
            keyValueService);

        // Act
        var result = await service.ApplyAsync();

        // Assert
        result.Failed.ShouldBeEmpty();
        result.Removed.ShouldBe([new("Composition", "seo", "SEO", "productPage")]);
        A.CallTo(() => persistedContentType.RemoveContentType("seo")).MustHaveHappenedOnceExactly();
        A.CallTo(() => contentTypeService.UpdateAsync(persistedContentType, A<Guid>._))
            .MustHaveHappenedOnceExactly();
        A.CallTo(() => keyValueService.SetValue(
                "shorthand.umbraco-codefirst:content-type:productPage",
                A<string>.That.Matches(value => !value.Contains("\"seo\"") && value.Contains("\"kept\""))))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task ApplyAsync_ObsoleteMediaComposition_PreviewsWithParentKindAndRemovesThroughMediaService_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        var mediaTypeService = A.Fake<IMediaTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        A.CallTo(() => contentTypeService.GetAll()).Returns([]);
        var imageAsset = A.Fake<IMediaType>();
        A.CallTo(() => imageAsset.Alias).Returns("imageAsset");
        A.CallTo(() => imageAsset.Name).Returns("Image Asset");
        A.CallTo(() => imageAsset.Key).Returns(Guid.Empty);
        A.CallTo(() => imageAsset.PropertyTypes).Returns([]);
        A.CallTo(() => imageAsset.PropertyGroups).Returns(new PropertyGroupCollection());
        A.CallTo(() => imageAsset.CompositionPropertyTypes).Returns([]);
        A.CallTo(() => imageAsset.CompositionPropertyGroups).Returns([]);
        A.CallTo(() => imageAsset.ContentTypeComposition).Returns([CreateComposition("mediaMetadata", "Media Metadata")]);
        A.CallTo(() => imageAsset.ContentTypeCompositionExists("mediaMetadata")).Returns(true);
        A.CallTo(() => mediaTypeService.GetAll()).Returns([imageAsset]);
        A.CallTo(() => mediaTypeService.Get("imageAsset")).Returns(imageAsset);
        A.CallTo(() => mediaTypeService.UpdateAsync(imageAsset, A<Guid>._))
            .Returns(Task.FromResult(Attempt.Succeed(ContentTypeOperationStatus.Success)));
        var keyValueService = CreateOwnershipKeyValueService("imageAsset", ["mediaMetadata"]);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(CodeFirstDefinitionKind.MediaType, "imageAsset", "Image Asset", null, [])],
            keyValueService,
            mediaTypeService);

        // Act
        var preview = await service.PreviewAsync();
        var result = await service.ApplyAsync();

        // Assert
        CodeFirstCleanupItem expected = new("Composition", "mediaMetadata", "Media Metadata", "imageAsset", "MediaType");
        preview.Items.ShouldBe([expected]);
        result.Failed.ShouldBeEmpty();
        result.Removed.ShouldBe([expected]);
        A.CallTo(() => imageAsset.RemoveContentType("mediaMetadata")).MustHaveHappenedOnceExactly();
        A.CallTo(() => mediaTypeService.UpdateAsync(imageAsset, A<Guid>._)).MustHaveHappenedOnceExactly();
        A.CallTo(() => contentTypeService.UpdateAsync(A<IContentType>._, A<Guid>._)).MustNotHaveHappened();
    }

    [Fact]
    public async Task ApplyAsync_ObsoleteCompositionAndObsoleteCompositionType_RemovesCompositionFirst_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var page = AsContentType(CreateContentType("productPage", "Product Page", null));
        var seo = AsContentType(CreateContentType("seo", "SEO", "shorthand.umbraco-codefirst:seo"));
        A.CallTo(() => page.ContentTypeComposition).Returns([seo]);
        A.CallTo(() => page.ContentTypeCompositionExists("seo")).Returns(true);
        A.CallTo(() => contentTypeService.GetAll()).Returns([page, seo]);
        A.CallTo(() => contentTypeService.Get("productPage")).Returns(page);
        A.CallTo(() => contentTypeService.Get("seo")).Returns(seo);
        A.CallTo(() => contentTypeService.UpdateAsync(page, A<Guid>._))
            .Returns(Task.FromResult(Attempt.Succeed(ContentTypeOperationStatus.Success)));
        A.CallTo(() => contentTypeService.DeleteAsync(A<Guid>._, A<Guid>._))
            .Returns(Task.FromResult(ContentTypeOperationStatus.Success));
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(CodeFirstDefinitionKind.DocumentType, "productPage", "Product Page", null, [])],
            CreateOwnershipKeyValueService("productPage", ["seo"]));

        // Act
        var result = await service.ApplyAsync();

        // Assert
        result.Failed.ShouldBeEmpty();
        result.Removed.Select(item => item.Kind).ShouldBe(["Composition", "DocumentType"]);
        A.CallTo(() => page.RemoveContentType("seo")).MustHaveHappenedOnceExactly()
            .Then(A.CallTo(() => contentTypeService.DeleteAsync(A<Guid>._, A<Guid>._)).MustHaveHappenedOnceExactly());
    }

    [Fact]
    public void Key_PropertyOfDocumentType_CombinesKindParentAndAlias() {
        // Arrange
        CodeFirstCleanupItem item = new("Property", "manualProperty", "Manual property", "heroBlock");

        // Act
        var key = item.Key;

        // Assert
        key.ShouldBe("Property::heroBlock:manualProperty");
    }

    [Fact]
    public async Task ApplyAsync_WithSelectedKeys_RemovesOnlyTheSelectedItems_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "heroBlock",
            "Hero Block",
            "shorthand.umbraco-codefirst:heroBlock");
        AddProperty(contentType, "heading", "Heading", "content");
        AddProperty(contentType, "removeMe", "Remove me", "content");
        AddProperty(contentType, "keepMe", "Keep me", "content");
        var persistedContentType = AsContentType(contentType);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        A.CallTo(() => contentTypeService.Get("heroBlock")).Returns(persistedContentType);
        SucceedUpdates(contentTypeService);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(
                CodeFirstDefinitionKind.DocumentType,
                "heroBlock",
                "Hero Block",
                null,
                [new("heading", "Heading", "text", GroupAlias: "content")])]);
        var preview = await service.PreviewAsync();
        var selected = preview.Items.Single(item => item.Alias == "removeMe");

        // Act
        var result = await service.ApplyAsync([selected.Key]);

        // Assert
        preview.Items.Count.ShouldBe(2);
        result.Removed.ShouldBe([selected]);
        result.Failed.ShouldBeEmpty();
        result.Skipped.ShouldBeEmpty();
        A.CallTo(() => persistedContentType.RemovePropertyType("removeMe")).MustHaveHappenedOnceExactly();
        A.CallTo(() => persistedContentType.RemovePropertyType("keepMe")).MustNotHaveHappened();
        contentType.PropertyTypes.ShouldContain(property => property.Alias == "keepMe");
    }

    [Fact]
    public async Task ApplyAsync_SelectedItemIsNoLongerObsolete_SkipsItWithoutRemovingIt_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "heroBlock",
            "Hero Block",
            "shorthand.umbraco-codefirst:heroBlock");
        AddProperty(contentType, "heading", "Heading", "content");
        var persistedContentType = AsContentType(contentType);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        A.CallTo(() => contentTypeService.Get("heroBlock")).Returns(persistedContentType);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(
                CodeFirstDefinitionKind.DocumentType,
                "heroBlock",
                "Hero Block",
                null,
                [new("heading", "Heading", "text", GroupAlias: "content")])]);
        var declaredKey = new CodeFirstCleanupItem("Property", "heading", "Heading", "heroBlock").Key;

        // Act
        var result = await service.ApplyAsync([declaredKey]);

        // Assert
        result.RemovedCount.ShouldBe(0);
        result.Removed.ShouldBeEmpty();
        var skipped = result.Skipped.ShouldHaveSingleItem();
        skipped.Key.ShouldBe(declaredKey);
        skipped.Item.ShouldBeNull();
        A.CallTo(() => persistedContentType.RemovePropertyType(A<string>._)).MustNotHaveHappened();
        A.CallTo(() => contentTypeService.UpdateAsync(A<IContentType>._, A<Guid>._)).MustNotHaveHappened();
    }

    [Fact]
    public async Task ApplyAsync_GroupSelectedWithoutItsProperties_SkipsTheGroupAndKeepsItsProperties_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "productPage",
            "Product Page",
            "shorthand.umbraco-codefirst:productPage");
        AddProperty(contentType, "manualProperty", "Manual property", "manualGroup");
        var persistedContentType = AsContentType(contentType);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        A.CallTo(() => contentTypeService.Get("productPage")).Returns(persistedContentType);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(CodeFirstDefinitionKind.DocumentType, "productPage", "Product Page", null, [])]);
        var preview = await service.PreviewAsync();
        var group = preview.Items.Single(item => item.Kind == "Group");

        // Act
        var result = await service.ApplyAsync([group.Key]);

        // Assert
        preview.Items.ShouldContain(item => item.Kind == "Property" && item.Alias == "manualProperty");
        result.Removed.ShouldBeEmpty();
        result.Failed.ShouldBeEmpty();
        var skipped = result.Skipped.ShouldHaveSingleItem();
        skipped.Item.ShouldBe(group);
        skipped.Reason.ShouldContain("still holds properties");
        A.CallTo(() => persistedContentType.RemovePropertyType(A<string>._)).MustNotHaveHappened();
        A.CallTo(() => persistedContentType.RemovePropertyGroup(A<string>._)).MustNotHaveHappened();
        contentType.PropertyTypes.ShouldContain(property => property.Alias == "manualProperty");
    }

    [Fact]
    public async Task ApplyAsync_GroupSelectedWithItsProperties_RemovesThePropertiesBeforeTheGroup_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "productPage",
            "Product Page",
            "shorthand.umbraco-codefirst:productPage");
        AddProperty(contentType, "manualProperty", "Manual property", "manualGroup");
        var persistedContentType = AsContentType(contentType);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        A.CallTo(() => contentTypeService.Get("productPage")).Returns(persistedContentType);
        SucceedUpdates(contentTypeService);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(CodeFirstDefinitionKind.DocumentType, "productPage", "Product Page", null, [])]);
        var preview = await service.PreviewAsync();

        // Act
        var result = await service.ApplyAsync(preview.Items.Select(item => item.Key).Reverse());

        // Assert
        result.Skipped.ShouldBeEmpty();
        result.Removed.Select(item => item.Kind).ShouldBe(["Property", "Group"]);
        A.CallTo(() => persistedContentType.RemovePropertyType("manualProperty"))
            .MustHaveHappenedOnceExactly()
            .Then(A.CallTo(() => persistedContentType.RemovePropertyGroup("manualGroup"))
                .MustHaveHappenedOnceExactly());
    }

    [Fact]
    public async Task ApplyAsync_EmptySelection_RemovesNothing_Async() {
        // Arrange
        var dataTypeService = A.Fake<IDataTypeService>();
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentType = CreateContentType(
            "productPage",
            "Product Page",
            "shorthand.umbraco-codefirst:productPage");
        AddProperty(contentType, "manualProperty", "Manual property", "manualGroup");
        var persistedContentType = AsContentType(contentType);
        A.CallTo(() => contentTypeService.GetAll()).Returns([persistedContentType]);
        A.CallTo(() => contentTypeService.Get("productPage")).Returns(persistedContentType);
        var service = CreateService(
            dataTypeService,
            contentTypeService,
            [new(CodeFirstDefinitionKind.DocumentType, "productPage", "Product Page", null, [])]);

        // Act
        var result = await service.ApplyAsync([]);

        // Assert
        result.RemovedCount.ShouldBe(0);
        result.Skipped.ShouldBeEmpty();
        A.CallTo(() => contentTypeService.UpdateAsync(A<IContentType>._, A<Guid>._)).MustNotHaveHappened();
    }

    // Attempt is a struct, so an unconfigured fake UpdateAsync returns a failed attempt.
    private static void SucceedUpdates(IContentTypeService contentTypeService) =>
        A.CallTo(() => contentTypeService.UpdateAsync(A<IContentType>._, A<Guid>._))
            .Returns(Task.FromResult(Attempt.Succeed(ContentTypeOperationStatus.Success)));

    private static IContentTypeComposition CreateComposition(string alias, string name) {
        var composition = A.Fake<IContentTypeComposition>();
        A.CallTo(() => composition.Alias).Returns(alias);
        A.CallTo(() => composition.Name).Returns(name);
        return composition;
    }

    private static IKeyValueService CreateOwnershipKeyValueService(string alias, IReadOnlyList<string> compositionAliases, Guid key = default) {
        var keyValueService = A.Fake<IKeyValueService>();
        A.CallTo(() => keyValueService.GetValue(A<string>._)).Returns(null);
        A.CallTo(() => keyValueService.GetValue($"shorthand.umbraco-codefirst:content-type:{alias}"))
            .Returns(System.Text.Json.JsonSerializer.Serialize(
                new CodeFirstDocumentTypeOwnership(key, alias, compositionAliases)));
        return keyValueService;
    }

    private static CodeFirstCleanupService CreateService(
        IDataTypeService dataTypeService,
        IContentTypeService contentTypeService,
        IReadOnlyList<CodeFirstDefinition> definitions,
        IKeyValueService? keyValueService = null,
        IMediaTypeService? mediaTypeService = null,
        IWebhookService? webhookService = null) {
        if(keyValueService is null) {
            keyValueService = A.Fake<IKeyValueService>();
            A.CallTo(() => keyValueService.GetValue(A<string>._)).Returns(null);
            A.CallTo(() => keyValueService.FindByKeyPrefix(A<string>._)).Returns(new Dictionary<string, string?>());
        }

        return new(
            new TestRegistry(definitions),
            dataTypeService,
            contentTypeService,
            mediaTypeService ?? A.Fake<IMediaTypeService>(),
            A.Fake<IMemberTypeService>(),
            new CodeFirstOwnershipStore(keyValueService),
            webhookService ?? A.Fake<IWebhookService>(),
            keyValueService);
    }

    private static ContentType CreateContentType(
        string alias,
        string name,
        string? description) {
        var contentType = new ContentType(CreateShortStringHelper(), -1) {
            Alias = alias,
            Name = name,
            Description = description,
        };
        return contentType;
    }

    private static void AddProperty(
        ContentType contentType,
        string alias,
        string name,
        string groupAlias) {
        if(contentType.PropertyGroups.All(group => group.Alias != groupAlias)) {
            contentType.AddPropertyGroup(groupAlias, groupAlias);
        }

        var propertyType = new PropertyType(
            CreateShortStringHelper(),
            A.Fake<IDataType>(),
            alias) {
            Name = name,
        };
        contentType.AddPropertyType(propertyType, groupAlias, groupAlias);
    }

    private static IContentType AsContentType(
        ContentType contentType,
        IEnumerable<IContentTypeComposition>? compositions = null) {
        var persistedContentType = A.Fake<IContentType>();
        A.CallTo(() => persistedContentType.Alias).Returns(contentType.Alias);
        A.CallTo(() => persistedContentType.Name).Returns(contentType.Name);
        A.CallTo(() => persistedContentType.Description).Returns(contentType.Description);
        A.CallTo(() => persistedContentType.IsElement).Returns(contentType.IsElement);
        A.CallTo(() => persistedContentType.PropertyTypes).Returns(contentType.PropertyTypes);
        A.CallTo(() => persistedContentType.PropertyGroups).Returns(contentType.PropertyGroups);
        A.CallTo(() => persistedContentType.ContentTypeComposition).Returns(compositions?.ToList() ?? []);
        A.CallTo(() => persistedContentType.RemovePropertyType(A<string>._))
            .Invokes((string alias) => contentType.RemovePropertyType(alias));
        A.CallTo(() => persistedContentType.RemovePropertyGroup(A<string>._))
            .Invokes((string alias) => contentType.RemovePropertyGroup(alias));

        // Like ContentTypeCompositionBase, the composition collections hold the members inherited from
        // the compositions and the type's own members.
        A.CallTo(() => persistedContentType.CompositionPropertyTypes)
            .ReturnsLazily(() => persistedContentType.ContentTypeComposition
                .SelectMany(composition => composition.CompositionPropertyTypes)
                .Union(persistedContentType.PropertyTypes)
                .ToList());
        A.CallTo(() => persistedContentType.CompositionPropertyGroups)
            .ReturnsLazily(() => persistedContentType.ContentTypeComposition
                .SelectMany(composition => composition.CompositionPropertyGroups)
                .Union(persistedContentType.PropertyGroups)
                .ToList());
        return persistedContentType;
    }

    private static IShortStringHelper CreateShortStringHelper() {
        var helper = A.Fake<IShortStringHelper>();
        A.CallTo(() => helper.CleanStringForSafeAlias(A<string>._))
            .ReturnsLazily((string value) => value);
        A.CallTo(() => helper.CleanString(A<string>._, A<CleanStringType>._))
            .ReturnsLazily((string value, CleanStringType _) => value);
        return helper;
    }

    private sealed class TestRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; }

        public TestRegistry(IReadOnlyList<CodeFirstDefinition> definitions) {
            Definitions = definitions;
        }
    }
}
