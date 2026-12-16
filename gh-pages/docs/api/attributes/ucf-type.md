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
| `Key` | `string?` | `null` | A fixed Umbraco key (GUID) for the type, such as `"3f1c6a2e-8b4d-4e7a-9c5f-1d2e3a4b5c6d"`. `null` lets Umbraco pick a random key. |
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
- **Key.** `Key` gives the type a fixed Umbraco key, a GUID, so it is the same in every
  environment. Generate the GUID once and never change it. Block List and Block Grid values store their Element Type's key, so content copied between environments only works when the keys match.
  - **Created:** a new type gets exactly this key.
  - **Found:** synchronization looks for the key before the alias, so changing the alias while keeping
    the key renames the existing type instead of creating a new one.
  - **Already created with another key:** Umbraco cannot change the key of a saved item, so it keeps
    its own key and is still updated. The item's result says that its key is not the declared one,
    and a warning is logged. Recreate it, or copy its key into `Key`, to make environments match.
  - **Owned by someone else:** when the key belongs to an item Code First does not own, the
    declaration is `Skipped`.

  A key that is not a GUID is [UCF156](../../analyzers/ucf156.md). A key used by two declarations, of
  any kind, is [UCF157](../../analyzers/ucf157.md).
- **Variations.** Parsed case-insensitively; `Nothing` is accepted as a synonym for `Invariant`. An
  invalid value is [UCF126](../../analyzers/ucf126.md). A property can only vary in ways its type allows
  ([UCF127](../../analyzers/ucf127.md)). Because `null` means "leave as is", you can let editors set
  variations in the backoffice until you decide to own them in code.

## Diagnostics

- [UCF100](../../analyzers/ucf100.md) Invalid alias
- [UCF101](../../analyzers/ucf101.md) Duplicate alias
- [UCF126](../../analyzers/ucf126.md) Invalid variations value
- [UCF127](../../analyzers/ucf127.md) Property varies in a way its type does not
- [UCF156](../../analyzers/ucf156.md) Invalid key
- [UCF157](../../analyzers/ucf157.md) Duplicate key

## Example

```csharp snippet="Reference/Models/ArticlePage.cs#document" title="Models/ArticlePage.cs"
```

An Element Type with a fixed key, so block content that uses it can move between environments:

```csharp snippet="Reference/Models/Testimonial.cs#keyed-element-type" title="Models/Testimonial.cs"
```
