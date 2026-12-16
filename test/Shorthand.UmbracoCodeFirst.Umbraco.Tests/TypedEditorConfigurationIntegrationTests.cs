using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Metadata;
using Shorthand.UmbracoCodeFirst.PropertyEditors;
using Shorthand.UmbracoCodeFirst.Synchronization;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Xunit.Sdk;

namespace Shorthand.UmbracoCodeFirst.Umbraco.Tests;

/// <summary>
/// Verifies that the typed editor configuration settings (value lists, colors, crops, file extensions, dynamic roots
/// and tree sources) are stored in the shape Umbraco reads, and that re-synchronizing them reports no changes.
/// </summary>
[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class TypedEditorConfigurationIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private static readonly Guid _dynamicRootOriginKey = Guid.Parse("6f0f7a7e-5c55-4f7e-9a5e-3d0c4b1f2a10");
    private static readonly Guid _dynamicRootDocTypeKey = Guid.Parse("0b4a2d8c-21f3-4c3a-8f5e-7e9d6c5b4a32");
    private static readonly Guid _treeSourceStartNodeKey = Guid.Parse("9d8c7b6a-5f4e-4d3c-8b2a-1f0e9d8c7b6a");
    private readonly UmbracoIntegrationFixture _fixture;

    public static TheoryData<string, string, Type> ValueListCases => new() {
        { UmbracoEditors.CheckBoxList.Alias, UmbracoEditors.CheckBoxList.UiAlias, typeof(CheckBoxListConfiguration) },
        { UmbracoEditors.DropdownSingle.Alias, UmbracoEditors.DropdownSingle.UiAlias, typeof(DropdownSingleConfiguration) },
        { UmbracoEditors.RadioButtonList.Alias, UmbracoEditors.RadioButtonList.UiAlias, typeof(RadioButtonListConfiguration) },
    };

    public static TheoryData<string, string, Type> DynamicRootCases => new() {
        { UmbracoEditors.DocumentPicker.Alias, UmbracoEditors.DocumentPicker.UiAlias, typeof(DocumentPickerConfiguration) },
        { UmbracoEditors.DocumentPickerMultiple.Alias, UmbracoEditors.DocumentPickerMultiple.UiAlias, typeof(DocumentPickerMultipleConfiguration) },
    };

    public TypedEditorConfigurationIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

    [Theory]
    [MemberData(nameof(ValueListCases))]
    public async Task SynchronizeAsync_TypedValueListItems_AreReadByUmbracoAndUnchangedOnResync_Async(
            string editorAlias,
            string uiAlias,
            Type configurationType) {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;

        // Act
        var (dataType, resynchronized) = await SynchronizeTwiceAsync(services, "ucfTypedValueList", editorAlias, uiAlias, configurationType);

        // Assert
        dataType.EditorAlias.ShouldBe(editorAlias);
        var configuration = dataType.ConfigurationObject.ShouldBeAssignableTo<global::Umbraco.Cms.Core.PropertyEditors.ValueListConfiguration>().ShouldNotBeNull();
        configuration.Items.ShouldBe(["Red", "Green", "Blue"]);
        services.GetRequiredService<IDataTypeService>().ValidateConfigurationData(dataType).ShouldBeEmpty();
        resynchronized.Status.ShouldBe(SynchronizationStatus.Unchanged, resynchronized.Message);
    }

    [Fact]
    public async Task SynchronizeAsync_TypedDropdownItems_AreReadByUmbracoAndUnchangedOnResync_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;

        // Act
        var (dataType, resynchronized) = await SynchronizeTwiceAsync(
            services, "ucfTypedDropdown", UmbracoEditors.Dropdown.Alias, UmbracoEditors.Dropdown.UiAlias, typeof(DropdownConfiguration));

        // Assert
        var configuration = dataType.ConfigurationObject.ShouldBeOfType<global::Umbraco.Cms.Core.PropertyEditors.DropDownFlexibleConfiguration>();
        configuration.Items.ShouldBe(["csharp", "fsharp"]);
#pragma warning disable CS0618 // Umbraco still reads Multiple for the flexible dropdown.
        configuration.Multiple.ShouldBeTrue();
#pragma warning restore CS0618
        services.GetRequiredService<IDataTypeService>().ValidateConfigurationData(dataType).ShouldBeEmpty();
        resynchronized.Status.ShouldBe(SynchronizationStatus.Unchanged, resynchronized.Message);
    }

    [Fact]
    public async Task SynchronizeAsync_TypedColorPickerItems_AreReadByUmbracoAndUnchangedOnResync_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;

        // Act
        var (dataType, resynchronized) = await SynchronizeTwiceAsync(
            services, "ucfTypedColorPicker", UmbracoEditors.ColorPicker.Alias, UmbracoEditors.ColorPicker.UiAlias, typeof(ColorPickerConfiguration));

        // Assert
        var configuration = dataType.ConfigurationObject.ShouldBeOfType<global::Umbraco.Cms.Core.PropertyEditors.ColorPickerConfiguration>();
        configuration.UseLabel.ShouldBeTrue();
        configuration.Items.Select(item => item.Value).ShouldBe(["ff0000", "00ff00"]);
        configuration.Items.Select(item => item.Label).ShouldBe(["Red", ""]);
        services.GetRequiredService<IDataTypeService>().ValidateConfigurationData(dataType).ShouldBeEmpty();
        resynchronized.Status.ShouldBe(SynchronizationStatus.Unchanged, resynchronized.Message);
    }

    [Fact]
    public async Task SynchronizeAsync_TypedEyeDropperSettings_AreStoredAndUnchangedOnResync_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;

        // Act
        var (dataType, resynchronized) = await SynchronizeTwiceAsync(
            services, "ucfTypedEyeDropper", UmbracoEditors.EyeDropperColorPicker.Alias, UmbracoEditors.EyeDropperColorPicker.UiAlias,
            typeof(EyeDropperColorPickerConfiguration));

        // Assert
        dataType.ConfigurationData.Keys.ShouldNotContain("items");
        JsonSerializer.Serialize(dataType.ConfigurationData["showAlpha"]).ShouldBe("true");
        JsonSerializer.Serialize(dataType.ConfigurationData["showPalette"]).ShouldBe("false");
        services.GetRequiredService<IDataTypeService>().ValidateConfigurationData(dataType).ShouldBeEmpty();
        resynchronized.Status.ShouldBe(SynchronizationStatus.Unchanged, resynchronized.Message);
    }

    [Fact]
    public async Task SynchronizeAsync_TypedImageCropperCrops_AreReadByUmbracoAndUnchangedOnResync_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;

        // Act
        var (dataType, resynchronized) = await SynchronizeTwiceAsync(
            services, "ucfTypedImageCropper", UmbracoEditors.ImageCropper.Alias, UmbracoEditors.ImageCropper.UiAlias, typeof(ImageCropperConfiguration));

        // Assert
        var configuration = dataType.ConfigurationObject.ShouldBeOfType<global::Umbraco.Cms.Core.PropertyEditors.ImageCropperConfiguration>();
        var crops = configuration.Crops.ShouldNotBeNull();
        crops.Select(crop => (crop.Alias, crop.Width, crop.Height)).ShouldBe([("hero", 1600, 900), ("thumbnail", 200, 200)]);
        services.GetRequiredService<IDataTypeService>().ValidateConfigurationData(dataType).ShouldBeEmpty();
        resynchronized.Status.ShouldBe(SynchronizationStatus.Unchanged, resynchronized.Message);
    }

    [Fact]
    public async Task SynchronizeAsync_TypedFileUploadExtensions_AreReadByUmbracoAndUnchangedOnResync_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;

        // Act
        var (dataType, resynchronized) = await SynchronizeTwiceAsync(
            services, "ucfTypedFileUpload", UmbracoEditors.FileUpload.Alias, UmbracoEditors.FileUpload.UiAlias, typeof(FileUploadConfiguration));

        // Assert
        var configuration = dataType.ConfigurationObject.ShouldBeOfType<global::Umbraco.Cms.Core.PropertyEditors.FileUploadConfiguration>();
        configuration.FileExtensions.ShouldBe(["pdf", "docx"]);
        services.GetRequiredService<IDataTypeService>().ValidateConfigurationData(dataType).ShouldBeEmpty();
        resynchronized.Status.ShouldBe(SynchronizationStatus.Unchanged, resynchronized.Message);
    }

    [Theory]
    [MemberData(nameof(DynamicRootCases))]
    public async Task SynchronizeAsync_TypedDocumentPickerDynamicRoot_IsStoredInBackofficeShapeAndUnchangedOnResync_Async(
            string editorAlias,
            string uiAlias,
            Type configurationType) {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var expected = JsonNode.Parse($$"""
            {
              "originAlias": "ByKey",
              "originKey": "{{_dynamicRootOriginKey}}",
              "querySteps": [
                { "alias": "NearestAncestorOrSelf", "anyOfDocTypeKeys": ["{{_dynamicRootDocTypeKey}}"] }
              ]
            }
            """);

        // Act
        var (dataType, resynchronized) = await SynchronizeTwiceAsync(services, "ucfTypedDynamicRoot", editorAlias, uiAlias, configurationType);

        // Assert
        dataType.EditorAlias.ShouldBe(editorAlias);
        var actual = JsonNode.Parse(JsonSerializer.Serialize(dataType.ConfigurationData["dynamicRoot"]));
        JsonNode.DeepEquals(actual, expected).ShouldBeTrue(actual?.ToJsonString());
        services.GetRequiredService<IDataTypeService>().ValidateConfigurationData(dataType).ShouldBeEmpty();
        resynchronized.Status.ShouldBe(SynchronizationStatus.Unchanged, resynchronized.Message);
    }

    [Fact]
    public async Task SynchronizeAsync_TypedTreePickerMediaStartNode_IsReadByUmbracoAndUnchangedOnResync_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;

        // Act
        var (dataType, resynchronized) = await SynchronizeTwiceAsync(
            services, "ucfTypedTreePickerMedia", TreePickerEditorAlias, TreePickerUiAlias, typeof(TreePickerMediaConfiguration));

        // Assert
        var treeSource = ReadTreeSource(dataType);
        treeSource.ObjectType.ShouldBe("media");
        treeSource.StartNodeId.ShouldBe(_treeSourceStartNodeKey);
        treeSource.DynamicRoot.ShouldBeNull();
        services.GetRequiredService<IDataTypeService>().ValidateConfigurationData(dataType).ShouldBeEmpty();
        resynchronized.Status.ShouldBe(SynchronizationStatus.Unchanged, resynchronized.Message);
    }

    [Fact]
    public async Task SynchronizeAsync_TypedTreePickerContentDynamicRoot_IsReadByUmbracoAndUnchangedOnResync_Async() {
        // Arrange
        EnsureEnabled();
        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;

        // Act
        var (dataType, resynchronized) = await SynchronizeTwiceAsync(
            services, "ucfTypedTreePickerContent", TreePickerEditorAlias, TreePickerUiAlias, typeof(TreePickerContentConfiguration));

        // Assert
        var treeSource = ReadTreeSource(dataType);
        treeSource.ObjectType.ShouldBe("content");
        treeSource.StartNodeId.ShouldBeNull();
        var dynamicRoot = treeSource.DynamicRoot.ShouldNotBeNull();
        dynamicRoot.OriginAlias.ShouldBe("Site");
        var step = dynamicRoot.QuerySteps.ShouldNotBeNull().ShouldHaveSingleItem();
        step.Alias.ShouldBe(CodeFirstDynamicRootQuerySteps.FurthestDescendantOrSelf);
        step.AnyOfDocTypeKeys.ShouldBe([_dynamicRootDocTypeKey]);
        services.GetRequiredService<IDataTypeService>().ValidateConfigurationData(dataType).ShouldBeEmpty();
        resynchronized.Status.ShouldBe(SynchronizationStatus.Unchanged, resynchronized.Message);
    }

    // The deprecated Multi Node Tree Picker (UmbracoEditors.ContentPicker) must keep working for existing sites.
