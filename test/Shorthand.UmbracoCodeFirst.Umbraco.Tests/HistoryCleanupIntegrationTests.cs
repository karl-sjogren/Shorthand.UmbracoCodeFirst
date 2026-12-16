using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.Services;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class HistoryCleanupIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    public HistoryCleanupIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task SynchronizeAsync_SampleBlogPost_AppliesHistoryCleanup_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var contentTypeService = scope.ServiceProvider.GetRequiredService<IContentTypeService>();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);

        // Act
        var blogPost = contentTypeService.Get("blogPost").ShouldNotBeNull();

        // Assert
        var cleanup = blogPost.HistoryCleanup.ShouldNotBeNull();
        cleanup.PreventCleanup.ShouldBeFalse();
        cleanup.KeepAllVersionsNewerThanDays.ShouldBe(7);
        cleanup.KeepLatestVersionPerDayForDays.ShouldBe(90);
    }

    [Fact]
    public async Task SynchronizeAsync_HistoryCleanup_AppliesUpdatesKeepsAndResets_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var contentTypeService = services.GetRequiredService<IContentTypeService>();
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var documentAlias = "ucfHistoryCleanupPage" + Guid.NewGuid().ToString("N");
        Task<SynchronizationReport> SynchronizeAsync(CodeFirstHistoryCleanupSettings? cleanup) => new CodeFirstSynchronizer(
            new TestRegistry([
                new(CodeFirstDefinitionKind.DocumentType, documentAlias, "History cleanup page " + documentAlias, null, [],
                    new CodeFirstTypeSettings(HistoryCleanup: cleanup)),
            ]),
            store, new SynchronizationReportStore(), TimeProvider.System, NullLogger<CodeFirstSynchronizer>.Instance)
            .SynchronizeAsync(TestContext.Current.CancellationToken);
        global::Umbraco.Cms.Core.Models.ContentEditing.HistoryCleanup? Current() =>
            contentTypeService.Get(documentAlias).ShouldNotBeNull().HistoryCleanup;
        SynchronizationStatus StatusOf(SynchronizationReport report) =>
            report.Items.Single(item => item.Alias == documentAlias).Status;

        // Act
        var created = await SynchronizeAsync(new CodeFirstHistoryCleanupSettings(KeepAllVersionsNewerThanDays: 7, KeepLatestVersionPerDayForDays: 90));
        var afterCreate = Current();
        var unchanged = await SynchronizeAsync(new CodeFirstHistoryCleanupSettings(KeepAllVersionsNewerThanDays: 7, KeepLatestVersionPerDayForDays: 90));
        var updated = await SynchronizeAsync(new CodeFirstHistoryCleanupSettings(PreventCleanup: true));
        var afterUpdate = Current();
        var undeclared = await SynchronizeAsync(null);
        var afterUndeclared = Current();
        var reset = await SynchronizeAsync(new CodeFirstHistoryCleanupSettings());
        var afterReset = Current();

        // Assert
        created.FailedCount.ShouldBe(0);
        afterCreate.ShouldNotBeNull().KeepAllVersionsNewerThanDays.ShouldBe(7);
        afterCreate.KeepLatestVersionPerDayForDays.ShouldBe(90);
        StatusOf(unchanged).ShouldBe(SynchronizationStatus.Unchanged);
        StatusOf(updated).ShouldBe(SynchronizationStatus.Updated);
        afterUpdate.ShouldNotBeNull().PreventCleanup.ShouldBeTrue();
        afterUpdate.KeepAllVersionsNewerThanDays.ShouldBeNull();

        // Without a declaration Umbraco's value is left alone.
        StatusOf(undeclared).ShouldBe(SynchronizationStatus.Unchanged);
        afterUndeclared.ShouldNotBeNull().PreventCleanup.ShouldBeTrue();

        // An empty declaration resets the type to the global settings.
        StatusOf(reset).ShouldBe(SynchronizationStatus.Updated);
        afterReset.ShouldNotBeNull().PreventCleanup.ShouldBeFalse();
        afterReset.KeepAllVersionsNewerThanDays.ShouldBeNull();
        afterReset.KeepLatestVersionPerDayForDays.ShouldBeNull();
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
