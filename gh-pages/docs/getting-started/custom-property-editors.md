---
sidebar_position: 4
title: "Custom property editors"
---

# Custom property editors

Umbraco's built-in editors cover most properties, but sooner or later a site needs an editor of its own.
This step adds one to the example site and gives the Blog Post a **Tagline** property that uses it.

Building the editor itself is covered by Umbraco's
[Creating a Property Editor](https://docs.umbraco.com/umbraco-cms/extend-your-project/tutorials/creating-a-property-editor)
tutorial. This page borrows its *Suggestions* editor, a text input with a button that fills in a random
suggestion, and shows how to declare a Data Type for it in code.

## Two aliases

A property editor has two parts, and a Data Type names both:

- **The schema** runs on the server. It decides how the value is stored and validated. Its alias is the
  *editor alias*, such as `Umbraco.TextBox`.
- **The UI** runs in the backoffice. It is the element editors see and type into. Its alias is the
  *UI alias*, such as `Umb.PropertyEditorUi.TextBox`.

Most custom editors, including the one in Umbraco's tutorial, are only a new UI. They reuse one of
Umbraco's schemas, such as `Umbraco.Plain.String` for a string or `Umbraco.Plain.Json` for a JSON value,
so no C# is needed on the server.

## The editor

A UI is registered with an `umbraco-package.json` manifest in a folder under `App_Plugins`. The example
site keeps the editor in `wwwroot/App_Plugins/Suggestions`:

```json snippet="Site/wwwroot/App_Plugins/Suggestions/umbraco-package.json" title="wwwroot/App_Plugins/Suggestions/umbraco-package.json"
```

Two values in it matter to Code First:

- **`alias`** is the UI alias.
- **`meta.propertyEditorSchemaAlias`** is the editor alias of the schema the UI works with.

The manifest also declares two settings, `placeholder` and `maxChars`, which show up when the Data Type
is edited in the backoffice. The element reads them from its `config`:

```js snippet="Site/wwwroot/App_Plugins/Suggestions/suggestions.js#config" title="wwwroot/App_Plugins/Suggestions/suggestions.js"
```

The example site's `suggestions.js` is the tutorial's element written as a plain JavaScript module, so it
works without a build step. In a real project, follow the tutorial and build it from TypeScript with Vite.

## Describe the editor in C#

You could pass both aliases to `UCFDataType` as strings. A small class that describes the editor is
better: the aliases live in one place, and every Data Type that uses the editor refers to it the same way
it refers to a built-in editor such as `typeof(UmbracoEditors.TextBox)`:

```csharp snippet="Site/Models/DataTypes/TaglineDataType.cs#suggestions-editor" title="Models/DataTypes/TaglineDataType.cs"
```

- **`Alias` and `UiAlias`** must be public `const string` fields. `UCFDataType` reads them when the class
  is passed as the editor. If either one is missing, the generator reports
  [UCF140](../analyzers/ucf140.md).
- **`Configuration`** is the editor's typed configuration. It derives from
  `CodeFirstEditorConfigurationDefinition` (namespace `Shorthand.UmbracoCodeFirst.Metadata`), the base
  class of every `UmbracoEditors.*.Configuration`. Its properties are serialized with camelCase names, so
  `MaxChars` is written as `maxChars`. That is the setting alias in the manifest and the alias the element
  reads. Nesting the class inside the editor class is not required, but it matches the built-in editors.

## Declare the Data Type

The Data Type passes the editor class and a configuration that derives from the editor's
`Configuration`, like the [Heading](data-types.md#a-data-type-with-typed-configuration) Data Type does
for the text box:

```csharp snippet="Site/Models/DataTypes/TaglineDataType.cs#tagline-data-type" title="Models/DataTypes/TaglineDataType.cs"
```

The analyzers check the editor alias, not the UI alias. `Umbraco.Plain.String` is one of Umbraco's own
schemas and is in the built-in editor catalog, so [UCF108](../analyzers/ucf108.md) has nothing to report.
[UCF109](../analyzers/ucf109.md) still checks every property that uses the Data Type against what the
schema returns, which is a `string`.

Properties left `null` in the configuration are not written, so the editor's own defaults apply. When the
editor has no settings, leave out the configuration type: `UCFDataType("Tagline", typeof(SuggestionsEditor))`.
For a quick setting you can use `ConfigurationJson` instead of a class, for example
`ConfigurationJson = """{ "maxChars": 120 }"""`.

### Without an editor class

For a simple editor that is used by one Data Type and has no settings, the editor class is optional.
Pass the schema alias and the UI alias as strings instead:

```csharp snippet="Reference/Models/TextDataTypes.cs#custom-editor-strings" title="Models/TextDataTypes.cs"
```

The analyzers treat it the same way: `Umbraco.Plain.String` is in the catalog, so there is no UCF108, and
properties are checked as `string`. The UI alias is repeated in every Data Type that uses the editor, so
move to an editor class once a second Data Type needs it or the editor gets settings.

## Use it

A property uses the Data Type through its generated alias constant, like any other Data Type:

```csharp snippet="Site/Models/Documents/BlogPost.cs#blog-post-tagline" title="Models/Documents/BlogPost.cs"
```

Build and start the site. Synchronization creates the **Tagline** Data Type in the **My Site** folder,
with **Suggestions** as its property editor. The settings declared in the manifest show the values from
`TaglineConfiguration`:

![The Tagline Data Type with the Suggestions editor and its two settings](/img/screenshots/data-type-tagline.png)

A Blog Post now has a Tagline field with the suggestion button:

![The Tagline property on a Blog Post, using the Suggestions editor](/img/screenshots/content-blog-post-tagline.png)

## Editors with a schema of their own

Some editors need server-side behaviour, such as validation or a custom storage format. They register their
own schema with a `DataEditor` class, and packages often do the same. Point `Alias` at that schema's
alias instead:

```csharp snippet="Reference/Models/TextDataTypes.cs#custom-schema-editor" title="Models/TextDataTypes.cs"
```

That alias is not in the built-in editor catalog, so [UCF108](../analyzers/ucf108.md) reports it as an
error. When you have checked the alias, suppress the diagnostic around the declaration as above. Another
option is a [catalog override](../api/property-editors.md#overriding-the-catalog-for-the-analyzers), which
also lets UCF109 check the property types. The override replaces the built-in catalog, so it has to
include Umbraco's editors as well.

Synchronization checks the editor alias too. When no installed schema has that alias, the Data Type fails
with `references unknown editor`.

## Value converters

By default the published value is whatever the schema returns: a `string` for `Umbraco.Plain.String`. To
give the property a richer type, add a
[property value converter](https://docs.umbraco.com/umbraco-cms/extend-your-project/backoffice-extensions/property-editors/property-value-converters)
that matches the UI alias (`propertyType.EditorUiAlias == SuggestionsEditor.UiAlias`). Then declare the
property as the converter's type. UCF109 compares the property with the schema's return type, not the
converter's, so suppress it on that property as shown in
[UCF109: When to suppress](../analyzers/ucf109.md#when-to-suppress).

## Gotchas

- **The UI alias is not checked when you build.** A typo in `UiAlias`, or a manifest that does not load,
  still synchronizes. The backoffice then shows the property without its editor. Check the alias against
  the manifest, and look at the Data Type in **Settings > Data Types** after the first run.
- **The manifest is cached.** Umbraco reads `umbraco-package.json` at startup and caches it. Restart the
  site after you change it, and hard-refresh the backoffice if the new element does not appear.
- **Setting aliases are not checked either.** A configuration property that the manifest does not declare
  is still written to the Data Type, but nothing reads it.
- **Changing the schema does not convert stored values.** As with built-in editors, moving a Data Type that
  is in use to another schema can leave existing content in a format the new schema does not expect.

The [`UCFDataType`](../api/attributes/ucf-data-type.md) reference lists every option, and
[Property editors and configuration](../api/property-editors.md) describes the configuration classes.

Next: [Document Types](document-types.md).
