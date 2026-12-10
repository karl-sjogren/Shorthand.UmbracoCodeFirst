---
sidebar_position: 6
title: "Block editor configuration"
---

# Block editor configuration

Block editors, the rich text editor, element pickers and media pickers reference other definitions (Element
Types, Media Types) by key in Umbraco. Code First lets you reference them by C# type instead: the
configuration classes on this page hold typed references, and synchronization resolves them to keys when it
writes the Data Type. All types are in the `Shorthand.UmbracoCodeFirst.Metadata` namespace.

The examples on this page use these Element Types:

```csharp snippet="Reference/Models/BlockEditors.cs#block-elements" title="Models/BlockEditors.cs"
```

## Block List, Block Grid and Single Block

The `Configuration` classes of `UmbracoEditors.BlockList`, `UmbracoEditors.BlockGrid` and
`UmbracoEditors.SingleBlock` derive from `CodeFirstBlockEditorConfigurationDefinition`, which adds typed
settings next to the editor's own (`UseLiveEditing`, `GridColumns`, `CreateLabel` and so on, listed on
[Property editors](property-editors.md#configuration-properties-per-editor)).

| Property | Type | Written to | Description |
| -------- | ---- | ---------- | ----------- |
| `BlockTypes` | `IReadOnlyList<CodeFirstBlockType>?` | `blocks` | The blocks editors can add. |
| `Groups` | `IReadOnlyList<CodeFirstBlockGroup>?` | `blockGroups` | Block groups, used by the Block Grid. |
| `ValidationRange` | `CodeFirstBlockValidationRange?` | `validationLimit` | The minimum and maximum number of blocks (`Min`, `Max`). |
| `ToolbarRows` | `List<List<List<string>>>?` | `toolbar` | Rich text only: toolbar rows of button groups. |
| `StatusbarGroups` | `List<List<string>>?` | `statusbar` | Rich text only: status bar groups. |
| `EditorDimensions` | `CodeFirstRichTextDimensions?` | `dimensions` | Rich text only: editor `Width` and `Height`. |
| `StylesheetPaths` | `IReadOnlyList<string>?` | `stylesheets` | Rich text only: stylesheets loaded in the editor. |

`CodeFirstBlockValidationRange` has nullable `Min` and `Max`; `CodeFirstRichTextDimensions` has nullable
`Width` and `Height`. These typed settings are not serialized directly; they are collected into
`CodeFirstEditorConfiguration.TypedSettings` and written when the Data Type is applied. Setting a typed
setting and its raw JSON counterpart (for example `BlockTypes` and `Blocks`) fails the Data Type. This
includes the keyed `MinItems` and `MaxItems` of the Block List and Block Grid: they are written to
`validationLimit`, so combining either of them with the typed `ValidationRange` fails with "Data type
'...' specifies both typed and raw 'validationLimit' configuration". Use one or the other.
[UCF151](../analyzers/ucf151.md) reports these combinations at compile time, together with duplicate group
and area aliases and `GroupAlias` values that match no declared group.

### CodeFirstBlockType

`CodeFirstBlockType` is a block. Create it with the Element Type's model type, `new CodeFirstBlockType(typeof(TextBlock))`, or with
its alias, `new CodeFirstBlockType("textBlock")`.

| Property | Type | Description |
| -------- | ---- | ----------- |
| `Content` | `CodeFirstElementReference` | The content Element Type, from the constructor. |
| `Settings` | `CodeFirstElementReference?` | The settings Element Type. |
| `Label` | `string?` | The block label template, such as `{=heading}`. |
| `Thumbnail` | `string?` | Path of a thumbnail image. |
| `IconColor`, `BackgroundColor` | `string?` | Colors of the block card. |
| `EditorSize` | `string?` | Size of the editing overlay: `small`, `medium` or `large`. |
| `ForceHideContentEditorInOverlay` | `bool?` | Hide the content editor in the overlay. |
| `DisplayInline` | `bool?` | Rich text: show the block inline with the text. |
| `InlineEditing` | `bool?` | Block List: edit the block inline. |
| `AllowAtRoot`, `AllowInAreas` | `bool?` | Block Grid: where the block can be placed. |
| `AreaGridColumns` | `int?` | Block Grid: number of columns for the block's areas. |
| `RowMinSpan`, `RowMaxSpan` | `int?` | Block Grid: row span limits. |
| `ColumnSpans` | `IReadOnlyList<int>?` | Block Grid: allowed column spans, written to `columnSpanOptions`. |
| `GroupAlias` | `string?` | Block Grid: the alias of a `CodeFirstBlockGroup`. |
| `Areas` | `IReadOnlyList<CodeFirstBlockArea>?` | Block Grid: the block's areas. |

`CodeFirstElementReference` holds either an `Alias` or a `ModelType`. A model type must be a code-first
Element Type (it is resolved through its generated `ModelTypeAlias`). At synchronization time each reference
must resolve to exactly one Element Type that code first owns; otherwise the Data Type fails. The
analyzers report a model type that is not a code-first Element Type of this project
([UCF143](../analyzers/ucf143.md)) and a constant alias that matches none ([UCF144](../analyzers/ucf144.md)).

### Groups and areas

- `CodeFirstBlockGroup(string alias, string name)` declares a group. Blocks join it through `GroupAlias`.
- `CodeFirstBlockArea(string alias)` declares an area of a Block Grid block, with `ColumnSpan`, `RowSpan`,
  `MinAllowed`, `MaxAllowed`, `CreateLabel` and `SpecifiedAllowance`.
- `CodeFirstBlockAreaPermission` limits what an area accepts: an `Element` or a `GroupAlias`, with
  `MinAllowed` and `MaxAllowed`.

Umbraco identifies groups and areas by key. When `Key` is not set, `CodeFirstBlockReferences.CreateKey`
derives a stable key (a SHA-256 hash turned into a GUID) from the Data Type alias and the group alias, or,
for an area, from the Data Type alias, the alias of the block's content Element Type and the area alias.
The key therefore stays the same across environments and runs. Group aliases and keys must be unique
within the Data Type, area aliases and keys within their block. `CodeFirstBlockReferences` also has `GetAlias` and `GetReferences`, which synchronization uses to
find the Element Types a configuration depends on.

### Ordering

A block Data Type that references Element Types is first created as a placeholder (through
`ICodeFirstBlockDefinitionStore.PrepareBlockDataTypeAsync`), so the Element Types can use it, and is
configured after all content types have been synchronized.

### Examples

```csharp snippet="Reference/Models/BlockEditors.cs#block-list" title="Models/BlockEditors.cs"
```

```csharp snippet="Reference/Models/BlockEditors.cs#block-grid" title="Models/BlockEditors.cs"
```

```csharp snippet="Reference/Models/BlockEditors.cs#single-block" title="Models/BlockEditors.cs"
```

The properties of a Document Type that use them:

```csharp snippet="Reference/Models/BlockEditors.cs#block-usage" title="Models/BlockEditors.cs"
```

## Rich text editor

`UmbracoEditors.RichTextEditor.Configuration` derives from `CodeFirstRichTextEditorConfigurationDefinition`,
which derives from the block definition above, so it supports `BlockTypes` (blocks in rich text),
`ToolbarRows`, `StatusbarGroups`, `EditorDimensions` and `StylesheetPaths`. It starts from Umbraco's
default Tiptap setup:

| Property | Default |
| -------- | ------- |
| `ToolbarRows` | One row: source editor; bold, italic, underline; align left, center, right; bullet and ordered list; blockquote, horizontal rule; link, unlink; media picker, embedded media. |
| `Extensions` | Umbraco's default extension set: `RichTextEssentials`, `Anchor`, `Block`, `Blockquote`, `Bold`, `BulletList`, `CodeBlock`, `Embed`, `Figure`, `Heading`, `HorizontalRule`, the `HtmlAttribute*` and `HtmlTag*` extensions, `Image`, `Italic`, `Link`, `MediaUpload`, `OrderedList`, `Strike`, `Subscript`, `Superscript`, `Table`, `TextAlign`, `TextDirection`, `TextIndent`, `TrailingNode`, `Underline`. |
| `MaxImageSize` | `500` |
| `OverlaySize` | `"medium"` |

Use the generated `TiptapToolbar`, `TiptapExtension` and `TiptapStatusbar` constants (namespace
`Shorthand.UmbracoCodeFirst.PropertyEditors`) for the aliases, for example
`TiptapToolbar.Bold` is `Umb.Tiptap.Toolbar.Bold`. They are generated from the aliases of the Umbraco
version the package targets. Modify the defaults in the constructor, or replace them:

```csharp snippet="Reference/Models/BlockEditors.cs#rich-text" title="Models/BlockEditors.cs"
```

:::note
The base class always sets `ToolbarRows`, so a raw `Toolbar` JSON value conflicts with it and fails the
Data Type ("specifies both typed and raw 'toolbar' configuration"). To use raw `Toolbar` JSON, set
`ToolbarRows = null` in the constructor first; [UCF151](../analyzers/ucf151.md) reports a `Toolbar` set
without it.
:::

## Element picker

`UmbracoEditors.ElementPicker.Configuration` has `MinNumber`, `MaxNumber` and `Filter`. `Filter` takes Element
Type aliases, such as `Hero.ModelTypeAlias`, or Element Type keys. At synchronization time each alias is
resolved to the key of an owned Element Type (keys are used as they are; a constant alias that matches no
code-first Element Type is [UCF144](../analyzers/ucf144.md)) and the result is written as
`allowedContentTypes`, and
`MinNumber`/`MaxNumber` as `validationLimit`. Setting both a filter and a raw `allowedContentTypes`, or both
limits and a raw `validationLimit`, fails the Data Type.

```csharp snippet="Reference/Models/BlockEditors.cs#element-picker" title="Models/BlockEditors.cs"
```

## Media pickers

`UmbracoEditors.MediaPickerSingle.Configuration` derives from
`CodeFirstSingleMediaPickerConfigurationDefinition`, and `UmbracoEditors.MediaPicker.Configuration` from
`CodeFirstMediaPickerConfigurationDefinition`, which adds multiple selection.

| Property | Type | Editors | Description |
| -------- | ---- | ------- | ----------- |
| `AcceptedMediaTypeKeys` | `List<Guid>?` | both | Keys of the accepted Media Types, written as the comma-separated `filter`. |
| `StartNodeId` | `Guid?` | both | The media start node. |
| `EnableLocalFocalPoint` | `bool?` | both | Allow a focal point per picked item. |
| `Crops` | `List<CodeFirstMediaPickerCrop>?` | both | Local crops: `CodeFirstMediaPickerCrop(string Alias, int Width, int Height)`. |
| `IgnoreUserStartNodes` | `bool?` | both | Ignore the user's media start nodes. |
| `Multiple` | `bool?` | `MediaPicker` | Allow several items. Umbraco 19 marks the setting obsolete; the picker returns `IEnumerable<MediaWithCrops>` either way ([UCF109](../analyzers/ucf109.md)). |
| `ValidationLimit` | `CodeFirstMediaPickerValidationLimit?` | `MediaPicker` | `CodeFirstMediaPickerValidationLimit(int? Min = null, int? Max = null)`. |

```csharp snippet="Reference/Models/PickerDataTypes.cs#media-picker" title="Models/PickerDataTypes.cs"
```

```csharp snippet="Reference/Models/PickerDataTypes.cs#media-picker-single" title="Models/PickerDataTypes.cs"
```

## Dynamic roots and start nodes

Document pickers can start from a node relative to the content being edited:

- `CodeFirstDynamicRoot(CodeFirstDynamicRootOrigin OriginAlias, Guid? OriginKey = null,
  IReadOnlyList<CodeFirstDynamicRootQueryStep>? QuerySteps = null)`.
- `CodeFirstDynamicRootOrigin`: `Root`, `Parent`, `Current`, `Site` (nearest ancestor with a domain),
  `ByKey` (set `OriginKey`) or `ContentRoot`.
- `CodeFirstDynamicRootQueryStep(string Alias, IReadOnlyList<Guid>? AnyOfDocTypeKeys = null)`, with the
  built-in step aliases in `CodeFirstDynamicRootQuerySteps`: `NearestAncestorOrSelf`,
  `FurthestAncestorOrSelf`, `NearestDescendantOrSelf` and `FurthestDescendantOrSelf`.

The obsolete `ContentPicker` (Multi Node Tree Picker) uses `CodeFirstTreePickerStartNode(CodeFirstTreePickerSource
Type, Guid? Id = null, CodeFirstDynamicRoot? DynamicRoot = null)`, where `CodeFirstTreePickerSource` is
`Content`, `Media` or `Member`.

```csharp snippet="Reference/Models/PickerDataTypes.cs#document-picker" title="Models/PickerDataTypes.cs"
```

## Collections

Collection (list view) configuration is not a Data Type you declare yourself: put
[`UCFCollection`](attributes/ucf-collection.md) on a Document or Media Type with a class deriving from
`CodeFirstCollectionConfiguration`. That page describes `CodeFirstCollectionConfiguration`,
`CodeFirstCollectionColumn`, `CodeFirstCollectionSystemFields` and `CodeFirstCollectionSettings`.
