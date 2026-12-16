using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Shorthand.UmbracoCodeFirst.Backoffice.Cleanup;
using Shorthand.UmbracoCodeFirst.Backoffice.Contracts;
using Shorthand.UmbracoCodeFirst.Backoffice.Controllers;
using Shorthand.UmbracoCodeFirst.Backoffice.Models;
using Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Tests;

public class ShorthandUmbracoCodeFirstBackofficeApiControllerTests {
    [Fact]
    public void Ping_ReturnsPong() {
        // Arrange
        var controller = new ShorthandUmbracoCodeFirstBackofficeApiController();

        // Act
        var result = controller.Ping();

        // Assert
        result.ShouldBe("Pong");
    }

    [Fact]
    public async Task StatusAsync_MapsOwnedDataTypeAndDocumentTypeUrls_Async() {
        // Arrange
        var dataTypeKey = Guid.NewGuid();
        var documentTypeKey = Guid.NewGuid();
        var dataType = A.Fake<IDataType>();
        A.CallTo(() => dataType.Key).Returns(dataTypeKey);
        A.CallTo(() => dataType.ConfigurationData)
            .Returns(new Dictionary<string, object> {
                ["shorthand.umbraco-codefirst"] = "text",
            });
        var dataTypeService = A.Fake<IDataTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([dataType]));

