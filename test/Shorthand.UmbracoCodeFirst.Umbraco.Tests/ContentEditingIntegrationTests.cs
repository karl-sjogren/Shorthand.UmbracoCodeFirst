using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Backoffice.Extensions;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Umbraco.BlogEntities.Documents;
using Shorthand.UmbracoCodeFirst.Umbraco.Models.DocumentTypes;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class ContentEditingIntegrationTests(UmbracoIntegrationFixture fixture) : IClassFixture<UmbracoIntegrationFixture> {
    [Fact]
    public async Task Save_InvariantDocument_StoresTypedValues_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = fixture.Services.CreateScope();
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
        reloaded.VatIncluded.ShouldBeTrue();
        reloaded.StockQuantity.ShouldBe(7);
        reloaded.RestockDate.ShouldBe(restockDate);
        contentService.GetById(product.Key).ShouldNotBeNull().GetValue<string>(ProductPage.PropertyAliases.ProductName).ShouldBe("Lamp");
    }

    [Fact]
    public async Task SaveAndPublish_VariantDocument_PublishesWritableCulture_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = fixture.Services.CreateScope();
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
        using var scope = fixture.Services.CreateScope();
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
        using var scope = fixture.Services.CreateScope();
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
        using var scope = fixture.Services.CreateScope();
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
    public async Task Get_KeyOfOtherContentType_ReturnsNull_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = fixture.Services.CreateScope();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);
        var editor = scope.ServiceProvider.GetRequiredService<ICodeFirstContentEditor>();
        var product = editor.Create<ProductPage.Writable>("Not a blog post", null, null).ShouldNotBeNull();
        editor.Save(product).Success.ShouldBeTrue();

        // Act
        var post = editor.Get<BlogPost.Writable>(product.Key, "en-US");

        // Assert
        post.ShouldBeNull();
    }

    private void EnsureEnabled() {
        if(!fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }
    }
}
