---
sidebar_position: 18
title: "UCFType"
---

# UCFType

`UCFTypeAttribute` is the abstract base class of [`UCFDocument`](ucf-document.md),
[`UCFElementType`](ucf-element-type.md), [`UCFMedia`](ucf-media.md) and [`UCFMember`](ucf-member.md).
It holds the settings every content type shares: name, alias, icon and variations. You never apply it
directly; the generator recognizes the four derived attributes by name.

## Usage

```csharp
public abstract class UCFTypeAttribute : Attribute
```

- Targets: none declared (the derived attributes are `AttributeTargets.Class`).
- `AllowMultiple`: `false`. Inherited: the derived attributes set `Inherited = false`.
- Abstract, so it cannot be applied. The derived attributes are all sealed.

## Constructor

```csharp
protected UCFTypeAttribute(string name)
```

| Parameter | Description |
| --------- | ----------- |
| `name` | The display name shown in the backoffice. Required by every derived attribute as its first argument. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Name` | `string` | – | The display name, from the constructor. |
| `Alias` | `string?` | derived from `Name` | The Umbraco alias. Set it only to override the derived alias. |
| `Icon` | `string?` | `null` | The backoffice icon, such as `UmbracoIcons.Document` (`"icon-document"`). `null` means no icon: synchronization clears an icon set in the backoffice. |
| `Variations` | `string?` | `null` | How the type varies: `Invariant`, `Culture`, `Segment`, `CultureAndSegment`, or a comma-separated combination such as `"Culture, Segment"`. `null` leaves the existing setting unchanged. |

## Behaviour

- **Alias.** Without `Alias`, the alias is derived from `Name` (`"Article Page"` → `articlePage`). The
  alias identifies the type: changing it makes the next synchronization look for a different type. Document,
  Element, Media and Member Types share one alias scope when checked for duplicates
  ([UCF101](../../analyzers/ucf101.md)); Data Types have a scope of their own, so a Data Type may use
  the same alias as a content type.
- **Icon.** Use the generated [`UmbracoIcons`](../generated-constants.md#umbracoicons) constants to avoid
  typos. A custom icon string is passed to Umbraco as is. The icon is code-first owned like the other
  type settings: leaving `Icon` unset clears an icon chosen in the backoffice on every synchronization.
  The type is then saved with no icon at all (`null`); Umbraco does not fill in a default.
- **Variations.** Parsed case-insensitively; `Nothing` is accepted as a synonym for `Invariant`. An
  invalid value is [UCF126](../../analyzers/ucf126.md). A property can only vary in ways its type allows
  ([UCF127](../../analyzers/ucf127.md)). Because `null` means "leave as is", you can let editors set
  variations in the backoffice until you decide to own them in code.

## Diagnostics

- [UCF100](../../analyzers/ucf100.md) Invalid alias
- [UCF101](../../analyzers/ucf101.md) Duplicate alias
- [UCF126](../../analyzers/ucf126.md) Invalid variations value
- [UCF127](../../analyzers/ucf127.md) Property varies in a way its type does not

## Example

```csharp snippet="Reference/Models/ArticlePage.cs#document" title="Models/ArticlePage.cs"
```
