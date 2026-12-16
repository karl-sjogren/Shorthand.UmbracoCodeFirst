using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Generated;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Shorthand.UmbracoCodeFirst.Umbraco.BlogEntities.Languages;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class LanguageIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    public LanguageIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task SynchronizeAsync_SampleLanguages_AdoptsInstallerDefaultAndCreatesFallbackLanguage_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var languageService = scope.ServiceProvider.GetRequiredService<ILanguageService>();
        await SynchronizeSampleAsync(scope.ServiceProvider);

        // Act
        var english = await languageService.GetAsync(English.IsoCode);
        var swedish = await languageService.GetAsync(Swedish.IsoCode);

        // Assert
        english.ShouldNotBeNull().IsDefault.ShouldBeTrue();
        english.CultureName.ShouldBe("English (United States)");
        swedish.ShouldNotBeNull().CultureName.ShouldBe("Svenska");
        swedish.FallbackIsoCode.ShouldBe(English.IsoCode);
        swedish.IsDefault.ShouldBeFalse();
    }

    [Fact]
    public async Task ApplyAsync_Language_CreatesThenReportsUnchangedThenUpdates_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var languageService = services.GetRequiredService<ILanguageService>();
        var token = TestContext.Current.CancellationToken;
        var definition = Language("nb-NO", "nb-NO", new CodeFirstLanguageSettings(FallbackIsoCode: English.IsoCode));

        // Act
        var created = await store.ApplyAsync(definition, token);
        var unchanged = await store.ApplyAsync(definition, token);
        var updated = await store.ApplyAsync(
            definition with { Name = "Norsk", Language = new CodeFirstLanguageSettings(IsMandatory: true) },
            token);

        // Assert
        created.Status.ShouldBe(SynchronizationStatus.Created);
        unchanged.Status.ShouldBe(SynchronizationStatus.Unchanged);
        updated.Status.ShouldBe(SynchronizationStatus.Updated);
        var language = (await languageService.GetAsync("nb-NO")).ShouldNotBeNull();
        language.CultureName.ShouldBe("Norsk");
        language.IsMandatory.ShouldBeTrue();
        language.FallbackIsoCode.ShouldBeNull();
        language.IsDefault.ShouldBeFalse();
    }

    [Fact]
    public async Task ApplyAsync_DefaultLanguage_MovesDefaultAndNeverUnsetsIt_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var languageService = services.GetRequiredService<ILanguageService>();
        var token = TestContext.Current.CancellationToken;
        try {
            // Act
            var moved = await store.ApplyAsync(Language("da-DK", "da-DK", new CodeFirstLanguageSettings(IsDefault: true)), token);
            var notUnset = await store.ApplyAsync(Language("da-DK", "da-DK", new CodeFirstLanguageSettings()), token);

            // Assert
            moved.Status.ShouldBe(SynchronizationStatus.Created);
            notUnset.Status.ShouldBe(SynchronizationStatus.Unchanged);
            (await languageService.GetDefaultIsoCodeAsync()).ShouldBe("da-DK");
            (await languageService.GetAsync(English.IsoCode)).ShouldNotBeNull().IsDefault.ShouldBeFalse();
        } finally {
            await store.ApplyAsync(Language(English.IsoCode, English.IsoCode, new CodeFirstLanguageSettings(IsDefault: true)), token);
        }

        (await languageService.GetDefaultIsoCodeAsync()).ShouldBe(English.IsoCode);
    }

    [Fact]
    public async Task SynchronizeAsync_ManualAndInvalidLanguages_AdoptsCustomizedManualLanguageAndFailsInvalidCode_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var languageService = services.GetRequiredService<ILanguageService>();
        var manual = await languageService.CreateAsync(
            new Language("fi-FI", "Manual Finnish") { IsMandatory = true },
            Constants.Security.SuperUserKey);
        manual.Success.ShouldBeTrue();
        var registry = new TestRegistry([
            .. new GeneratedCodeFirstDefinitionRegistry().Definitions,
            Language("xx-NOTREAL", "Not real", new CodeFirstLanguageSettings()),
            Language("fi-FI", "fi-FI", new CodeFirstLanguageSettings()),
        ]);
        var synchronizer = new CodeFirstSynchronizer(
            registry, services.GetRequiredService<ICodeFirstDefinitionStore>(), new SynchronizationReportStore(),
            TimeProvider.System, NullLogger<CodeFirstSynchronizer>.Instance);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        var invalid = report.Items.Single(item => item.Alias == "xx-NOTREAL");
        invalid.Status.ShouldBe(SynchronizationStatus.Failed);
        invalid.Message.ShouldNotBeNull().ShouldContain("not a known culture");
        report.Items.Single(item => item.Alias == "fi-FI").Status.ShouldBe(SynchronizationStatus.Updated);
        report.Items.Where(item => item.Kind == CodeFirstDefinitionKind.Language && item.Alias != "xx-NOTREAL")
            .ShouldAllBe(item => item.Status != SynchronizationStatus.Failed);
        var adopted = (await languageService.GetAsync("fi-FI")).ShouldNotBeNull();
        adopted.CultureName.ShouldBe("Manual Finnish");
        adopted.IsMandatory.ShouldBeFalse();
    }

    internal static async Task SynchronizeSampleAsync(IServiceProvider services) {
        var report = await new CodeFirstSynchronizer(
            new GeneratedCodeFirstDefinitionRegistry(), services.GetRequiredService<ICodeFirstDefinitionStore>(),
            new SynchronizationReportStore(), TimeProvider.System, NullLogger<CodeFirstSynchronizer>.Instance)
            .SynchronizeAsync(TestContext.Current.CancellationToken);
        report.Items.Where(item => item.Status == SynchronizationStatus.Failed)
            .Select(item => $"{item.Alias}: {item.Message}").ShouldBeEmpty();
    }

    private void EnsureEnabled() {
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }
    }

    private static CodeFirstDefinition Language(string isoCode, string name, CodeFirstLanguageSettings settings) =>
        new(CodeFirstDefinitionKind.Language, isoCode, name, null, [], Language: settings);

    private sealed class TestRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; }

        public TestRegistry(IReadOnlyList<CodeFirstDefinition> definitions) {
            Definitions = definitions;
        }
    }
}
