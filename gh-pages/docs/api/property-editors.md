---
sidebar_position: 5
title: "Property editors and configuration"
---

# Property editors and configuration

A [`UCFDataType`](attributes/ucf-data-type.md) names a property editor and its configuration. The
`UmbracoEditors` class (namespace `Shorthand.UmbracoCodeFirst.PropertyEditors`) lists Umbraco's built-in
editors so you can write `typeof(UmbracoEditors.TextBox)` instead of alias strings, and gives every editor a
typed configuration class.

## The editor catalog

`UmbracoEditors` is generated at build time from `umbraco-property-editors.json` in the Core project.
Every editor is a nested static class with:

- `const string Alias`: the property editor alias (schema), such as `Umbraco.TextBox`.
- `const string UiAlias`: the property editor UI alias, such as `Umb.PropertyEditorUi.TextBox`.
- `static UmbracoEditor Definition`: an `UmbracoEditor` record with `Alias`, `UiAlias`, `Name`,
  `Description`, `ReturnType` and `DocumentationUrl`.
- `class Configuration`: the typed configuration base class for that editor.

`UCFDataType(name, typeof(UmbracoEditors.X))` reads `Alias` and `UiAlias` from the class. Return types below
are shortened (`IPublishedContent` is `Umbraco.Cms.Core.Models.PublishedContent.IPublishedContent`, and so
on). They are the types Umbraco 19's value converters return, which is also what ModelsBuilder generates.
Editors without a value converter (`Collection` and `UserPicker`) return the raw value as `object`.