#pragma warning disable CS0618
    private static string TreePickerEditorAlias => UmbracoEditors.ContentPicker.Alias;

    private static string TreePickerUiAlias => UmbracoEditors.ContentPicker.UiAlias;

    private static global::Umbraco.Cms.Core.PropertyEditors.MultiNodePickerConfigurationTreeSource ReadTreeSource(IDataType dataType) =>
        dataType.ConfigurationObject.ShouldBeOfType<global::Umbraco.Cms.Core.PropertyEditors.MultiNodePickerConfiguration>()
            .TreeSource.ShouldNotBeNull();
#pragma warning restore CS0618

    private void EnsureEnabled() {
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }
    }

    private static async Task<(IDataType DataType, SynchronizationItem Resynchronized)> SynchronizeTwiceAsync(
            IServiceProvider services,
            string aliasPrefix,
            string editorAlias,
            string uiAlias,
            Type configurationType) {
        var alias = aliasPrefix + Guid.NewGuid().ToString("N");
        var definition = new CodeFirstDefinition(
            CodeFirstDefinitionKind.DataType, alias, alias, editorAlias, [],
            EditorUiAlias: uiAlias,
            EditorConfiguration: CodeFirstEditorConfiguration.FromType(configurationType, editorAlias));
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        Task<SynchronizationReport> SynchronizeAsync() => new CodeFirstSynchronizer(
            new TestRegistry([definition]), store, new SynchronizationReportStore(),
            TimeProvider.System, NullLogger<CodeFirstSynchronizer>.Instance)
            .SynchronizeAsync(TestContext.Current.CancellationToken);

        var created = await SynchronizeAsync();
        var createdItem = created.Items.Single(item => item.Alias == alias);
        createdItem.Status.ShouldBe(SynchronizationStatus.Created, createdItem.Message);
        var resynchronized = (await SynchronizeAsync()).Items.Single(item => item.Alias == alias);
        var dataType = (await services.GetRequiredService<IDataTypeService>().GetAllAsync()).Single(item => item.Name == alias);
        return (dataType, resynchronized);
    }

    private sealed class TestRegistry : ICodeFirstDefinitionRegistry {
        public IReadOnlyList<CodeFirstDefinition> Definitions { get; }

        public TestRegistry(IReadOnlyList<CodeFirstDefinition> definitions) {
            Definitions = definitions;
        }
    }

    private sealed class CheckBoxListConfiguration : UmbracoEditors.CheckBoxList.Configuration {
        public CheckBoxListConfiguration() {
            Items = ["Red", "Green", "Blue"];
        }
    }

    private sealed class DropdownSingleConfiguration : UmbracoEditors.DropdownSingle.Configuration {
        public DropdownSingleConfiguration() {
            Items = ["Red", "Green", "Blue"];
        }
    }

    private sealed class RadioButtonListConfiguration : UmbracoEditors.RadioButtonList.Configuration {
        public RadioButtonListConfiguration() {
            Items = ["Red", "Green", "Blue"];
        }
    }

    private sealed class DropdownConfiguration : UmbracoEditors.Dropdown.Configuration {
        public DropdownConfiguration() {
            Items = ["csharp", "fsharp"];
            Multiple = true;
        }
    }

    private sealed class ColorPickerConfiguration : UmbracoEditors.ColorPicker.Configuration {
        public ColorPickerConfiguration() {
            Items = [new("ff0000", "Red"), new("00ff00")];
            UseLabel = true;
        }
    }

    private sealed class EyeDropperColorPickerConfiguration : UmbracoEditors.EyeDropperColorPicker.Configuration {
        public EyeDropperColorPickerConfiguration() {
            ShowAlpha = true;
            ShowPalette = false;
        }
    }

    private sealed class ImageCropperConfiguration : UmbracoEditors.ImageCropper.Configuration {
        public ImageCropperConfiguration() {
            Crops = [new("hero", 1600, 900), new("thumbnail", 200, 200)];
        }
    }

    private sealed class FileUploadConfiguration : UmbracoEditors.FileUpload.Configuration {
        public FileUploadConfiguration() {
            FileExtensions = ["pdf", "docx"];
        }
    }

    private sealed class DocumentPickerConfiguration : UmbracoEditors.DocumentPicker.Configuration {
        public DocumentPickerConfiguration() {
            DynamicRoot = CreateDynamicRoot();
        }
    }

    private sealed class DocumentPickerMultipleConfiguration : UmbracoEditors.DocumentPickerMultiple.Configuration {
        public DocumentPickerMultipleConfiguration() {
            DynamicRoot = CreateDynamicRoot();
        }
    }

    private static CodeFirstDynamicRoot CreateDynamicRoot() =>
        new(CodeFirstDynamicRootOrigin.ByKey, _dynamicRootOriginKey,
            [new(CodeFirstDynamicRootQuerySteps.NearestAncestorOrSelf, [_dynamicRootDocTypeKey])]);

#pragma warning disable CS0618 // The deprecated Multi Node Tree Picker must keep working for existing sites.
    private sealed class TreePickerMediaConfiguration : UmbracoEditors.ContentPicker.Configuration {
#pragma warning restore CS0618
        public TreePickerMediaConfiguration() {
            StartNode = new(CodeFirstTreePickerSource.Media, _treeSourceStartNodeKey);
        }
    }

#pragma warning disable CS0618 // The deprecated Multi Node Tree Picker must keep working for existing sites.
    private sealed class TreePickerContentConfiguration : UmbracoEditors.ContentPicker.Configuration {
#pragma warning restore CS0618
        public TreePickerContentConfiguration() {
            StartNode = new(
                CodeFirstTreePickerSource.Content,
                DynamicRoot: new(CodeFirstDynamicRootOrigin.Site,
                    QuerySteps: [new(CodeFirstDynamicRootQuerySteps.FurthestDescendantOrSelf, [_dynamicRootDocTypeKey])]));
        }
    }
}