        var contentType = A.Fake<IContentType>();
        A.CallTo(() => contentType.Key).Returns(documentTypeKey);
        var contentTypeService = A.Fake<IContentTypeService>();
        A.CallTo(() => contentTypeService.Get("article")).Returns(contentType);
        var mediaTypeService = A.Fake<IMediaTypeService>();
        var memberTypeService = A.Fake<IMemberTypeService>();

        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "text", "Text", "Umbraco.TextBox", []),
            new(CodeFirstDefinitionKind.DocumentType, "article", "Article", null, []),
        ]);
        var reportStore = new SynchronizationReportStore();

        // Act
        var response = await new ShorthandUmbracoCodeFirstBackofficeApiController()
            .StatusAsync(
                registry,
                reportStore,
                dataTypeService,
                contentTypeService,
                mediaTypeService,
                memberTypeService,
                A.Fake<ITemplateService>(), A.Fake<ILanguageService>());

        // Assert
        var informationalVersion = typeof(CodeFirstStatusResponse).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        informationalVersion.ShouldNotBeNullOrWhiteSpace();
        response.Version.ShouldBe(informationalVersion.Split('+')[0]);
        response.DataTypes.Single().BackofficeUrl.ShouldBe(
            $"/umbraco/section/settings/workspace/data-type/edit/{dataTypeKey:D}");
        response.DocumentTypes.Single().BackofficeUrl.ShouldBe(
            $"/umbraco/section/settings/workspace/document-type/edit/{documentTypeKey:D}");
    }

    [Fact]
    public async Task StatusAsync_MapsMediaAndMemberTypeUrls_Async() {
        // Arrange
        var mediaTypeKey = Guid.NewGuid();
        var memberTypeKey = Guid.NewGuid();
        var mediaType = A.Fake<IMediaType>();
        var memberType = A.Fake<IMemberType>();
        A.CallTo(() => mediaType.Key).Returns(mediaTypeKey);
        A.CallTo(() => memberType.Key).Returns(memberTypeKey);
        var mediaTypeService = A.Fake<IMediaTypeService>();
        var memberTypeService = A.Fake<IMemberTypeService>();
        A.CallTo(() => mediaTypeService.Get("imageAsset")).Returns(mediaType);
        A.CallTo(() => memberTypeService.Get("memberProfile")).Returns(memberType);

        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.MediaType, "imageAsset", "Image Asset", null, []),
            new(CodeFirstDefinitionKind.MemberType, "memberProfile", "Member Profile", null, []),
        ]);

        // Act
        var response = await new ShorthandUmbracoCodeFirstBackofficeApiController()
            .StatusAsync(
                registry,
                new SynchronizationReportStore(),
                A.Fake<IDataTypeService>(),
                A.Fake<IContentTypeService>(),
                mediaTypeService,
                memberTypeService,
                A.Fake<ITemplateService>(), A.Fake<ILanguageService>());

        // Assert
        response.MediaTypes.Single().BackofficeUrl.ShouldBe(
            $"/umbraco/section/settings/workspace/media-type/edit/{mediaTypeKey:D}");
        response.MemberTypes.Single().BackofficeUrl.ShouldBe(
            $"/umbraco/section/settings/workspace/member-type/edit/{memberTypeKey:D}");
    }

    [Fact]
    public async Task StatusAsync_ExistingLanguage_MapsLanguageWorkspaceUrl_Async() {
        // Arrange
        var language = A.Fake<ILanguage>();
        A.CallTo(() => language.IsoCode).Returns("sv-SE");
        var languageService = A.Fake<ILanguageService>();
        A.CallTo(() => languageService.GetAsync("sv-SE")).Returns(Task.FromResult<ILanguage?>(language));
        A.CallTo(() => languageService.GetAsync("da-DK")).Returns(Task.FromResult<ILanguage?>(null));
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Language, "sv-SE", "Svenska", null, []),
            new(CodeFirstDefinitionKind.Language, "da-DK", "Dansk", null, []),
        ]);

        // Act
        var response = await new ShorthandUmbracoCodeFirstBackofficeApiController().StatusAsync(
            registry, new SynchronizationReportStore(), A.Fake<IDataTypeService>(), A.Fake<IContentTypeService>(),
            A.Fake<IMediaTypeService>(), A.Fake<IMemberTypeService>(), A.Fake<ITemplateService>(), languageService);

        // Assert
        response.Languages.Single(item => item.Alias == "sv-SE").BackofficeUrl
            .ShouldBe("/umbraco/section/settings/workspace/language/edit/sv-SE");
        response.Languages.Single(item => item.Alias == "da-DK").BackofficeUrl.ShouldBeNull();
    }

    [Fact]
    public async Task StatusAsync_OwnedWebhook_MapsWebhookWorkspaceUrlFromOwnershipKey_Async() {
        // Arrange
        var webhookKey = Guid.Parse("0f1e2d3c-4b5a-4968-8776-655443322110");
        var keyValueService = A.Fake<IKeyValueService>();
        A.CallTo(() => keyValueService.GetValue(CodeFirstWebhookDefinitionStore.OwnershipKey("search")))
            .Returns(webhookKey.ToString());
        A.CallTo(() => keyValueService.GetValue(CodeFirstWebhookDefinitionStore.OwnershipKey("notCreated")))
            .Returns(null);
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.Webhook, "search", "Search", null, []),
            new(CodeFirstDefinitionKind.Webhook, "notCreated", "Not created", null, []),
        ]);

        // Act
        var response = await new ShorthandUmbracoCodeFirstBackofficeApiController().StatusAsync(
            registry, new SynchronizationReportStore(), A.Fake<IDataTypeService>(), A.Fake<IContentTypeService>(),
            A.Fake<IMediaTypeService>(), A.Fake<IMemberTypeService>(), A.Fake<ITemplateService>(), A.Fake<ILanguageService>(),
            keyValueService: keyValueService);

        // Assert
        response.Webhooks.Single(item => item.Alias == "search").BackofficeUrl
            .ShouldBe($"/umbraco/section/settings/workspace/webhook/edit/{webhookKey:D}");
        response.Webhooks.Single(item => item.Alias == "notCreated").BackofficeUrl.ShouldBeNull();
    }

    [Fact]
    public async Task StatusAsync_DuplicateDataTypes_ReportsConflictsWithoutApplyingThem_Async() {
        // Arrange
        var registry = new TestRegistry([
            new(CodeFirstDefinitionKind.DataType, "codeEditor", "Code Editor", "Umbraco.Plain.String", []),
            new(CodeFirstDefinitionKind.DataType, "codeEditor", "Code Editor", "Umbraco.Plain.String", []),
        ]);
        var reportStore = new SynchronizationReportStore();
        var store = A.Fake<ICodeFirstDefinitionStore>();
        var synchronizer = new CodeFirstSynchronizer(
            registry, store, reportStore, TimeProvider.System, NullLogger<CodeFirstSynchronizer>.Instance);
        var dataTypeService = A.Fake<IDataTypeService>();
        A.CallTo(() => dataTypeService.GetAllAsync())
            .Returns(Task.FromResult<IEnumerable<IDataType>>([]));

        // Act
        await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);
        var response = await new ShorthandUmbracoCodeFirstBackofficeApiController().StatusAsync(
            registry, reportStore, dataTypeService, A.Fake<IContentTypeService>(),
            A.Fake<IMediaTypeService>(), A.Fake<IMemberTypeService>(), A.Fake<ITemplateService>(), A.Fake<ILanguageService>());

        // Assert
        A.CallTo(() => store.ApplyAsync(A<CodeFirstDefinition>._, A<CancellationToken>._))
            .MustNotHaveHappened();
        response.FailedCount.ShouldBe(2);
        response.DataTypes.Count.ShouldBe(2);
        foreach(var dataType in response.DataTypes) {
            dataType.Status.ShouldBe(nameof(SynchronizationStatus.Failed));
            dataType.Message.ShouldNotBeNull().ShouldContain("codeEditor");
        }
    }

    [Fact]
    public async Task CleanupAsync_WithSelectedKeys_PassesThemToTheCleanupService_Async() {
        // Arrange
        var cleanupService = A.Fake<ICodeFirstCleanupService>();
        CodeFirstCleanupResult expected = new(0, [], [], []);
        A.CallTo(() => cleanupService.ApplyAsync(A<IEnumerable<string>>._)).Returns(expected);
        CodeFirstCleanupRequest request = new(["Property::page:manualProperty"]);

        // Act
        var response = await new ShorthandUmbracoCodeFirstBackofficeApiController().CleanupAsync(request, cleanupService);

        // Assert
        response.Value.ShouldBeSameAs(expected);
        A.CallTo(() => cleanupService.ApplyAsync(
                A<IEnumerable<string>>.That.IsSameSequenceAs(new[] { "Property::page:manualProperty" })))
            .MustHaveHappenedOnceExactly();
        A.CallTo(() => cleanupService.ApplyAsync()).MustNotHaveHappened();
    }

    [Fact]
    public async Task CleanupAsync_WithoutSelection_ReturnsBadRequestAndRemovesNothing_Async() {
        // Arrange
        var cleanupService = A.Fake<ICodeFirstCleanupService>();

        // Act
        var response = await new ShorthandUmbracoCodeFirstBackofficeApiController().CleanupAsync(
            new CodeFirstCleanupRequest(null!), cleanupService);

        // Assert
        response.Result.ShouldBeOfType<BadRequestResult>();
        A.CallTo(() => cleanupService.ApplyAsync()).MustNotHaveHappened();
        A.CallTo(() => cleanupService.ApplyAsync(A<IEnumerable<string>>._)).MustNotHaveHappened();
    }

    private sealed class TestRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; }

        public TestRegistry(IReadOnlyList<CodeFirstDefinition> definitions) {
            Definitions = definitions;
        }
    }
}
