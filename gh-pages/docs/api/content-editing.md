---
sidebar_position: 9
title: "Content editing"
---

# Content editing

Published models are read-only. To create or change content from code, the generator also emits a nested
`Writable` class for every Document Type and Element Type, such as `ArticlePage.Writable`. It reads and writes
the stored values of one item through typed properties, so you don't call `IContent.SetValue` with string
aliases. You get, create and save writable models with `ICodeFirstContentEditor`.

:::note
This is a prototype. Only some property editors have typed values yet (see [Value types](#value-types)), and
saving goes straight to Umbraco's `IContentService` / `IElementService`. `Save` does not validate; use
`SaveValidated` to apply mandatory, regex and editor validation before saving. Neither applies the rules of
Umbraco's `IContentEditingService`, such as user permissions and allowed child types.
:::

```csharp snippet="Reference/Services/ContentEditingExamples.cs#content-editor" title="Services/ContentEditingExamples.cs"
```

## The generated `Writable` class

`ArticlePage.Writable` derives from `CodeFirstWritableContent` and implements `ICodeFirstWritable<TSelf>`. It
has one property per code-first property, including the ones from compositions:

- **Invariant properties** read and write the value without a culture.
- **Properties that vary by culture** use the culture the writable model was created with. They throw
  `InvalidOperationException` when it has none. They also get `GetX(culture, segment)` and
  `SetX(value, culture, segment)` methods for any other culture.
- **`Name`** is the item's name, in the writable model's culture when the content type varies by culture.
- **`Key`** and **`Culture`** are read-only. `Values` is the `ICodeFirstContentValues` the model reads and
  writes through.

A property named like a member of `CodeFirstWritableContent` (such as `Name`) hides it. No `Writable` class is
generated for a declaration that already has a member named `Writable`; [UCF155](../analyzers/ucf155.md)
warns about it.

### Value types

Published models expose converted values (`IPublishedContent`, `BlockListModel`, `MediaWithCrops`), but Umbraco
stores something else (UDI strings, block JSON) and has no converter back. A writable property therefore uses
the type Umbraco stores:

| Property | Writable type |
| -------- | ------------- |
| Data Type using `UmbracoEditors.DocumentPicker` (`Umbraco.ContentPicker`) | `GuidUdi?` |
| Data Type using `UmbracoEditors.ContentPicker` (`Umbraco.MultiNodeTreePicker`) | `IReadOnlyList<GuidUdi>?`, stored comma-separated |
| Declared as `string`, a number, `bool`, `DateTime`, `DateTimeOffset` or `Guid` | the declared type, always nullable |
| Anything else: media pickers, block editors, rich text, tags, other pickers | `object?`, the raw stored value |

Every writable type is nullable, value types included, even when the published model's property is not: an
item that has no value reads as `null`, and setting a property to `null` clears the stored value.

The editor is known only for code-first Data Types; a property that uses `DataTypeKey` is typed from its
declared type.

## `ICodeFirstContentEditor`

Namespace `Shorthand.UmbracoCodeFirst.Contracts`, registered as a singleton by the composer.

| Member | Description |
| ------ | ----------- |
| `TWritable? Get<TWritable>(Guid key, string? culture)` | Gets the item. Returns `null` when it does not exist or is of another content type. Element Types are read from the element library. |
| `TWritable? Create<TWritable>(string name, Guid? parentKey, string? culture)` | Creates an unsaved item under a document (or element folder for Element Types), or at the root when `parentKey` is `null`. Returns `null` when the content type or parent does not exist. |
| `CodeFirstSaveResult Save(CodeFirstWritableContent writable)` | Saves without publishing or validating. |
| `CodeFirstSaveResult SaveValidated(CodeFirstWritableContent writable)` | Validates like publishing does (mandatory, regex and editor validation) and saves only when the item is valid. Validates `Culture` plus invariant properties when the content type varies by culture and a culture is set, otherwise every culture. An invalid item is not saved, and the result has status `PropertyValidationError`. |
| `CodeFirstSaveResult SaveAndPublish(CodeFirstWritableContent writable)` | Saves and publishes. When the content type varies by culture, publishes `Culture`, or every culture the item has a name in when `Culture` is not set. |

`CodeFirstSaveResult` (namespace `Shorthand.UmbracoCodeFirst.Editing`) has `Success`, `Status` (Umbraco's
result type, such as `FailedPublishContentInvalid`, or `PropertyValidationError` from `SaveValidated`) and `Messages` (Umbraco's event messages and the aliases of
invalid properties).

The Backoffice package adds two extension methods in `Shorthand.UmbracoCodeFirst.Backoffice.Extensions`:

- `editor.Get<TWritable>(IPublishedElement published, string? culture)` gets the item behind a published model.
- `writable.GetUmbracoContent()` returns the wrapped `IContent` or `IElement`, for anything the writable model
  does not cover, such as a value from an editor without a typed writer.

## `ICodeFirstContentValues`

Namespace `Shorthand.UmbracoCodeFirst.Contracts`. The Umbraco-free view of one item's stored values that a
writable model reads and writes through (`Key`, `ContentTypeAlias`, `VariesByCulture`, `GetName`/`SetName`,
`GetValue<T>`/`SetValue`). The Backoffice package implements it over `IContent` and `IElement`. Implement it
yourself to test code that uses writable models without Umbraco:

```csharp
var article = new ArticlePage.Writable(fakeValues, "en-US");
```
