---
sidebar_position: 2
title: "UCFCollection"
---

# UCFCollection

`UCFCollectionAttribute` shows the children of a Document Type or Media Type as a collection (list view)
instead of in the tree. The layout, columns, page size and ordering come from a configuration class that
derives from `CodeFirstCollectionConfiguration`.

## Usage

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UCFCollectionAttribute(Type collectionConfiguration) : Attribute
```

- Targets: classes with [`UCFDocument`](ucf-document.md) or [`UCFMedia`](ucf-media.md).
- `AllowMultiple`: `false`. Inherited: no. Sealed: yes.

## Constructor

```csharp
public UCFCollectionAttribute(Type collectionConfiguration)
```

| Parameter | Description |
| --------- | ----------- |
| `collectionConfiguration` | A concrete class deriving from `CodeFirstCollectionConfiguration` with a public parameterless constructor. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `CollectionConfiguration` | `Type` | – | The configuration class, from the constructor. |

## Configuration class

Derive from `CodeFirstCollectionConfiguration`, or from `CodeFirstCollectionConfiguration<T>` to get the
protected `Alias(item => item.Property)` helper that returns a property alias of `T`. Set the properties in
the constructor:

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `List` | `bool` | `true` | Offer the table layout. |
| `Grid` | `bool` | `true` | Offer the grid layout. |
| `ListViewAlias` | `string?` | `null` | A custom collection view alias for the table layout; `null` uses `Umb.CollectionView.Document.Table` or `Umb.CollectionView.Media.Table`. |
| `PageSize` | `int` | `10` | Items per page. Must be greater than zero. |
| `OrderBy` | `string` | `"sortOrder"` | The field to order by: `"name"` or the alias of one of the columns. |
| `OrderDirection` | `string` | `"desc"` | `"asc"` or `"desc"`. |
| `Columns` | `IReadOnlyList<CodeFirstCollectionColumn>` | Sort, Last edited, Created by | The columns, in order. Aliases must be unique (case-insensitive) and headers non-empty. |

`CodeFirstCollectionColumn(string Alias, string Header, string? NameTemplate = null)` describes a
column. Use the `CodeFirstCollectionSystemFields` constants for Umbraco's built-in fields (`Name`,
`ContentTypeAlias`, `CreateDate`, `SortOrder`, `UpdateDate`, `Creator`, `Updater`, `Published`); any
other alias is a property alias. `IsSystem` tells them apart.

## Behaviour

- **Compile time.** A type that does not derive from `CodeFirstCollectionConfiguration` gets both
  [UCF115](../../analyzers/ucf115.md) (from the analyzer) and [UCF114](../../analyzers/ucf114.md) (from
  the source generator). UCF114 also reports an abstract type, a missing public parameterless
  constructor, or the attribute on an Element or Member Type. On a class that is not a content type
  (a Data Type, Language, Webhook or plain class) the attribute is ignored without a diagnostic.
- **Runtime validation.** The generated registry calls `CodeFirstCollectionConfiguration.FromType`, which
  creates the class and returns `CodeFirstCollectionSettings` (the JSON, the layouts, the page size and an
  `Error`). It requires at least one layout, a positive page size, `asc` or `desc`, a non-blank
  `ListViewAlias` when set, at least one column (even when ordering by `name`), columns with non-blank,
  unique aliases (compared case-insensitively) and non-empty headers, and a non-blank `OrderBy` that is
  `name` or a column alias (compared case-sensitively). When `Error` is set, the type fails to synchronize with that message.
  [UCF150](../../analyzers/ucf150.md) reports these problems at compile time for values set in the
  configuration constructor.
- **Synchronization.** Code first creates and owns a collection Data Type (`Umbraco.ListView` with
  `Umb.PropertyEditorUi.Collection`) named `Code First <Kind> <alias> collection`, with the alias
  `collection:<Kind>:<alias>` (see `CodeFirstCollectionSettings.GetDataTypeAlias`), and assigns it to the
  type. If the type already uses a collection that code first does not own, the type fails rather than
  overwriting it.
- **Removing.** Removing the attribute detaches the managed collection from the type. A collection set in
  the backoffice is left alone.

## Diagnostics

- [UCF114](../../analyzers/ucf114.md) Invalid collection configuration
- [UCF115](../../analyzers/ucf115.md) Invalid collection configuration type
- [UCF150](../../analyzers/ucf150.md) Invalid collection configuration value

## Example

```csharp snippet="Reference/Models/NewsArchive.cs#collection" title="Models/NewsArchive.cs"
```
