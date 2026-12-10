---
sidebar_position: 7
title: "Element Types and blocks"
---

# Element Types and blocks

A blog post body is more than one text field: editors mix text, images and quotes. Umbraco models
this with block editors whose blocks are Element Types. This step declares the Element Types, the
Data Types for rich text and images, and three block editors: a Block List for the post body, a
Block Grid for the Start Page and a single block for its hero. It also adds a Site settings element
that editors pick from the element library.

## Rich text, images and colors

The blocks need three more Data Types:

```csharp snippet="Site/Models/DataTypes/EditorDataTypes.cs#rich-text-data-type" title="Models/DataTypes/EditorDataTypes.cs"
```

The rich text configuration starts with Umbraco's default toolbar and extensions, so you only change
what differs. `TiptapExtension`, `TiptapToolbar` and `TiptapStatusbar` (namespace
`Shorthand.UmbracoCodeFirst.PropertyEditors`) hold the aliases of the built-in Tiptap extensions,
toolbar buttons and statusbar items. Some items need an extension: the word count in the statusbar
only works with the `WordCount` extension enabled.

```csharp snippet="Site/Models/DataTypes/EditorDataTypes.cs#image-picker-data-type" title="Models/DataTypes/EditorDataTypes.cs"
```

The site uses `MediaPickerSingle`, which picks one media item and returns `MediaWithCrops`.
`MediaPicker` always returns a list, `IEnumerable<MediaWithCrops>`, in Umbraco 19, even when it allows
only one item. The crop is requested by its alias in the views, so keep
crop aliases stable. `AcceptedMediaTypeKeys` limits the picker to some Media Types.

```csharp snippet="Site/Models/DataTypes/EditorDataTypes.cs#accent-color-data-type" title="Models/DataTypes/EditorDataTypes.cs"
```

Colors may be written with or without `#`; Umbraco stores them without it. A color picker property is a
`ColorPickerValueConverter.PickedColor` (namespace `Umbraco.Cms.Core.PropertyEditors.ValueConverters`)
with the selected `Color` and its `Label`.
[UCF132](../analyzers/ucf132.md) checks constant colors and duplicates.

## Element Types

An Element Type is declared like a Document Type, with `UCFElementType`:

```csharp snippet="Site/Models/Elements/ContentBlock.cs#content-block" title="Models/Elements/ContentBlock.cs"
```

The rich text property is an `IHtmlEncodedString?`, the type Umbraco's rich text editor returns. It holds
the HTML, and Razor writes it without encoding it again. The other elements are short:

```csharp snippet="Site/Models/Elements/Blocks.cs#image-block" title="Models/Elements/Blocks.cs"
```

```csharp snippet="Site/Models/Elements/Blocks.cs#quote-block" title="Models/Elements/Blocks.cs"
```

```csharp snippet="Site/Models/Elements/Blocks.cs#block-settings" title="Models/Elements/Blocks.cs"
```

```csharp snippet="Site/Models/Elements/Blocks.cs#two-columns" title="Models/Elements/Blocks.cs"
```

```csharp snippet="Site/Models/Elements/Blocks.cs#hero" title="Models/Elements/Blocks.cs"
```

Element Types have no templates, root permission or allowed children: those settings exist on
`UCFDocument` (and root and allowed children on `UCFMedia`), not on `UCFElementType`, so they cannot
be set by mistake. Collections are a separate attribute, `UCFCollection`, for Document and Media Types;
[UCF114](../analyzers/ucf114.md) reports it on an Element Type. Element Types do get published models, just
like Document Types (see [Using the published models](published-models.md)).

## A Block List for the post body

Block editors are Data Types whose configuration lists the allowed blocks:

```csharp snippet="Site/Models/DataTypes/BlockDataTypes.cs#content-blocks-data-type" title="Models/DataTypes/BlockDataTypes.cs"
```

- **`CodeFirstBlockType`** (namespace `Shorthand.UmbracoCodeFirst.Metadata`) is one allowed block.
  Reference the content element by its class, `typeof(ContentBlock)`, or by its alias,
  `QuoteBlock.ModelTypeAlias`. Both must be code-first Element Types.
- **`Settings`** sets the settings element. Editors then choose a background per block, and the view
  reads it from the block's settings model.
- **`Label`, `IconColor`, `BackgroundColor`, `EditorSize`** and the other block properties are the
  options of the block in the Data Type editor.
