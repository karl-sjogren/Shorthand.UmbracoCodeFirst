using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Backoffice.Cleanup;
using Shorthand.UmbracoCodeFirst.Backoffice.Contracts;
using Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;

using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Shorthand.UmbracoCodeFirst.Umbraco.BlogEntities.Documents;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class WebhookIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    public WebhookIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task SynchronizeAsync_SampleWebhookWithoutConfiguredUrl_CreatesItDisabledForBlogPosts_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        await LanguageIntegrationTests.SynchronizeSampleAsync(services);

        // Act
        var webhook = await GetOwnedWebhookAsync(services, "blogPostPublished");

        // Assert
        webhook.ShouldNotBeNull();
        webhook.Name.ShouldBe("Blog post published");
        webhook.Url.ShouldBe(CodeFirstWebhookDefinitionStore.PlaceholderUrl);
        webhook.Enabled.ShouldBeFalse();
        webhook.Events.ShouldBe([UmbracoWebhookEvents.ContentPublish, UmbracoWebhookEvents.ContentUnpublish], ignoreOrder: true);
        var blogPost = services.GetRequiredService<IContentTypeService>().Get(BlogPost.ModelTypeAlias).ShouldNotBeNull();
        webhook.ContentTypeKeys.ShouldBe([blogPost.Key]);
    }

    [Fact]
    public async Task ApplyAsync_Webhook_CreatesThenReportsUnchangedThenAppliesConfiguredUrl_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var token = TestContext.Current.CancellationToken;
        // The webhook filters on Blog Post, which only exists once the sample is synchronized.
        await LanguageIntegrationTests.SynchronizeSampleAsync(services);
        var definition = Webhook("integrationRoundTrip", [BlogPost.ModelTypeAlias]);
        var unconfigured = CreateStore(services, []);
        var configured = CreateStore(services, new() {
            ["Shorthand:UmbracoCodeFirst:Webhooks:integrationRoundTrip:Url"] = "https://hooks.example.com/umbraco",
            ["Shorthand:UmbracoCodeFirst:Webhooks:integrationRoundTrip:Headers:X-Api-Key"] = "secret",
        });

        // Act
        var created = await unconfigured.ApplyAsync(definition, token);
        var unchanged = await unconfigured.ApplyAsync(definition, token);
        var updated = await configured.ApplyAsync(definition, token);
        var unchangedAfterUpdate = await configured.ApplyAsync(definition, token);

        // Assert
        created.Status.ShouldBe(SynchronizationStatus.Created);
        created.Message.ShouldNotBeNull().ShouldContain("Shorthand:UmbracoCodeFirst:Webhooks:integrationRoundTrip:Url");
        unchanged.Status.ShouldBe(SynchronizationStatus.Unchanged);
        updated.Status.ShouldBe(SynchronizationStatus.Updated);
        updated.Message.ShouldBeNull();
        unchangedAfterUpdate.Status.ShouldBe(SynchronizationStatus.Unchanged);
        var webhook = (await GetOwnedWebhookAsync(services, "integrationRoundTrip")).ShouldNotBeNull();
        webhook.Url.ShouldBe("https://hooks.example.com/umbraco");
        webhook.Enabled.ShouldBeTrue();
        webhook.Headers["X-Api-Key"].ShouldBe("secret");
        webhook.Description.ShouldBe("Integration webhook");
    }

    [Fact]
    public async Task Cleanup_OwnedWebhookNoLongerDeclared_IsPreviewedAndDeleted_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        await CreateStore(services, []).ApplyAsync(Webhook("integrationObsolete"), TestContext.Current.CancellationToken);
        var webhookKey = (await GetOwnedWebhookAsync(services, "integrationObsolete")).ShouldNotBeNull().Key;
        var cleanup = CreateWebhookOnlyCleanupService(services);

        // Act
        var preview = await cleanup.PreviewAsync();
        var result = await cleanup.ApplyAsync();

        // Assert
        preview.Items.ShouldContain(item => item.Kind == "Webhook" && item.Alias == "integrationobsolete");
        result.Removed.ShouldContain(item => item.Alias == "integrationobsolete");
        (await services.GetRequiredService<IWebhookService>().GetAsync(webhookKey)).ShouldBeNull();
    }

    private static CodeFirstWebhookDefinitionStore CreateStore(IServiceProvider services, Dictionary<string, string?> settings) =>
        new(services.GetRequiredService<IWebhookService>(),
            services.GetRequiredService<IKeyValueService>(),
            services.GetRequiredService<IContentTypeService>(),
            services.GetRequiredService<IMediaTypeService>(),
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build());

    // Real webhook and key/value services, but no other definitions, so the cleanup only ever touches webhooks
    // and leaves definitions created by other tests in the shared database alone. The other webhooks these
    // tests create stay declared.
    private static CodeFirstCleanupService CreateWebhookOnlyCleanupService(IServiceProvider services) {
        var dataTypes = A.Fake<IDataTypeService>();
        A.CallTo(() => dataTypes.GetAllAsync()).Returns(Task.FromResult<IEnumerable<IDataType>>([]));
        var contentTypes = A.Fake<IContentTypeService>();
        A.CallTo(() => contentTypes.GetAll()).Returns([]);
        var mediaTypes = A.Fake<IMediaTypeService>();
        A.CallTo(() => mediaTypes.GetAll()).Returns([]);
        var memberTypes = A.Fake<IMemberTypeService>();
        A.CallTo(() => memberTypes.GetAll()).Returns([]);
        var keyValueService = services.GetRequiredService<IKeyValueService>();
        return new CodeFirstCleanupService(
            new WebhookRegistry(), dataTypes, contentTypes, mediaTypes, memberTypes,
            services.GetRequiredService<ICodeFirstOwnershipStore>(),
            services.GetRequiredService<IWebhookService>(), keyValueService);
    }

    private static async Task<IWebhook?> GetOwnedWebhookAsync(IServiceProvider services, string alias) {
        var value = services.GetRequiredService<IKeyValueService>().GetValue(CodeFirstWebhookDefinitionStore.OwnershipKey(alias));
        return Guid.TryParse(value, out var key)
            ? await services.GetRequiredService<IWebhookService>().GetAsync(key)
            : null;
    }

    // Without content types by default, so a test does not depend on another test having created them.
    private static CodeFirstDefinition Webhook(string alias, IReadOnlyList<string>? contentTypes = null) =>
        new(CodeFirstDefinitionKind.Webhook, alias, "Integration webhook", null, [],
            Webhook: new CodeFirstWebhookSettings("Integration webhook", [UmbracoWebhookEvents.ContentPublish], contentTypes ?? []));

    private void EnsureEnabled() {
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }
    }

    private sealed class WebhookRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; } = [Webhook("blogPostPublished"), Webhook("integrationRoundTrip")];
    }
}
