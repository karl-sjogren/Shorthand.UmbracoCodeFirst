---
sidebar_position: 12
title: "UCFMedia"
---

# UCFMedia

`UCFMediaAttribute` declares a Media Type. Media Types get no published model; the generator adds a
nested `PropertyAliases` class with one constant per property, so you can read values with
`media.Value<T>(DocumentFile.PropertyAliases.Summary)`.

## Usage

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class UCFMediaAttribute : UCFTypeAttribute
```

- Targets: classes. The class must be `partial`; the generator ignores a class that is not.
- `AllowMultiple`: `false`. Inherited: no. Sealed: yes.
- Derives from [`UCFType`](ucf-type.md).

## Constructor

```csharp
public UCFMediaAttribute(string name)
```

| Parameter | Description |
| --------- | ----------- |
| `name` | The display name of the Media Type. |

## Properties

| Property | Type | Default | Description |
| -------- | ---- | ------- | ----------- |
| `Name` | `string` | – | The display name, from the constructor. |
| `Alias` | `string?` | derived from `Name` | The Media Type alias. |
| `Icon` | `string?` | `null` | The backoffice icon. `null` clears an icon set in the backoffice. |
| `Variations` | `string?` | `null` | `Invariant`, `Culture`, `Segment` or `CultureAndSegment`. `null` leaves it unchanged. |
| `Key` | `string?` | `null` | A fixed Umbraco key (GUID), so the type has the same key in every environment. See [UCFType](ucf-type.md#behaviour). |
| `AllowAsRoot` | `bool` | `false` | Whether media of this type can be created at the root of the media tree. |
| `AllowedChildAliases` | `string[]` | `[]` | Aliases of the Media Types allowed as children, in display order. |

## Behaviour

- **Kind.** The definition kind is `MediaType`. Media Types are synchronized with the other content types
  (compositions first).
- **Properties.** Properties are ordinary (non-partial) properties, because no model implements them.
- **Allowed children.** Resolved against Media Types and synchronized on every run. An unknown alias
  fails the Media Type; a constant that matches no code-first Media Type is
  [UCF146](../../analyzers/ucf146.md). Media Types have no generated `ModelTypeAlias`, so list them as string aliases
  (or constants); an expression that is neither is reported as [UCF113](../../analyzers/ucf113.md).
- **Collections.** A Media Type can carry [`UCFCollection`](ucf-collection.md), for example for folders.
- **Compositions.** A Media Type can only compose Media Types ([UCF110](../../analyzers/ucf110.md)).

## Diagnostics

- [UCF100](../../analyzers/ucf100.md) Invalid alias
- [UCF101](../../analyzers/ucf101.md) Duplicate alias
- [UCF110](../../analyzers/ucf110.md) Incompatible composition type
- [UCF113](../../analyzers/ucf113.md) Unresolved allowed child alias
- [UCF116](../../analyzers/ucf116.md) Property alias constants conflict
- [UCF126](../../analyzers/ucf126.md) Invalid variations value
- [UCF135](../../analyzers/ucf135.md) Unsupported declaration class
- [UCF146](../../analyzers/ucf146.md) Unknown allowed child alias

## Example

```csharp snippet="Reference/Models/DocumentFile.cs#media" title="Models/DocumentFile.cs"
```