- **`MaxItems`**, **`UseLiveEditing`** and **`CreateModalSize`** are settings of the Block List
  editor itself.

The Blog Post's `Body` property uses this Data Type and is declared as `BlockListModel?`.

## A Block Grid and a single block for the Start Page

The Start Page uses a Block Grid, with a two-column layout block whose areas hold content, and a
single block for the hero:

```csharp snippet="Site/Models/DataTypes/BlockDataTypes.cs#page-grid-data-type" title="Models/DataTypes/BlockDataTypes.cs"
```

Block Grid adds **groups** (`CodeFirstBlockGroup`), placement (`AllowAtRoot`, `AllowInAreas`),
column spans and **areas** (`CodeFirstBlockArea`). An area can restrict what it accepts with
`SpecifiedAllowance`, per element or per group.

```csharp snippet="Site/Models/DataTypes/BlockDataTypes.cs#hero-data-type" title="Models/DataTypes/BlockDataTypes.cs"
```

The Single Block editor holds exactly one block. A property that uses it is a `BlockListItem?`.

## Site settings from the element library

Settings such as the site name are not page content. The Site settings Element Type sets
`AllowInLibrary = true`, so editors can create one Site settings element in the element library:

```csharp snippet="Site/Models/Elements/Blocks.cs#site-settings" title="Models/Elements/Blocks.cs"
```

The Start Page picks it with an Element Picker that only offers Site settings elements:

```csharp snippet="Site/Models/DataTypes/BlockDataTypes.cs#site-settings-picker-data-type" title="Models/DataTypes/BlockDataTypes.cs"
```

`Filter` takes code-first element aliases (or Element Type keys); aliases are resolved to the keys
of the synchronized Element Types.

## The Start Page

Now the Start Page can be declared in full:

```csharp snippet="Site/Models/Documents/StartPage.cs#start-page" title="Models/Documents/StartPage.cs"
```

The Element Picker property is an `IEnumerable<IPublishedElement>?`: Umbraco returns a collection
even when only one element can be picked.

## Run the site

Restart the site. **Settings > Document Types** has an **Elements** folder with the seven Element
Types, and **Settings > Data Types > My Site > Blocks** has the three block editors. Open
**Content blocks** to see the configured blocks, labels and colors.

![The Content blocks Block List Data Type with its three blocks](/img/screenshots/data-type-content-blocks.png)

Create a Site settings element in the element library, then a Start Page: the Content tab has the
hero and the grid, the Settings tab the Site settings picker. A Blog Post body now offers Text, Image
and Quote blocks.

![Adding a block to a Blog Post body](/img/screenshots/content-add-block.png)

## Gotchas

- **Block Data Types are created in two passes.** A new block Data Type is first created with a
  minimal configuration, then the Element Types are synchronized, and then the blocks are resolved to
  the Element Types' keys. This is why an Element Type can itself contain a property that uses the
  block Data Type. If a referenced element is missing, failed or not owned by Code First, the Data
  Type is reported as failed and its existing block configuration is left as it was.
- **Grid group and area keys come from aliases.** Umbraco identifies Block Grid groups and areas by
  key. Code First derives group keys from the Data Type and group aliases, and area keys from the Data
  Type alias, the block's Element Type alias and the area alias, so reordering is safe
  but renaming an alias changes the key. Set `Key` on the group or area to keep its identity across a
  rename.
- **Do not mix typed and raw settings.** The configuration classes also have raw JSON properties
  such as `Blocks`; setting both `Blocks` and `BlockTypes` fails synchronization.
- **Content type aliases are shared.** Document Types, Element Types, Media Types and Member Types
  share one set of aliases, so an Element Type cannot reuse a Document Type's alias;
  [UCF101](../analyzers/ucf101.md) reports such collisions. Data Types have aliases of their own, which
  is why the Hero Data Type and the Hero Element Type can both use `hero`.
- **Rich text is an `IHtmlEncodedString`.** The analyzer expects the type the editor catalog documents,
  which is the type Umbraco's ModelsBuilder would use; [UCF109](../analyzers/ucf109.md) warns about other
  types, including `string`.

The [Block editor configuration](../api/block-editors.md) reference lists every block, area and
group option, and [`UCFElementType`](../api/attributes/ucf-element-type.md) the Element Type options.

Next: [Compositions](compositions.md).
