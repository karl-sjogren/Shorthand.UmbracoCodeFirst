using System.Text.Json;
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
/// Verifies that catalog configuration settings are written to the keys Umbraco 19 reads (validationLimit /
/// validationRange), and that the new dedicated pickers can be created.
/// </summary>
[Trait("Category", "Integration")]
[Collection("Umbraco integration")]
public class EditorConfigurationKeyIntegrationTests : IClassFixture<UmbracoIntegrationFixture> {
    private readonly UmbracoIntegrationFixture _fixture;

    // The deprecated Multi Node Tree Picker (UmbracoEditors.ContentPicker) must keep working for existing sites.
#pragma warning disable CS0618
    public static TheoryData<string, Type, string, string, string> RangeCases => new() {
        { UmbracoEditors.Integer.Alias, typeof(IntegerConfiguration), UmbracoEditors.Integer.UiAlias, "validationRange", """{"max":5,"min":1}""" },
        { UmbracoEditors.Decimal.Alias, typeof(DecimalConfiguration), UmbracoEditors.Decimal.UiAlias, "validationRange", """{"max":9.5,"min":0.5}""" },
        { UmbracoEditors.Slider.Alias, typeof(SliderConfiguration), UmbracoEditors.Slider.UiAlias, "validationRange", """{"max":10,"min":2}""" },
        { UmbracoEditors.SliderRange.Alias, typeof(SliderRangeConfiguration), UmbracoEditors.SliderRange.UiAlias, "validationRange", """{"max":20,"min":5}""" },
        { UmbracoEditors.RepeatableTextstrings.Alias, typeof(RepeatableTextstringsConfiguration), UmbracoEditors.RepeatableTextstrings.UiAlias, "validationLimit", """{"max":4,"min":1}""" },
        { UmbracoEditors.MultiUrlPicker.Alias, typeof(MultiUrlPickerConfiguration), UmbracoEditors.MultiUrlPicker.UiAlias, "validationLimit", """{"max":3,"min":1}""" },
        { UmbracoEditors.DocumentPickerMultiple.Alias, typeof(DocumentPickerMultipleConfiguration), UmbracoEditors.DocumentPickerMultiple.UiAlias, "validationLimit", """{"max":2,"min":1}""" },
        { UmbracoEditors.MemberPickerMultiple.Alias, typeof(MemberPickerMultipleConfiguration), UmbracoEditors.MemberPickerMultiple.UiAlias, "validationLimit", """{"max":2}""" },
        { UmbracoEditors.ContentPicker.Alias, typeof(MultiNodeTreePickerConfiguration), UmbracoEditors.ContentPicker.UiAlias, "validationLimit", """{"max":2}""" },
    };

    public EditorConfigurationKeyIntegrationTests(UmbracoIntegrationFixture fixture) {
        _fixture = fixture;
    }

#pragma warning restore CS0618

    [Theory]
    [MemberData(nameof(RangeCases))]
    public async Task ApplyAsync_RangeSettings_AreStoredWhereUmbracoReadsThem_Async(
            string editorAlias,
            Type configurationType,
            string uiAlias,
            string expectedKey,
            string expectedJson) {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var alias = "integrationKeys" + editorAlias.Replace(".", string.Empty, StringComparison.Ordinal);
        var definition = new CodeFirstDefinition(
            CodeFirstDefinitionKind.DataType, alias, alias, editorAlias, [],
            EditorUiAlias: uiAlias,
            EditorConfiguration: CodeFirstEditorConfiguration.FromType(configurationType, editorAlias));

        // Act
        var result = await services.GetRequiredService<ICodeFirstDefinitionStore>()
            .ApplyAsync(definition, TestContext.Current.CancellationToken);
        var dataTypes = services.GetRequiredService<IDataTypeService>();
        var dataType = (await dataTypes.GetAllAsync()).Single(item => item.Name == alias);

        // Assert
        result.Status.ShouldNotBe(SynchronizationStatus.Failed, result.Message);
        dataType.EditorAlias.ShouldBe(editorAlias);
        dataType.ConfigurationData.Keys.Intersect(["min", "max", "minNumber", "maxNumber", "minItems", "maxItems", "minimum", "maximum"]).ShouldBeEmpty();
        Canonical(JsonSerializer.SerializeToElement(dataType.ConfigurationData[expectedKey])).ShouldBe(expectedJson);
        dataTypes.ValidateConfigurationData(dataType).ShouldBeEmpty();
    }