| Class | `Alias` | `UiAlias` | Return type |
| ----- | ------- | --------- | ----------- |
| `BlockGrid` | `Umbraco.BlockGrid` | `Umb.PropertyEditorUi.BlockGrid` | `BlockGridModel` |
| `BlockList` | `Umbraco.BlockList` | `Umb.PropertyEditorUi.BlockList` | `BlockListModel` |
| `Boolean` | `Umbraco.TrueFalse` | `Umb.PropertyEditorUi.Toggle` | `bool` |
| `CheckBoxList` | `Umbraco.CheckBoxList` | `Umb.PropertyEditorUi.CheckBoxList` | `IEnumerable<string>` |
| `CodeEditor` | `Umbraco.Plain.String` | `Umb.PropertyEditorUi.CodeEditor` | `string` |
| `Collection` | `Umbraco.ListView` | `Umb.PropertyEditorUi.Collection` | `object` |
| `ColorPicker` | `Umbraco.ColorPicker` | `Umb.PropertyEditorUi.ColorPicker` | `ColorPickerValueConverter.PickedColor` |
| `ContentPicker` (obsolete) | `Umbraco.MultiNodeTreePicker` | `Umb.PropertyEditorUi.ContentPicker` | `IEnumerable<IPublishedContent>`, or `IPublishedContent` when `MaxNumber` is 1 |
| `DateOnly` | `Umbraco.DateOnly` | `Umb.PropertyEditorUi.DateOnlyPicker` | `System.DateOnly` |
| `DateTime` | `Umbraco.DateTime` | `Umb.PropertyEditorUi.DatePicker` | `System.DateTime` |
| `DateTimeUnspecified` | `Umbraco.DateTimeUnspecified` | `Umb.PropertyEditorUi.DateTimePicker` | `System.DateTime` |
| `DateTimeWithTimeZone` | `Umbraco.DateTimeWithTimeZone` | `Umb.PropertyEditorUi.DateTimeWithTimeZonePicker` | `System.DateTimeOffset` |
| `Decimal` | `Umbraco.Decimal` | `Umb.PropertyEditorUi.Decimal` | `decimal` |
| `DocumentPicker` | `Umbraco.ContentPicker` | `Umb.PropertyEditorUi.DocumentPicker` | `IPublishedContent` |
| `DocumentPickerMultiple` | `Umbraco.DocumentPicker.Multiple` | `Umb.PropertyEditorUi.DocumentPicker.Multiple` | `IEnumerable<IPublishedContent>` |
| `Dropdown` | `Umbraco.DropDown.Flexible` | `Umb.PropertyEditorUi.Dropdown` | `IEnumerable<string>` |
| `DropdownSingle` | `Umbraco.DropDown.Single` | `Umb.PropertyEditorUi.Dropdown.Single` | `string` |
| `ElementPicker` | `Umbraco.ElementPicker` | `Umb.PropertyEditorUi.ElementPicker` | `IEnumerable<IPublishedElement>` |
| `EmailAddress` | `Umbraco.EmailAddress` | `Umb.PropertyEditorUi.EmailAddress` | `string` |
| `EntityDataPicker` | `Umbraco.EntityDataPicker` | `Umb.PropertyEditorUi.EntityDataPicker` | `EntityDataPickerValue` |
| `EyeDropperColorPicker` | `Umbraco.ColorPicker.EyeDropper` | `Umb.PropertyEditorUi.EyeDropper` | `string` |
| `FileUpload` | `Umbraco.UploadField` | `Umb.PropertyEditorUi.UploadField` | `string` |
| `ImageCropper` | `Umbraco.ImageCropper` | `Umb.PropertyEditorUi.ImageCropper` | `ImageCropperValue` |
| `Integer` | `Umbraco.Integer` | `Umb.PropertyEditorUi.Integer` | `int` |
| `Label` | `Umbraco.Label` | `Umb.PropertyEditorUi.Label` | `string` |
| `MarkdownEditor` | `Umbraco.MarkdownEditor` | `Umb.PropertyEditorUi.MarkdownEditor` | `IHtmlEncodedString` |
| `MediaPicker` | `Umbraco.MediaPicker3` | `Umb.PropertyEditorUi.MediaPicker` | `IEnumerable<MediaWithCrops>` |
| `MediaPickerSingle` | `Umbraco.MediaPicker.Single` | `Umb.PropertyEditorUi.MediaPicker.Single` | `MediaWithCrops` |
| `MemberGroupPicker` | `Umbraco.MemberGroupPicker` | `Umb.PropertyEditorUi.MemberGroupPicker` | `string` |
| `MemberPicker` | `Umbraco.MemberPicker` | `Umb.PropertyEditorUi.MemberPicker` | `IPublishedContent` |
| `MemberPickerMultiple` | `Umbraco.MemberPicker.Multiple` | `Umb.PropertyEditorUi.MemberPicker.Multiple` | `IEnumerable<IPublishedContent>` |
| `MultiUrlPicker` | `Umbraco.MultiUrlPicker` | `Umb.PropertyEditorUi.MultiUrlPicker` | `IEnumerable<Link>` |
| `RadioButtonList` | `Umbraco.RadioButtonList` | `Umb.PropertyEditorUi.RadioButtonList` | `string` |
| `RepeatableTextstrings` | `Umbraco.MultipleTextstring` | `Umb.PropertyEditorUi.MultipleTextString` | `IEnumerable<string>` |
| `RichTextEditor` | `Umbraco.RichText` | `Umb.PropertyEditorUi.Tiptap` | `IHtmlEncodedString` |
| `SingleBlock` | `Umbraco.SingleBlock` | `Umb.PropertyEditorUi.BlockSingle` | `BlockListItem` |
| `Slider` | `Umbraco.Slider` | `Umb.PropertyEditorUi.Slider` | `decimal` |
| `SliderRange` | `Umbraco.Slider.Range` | `Umb.PropertyEditorUi.Slider.Range` | `Range<decimal>` |
| `Tags` | `Umbraco.Tags` | `Umb.PropertyEditorUi.Tags` | `IEnumerable<string>` |
| `TextArea` | `Umbraco.TextArea` | `Umb.PropertyEditorUi.TextArea` | `string` |
| `TextBox` | `Umbraco.TextBox` | `Umb.PropertyEditorUi.TextBox` | `string` |
| `TimeOnly` | `Umbraco.TimeOnly` | `Umb.PropertyEditorUi.TimeOnlyPicker` | `System.TimeOnly` |
| `UrlPickerSingle` | `Umbraco.UrlPicker.Single` | `Umb.PropertyEditorUi.UrlPicker.Single` | `Link` |
| `UserPicker` | `Umbraco.UserPicker` | `Umb.PropertyEditorUi.UserPicker` | `object` |
| `Numeric` | `Umbraco.Integer` | `Umb.PropertyEditorUi.Integer` | `int` |

- `Numeric` is another name for `Integer`: it has the same constants and `Definition`, and no
  `Configuration` class of its own.
