using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class DeclaredKeyIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    public DeclaredKeyIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task ApplyAsync_DeclaredKeys_CreatesElementTypeAndDataTypeWithThoseKeys_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var suffix = Guid.NewGuid().ToString("N");
        var dataTypeKey = Guid.NewGuid();
        var elementKey = Guid.NewGuid();

        // Act
        var dataTypeResult = await store.ApplyAsync(DataType("ucfKeyedText" + suffix, "Keyed text " + suffix, dataTypeKey), TestCancellationToken);
        var elementResult = await store.ApplyAsync(ElementType("ucfKeyedCard" + suffix, "Keyed card " + suffix, "ucfKeyedText" + suffix, elementKey), TestCancellationToken);

        // Assert
        dataTypeResult.Status.ShouldBe(SynchronizationStatus.Created);
        elementResult.Status.ShouldBe(SynchronizationStatus.Created);
        (await services.GetRequiredService<IDataTypeService>().GetAsync(dataTypeKey)).ShouldNotBeNull().Name.ShouldBe("Keyed text " + suffix);
        var element = services.GetRequiredService<IContentTypeService>().Get("ucfKeyedCard" + suffix).ShouldNotBeNull();
        element.Key.ShouldBe(elementKey);
        element.IsElement.ShouldBeTrue();
        element.PropertyTypes.Single().DataTypeKey.ShouldBe(dataTypeKey);
    }

    [Fact]
    public async Task ApplyAsync_ExistingTypeWithOtherKey_UpdatesItAndReportsMismatch_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var suffix = Guid.NewGuid().ToString("N");
        var dataTypeAlias = "ucfMismatchText" + suffix;
        var alias = "ucfMismatchCard" + suffix;
        await store.ApplyAsync(DataType(dataTypeAlias, "Mismatch text " + suffix, null), TestCancellationToken);
        await store.ApplyAsync(ElementType(alias, "Mismatch card " + suffix, dataTypeAlias, null), TestCancellationToken);
        var originalKey = services.GetRequiredService<IContentTypeService>().Get(alias).ShouldNotBeNull().Key;
        var declaredKey = Guid.NewGuid();

        // Act
        var result = await store.ApplyAsync(ElementType(alias, "Renamed mismatch card " + suffix, dataTypeAlias, declaredKey), TestCancellationToken);

        // Assert
        result.Status.ShouldBe(SynchronizationStatus.Updated);
        result.Message.ShouldNotBeNull().ShouldContain($"not the declared key {declaredKey}");
        var updated = services.GetRequiredService<IContentTypeService>().Get(alias).ShouldNotBeNull();
        updated.Key.ShouldBe(originalKey);
        updated.Name.ShouldBe("Renamed mismatch card " + suffix);
    }

    [Fact]
    public async Task ApplyAsync_AliasChangedWithSameKey_RenamesDocumentTypeAndDataType_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var contentTypeService = services.GetRequiredService<IContentTypeService>();
        var dataTypeService = services.GetRequiredService<IDataTypeService>();
        var suffix = Guid.NewGuid().ToString("N");
        var dataTypeKey = Guid.NewGuid();
        var documentKey = Guid.NewGuid();
        await store.ApplyAsync(DataType("ucfOldText" + suffix, "Old text " + suffix, dataTypeKey), TestCancellationToken);
        await store.ApplyAsync(Document("ucfOldPage" + suffix, "Old page " + suffix, "ucfOldText" + suffix, documentKey), TestCancellationToken);
        var dataTypeCount = (await dataTypeService.GetAllAsync()).Count();

        // Act
        var dataTypeResult = await store.ApplyAsync(DataType("ucfNewText" + suffix, "New text " + suffix, dataTypeKey), TestCancellationToken);
        var documentResult = await store.ApplyAsync(Document("ucfNewPage" + suffix, "New page " + suffix, "ucfNewText" + suffix, documentKey), TestCancellationToken);
        var unchanged = await store.ApplyAsync(Document("ucfNewPage" + suffix, "New page " + suffix, "ucfNewText" + suffix, documentKey), TestCancellationToken);

        // Assert
        dataTypeResult.Status.ShouldBe(SynchronizationStatus.Updated);
        documentResult.Status.ShouldBe(SynchronizationStatus.Updated);
        unchanged.Status.ShouldBe(SynchronizationStatus.Unchanged);
        contentTypeService.Get("ucfOldPage" + suffix).ShouldBeNull();
        var renamed = contentTypeService.Get("ucfNewPage" + suffix).ShouldNotBeNull();
        renamed.Key.ShouldBe(documentKey);
        renamed.PropertyTypes.Single().DataTypeKey.ShouldBe(dataTypeKey);
        (await dataTypeService.GetAsync(dataTypeKey)).ShouldNotBeNull().Name.ShouldBe("New text " + suffix);
        (await dataTypeService.GetAllAsync()).Count().ShouldBe(dataTypeCount);
    }

    [Fact]
    public async Task ApplyAsync_KeyOfManualDocumentType_SkipsIt_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var contentTypeService = services.GetRequiredService<IContentTypeService>();
        var suffix = Guid.NewGuid().ToString("N");
        var key = Guid.NewGuid();
        var manual = new ContentType(services.GetRequiredService<IShortStringHelper>(), -1) {
            Alias = "ucfManualKeyed" + suffix,
            Name = "Manual keyed " + suffix,
            Key = key
        };
        await contentTypeService.CreateAsync(manual, global::Umbraco.Cms.Core.Constants.Security.SuperUserKey);

        // Act
        var result = await services.GetRequiredService<ICodeFirstDefinitionStore>()
            .ApplyAsync(Document("ucfClaimingPage" + suffix, "Claiming page " + suffix, null, key), TestCancellationToken);

        // Assert
        result.Status.ShouldBe(SynchronizationStatus.Skipped);
        result.Message.ShouldNotBeNull().ShouldContain("not owned by Code First");
        contentTypeService.Get("ucfManualKeyed" + suffix).ShouldNotBeNull().Name.ShouldBe("Manual keyed " + suffix);
        contentTypeService.Get("ucfClaimingPage" + suffix).ShouldBeNull();
    }

    private static CancellationToken TestCancellationToken => TestContext.Current.CancellationToken;

    private static CodeFirstDefinition DataType(string alias, string name, Guid? key) =>
        new(CodeFirstDefinitionKind.DataType, alias, name, "Umbraco.TextBox", [], EditorUiAlias: "Umb.PropertyEditorUi.TextBox", Key: key);

    private static CodeFirstDefinition ElementType(string alias, string name, string dataTypeAlias, Guid? key) =>
        new(CodeFirstDefinitionKind.DocumentType, alias, name, null, [new("text", "Text", dataTypeAlias)], Settings: new(IsElement: true), Key: key);

    private static CodeFirstDefinition Document(string alias, string name, string? dataTypeAlias, Guid? key) =>
        new(CodeFirstDefinitionKind.DocumentType, alias, name, null, dataTypeAlias is null ? [] : [new("text", "Text", dataTypeAlias)], Key: key);

    private void EnsureEnabled() {
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }
    }
}