    [Fact]
    public async Task ApplyAsync_RangeSettings_AreReadByUmbracoConfigurationObjects_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<ICodeFirstDefinitionStore>();
        var token = TestContext.Current.CancellationToken;

        // Act
        var integer = await ApplyAsync(store, services, "integrationKeysTypedInteger", UmbracoEditors.Integer.Alias, UmbracoEditors.Integer.UiAlias, typeof(IntegerConfiguration), token);
        var urls = await ApplyAsync(store, services, "integrationKeysTypedUrls", UmbracoEditors.MultiUrlPicker.Alias, UmbracoEditors.MultiUrlPicker.UiAlias, typeof(MultiUrlPickerConfiguration), token);

        // Assert
        var integerConfiguration = integer.ConfigurationObject.ShouldBeOfType<global::Umbraco.Cms.Core.PropertyEditors.IntegerConfiguration>();
        integerConfiguration.ValidationRange.ShouldNotBeNull().Min.ShouldBe(1);
        integerConfiguration.ValidationRange.Max.ShouldBe(5);
        var urlConfiguration = urls.ConfigurationObject.ShouldBeOfType<global::Umbraco.Cms.Core.PropertyEditors.MultiUrlPickerConfiguration>();
        urlConfiguration.ValidationLimit.ShouldNotBeNull().Min.ShouldBe(1);
        urlConfiguration.ValidationLimit.Max.ShouldBe(3);
    }

    [Theory]
    [InlineData("Umbraco.MediaPicker.Single", "Umb.PropertyEditorUi.MediaPicker.Single")]
    [InlineData("Umbraco.UrlPicker.Single", "Umb.PropertyEditorUi.UrlPicker.Single")]
    public async Task ApplyAsync_NewSinglePicker_IsCreatedWithValidConfiguration_Async(string editorAlias, string uiAlias) {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var configurationType = editorAlias == UmbracoEditors.MediaPickerSingle.Alias
            ? typeof(MediaPickerSingleConfiguration)
            : typeof(UrlPickerSingleConfiguration);

        // Act
        var dataType = await ApplyAsync(
            services.GetRequiredService<ICodeFirstDefinitionStore>(), services,
            "integrationKeys" + editorAlias.Replace(".", string.Empty, StringComparison.Ordinal),
            editorAlias, uiAlias, configurationType, TestContext.Current.CancellationToken);

        // Assert
        dataType.EditorAlias.ShouldBe(editorAlias);
        dataType.EditorUiAlias.ShouldBe(uiAlias);
        dataType.ConfigurationData["ignoreUserStartNodes"].ShouldBe(true);
        services.GetRequiredService<IDataTypeService>().ValidateConfigurationData(dataType).ShouldBeEmpty();
    }

    [Fact]
    public async Task ApplyAsync_SingleDropdown_IsCreatedWithItems_Async() {
        // Arrange
        if(!_fixture.IsEnabled) {
            throw SkipException.ForSkip("Umbraco integration tests are disabled.");
        }

        using var scope = _fixture.Services.CreateScope();
        var services = scope.ServiceProvider;

        // Act
        var dataType = await ApplyAsync(
            services.GetRequiredService<ICodeFirstDefinitionStore>(), services, "integrationKeysSingleDropdown",
            UmbracoEditors.DropdownSingle.Alias, UmbracoEditors.DropdownSingle.UiAlias, typeof(DropdownSingleConfiguration),
            TestContext.Current.CancellationToken);

        // Assert
        dataType.EditorAlias.ShouldBe("Umbraco.DropDown.Single");
        JsonSerializer.Serialize(dataType.ConfigurationData["items"]).ShouldBe("""["Red","Green"]""");
        services.GetRequiredService<IDataTypeService>().ValidateConfigurationData(dataType).ShouldBeEmpty();
    }

    private static async Task<IDataType> ApplyAsync(
            ICodeFirstDefinitionStore store,
            IServiceProvider services,
            string alias,
            string editorAlias,
            string uiAlias,
            Type configurationType,
            CancellationToken cancellationToken) {
        var result = await store.ApplyAsync(
            new CodeFirstDefinition(
                CodeFirstDefinitionKind.DataType, alias, alias, editorAlias, [],
                EditorUiAlias: uiAlias,
                EditorConfiguration: CodeFirstEditorConfiguration.FromType(configurationType, editorAlias)),
            cancellationToken);
        result.Status.ShouldNotBe(SynchronizationStatus.Failed, result.Message);
        return (await services.GetRequiredService<IDataTypeService>().GetAllAsync()).Single(item => item.Name == alias);
    }

    private static string Canonical(JsonElement element) =>
        JsonSerializer.Serialize(element.EnumerateObject()
            .OrderBy(property => property.Name, StringComparer.Ordinal)
            .ToDictionary(property => property.Name, property => property.Value));

    private sealed class IntegerConfiguration : UmbracoEditors.Integer.Configuration {
        public IntegerConfiguration() {
            Min = 1;
            Max = 5;
        }
    }

    private sealed class DecimalConfiguration : UmbracoEditors.Decimal.Configuration {
        public DecimalConfiguration() {
            Min = 0.5m;
            Max = 9.5m;
        }
    }

    private sealed class SliderConfiguration : UmbracoEditors.Slider.Configuration {
        public SliderConfiguration() {
            Minimum = 2;
            Maximum = 10;
            Step = 1;
        }
    }

    private sealed class SliderRangeConfiguration : UmbracoEditors.SliderRange.Configuration {
        public SliderRangeConfiguration() {
            Minimum = 5;
            Maximum = 20;
            MinimumRange = 1;
        }
    }

    private sealed class DropdownSingleConfiguration : UmbracoEditors.DropdownSingle.Configuration {
        public DropdownSingleConfiguration() {
            Items = ["Red", "Green"];
        }
    }

    private sealed class RepeatableTextstringsConfiguration : UmbracoEditors.RepeatableTextstrings.Configuration {
        public RepeatableTextstringsConfiguration() {
            MinItems = 1;
            MaxItems = 4;
        }
    }

    private sealed class MultiUrlPickerConfiguration : UmbracoEditors.MultiUrlPicker.Configuration {
        public MultiUrlPickerConfiguration() {
            MinNumber = 1;
            MaxNumber = 3;
        }
    }

    private sealed class DocumentPickerMultipleConfiguration : UmbracoEditors.DocumentPickerMultiple.Configuration {
        public DocumentPickerMultipleConfiguration() {
            MinNumber = 1;
            MaxNumber = 2;
        }
    }

    private sealed class MemberPickerMultipleConfiguration : UmbracoEditors.MemberPickerMultiple.Configuration {
        public MemberPickerMultipleConfiguration() {
            MaxNumber = 2;
        }
    }

#pragma warning disable CS0618 // The deprecated Multi Node Tree Picker must keep working for existing sites.
    private sealed class MultiNodeTreePickerConfiguration : UmbracoEditors.ContentPicker.Configuration {
#pragma warning restore CS0618
        public MultiNodeTreePickerConfiguration() {
            MaxNumber = 2;
        }
    }

    private sealed class MediaPickerSingleConfiguration : UmbracoEditors.MediaPickerSingle.Configuration {
        public MediaPickerSingleConfiguration() {
            IgnoreUserStartNodes = true;
        }
    }

    private sealed class UrlPickerSingleConfiguration : UmbracoEditors.UrlPickerSingle.Configuration {
        public UrlPickerSingleConfiguration() {
            IgnoreUserStartNodes = true;
        }
    }
}
