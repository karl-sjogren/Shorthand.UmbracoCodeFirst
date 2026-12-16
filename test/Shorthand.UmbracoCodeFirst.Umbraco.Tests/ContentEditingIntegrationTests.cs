using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Backoffice.Extensions;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Umbraco.BlogEntities.Documents;
using Shorthand.UmbracoCodeFirst.Umbraco.BlogEntities.Elements;
using Shorthand.UmbracoCodeFirst.Umbraco.Models.DocumentTypes;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class ContentEditingIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    public ContentEditingIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task Save_InvariantDocument_StoresTypedValues_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);
        var editor = scope.ServiceProvider.GetRequiredService<ICodeFirstContentEditor>();
        var contentService = scope.ServiceProvider.GetRequiredService<IContentService>();
        var restockDate = new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Unspecified);
        var product = editor.Create<ProductPage.Writable>("Writable product", null, null).ShouldNotBeNull();
        product.ProductName = "Lamp";
        product.Price = 12.5m;
        product.VatIncluded = true;
        product.StockQuantity = 7;
        product.RestockDate = restockDate;

        // Act
        var result = editor.Save(product);
        var reloaded = editor.Get<ProductPage.Writable>(product.Key, null).ShouldNotBeNull();

        // Assert
        result.Success.ShouldBeTrue(string.Join(", ", result.Messages));
        reloaded.Name.ShouldBe("Writable product");
        reloaded.ProductName.ShouldBe("Lamp");
        reloaded.Price.ShouldBe(12.5m);
        reloaded.VatIncluded.ShouldBe(true);
        reloaded.StockQuantity.ShouldBe(7);
        reloaded.RestockDate.ShouldBe(restockDate);
        reloaded.LowStockThreshold.ShouldBeNull();
        contentService.GetById(product.Key).ShouldNotBeNull().GetValue<string>(ProductPage.PropertyAliases.ProductName).ShouldBe("Lamp");
    }

    [Fact]
    public async Task Save_NullValue_ClearsStoredValue_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);
        var editor = scope.ServiceProvider.GetRequiredService<ICodeFirstContentEditor>();
        var product = editor.Create<ProductPage.Writable>("Cleared product", null, null).ShouldNotBeNull();
        product.StockQuantity = 7;
        editor.Save(product).Success.ShouldBeTrue();
        var saved = editor.Get<ProductPage.Writable>(product.Key, null).ShouldNotBeNull();

        // Act
        saved.StockQuantity = null;
        var result = editor.Save(saved);
        var reloaded = editor.Get<ProductPage.Writable>(product.Key, null).ShouldNotBeNull();

        // Assert
        result.Success.ShouldBeTrue(string.Join(", ", result.Messages));
        reloaded.StockQuantity.ShouldBeNull();
    }

    [Fact]
    public async Task SaveAndPublish_VariantDocument_PublishesWritableCulture_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);
        var editor = scope.ServiceProvider.GetRequiredService<ICodeFirstContentEditor>();
        var post = editor.Create<BlogPost.Writable>("Writable post", null, "en-US").ShouldNotBeNull();
        post.MainHeading = "English heading";
        post.SetMainHeading("Svensk rubrik", "sv-SE");
        post.PublishDate = new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Unspecified);

        // Act
        var result = editor.SaveAndPublish(post);
        var reloaded = editor.Get<BlogPost.Writable>(post.Key, "sv-SE").ShouldNotBeNull();

        // Assert
        result.Success.ShouldBeTrue(string.Join(", ", result.Messages));
        reloaded.MainHeading.ShouldBe("Svensk rubrik");
        reloaded.GetMainHeading("en-US").ShouldBe("English heading");
        var content = reloaded.GetUmbracoContent().ShouldBeAssignableTo<IContent>().ShouldNotBeNull();
        content.IsCulturePublished("en-US").ShouldBeTrue();
        content.IsCulturePublished("sv-SE").ShouldBeFalse();
    }

    [Fact]
    public async Task SaveAndPublish_MissingMandatoryValue_ReportsInvalidProperty_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);
        var editor = scope.ServiceProvider.GetRequiredService<ICodeFirstContentEditor>();
        var post = editor.Create<BlogPost.Writable>("Writable post without heading", null, "en-US").ShouldNotBeNull();
        post.PublishDate = new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Unspecified);

        // Act
        var result = editor.SaveAndPublish(post);

        // Assert
        result.Success.ShouldBeFalse();
        result.Messages.ShouldContain(message => message.Contains(BlogPost.PropertyAliases.MainHeading, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false, true, "mainHeading")]
    [InlineData(true, false, "publishDate")]
    public async Task SaveValidated_MissingMandatoryValue_DoesNotSave_Async(bool setHeading, bool setPublishDate, string invalidAlias) {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);
        var editor = scope.ServiceProvider.GetRequiredService<ICodeFirstContentEditor>();
        var contentService = scope.ServiceProvider.GetRequiredService<IContentService>();
        var post = editor.Create<BlogPost.Writable>("Validated post", null, "en-US").ShouldNotBeNull();
        if(setHeading) {
            post.MainHeading = "English heading";
        }

        if(setPublishDate) {
            post.PublishDate = new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Unspecified);
        }

        // Act
        var result = editor.SaveValidated(post);

        // Assert
        result.Success.ShouldBeFalse();
        result.Status.ShouldBe("PropertyValidationError");
        result.Messages.ShouldContain($"Invalid property: {invalidAlias}");
        contentService.GetById(post.Key).ShouldBeNull();
    }

    [Fact]
    public async Task SaveValidated_ValidDocument_Saves_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);
        var editor = scope.ServiceProvider.GetRequiredService<ICodeFirstContentEditor>();
        var contentService = scope.ServiceProvider.GetRequiredService<IContentService>();
        var post = editor.Create<BlogPost.Writable>("Validated post", null, "en-US").ShouldNotBeNull();
        post.MainHeading = "English heading";
        post.PublishDate = new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Unspecified);

        // Act
        var result = editor.SaveValidated(post);

        // Assert
        result.Success.ShouldBeTrue(string.Join(", ", result.Messages));
        contentService.GetById(post.Key).ShouldNotBeNull().GetValue<string>(BlogPost.PropertyAliases.MainHeading, "en-US")
            .ShouldBe("English heading");
    }

    [Fact]
    public async Task SaveAndPublish_PickerValues_AreReadByUmbracosValueConverters_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        await LanguageIntegrationTests.SynchronizeSampleAsync(services);
        var editor = services.GetRequiredService<ICodeFirstContentEditor>();
        var first = CreatePublishedTarget(editor, "First target");
        var second = CreatePublishedTarget(editor, "Second target");
        var links = editor.Create<LinkPage.Writable>("Links", null, null).ShouldNotBeNull();
        links.RelatedPage = new GuidUdi(global::Umbraco.Cms.Core.Constants.UdiEntityType.Document, first);
        links.RelatedPages = [
            new GuidUdi(global::Umbraco.Cms.Core.Constants.UdiEntityType.Document, second),
            new GuidUdi(global::Umbraco.Cms.Core.Constants.UdiEntityType.Document, first)
        ];

        // Act
        var result = editor.SaveAndPublish(links);
        var reloaded = editor.Get<LinkPage.Writable>(links.Key, null).ShouldNotBeNull();
        using var context = services.GetRequiredService<IUmbracoContextFactory>().EnsureUmbracoContext();
        var published = (await context.UmbracoContext.Content!.GetByIdAsync(links.Key)).ShouldNotBeNull();
        var model = new LinkPage(published, services.GetRequiredService<IPublishedValueFallback>());

        // Assert
        result.Success.ShouldBeTrue(string.Join(", ", result.Messages));
        reloaded.RelatedPage.ShouldNotBeNull().Guid.ShouldBe(first);
        reloaded.RelatedPages.ShouldNotBeNull().Select(udi => udi.Guid).ShouldBe([second, first]);
        model.RelatedPage.ShouldNotBeNull().Key.ShouldBe(first);
        model.RelatedPages.ShouldNotBeNull().Select(page => page.Key).ShouldBe([second, first]);
    }

    [Fact]
    public async Task Save_LibraryElement_SavesThroughElementService_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);
        var editor = scope.ServiceProvider.GetRequiredService<ICodeFirstContentEditor>();
        var elementService = scope.ServiceProvider.GetRequiredService<IElementService>();
        var block = editor.Create<CodeBlock.Writable>("Writable snippet", null, null).ShouldNotBeNull();
        block.Code = "Console.WriteLine(\"Hello\");";

        // Act
        var saved = editor.Save(block);
        var published = editor.SaveAndPublish(block);
        var reloaded = editor.Get<CodeBlock.Writable>(block.Key, null).ShouldNotBeNull();

        // Assert
        saved.Success.ShouldBeTrue(string.Join(", ", saved.Messages));
        published.Success.ShouldBeTrue(string.Join(", ", published.Messages));
        reloaded.Code.ShouldBe("Console.WriteLine(\"Hello\");");
        reloaded.GetUmbracoContent().ShouldBeAssignableTo<IElement>().ShouldNotBeNull().Published.ShouldBeTrue();
        elementService.GetByIds([block.Key]).ShouldHaveSingleItem();
        editor.Get<ContentBlock.Writable>(block.Key, null).ShouldBeNull();
    }

    [Fact]
    public async Task Get_KeyOfOtherContentType_ReturnsNull_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);
        var editor = scope.ServiceProvider.GetRequiredService<ICodeFirstContentEditor>();
        var product = editor.Create<ProductPage.Writable>("Not a blog post", null, null).ShouldNotBeNull();
        editor.Save(product).Success.ShouldBeTrue();

        // Act
        var post = editor.Get<BlogPost.Writable>(product.Key, "en-US");

        // Assert
        post.ShouldBeNull();
    }

    // Link pages have no mandatory properties, so they publish without any values.
    private static Guid CreatePublishedTarget(ICodeFirstContentEditor editor, string name) {
        var target = editor.Create<LinkPage.Writable>(name, null, null).ShouldNotBeNull();
        var result = editor.SaveAndPublish(target);
        result.Success.ShouldBeTrue($"{result.Status}: {string.Join(", ", result.Messages)}");
        return target.Key;
    }

    private void EnsureEnabled() {
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }
    }
}
