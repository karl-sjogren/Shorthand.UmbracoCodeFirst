---
sidebar_position: 4
title: "UCFDataType"
---

# UCFDataType

`UCFDataTypeAttribute` declares a Data Type: a property editor plus its configuration. The generator adds
a `public const string Alias` to the class, which properties use to reference the Data Type
(`[UCFProperty("Title", TextDataType.Alias)]`).

## Usage

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UCFDataTypeAttribute : Attribute
```

- Targets: classes. The class must be `partial` (the generator ignores a class that is not); it usually
  has no body.
- `AllowMultiple`: `false`. Inherited: no. Sealed: yes.

## Constructors

```csharp
public UCFDataTypeAttribute(string name, Type editor)
public UCFDataTypeAttribute(string name, Type editor, Type configurationType)
public UCFDataTypeAttribute(string name, string editorAlias, string editorUiAlias)
```

| Parameter | Description |
| --------- | ----------- |
| `name` | The Data Type name shown in the backoffice. |
| `editor` | An editor class from [`UmbracoEditors`](../property-editors.md), such as `typeof(UmbracoEditors.TextBox)`. Its public `Alias` and `UiAlias` constants are read, so your own class for a [custom editor](../../getting-started/custom-property-editors.md) works too. A type without them is [UCF140](../../analyzers/ucf140.md). |
| `configurationType` | A configuration class; sets `ConfigurationType`. |
| `editorAlias`, `editorUiAlias` | The editor alias and UI alias as strings, for editors that are not in the catalog (for example a package's editor). An alias outside the catalog is reported as [UCF108](../../analyzers/ucf108.md), an error: add the editor to a [catalog override](../property-editors.md#overriding-the-catalog-for-the-analyzers) or suppress the diagnostic. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Name` | `string` | – | The Data Type name. |
| `Alias` | `string?` | derived from `Name` | The code-first identity of the Data Type, also emitted as the generated `Alias` constant. |
| `EditorAlias` | `string` | – | The property editor alias, such as `Umbraco.TextBox`. |
| `EditorUiAlias` | `string` | – | The property editor UI alias, such as `Umb.PropertyEditorUi.TextBox`. |
| `Editor` | `Type?` | `null` | The editor class passed to the constructor; `null` for the string constructor. |
| `ConfigurationType` | `Type?` | `null` | A configuration class. Takes precedence over `ConfigurationJson`. |
| `Key` | `string?` | `null` | A fixed Umbraco key (GUID) for the Data Type. `null` lets Umbraco pick a random key. |
| `ConfigurationJson` | `string?` | `null` | The editor configuration as a JSON object. JSON that is not an object is [UCF141](../../analyzers/ucf141.md). |

## Behaviour

- **Alias.** Umbraco Data Types have no alias, so the code-first alias is stored in the Data Type's
  configuration under the key `shorthand.umbraco-codefirst`. That entry also marks the Data Type as owned
  by code first. Data Type aliases are checked for duplicates among Data Types only
  ([UCF101](../../analyzers/ucf101.md)), so a Data Type may use the same alias as a content type.
- **Key.** `Key` gives the Data Type a fixed Umbraco key, a GUID, so it is the same in every
  environment. Generate the GUID once and never change it. Use it when something outside Code First refers to the Data Type by key, such as a deployment tool.
  - **Created:** a new Data Type gets exactly this key.
  - **Found:** synchronization looks for the key before the alias, so changing the alias while keeping
    the key renames the existing Data Type instead of creating a new one.
  - **Already created with another key:** Umbraco cannot change the key of a saved item, so it keeps
    its own key and is still updated. The item's result says that its key is not the declared one,
    and a warning is logged. Recreate it, or copy its key into `Key`, to make environments match.
  - **Owned by someone else:** when the key belongs to an item Code First does not own, the
    declaration is `Skipped`.

  A key that is not a GUID is [UCF156](../../analyzers/ucf156.md). A key used by two declarations, of
  any kind, is [UCF157](../../analyzers/ucf157.md).
