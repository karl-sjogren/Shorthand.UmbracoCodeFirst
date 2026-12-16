using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.Services;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class MemberPropertyIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    public MemberPropertyIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task SynchronizeAsync_SampleMemberProfile_AppliesMemberPropertySettings_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var memberTypeService = scope.ServiceProvider.GetRequiredService<IMemberTypeService>();
        await LanguageIntegrationTests.SynchronizeSampleAsync(scope.ServiceProvider);

        // Act
        var memberProfile = memberTypeService.Get("memberProfile").ShouldNotBeNull();

        // Assert
        memberProfile.IsSensitiveProperty("dateOfBirth").ShouldBeTrue();
        memberProfile.MemberCanEditProperty("dateOfBirth").ShouldBeFalse();
        memberProfile.MemberCanViewProperty("dateOfBirth").ShouldBeFalse();
        memberProfile.IsSensitiveProperty("displayName").ShouldBeFalse();
        memberProfile.MemberCanEditProperty("displayName").ShouldBeTrue();
        memberProfile.MemberCanViewProperty("displayName").ShouldBeTrue();
        memberProfile.IsSensitiveProperty("biography").ShouldBeFalse();
        memberProfile.MemberCanEditProperty("biography").ShouldBeFalse();
        memberProfile.MemberCanViewProperty("biography").ShouldBeFalse();
    }

    [Fact]
    public async Task SynchronizeAsync_MemberPropertySettings_AppliesAndClearsSettings_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var memberTypeService = services.GetRequiredService<IMemberTypeService>();
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var suffix = Guid.NewGuid().ToString("N");
        var dataTypeAlias = "ucfMemberText" + suffix;
        var memberAlias = "ucfMemberProfile" + suffix;
        CodeFirstDefinition[] Definitions(bool enabled) => [
            new(CodeFirstDefinitionKind.DataType, dataTypeAlias, "Member text " + suffix, "Umbraco.TextBox", [],
                EditorUiAlias: "Umb.PropertyEditorUi.TextBox"),
            new(CodeFirstDefinitionKind.MemberType, memberAlias, "Member profile " + suffix, null,
                [
                    new("secret", "Secret", dataTypeAlias, IsSensitive: enabled),
                    new("nickname", "Nickname", dataTypeAlias, SortOrder: 1, MemberCanEdit: enabled, MemberCanView: enabled),
                ]),
        ];
        Task<SynchronizationReport> SynchronizeAsync(bool enabled) => new CodeFirstSynchronizer(
            new TestRegistry(Definitions(enabled)), store, new SynchronizationReportStore(),
            TimeProvider.System, NullLogger<CodeFirstSynchronizer>.Instance)
            .SynchronizeAsync(TestContext.Current.CancellationToken);

        // Act
        var created = await SynchronizeAsync(enabled: true);
        var applied = memberTypeService.Get(memberAlias).ShouldNotBeNull();
        var unchanged = await SynchronizeAsync(enabled: true);
        var updated = await SynchronizeAsync(enabled: false);
        var cleared = memberTypeService.Get(memberAlias).ShouldNotBeNull();
        var repeated = await SynchronizeAsync(enabled: false);

        // Assert
        created.FailedCount.ShouldBe(0);
        applied.IsSensitiveProperty("secret").ShouldBeTrue();
        applied.MemberCanEditProperty("secret").ShouldBeFalse();
        applied.MemberCanViewProperty("secret").ShouldBeFalse();
        applied.IsSensitiveProperty("nickname").ShouldBeFalse();
        applied.MemberCanEditProperty("nickname").ShouldBeTrue();
        applied.MemberCanViewProperty("nickname").ShouldBeTrue();
        unchanged.Items.Single(item => item.Alias == memberAlias).Status.ShouldBe(SynchronizationStatus.Unchanged);
        updated.Items.Single(item => item.Alias == memberAlias).Status.ShouldBe(SynchronizationStatus.Updated);
        cleared.IsSensitiveProperty("secret").ShouldBeFalse();
        cleared.MemberCanEditProperty("nickname").ShouldBeFalse();
        cleared.MemberCanViewProperty("nickname").ShouldBeFalse();
        repeated.Items.Single(item => item.Alias == memberAlias).Status.ShouldBe(SynchronizationStatus.Unchanged);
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
