using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class DataTypeNameConflictIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    public DataTypeNameConflictIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Fact]
    public async Task SynchronizeAsync_ManualDataTypeWithSameName_SkipsDataTypeAndFailsDependentType_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var dataTypeService = services.GetRequiredService<IDataTypeService>();
        var editor = services.GetRequiredService<PropertyEditorCollection>()[Constants.PropertyEditors.Aliases.TextBox]!;
        var manual = new DataType(editor, services.GetRequiredService<IConfigurationEditorJsonSerializer>()) {
            Name = "Conflicting Heading",
        };
        (await dataTypeService.CreateAsync(manual, Constants.Security.SuperUserKey)).Success.ShouldBeTrue();
        var synchronizer = CreateSynchronizer(services, [
            DataType("conflictingHeading", "Conflicting Heading", Constants.PropertyEditors.Aliases.TextBox, "Umb.PropertyEditorUi.TextBox"),
            DocumentType("conflictingPage", "Conflicting Page", "conflictingHeading"),
        ]);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        var dataTypeItem = report.Items.Single(item => item.Alias == "conflictingHeading");
        dataTypeItem.Status.ShouldBe(SynchronizationStatus.Skipped);
        dataTypeItem.Message.ShouldBe(
            "A Data Type named 'Conflicting Heading' that is not owned by Code First already exists. "
            + "Rename the declaration or delete the manual Data Type.");
        (await dataTypeService.GetAllAsync())
            .Where(dataType => dataType.Name!.StartsWith("Conflicting Heading", StringComparison.Ordinal))
            .Select(dataType => dataType.Key)
            .ShouldBe([manual.Key]);
        var pageItem = report.Items.Single(item => item.Alias == "conflictingPage");
        pageItem.Status.ShouldBe(SynchronizationStatus.Failed);
        pageItem.Message.ShouldBe(
            "The DocumentType 'conflictingPage' property 'heading' references data type 'conflictingHeading', "
            + "which was skipped because a manual Data Type named 'Conflicting Heading' already exists.");
        services.GetRequiredService<IContentTypeService>().Get("conflictingPage").ShouldBeNull();
    }

    [Fact]
    public async Task SynchronizeAsync_BuiltInDataTypeName_CreatesDataTypeAndDependentType_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var dataTypeService = services.GetRequiredService<IDataTypeService>();
        var synchronizer = CreateSynchronizer(services, [
            DataType("builtInNameTextarea", "Textarea", Constants.PropertyEditors.Aliases.TextArea, "Umb.PropertyEditorUi.TextArea"),
            DocumentType("builtInNamePage", "Built-in Name Page", "builtInNameTextarea"),
        ]);

        // Act
        var report = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        // Assert
        report.Items.Single(item => item.Alias == "builtInNameTextarea").Status.ShouldBe(SynchronizationStatus.Created);
        report.Items.Single(item => item.Alias == "builtInNamePage").Status.ShouldBe(SynchronizationStatus.Created);
        var textareas = (await dataTypeService.GetAllAsync())
            .Where(dataType => dataType.Name!.StartsWith("Textarea", StringComparison.Ordinal))
            .ToArray();
        textareas.Length.ShouldBe(2);
        textareas.ShouldContain(dataType => dataType.Key == Constants.DataTypes.Guids.TextareaGuid);
        var created = textareas.Single(dataType => dataType.Key != Constants.DataTypes.Guids.TextareaGuid);
        services.GetRequiredService<IContentTypeService>().Get("builtInNamePage").ShouldNotBeNull()
            .PropertyTypes.Single(property => property.Alias == "heading").DataTypeKey.ShouldBe(created.Key);
    }

    [Fact]
    public async Task UmbracoBuiltInDataTypeNames_FreshInstall_MatchesNamesOfBuiltInDataTypesAsync() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var dataTypeService = scope.ServiceProvider.GetRequiredService<IDataTypeService>();

        // Act
        var names = (await dataTypeService.GetAllAsync([.. UmbracoBuiltInDataTypes.Keys]))
            .Select(dataType => dataType.Name!)
            .ToArray();

        // Assert
        names.Length.ShouldBe(UmbracoBuiltInDataTypes.Keys.Count);
        names.ShouldBe(UmbracoBuiltInDataTypeNames.Names, ignoreOrder: true);
    }

    private void EnsureEnabled() {
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }
    }

    private static CodeFirstSynchronizer CreateSynchronizer(
            IServiceProvider services,
            IReadOnlyList<CodeFirstDefinition> definitions) =>
        new(
            new TestRegistry(definitions),
            services.GetRequiredService<ICodeFirstDefinitionStore>(),
            new SynchronizationReportStore(),
            TimeProvider.System,
            NullLogger<CodeFirstSynchronizer>.Instance);

    private static CodeFirstDefinition DataType(string alias, string name, string editorAlias, string editorUiAlias) =>
        new(CodeFirstDefinitionKind.DataType, alias, name, editorAlias, [], EditorUiAlias: editorUiAlias);

    private static CodeFirstDefinition DocumentType(string alias, string name, string dataTypeAlias) =>
        new(
            CodeFirstDefinitionKind.DocumentType,
            alias,
            name,
            null,
            [new CodeFirstPropertyDefinition("heading", "Heading", dataTypeAlias, GroupAlias: "content", GroupName: "Content")],
            Settings: new CodeFirstTypeSettings(AllowAsRoot: true));

    private sealed class TestRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; }

        public TestRegistry(IReadOnlyList<CodeFirstDefinition> definitions) {
            Definitions = definitions;
        }
    }
}
