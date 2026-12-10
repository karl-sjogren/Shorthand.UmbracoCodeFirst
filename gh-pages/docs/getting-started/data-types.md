---
sidebar_position: 3
title: "Data Types"
---

# Data Types

Every property in Umbraco uses a Data Type: a property editor plus its configuration. The site needs
a handful of them before it can declare any pages, so this step adds the Data Types for headings,
plain text, summaries, dates, tags and reading time.

## A Data Type with typed configuration

A Data Type is a partial class with `UCFDataType`. The first argument is the display name, the
second the editor, and the optional third a class that configures it:

```csharp snippet="Site/Models/DataTypes/HeadingDataType.cs#heading-data-type" title="Models/DataTypes/HeadingDataType.cs"
```

- **`UmbracoEditors`** (namespace `Shorthand.UmbracoCodeFirst.PropertyEditors`) has a class for each
  built-in Umbraco property editor. Passing `typeof(UmbracoEditors.TextBox)` reads the editor's
  schema alias (`Umbraco.TextBox`) and UI alias (`Umb.PropertyEditorUi.TextBox`) from its `Alias` and
  `UiAlias` constants, so you never type them by hand.
- **`UmbracoEditors.TextBox.Configuration`** is a base class with one nullable property per editor
  setting, with IntelliSense documentation. Derive from it, set what you need in the constructor and
  pass the derived type as the third argument. Settings you leave `null` are not written, so Umbraco
  uses its default for them.
- **`UCFFolderPath`** places the Data Type in a folder in the backoffice tree. Use `/` to nest
  folders (`"My Site/Blocks"`); missing folders are created. The same attribute works on every other
  kind of type.

The generator adds a constant to the class:

```csharp
public partial class HeadingDataType {
    public const string Alias = "heading";
}
```

The alias is derived from the name, and it is what properties use to refer to the Data Type:
`HeadingDataType.Alias`. It is a code-first identity only; Umbraco Data Types have no alias of their
own.

## More Data Types

The site needs a few more. They show the other ways to configure a Data Type:

```csharp snippet="Site/Models/DataTypes/TextDataTypes.cs#text-data-type" title="Models/DataTypes/TextDataTypes.cs"
```

Without a configuration class, the editor's defaults are used. `Alias = "plainText"` overrides the
derived alias `text`, so the generated constant `TextDataType.Alias` is `"plainText"`. An explicit
alias is useful when the name you want to show would derive an alias that is already taken, or when
you rename a Data Type and want to keep its identity.

```csharp snippet="Site/Models/DataTypes/TextDataTypes.cs#summary-data-type" title="Models/DataTypes/TextDataTypes.cs"
```

The configuration class can be the Data Type class itself, which keeps small Data Types in one
declaration.

```csharp snippet="Site/Models/DataTypes/EditorDataTypes.cs#date-data-type" title="Models/DataTypes/EditorDataTypes.cs"
```

```csharp snippet="Site/Models/DataTypes/EditorDataTypes.cs#tags-data-type" title="Models/DataTypes/EditorDataTypes.cs"
```

```csharp snippet="Site/Models/DataTypes/TextDataTypes.cs#email-data-type" title="Models/DataTypes/TextDataTypes.cs"
```

### Raw configuration JSON

Some settings have no typed property, and third-party editors have no configuration class at all.
For those, `ConfigurationJson` takes a JSON object that is merged into the Data Type's configuration.
The Reading time Data Type shows the raw form for illustration only: the Integer editor does have
typed `Min`, `Max` and `Step` settings on `UmbracoEditors.Integer.Configuration`, and in a real site
you would use them instead.

```csharp snippet="Site/Models/DataTypes/TextDataTypes.cs#reading-time-data-type" title="Models/DataTypes/TextDataTypes.cs"
```

The top-level keys are written as they are, so they must match what the editor stores. Prefer a
configuration class when one exists: it is checked by the compiler, and it knows how Umbraco 19
stores values such as limits (`Min` and `Max` on the Integer editor are written to
`validationRange`). When both are set, `ConfigurationType` wins.

### Editors that are not built in

For a property editor from a package, pass its schema alias and UI alias as strings instead of an
`UmbracoEditors` type, with `UCFDataType(name, editorAlias, editorUiAlias)`. Such editors are not
in the built-in editor catalog, so [UCF108](../analyzers/ucf108.md) reports them as unknown editors
(an error). Suppress it around the declaration with `#pragma warning disable UCF108` once you have
checked the alias. The property type checks of [UCF109](../analyzers/ucf109.md) do not apply to these
editors, since the catalog does not know what they return. See
[Property editors and configuration](../api/property-editors.md) for the catalog and every
configuration class.

An editor you write yourself is often only a new UI on one of Umbraco's schemas, which the catalog does
know. The [next step](custom-property-editors.md) declares a Data Type for one.

## Run the site

Build and start the site. Synchronization creates the Data Types, and **Settings > Data Types** now
has a **My Site** folder with Heading, Text, Summary, Date, Blog tags, Email and Reading time.

![The My Site folder under Settings, Data Types, with the Heading Data Type open](/img/screenshots/data-type-heading.png)

The **Code First** page lists the same Data Types on its **Data types** tab with the editor and the
result of the last synchronization: **Created** the first time, **Unchanged** after the next restart.

![The Data types tab on the Code First page after the first synchronization](/img/screenshots/code-first-data-types.png)

Code First marks the Data Types it creates as its own (an ownership marker in the configuration) and
from then on keeps them in step with the code: change `MaxChars` to `100`, restart, and the Data Type
is **Updated**. Data Types you create in the backoffice are never touched.

## Gotchas

- **Data Type aliases must be unique among Data Types.** Two Data Types cannot share an alias, and
  neither can two content types; a Data Type and a Document Type or Element Type can (the example
  site has both a `hero` Data Type and a `hero` Element Type). [UCF101](../analyzers/ucf101.md)
  reports duplicates while you type; if two Data Types still end up with the same alias,
  synchronization fails both rather than letting one overwrite the other.
- **A name already used by a manual Data Type.** If the backoffice already has a Data Type with the
  same name that Code First does not own, the code-first one is **Skipped** and nothing is created;
  properties that use it fail. Rename one of them. See
  [Synchronization](../how-it-works/synchronization.md#data-types).
- **Unknown editors fail.** [UCF108](../analyzers/ucf108.md) reports an editor alias that is not in
  the catalog, with a code fix that suggests the closest known alias.
- **Configuration is merged, not replaced.** Only the settings your configuration sets are written.
  Removing a setting from the configuration class leaves the stored value in Umbraco as it is; set it
  explicitly to the value you want instead.
- **Changing the editor of an existing Data Type does not convert stored values.** Different editors
  can store different value formats. Check existing content before switching the editor of a Data
  Type that is in use.
- **Removing a Data Type from code does not delete it.** Synchronization never deletes anything; the
  [cleanup](backoffice-and-cleanup.md) action on the Code First page removes obsolete Data Types
  after showing you a preview.
- [UCF111](../analyzers/ucf111.md) and [UCF112](../analyzers/ucf112.md) report configuration classes
  the generator cannot read.

The [`UCFDataType`](../api/attributes/ucf-data-type.md) and
[`UCFFolderPath`](../api/attributes/ucf-folder-path.md) reference pages list every option.

Next: [Custom property editors](custom-property-editors.md).
