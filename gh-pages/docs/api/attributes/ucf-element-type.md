---
sidebar_position: 7
title: "UCFElementType"
---

# UCFElementType

`UCFElementTypeAttribute` declares an Element Type: a Document Type with "Is an Element Type" set, used
for blocks, element pickers and settings. Like a Document Type it gets a generated published model,
deriving from `PublishedElementModel`.

## Usage

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UCFElementTypeAttribute : UCFTypeAttribute
```

- Targets: classes. The class must be `partial`; the generator ignores a class that is not.
- `AllowMultiple`: `false`. Inherited: no. Sealed: yes.
- Derives from [`UCFType`](ucf-type.md).

## Constructor

```csharp
public UCFElementTypeAttribute(string name)
```

| Parameter | Description |
| --------- | ----------- |
| `name` | The display name of the Element Type. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Name` | `string` | – | The display name, from the constructor. |
| `Alias` | `string?` | derived from `Name` | The Element Type alias. |
| `Icon` | `string?` | `null` | The backoffice icon. `null` clears an icon set in the backoffice. |
| `Variations` | `string?` | `null` | `Invariant`, `Culture`, `Segment` or `CultureAndSegment`. `null` leaves it unchanged. |
| `Key` | `string?` | `null` | A fixed Umbraco key (GUID), so the type has the same key in every environment. See [UCFType](ucf-type.md#behaviour). |
| `AllowInLibrary` | `bool` | `false` | Whether the Element Type can be used for elements created in the element library. |

## Behaviour

- **Kind.** The definition kind is `DocumentType` with `IsElement` set, so Element Types and Document
  Types share one alias scope and synchronize together (compositions first).
- **Model.** The generated model derives from `PublishedElementModel` and its constructor takes an
  `IPublishedElement`. `ModelItemType` is `PublishedItemType.Element`.
- **Blocks.** Block List, Block Grid, Single Block and rich text blocks reference Element Types by type
  (`new CodeFirstBlockType(typeof(Hero))`); see [Block editor configuration](../block-editors.md).
  Referenced Element Types must be declared in code.
- **Compositions.** An Element Type can compose other Element Types. Mixing elements and documents in a
  composition is [UCF110](../../analyzers/ucf110.md).

## Diagnostics

- [UCF001](../../analyzers/ucf001.md) Unsupported published model property type
- [UCF100](../../analyzers/ucf100.md) Invalid alias
- [UCF101](../../analyzers/ucf101.md) Duplicate alias
- [UCF110](../../analyzers/ucf110.md) Incompatible composition type
- [UCF126](../../analyzers/ucf126.md) Invalid variations value
- [UCF135](../../analyzers/ucf135.md) Unsupported declaration class
- [UCF138](../../analyzers/ucf138.md) Unsupported published model constructor

## Example

```csharp snippet="Reference/Models/Hero.cs#element-type" title="Models/Hero.cs"
```