- `ContentPicker` (the `Umbraco.MultiNodeTreePicker` editor) is marked `[Obsolete]`: Umbraco 19 deprecates
  it and Umbraco 22 removes it. Use `DocumentPicker`, `DocumentPickerMultiple`, `MemberPicker` or
  `MediaPicker` instead.
- `MediaPicker` always returns a list in Umbraco 19, even when its `Multiple` setting is `false` or it allows
  only one item. Use `MediaPickerSingle` for a property that holds a single `MediaWithCrops`.
- `Dropdown` always returns a list in Umbraco 19, whatever its `Multiple` setting. Use `DropdownSingle` for a
  single `string`.

The editor type does not have to come from `UmbracoEditors`: any class with public `Alias` and `UiAlias`
constants works. A custom UI that reuses one of Umbraco's schemas, such as `Umbraco.Plain.String`, is
checked against the catalog like a built-in editor, because the analyzers look at the schema alias only.
[Custom property editors](../getting-started/custom-property-editors.md) walks through one, with a typed
configuration class derived from `CodeFirstEditorConfigurationDefinition`.

For editors that are not in the catalog, such as editors from packages, use the string constructor
`UCFDataType(name, editorAlias, editorUiAlias)` with `ConfigurationJson`. The analyzers report such an
alias as [UCF108](../analyzers/ucf108.md), an error; add the editor to a
[catalog override](#overriding-the-catalog-for-the-analyzers) or suppress the diagnostic.

## Typed configuration

Each editor's `Configuration` class has one nullable property per setting. Derive from it, set the values in
the constructor, and pass the derived class as the configuration type:

```csharp snippet="Reference/Models/TextDataTypes.cs#typed-configuration" title="Models/TextDataTypes.cs"
```

At startup the class is created with its public parameterless constructor (`CodeFirstEditorConfiguration.FromType`;
an abstract class or one without that constructor is [UCF139](../analyzers/ucf139.md)) and serialized to JSON with camelCase names. Properties left `null` are not written, so Umbraco keeps its
default or the value set in the backoffice. The analyzers know the catalog too and suggest the right editor
alias for a typo ([UCF108](../analyzers/ucf108.md)).

Some settings live at a nested path in Umbraco's configuration. The generated properties carry a
`CodeFirstConfigurationKeyAttribute` with that path, so `Min` on `UmbracoEditors.Integer.Configuration` is
written to `validationRange.min`. A keyed property cannot be combined with the same key in raw JSON: setting
`MaxItems` on a `BlockList` configuration (written to `validationLimit.max`) and also a `ValidationLimit`
JSON object that contains `max` throws when the configuration is read.

```csharp snippet="Reference/Models/ScalarDataTypes.cs#range-keys" title="Models/ScalarDataTypes.cs"
```

### Configuration base classes

All `Configuration` classes derive from `CodeFirstEditorConfigurationDefinition`, which has two virtual
properties that are not serialized: `EditorId` (defaults to the editor alias) and `SchemaVersion` (defaults
to `1`). Editors with richer configuration use a more specific base class with typed settings:

| Editors | Base class | Page |
| ------- | ---------- | ---- |
| `BlockList`, `BlockGrid`, `SingleBlock` | `CodeFirstBlockEditorConfigurationDefinition` | [Block editors](block-editors.md#block-list-block-grid-and-single-block) |
| `RichTextEditor` | `CodeFirstRichTextEditorConfigurationDefinition` | [Rich text](block-editors.md#rich-text-editor) |
| `MediaPicker` | `CodeFirstMediaPickerConfigurationDefinition` | [Media pickers](block-editors.md#media-pickers) |
| `MediaPickerSingle` | `CodeFirstSingleMediaPickerConfigurationDefinition` | [Media pickers](block-editors.md#media-pickers) |
| all others | `CodeFirstEditorConfigurationDefinition` | |

### Configuration properties per editor

| Class | Properties of `Configuration` |
| ----- | ----------------------------- |
| `BlockGrid` | `Blocks`, `BlockGroups`, `GridColumns`, `MaxItems`, `MinItems`, `ValidationLimit`, `UseLiveEditing`, `MaxPropertyWidth`, `CreateLabel`, `CreateModalSize`, `LayoutStylesheet`, plus the typed block settings |
| `BlockList` | `Blocks`, `MaxItems`, `MinItems`, `ValidationLimit`, `UseLiveEditing`, `UseInlineEditingAsDefault`, `MaxPropertyWidth`, `CreateModalSize`, plus the typed block settings |
| `Boolean` | `Default` |
| `CheckBoxList` | `Items` |
| `CodeEditor` | `Language`, `Height`, `LineNumbers`, `Minimap`, `WordWrap` |
| `Collection` | `PageSize`, `OrderBy`, `OrderDirection` |
| `ColorPicker` | `Items`, `UseLabel` |
| `ContentPicker` (obsolete) | `MinNumber`, `MaxNumber`, `IgnoreUserStartNodes`, `Filter`, `StartNode` |
| `DateOnly` | `Format` |
| `DateTime` | `Format` |
| `DateTimeUnspecified` | `Format` |
| `DateTimeWithTimeZone` | `Format` |
| `Decimal` | `Min`, `Max`, `Step` |
| `DocumentPicker` | `IgnoreUserStartNodes`, `AllowedContentTypes`, `StartNodeId`, `DynamicRoot` |
| `DocumentPickerMultiple` | `MinNumber`, `MaxNumber`, `IgnoreUserStartNodes`, `AllowedContentTypes`, `StartNodeId`, `DynamicRoot` |
| `Dropdown` | `Multiple`, `Items` |
| `DropdownSingle` | `Items` |
| `ElementPicker` | `MinNumber`, `MaxNumber`, `Filter` |
| `EmailAddress` | `InputType` |
| `EntityDataPicker` | `EntityType`, `Multiple` |
| `EyeDropperColorPicker` | `ShowAlpha`, `ShowPalette` |
| `FileUpload` | `FileExtensions`, `Size` |
| `ImageCropper` | `Crops` |
| `Integer` | `Min`, `Max`, `Step` |
| `Label` | (none) |
| `MarkdownEditor` | (none) |
| `MediaPicker` | Inherited from the media picker base classes; see [media pickers](block-editors.md#media-pickers) |
| `MediaPickerSingle` | Inherited from the media picker base classes; see [media pickers](block-editors.md#media-pickers) |
| `MemberGroupPicker` | `Multiple` |
| `MemberPicker` | `Filter` |
| `MemberPickerMultiple` | `MinNumber`, `MaxNumber`, `Filter` |
| `MultiUrlPicker` | `MinNumber`, `MaxNumber`, `IgnoreUserStartNodes`, `OverlaySize`, `HideAnchor`, `AllowCultureSpecificDocumentLinks` |
| `RadioButtonList` | `Items` |
| `RepeatableTextstrings` | `MinItems`, `MaxItems` |
| `RichTextEditor` | `Toolbar`, `Stylesheets`, `Blocks`, `MaxSize`, `Statusbar`, `Dimensions`, `CreateModalSize`, `MediaParentId`, `AllowedMediaTypes`, `IgnoreUserStartNodes`, plus the rich text base class settings |
| `SingleBlock` | `Blocks`, `UseLiveEditing`, `UseInlineEditingAsDefault`, `MaxPropertyWidth`, `CreateModalSize`, plus the typed block settings |
| `Slider` | `Minimum`, `Maximum`, `Step`, `EnableRange` |
| `SliderRange` | `Minimum`, `Maximum`, `MinimumRange`, `Step` |
| `Tags` | `StorageType`, `Group` |
| `TextArea` | `Placeholder`, `MaxChars`, `Rows` |
| `TextBox` | `Placeholder`, `MaxChars` |
| `TimeOnly` | `Format` |
| `UrlPickerSingle` | `IgnoreUserStartNodes` |
| `UserPicker` | (none) |

Settings typed as JSON in the catalog (such as `Blocks` and `ValidationLimit`) are `JsonElement` properties
for raw JSON; prefer the typed settings of the base classes. List settings use these helper types:

- `CodeFirstColorPickerItem(string Value, string? Label = null)` for `ColorPicker.Items`. A leading `#` is
  removed from the value, and an unset label is stored as an empty string because Umbraco requires one. Invalid colors are
  [UCF132](../analyzers/ucf132.md).
- `CodeFirstMediaPickerCrop(string Alias, int Width, int Height)` for `ImageCropper.Crops`.
- `CodeFirstDynamicRoot` for `DocumentPicker.DynamicRoot`, and `CodeFirstTreePickerStartNode` for
  `ContentPicker.StartNode`; see [Dynamic roots](block-editors.md#dynamic-roots-and-start-nodes).
- `UmbracoCodeEditorLanguages` for `CodeEditor.Language`: `CSharp`, `Css`, `Html`, `JavaScript`, `Json`,
  `Markdown`, `Razor` and `TypeScript`.

```csharp snippet="Reference/Models/PickerDataTypes.cs#color-picker" title="Models/PickerDataTypes.cs"
```

```csharp snippet="Reference/Models/ScalarDataTypes.cs#code-editor" title="Models/ScalarDataTypes.cs"
```

## Typed configuration or ConfigurationJson

| | Typed `Configuration` class | `ConfigurationJson` |
| - | --------------------------- | ------------------- |
| Checked by the compiler | Yes: names and types | No: any JSON object |
| Nested paths (`validationLimit.min`) | Handled by `CodeFirstConfigurationKey` | Write the nesting yourself |
| Element references in blocks | `typeof(...)`, resolved to keys at startup | Element Type keys you look up yourself |
| Editors outside the catalog | Not available | Works with any editor |

Both are merged into the existing Data Type configuration: the keys you set are overwritten, others are
left as they are. When both are given, `ConfigurationType` wins. A third form, a class with only
public constants, is described on the [`UCFDataType`](attributes/ucf-data-type.md#behaviour) page.

```csharp snippet="Reference/Models/TextDataTypes.cs#configuration-json" title="Models/TextDataTypes.cs"
```

## Return-type compatibility

The analyzers compare the CLR type of each [`UCFProperty`](attributes/ucf-property.md) with the return type
of its Data Type's editor and report a mismatch as [UCF109](../analyzers/ucf109.md). The check is
deliberately loose:

- `Nullable<T>` is unwrapped, so `int?` matches `int`.
- `object` accepts any type.
- `string`, `bool`, `int`, `decimal`, `DateTime`, `DateTimeOffset`, `DateOnly` and `TimeOnly` must match
  exactly.
- `IEnumerable<string>` requires an array or enumerable of `string`.
- `IEnumerable<Umbraco...>` requires any array or enumerable (other than `string`), because the element type
  may not resolve in your compilation.
- Any other `Umbraco...` return type requires that type, a type deriving from or implementing it (for
  example `HtmlEncodedString` for `IHtmlEncodedString`, or a generated model for `IPublishedContent`), or a
  base type or interface of it, such as `IEnumerable<BlockListItem>` for `BlockListModel` or `object`.
  Base types are only recognized when the Umbraco type is referenced by your project.
- `ContentPicker` (`Umbraco.MultiNodeTreePicker`) depends on its maximum number of items: with `MaxNumber`
  set to 1 it expects `IPublishedContent`, otherwise `IEnumerable<IPublishedContent>`, as Umbraco does.
  `MaxNumber` is read from `"validationLimit": { "max": ... }` in `ConfigurationJson`, or from the
  configuration class when its parameterless constructor (and those of its base classes up to
  `UmbracoEditors.ContentPicker.Configuration`) assigns `MaxNumber` a literal such as `MaxNumber = 1;`. A
  Data Type without a configuration, or one that never sets `MaxNumber`, is a multiple picker. When the
  value cannot be read at compile time, for example because it comes from a variable or an `if`, both
  shapes are accepted.
- `MediaPicker` (`Umbraco.MediaPicker3`) always expects an enumerable such as `IEnumerable<MediaWithCrops>`:
  Umbraco 19 returns a list whatever the configuration.
- Umbraco's built-in media picker Data Types referenced by `DataTypeKey` are checked against the editor
  they use in Umbraco 19. "Media Picker" (`Guids.MediaPicker3`) and "Image Media Picker"
  (`Guids.MediaPicker3SingleImage`) use the single Media Picker and expect `MediaWithCrops`; "Multiple
  Media Picker" and "Multiple Image Media Picker" use `MediaPicker` and expect `IEnumerable<MediaWithCrops>`.

```csharp snippet="Reference/Models/PickerDataTypes.cs#picker-usage" title="Models/PickerDataTypes.cs"
```

## Overriding the catalog for the analyzers

The analyzers embed the same catalog. To check against a different one (for example with a package's
editors added), add a file named `umbraco-property-editors.json` to the project as an `AdditionalFiles`
item; it replaces the embedded catalog for UCF108 and UCF109.
