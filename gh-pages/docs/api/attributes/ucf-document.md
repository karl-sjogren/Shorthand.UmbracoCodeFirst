---
sidebar_position: 6
title: "UCFDocument"
---

# UCFDocument

`UCFDocumentAttribute` declares a Document Type. The class becomes the Document Type's published model:
the generator adds the `PublishedContentModel` base class, a constructor, `ModelTypeAlias`,
`PropertyAliases` and an implementation for every `partial` property marked with
[`UCFProperty`](ucf-property.md).

## Usage

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UCFDocumentAttribute : UCFTypeAttribute
```

- Targets: classes. The class must be `partial`; the generator ignores a class that is not.
- `AllowMultiple`: `false`. Inherited: no. Sealed: yes.
- Derives from [`UCFType`](ucf-type.md).

## Constructor

```csharp
public UCFDocumentAttribute(string name)
```

| Parameter | Description |
| --------- | ----------- |
| `name` | The display name of the Document Type. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Name` | `string` | – | The display name, from the constructor. |
| `Alias` | `string?` | derived from `Name` | The Document Type alias. |
| `Icon` | `string?` | `null` | The backoffice icon, for example `UmbracoIcons.Article`. `null` clears an icon set in the backoffice. |
| `Variations` | `string?` | `null` | `Invariant`, `Culture`, `Segment` or `CultureAndSegment`. `null` leaves it unchanged. |
| `Key` | `string?` | `null` | A fixed Umbraco key (GUID), so the type has the same key in every environment. See [UCFType](ucf-type.md#behaviour). |
| `AllowAsRoot` | `bool` | `false` | Whether content of this type can be created at the root of the content tree. |
| `AllowedTemplateAliases` | `string[]` | `[]` | Aliases of the Templates the Document Type may use. Use the generated [`UmbracoTemplates`](../generated-constants.md#umbracotemplates) constants. |
| `DefaultTemplateAlias` | `string?` | `null` | The default Template. It must also be listed in `AllowedTemplateAliases`. |
| `AllowedChildAliases` | `string[]` | `[]` | Aliases of the Document Types allowed as children, in the order the backoffice shows them. |

## Behaviour

- **Kind and model.** The definition kind is `DocumentType`. The generated model derives from
  `PublishedContentModel` and gets `[PublishedModel("alias")]`; see
  [Generated constants](../generated-constants.md#published-models).
- **Templates.** Synchronization sets the allowed Templates and the default Template on every run. A
  Template alias that does not exist in Umbraco fails the Document Type; one that matches no code-first
  Template is [UCF147](../../analyzers/ucf147.md). A default Template outside the
  allowed list is [UCF119](../../analyzers/ucf119.md). Removing `DefaultTemplateAlias` later does not clear
  the default Template: the one already set in Umbraco stays as it is.
- **Allowed children.** Synchronized on every run, in the declared order. Use string constants or another
  generated model's `ModelTypeAlias` (`[ArticleComment.ModelTypeAlias]`); an expression the generator
  cannot resolve is [UCF113](../../analyzers/ucf113.md). An alias that matches no Document Type fails the item at runtime;
  a constant that matches no code-first Document or Element Type is [UCF146](../../analyzers/ucf146.md).
- **Ownership.** A Document Type is created when no type with the alias exists. If one exists that code
  first did not create, synchronization skips it rather than taking it over. See
  [Ownership and cleanup](../../how-it-works/ownership-and-cleanup.md).
- **Related attributes.** [`UCFComposite`](ucf-composite.md), [`UCFFolderPath`](ucf-folder-path.md),
  [`UCFDescription`](ucf-description.md), [`UCFCollection`](ucf-collection.md) and
  [`UCFHistoryCleanup`](ucf-history-cleanup.md) can be combined with it.

## Diagnostics

- [UCF001](../../analyzers/ucf001.md) Unsupported published model property type
- [UCF100](../../analyzers/ucf100.md) Invalid alias
- [UCF101](../../analyzers/ucf101.md) Duplicate alias
- [UCF110](../../analyzers/ucf110.md) Incompatible composition type
- [UCF113](../../analyzers/ucf113.md) Unresolved allowed child alias
- [UCF119](../../analyzers/ucf119.md) Default template not allowed
- [UCF126](../../analyzers/ucf126.md) Invalid variations value
- [UCF135](../../analyzers/ucf135.md) Unsupported declaration class
- [UCF138](../../analyzers/ucf138.md) Unsupported published model constructor
- [UCF146](../../analyzers/ucf146.md) Unknown allowed child alias
- [UCF147](../../analyzers/ucf147.md) Unknown template alias

## Example

```csharp snippet="Reference/Models/ArticlePage.cs#document" title="Models/ArticlePage.cs"
```

An explicit alias, for a Document Type whose alias should not follow its name:

```csharp snippet="Reference/Models/ArticlePage.cs#explicit-alias" title="Models/ArticlePage.cs"
```