- **Configuration type.** Two forms are supported:
  1. A class deriving from the generated `UmbracoEditors.<Editor>.Configuration` (or any
     `CodeFirstEditorConfigurationDefinition`). It is created at runtime with its public parameterless
     constructor ([UCF139](../../analyzers/ucf139.md) when it has none) and serialized to camelCase JSON, leaving out `null` properties. This is the typed and
     recommended form; see [Property editors and configuration](../property-editors.md).
  2. Any class with public `const` fields (string, bool or numeric); it does not have to be static.
     The constants are serialized to camelCase JSON at compile time, or a single `const string Json`
     is used as is. Optional `EditorId` and `SchemaVersion` constants
     override the editor id and schema version. A class with no usable constants is
     [UCF111](../../analyzers/ucf111.md); a constant of another type is
     [UCF112](../../analyzers/ucf112.md).
- **Configuration is merged.** The JSON is merged into the existing configuration: the declared top-level
  keys are overwritten, keys you do not declare are kept. A setting you remove from code therefore stays
  at its last value in Umbraco.
- **Editor changes.** Changing the editor updates the Data Type. An editor that is not installed fails
  the item.
- **Ownership.** A Data Type is found only by the ownership key in its configuration, never by name. A
  Data Type created in the backoffice has no such key, so it is never matched or adopted. When one
  already has the declared name, the declaration is reported as `Skipped` with "A Data Type named 'X'
  that is not owned by Code First already exists. Rename the declaration or delete the manual Data
  Type." and nothing is created; types that use it fail until the clash is resolved.
- **Built-in names.** Umbraco's own Data Types, such as `Textstring`, `Textarea` or `Tags`, are the
  exception: a declaration with one of their names is created next to the built-in one, and Umbraco
  names it with a `" (1)"`-style suffix. That works, but two Data Types with almost the same name are
  confusing in the backoffice, so choose another name. [UCF134](../../analyzers/ucf134.md) points
  out such a name at compile time.
- **Ordering.** Data Types synchronize before content types. Block editors that reference Element Types
  are created first as placeholders and configured after the Element Types exist.
- **Compatibility.** The analyzers compare each property's CLR type with the editor's documented return
  type ([UCF109](../../analyzers/ucf109.md)) and check editor aliases against the catalog
  ([UCF108](../../analyzers/ucf108.md)).

## Diagnostics

- [UCF100](../../analyzers/ucf100.md) Invalid alias
- [UCF101](../../analyzers/ucf101.md) Duplicate alias
- [UCF108](../../analyzers/ucf108.md) Unknown editor alias
- [UCF109](../../analyzers/ucf109.md) Incompatible editor type
- [UCF111](../../analyzers/ucf111.md) Invalid data type configuration
- [UCF112](../../analyzers/ucf112.md) Unsupported data type configuration setting
- [UCF132](../../analyzers/ucf132.md) Invalid color picker color
- [UCF134](../../analyzers/ucf134.md) Data Type name is used by a built-in Umbraco Data Type
- [UCF135](../../analyzers/ucf135.md) Unsupported declaration class
- [UCF139](../../analyzers/ucf139.md) Data Type configuration type cannot be created
- [UCF140](../../analyzers/ucf140.md) Invalid property editor type
- [UCF141](../../analyzers/ucf141.md) Invalid Data Type configuration JSON
- [UCF151](../../analyzers/ucf151.md) Invalid block editor configuration
- [UCF156](../../analyzers/ucf156.md) Invalid key
- [UCF157](../../analyzers/ucf157.md) Duplicate key

## Examples

An editor without configuration:

```csharp snippet="Reference/Models/TextDataTypes.cs#editor-type" title="Models/TextDataTypes.cs"
```

A typed configuration class:

```csharp snippet="Reference/Models/TextDataTypes.cs#typed-configuration" title="Models/TextDataTypes.cs"
```

Raw JSON, a constants class, and the string constructor:

```csharp snippet="Reference/Models/TextDataTypes.cs#configuration-json" title="Models/TextDataTypes.cs"
```

```csharp snippet="Reference/Models/TextDataTypes.cs#constant-configuration" title="Models/TextDataTypes.cs"
```

```csharp snippet="Reference/Models/TextDataTypes.cs#explicit-editor-aliases" title="Models/TextDataTypes.cs"
```

An explicit alias and a folder:

```csharp snippet="Reference/Models/TextDataTypes.cs#explicit-alias" title="Models/TextDataTypes.cs"
```

The generated constant:

```csharp title="TextDataType.DataType.g.cs"
public partial class TextDataType {
    public const string Alias = "text";
}
```
